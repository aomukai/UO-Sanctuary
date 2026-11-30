// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.CompilerServices;
using Server;
using Server.Mobiles;

namespace Sanctuary;

// Native wildlife has no Sanctuary spawner leash. Keep its normal AI outside the provoked encounter.
internal static class WildCurseCombat
{
    private sealed class Encounter(Map map, Point3D home)
    {
        internal readonly Map Map = map;
        internal readonly Point3D Home = home;
        internal long LastContact = Core.TickCount;
        internal bool Returning;
    }

    private static readonly ConditionalWeakTable<BaseCreature, Encounter> _encounters = new();

    internal static bool Returning(BaseCreature creature) =>
        _encounters.TryGetValue(creature, out var encounter) && encounter.Returning;

    internal static bool TurnedHostile(BaseCreature creature) =>
        NecromancerEffects.Profiles?.Find(creature)?.WildHostile == true;

    internal static bool CanTurnHostile(PlayerMobile caster, BaseCreature creature) =>
        ClassCombat.CanTargetHostileOrWild(caster, creature)
        && (TurnedHostile(creature) || MobileNameColours.Classify(caster, creature) == MobileNameStyle.Neutral);

    internal static void Provoke(BaseCreature creature, PlayerMobile caster)
    {
        // Fight mode is native saved data. Keep the conversion independent of the curse deadline.
        var state = NecromancerEffects.Profiles.Find(creature);
        if (state is { WildHostile: false })
        {
            NecromancerEffects.Profiles.Store(creature, state with { WildHostile = true });
            creature.FightMode = FightMode.Closest;
            if (creature.Home == Point3D.Zero || creature.HomeMap != creature.Map)
            {
                creature.Home = creature.Location;
                creature.HomeMap = creature.Map;
            }
        }
        if (creature.AIObject is LeashedMeleeAI leashed)
        {
            leashed.ProvokeWithCurse(caster);
            return;
        }
        if (creature.AIObject is not { } ai || creature.BardPacified || !creature.CanBeHarmful(caster, false))
            return;

        var encounter = _encounters.GetValue(creature, animal => new Encounter(animal.Map, animal.Home));
        if (encounter.Returning && (encounter.Map != caster.Map || !WithinLeash(encounter, creature)
            || !WithinLeash(encounter, caster)))
            return;

        encounter.Returning = false;
        encounter.LastContact = Core.TickCount;
        creature.Combatant = caster;
        creature.FocusMob = caster;
        ai.Action = ActionType.Combat;
        ai.AITimer.Prod();
    }

    internal static bool Think(BaseCreature creature)
    {
        if (!TurnedHostile(creature) || creature.Controlled || creature.Summoned
            || creature.Map != creature.HomeMap || creature.AIObject is not { } ai || ai is LeashedMeleeAI)
        {
            _encounters.Remove(creature);
            return false;
        }

        var target = creature.Combatant;
        if (!_encounters.TryGetValue(creature, out var encounter))
        {
            if (target == null)
                return false;
            encounter = _encounters.GetValue(creature, animal => new Encounter(animal.Map, animal.Home));
        }
        bool active = target is { Alive: true, Deleted: false } && target.Map == creature.Map;
        if (!encounter.Returning && active && creature.InRange(target, creature.RangeFight) && creature.InLOS(target))
            encounter.LastContact = Core.TickCount;

        if (encounter.Returning || !WithinLeash(encounter, creature) || !active
            || Core.TickCount - encounter.LastContact >= LeashedMeleeAI.ChaseTimeoutMs)
        {
            encounter.Returning = true;
            creature.Combatant = null;
            creature.FocusMob = null;
            ai.Action = ActionType.Wander;
            if (creature.InRange(encounter.Home, 1))
            {
                _encounters.Remove(creature);
                ai.ClearMoveIntent();
            }
            else if (!creature.Frozen && !creature.Paralyzed)
                ai.MoveToPoint(encounter.Home, 1);
            return true;
        }

        if (creature.InRange(target, creature.RangeFight) && creature.InLOS(target))
            return false;
        if (!creature.Frozen && !creature.Paralyzed)
            ai.MoveTo(target, creature.InLOS(target) ? creature.RangeFight : 0);
        return true;
    }

    private static bool WithinLeash(Encounter encounter, Mobile actor) =>
        actor.InRange(encounter.Home, LeashedMeleeAI.HomeRadius);
}
