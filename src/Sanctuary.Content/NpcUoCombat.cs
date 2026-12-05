// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

internal static partial class NpcUoCombat
{
    private sealed class Actor
    {
        internal long NextDecision = Core.TickCount;
        internal readonly Dictionary<NpcUoAbility, long> ReadyAt = [];
        internal long SneakUntil;
        internal long VeilUntil;
        internal Mobile SneakTarget;
        internal NpcUoAbility SneakMove;
        internal Point3D KiOrigin;
        internal long KiUntil;
        internal Clone Image;
        internal bool Initialized;
    }

    private static readonly ConditionalWeakTable<BaseCreature, Actor> _actors = new();
    private const int DecisionInterval = 800;

    internal static NpcUoAbilityUse[] Loadout(BaseCreature actor) => actor is EncounterCreature encounter
        ? encounter.Dungeon.UoAbilities ?? CreatureProfiles.UoLoadout(actor)
        : actor is HiryuFledgeling ? HiryuFledgeling.Species.UoAbilities : CreatureProfiles.UoLoadout(actor);

    internal static bool HasLoadout(BaseCreature source) => Loadout(source) is { Length: > 0 };
    internal static bool OwnsAction(BaseCreature source) => source.Spell is BankCast
        || _actors.TryGetValue(source, out var actor) && source.Hidden
            && (actor.SneakTarget != null || actor.VeilUntil > Core.TickCount);

    private static bool Present(BaseCreature source) => source is { Alive: true, Deleted: false, IsDeadBondedPet: false }
        && source.Map != null && source.Map != Map.Internal
        && source is not Clone && !World.Loading && !SpellHelper.IsTown(source.Location, source);

    private static bool CanAct(BaseCreature source) => Present(source) && !source.Frozen && !source.Paralyzed
        && !source.BardPacified && ClassCombatHooks.ActionAllowed?.Invoke(source) != false
        && NamedControl.SpecialAllowed(source) && CreatureHitRecovery.Remaining(source) == 0
        && (source is not GraveyardUndead undead || !undead.ReturningHome);

    private static bool WildCaster(BaseCreature source) =>
        !source.Controlled && !source.Summoned && source.GetMaster() is not PlayerMobile;

    internal static bool FireballSource(BaseCreature source, long? reviveOrder) =>
        Present(source) && (source is not GraveyardUndead undead || !undead.ReturningHome)
        && (reviveOrder.HasValue
            ? ReviveNativeActivation.State(source)?.Order == reviveOrder && ReviveNativeActivation.CanAct(source)
            : WildCaster(source));

    private static bool AllowedCaster(BaseCreature source, NpcUoAbility ability, long? reviveOrder) =>
        source is Zevior mystic ? mystic.ActiveOwner != null && Zevior.Knows(ability) :
        ability.Effect == NpcUoEffect.Fireball ? FireballSource(source, reviveOrder) : WildCaster(source);

    private static bool InPlay(BaseCreature source, Mobile target, int range, bool visible = true) =>
        target is { Alive: true, Deleted: false } && target.Map == source.Map && source.InRange(target, range)
        && Math.Abs(source.Z - target.Z) < 16 && (!visible || source.CanSee(target)) && source.InLOS(target)
        && !SpellHelper.IsTown(target.Location, source)
        && (source is not EncounterCreature encounter || !encounter.RepelledByRefuge(target.Location));

    internal static bool Enemy(BaseCreature source, Mobile target, int range, bool visible = true) =>
        target != source && InPlay(source, target, range, visible) && !target.Blessed
        && (source is Zevior mystic ? mystic.Hostile(target) : source.IsEnemy(target)) && ClassCombatHooks.Friendly?.Invoke(source, target) != true
        && source.CanBeHarmful(target, false) && ClassCombatHooks.TargetAllowed?.Invoke(source, target) != false;

    private static bool Ally(BaseCreature source, Mobile target, int range) =>
        InPlay(source, target, range) && (source is Zevior mystic ? mystic.Allied(target) : target == source || ClassCombat.Friendly(source, target)
            || target is BaseCreature creature && creature is not BaseVendor && source.IsFriend(creature) && !source.IsEnemy(creature))
        && source.CanBeBeneficial(target, false);

    private static bool Ready(Actor actor, NpcUoAbility ability, long now) =>
        !actor.ReadyAt.TryGetValue(ability, out var until) || now - until >= 0;

    private static void Cooldown(Actor actor, NpcUoAbility ability, NpcUoAbilityUse use, long now) =>
        actor.ReadyAt[ability] = now + (use.CooldownMs ?? ability.CooldownMs);

    private static bool Roll(NpcUoAbility ability, NpcUoAbilityUse use) =>
        Utility.Random(100) < (use.Chance ?? ability.Chance);

    private static bool Useful(BaseCreature source, Mobile target, NpcUoAbility ability) => ability.Effect switch
    {
        NpcUoEffect.Heal when ability.Variant == "cleanse" && (target.Poisoned || HasHarmful(target)) => true,
        NpcUoEffect.Heal when source is YomotsuEncounter { IsPriest: true } && (target == source || target is not YomotsuEncounter) => false,
        NpcUoEffect.Renewal when HasEffect(target, ability) => false,
        NpcUoEffect.Renewal when target.Poisoned => true,
        NpcUoEffect.Heal or NpcUoEffect.Renewal => (long)SkillHealth.Balance256(target) * 100 <= (long)SkillHealth.Maximum256(target) * 70
            && !target.Poisoned && !Mortal(target),
        NpcUoEffect.Cure when ability.Variant == "purge" => EffectsOn(target).Any(lease => !HarmfulEffect(lease.Ability)),
        NpcUoEffect.Cure => target.Poisoned || ability.Variant == "cleanse" && HasHarmful(target),
        NpcUoEffect.Poison or NpcUoEffect.Infectious => !target.Poisoned,
        NpcUoEffect.Paralyze or NpcUoEffect.Nerve or NpcUoEffect.Sleep => ControlReady(target),
        NpcUoEffect.Mirror => !_actors.TryGetValue(source, out var actor) || actor.Image is not { Alive: true, Deleted: false },
        NpcUoEffect.DispelField => FindEnemyField(source, ability.Range) != null,
        NpcUoEffect.ManaDrain or NpcUoEffect.ManaVampire => target is PlayerMobile && target.Mana > 0,
        NpcUoEffect.Rot when target is not PlayerMobile => false,
        NpcUoEffect.Dismount => target.Mounted,
        NpcUoEffect.Hide when source is YomotsuEncounter { IsPriest: true } priest => !source.Hidden && priest.IsTargeted(ability.Range),
        NpcUoEffect.Hide => source.Hits * 2 <= source.HitsMax && !source.Hidden,
        NpcUoEffect.FireWeapon when ability.Variant == "weapon" => HasMeleeWeapon(source) && !HasEffect(source, ability),
        NpcUoEffect.Honor => (long)target.Hits * 100 <= (long)target.HitsMax * 25,
        NpcUoEffect.Omen or NpcUoEffect.Oath or NpcUoEffect.Plague or NpcUoEffect.Stat or NpcUoEffect.Rot
            or NpcUoEffect.Reflect or NpcUoEffect.Ward or NpcUoEffect.Form or NpcUoEffect.Blood
            or NpcUoEffect.CurseWeapon or NpcUoEffect.FireWeapon or NpcUoEffect.Confidence
            or NpcUoEffect.CounterAttack or NpcUoEffect.Evasion or NpcUoEffect.Attune or NpcUoEffect.Feint
            => !HasEffect(target, ability),
        _ => true
    };

    private static Mobile SelectTarget(BaseCreature source, NpcUoAbility ability)
    {
        var opponent = source.Combatant;
        switch (ability.Target)
        {
            case NpcUoTarget.Self:
                return Useful(source, source, ability) ? source : null;
            case NpcUoTarget.Ally:
            case NpcUoTarget.AlliesAroundAlly:
                Mobile best = null;
                foreach (var target in source.Map.GetMobilesInRange(source.Location, ability.Range))
                {
                    if (Ally(source, target, ability.Range) && Useful(source, target, ability)
                        && (best == null || (long)target.Hits * best.HitsMax < (long)best.Hits * target.HitsMax))
                        best = target;
                }
                return best;
            case NpcUoTarget.Dispel:
                foreach (var target in source.Map.GetMobilesInRange(source.Location, ability.Range))
                    if (target is BaseCreature { Summoned: true, IsDispellable: true } && Enemy(source, target, ability.Range))
                        return target;
                return null;
            case NpcUoTarget.HiddenEnemy:
                foreach (var target in source.Map.GetMobilesInRange(source.Location, ability.Range))
                    if (target.Hidden && Enemy(source, target, ability.Range, visible: false))
                        return target;
                return null;
            default:
                return Enemy(source, opponent, ability.Range) && Useful(source, opponent, ability) ? opponent : null;
        }
    }

    private static bool CombatPresent(BaseCreature source) =>
        Enemy(source, source.Combatant, Math.Clamp(source.RangePerception, 1, 18), visible: false);

    internal static bool Think(BaseCreature source)
    {
        if (Loadout(source) is not { Length: > 0 } loadout)
            return false;
        bool revived = ReviveNativeActivation.State(source) != null;
        if (!Present(source) || (revived
            ? !ReviveNativeActivation.CanAct(source) || !loadout.Any(use => NpcUoAbilityBank.Find(use.Ability).Effect == NpcUoEffect.Fireball)
            : !WildCaster(source)))
        {
            StopStealth(source);
            return false;
        }
        var actor = _actors.GetValue(source, static _ => new());
        if (!revived && !actor.Initialized)
        {
            actor.Initialized = true;
            if (source.AIObject?.GetType() == typeof(MageAI))
            {
                source.ChangeAIType(AIType.AI_Melee);
                return true;
            }
        }

        if (!CanAct(source))
        {
            StopStealth(source);
            return false;
        }
        if (source.Spell is BankCast)
            return true;
        if (source.Spell != null)
            return false;

        long now = Core.TickCount;
        if (source.Hidden && actor.VeilUntil > now)
            return true;
        if (actor.SneakTarget != null && ContinueStealth(source, actor, loadout, now))
            return true;
        bool engaged = CombatPresent(source);
        if (!engaged && source is not YomotsuEncounter { IsPriest: true })
        {
            RemoveImage(actor);
            return false;
        }
        if (now - actor.NextDecision < 0 || source is GraveyardUndead undead && undead.CastingOrSwinging)
            return false;

        actor.NextDecision = now + DecisionInterval;
        if (loadout.Any(use => NpcUoAbilityBank.Find(use.Ability).Effect == NpcUoEffect.KiAttack))
            ObserveRunUp(source, actor, now);
        foreach (var use in loadout)
        {
            var ability = NpcUoAbilityBank.Find(use.Ability);
            if (revived && ability.Effect != NpcUoEffect.Fireball)
                continue;
            if (!engaged && ability.Effect is not (NpcUoEffect.Heal or NpcUoEffect.Hide))
                continue;
            if (!Ready(actor, ability, now) || ability.Delivery is NpcUoDelivery.Strike or NpcUoDelivery.Accuracy)
                continue;

            if (ability.Delivery == NpcUoDelivery.Ambush)
            {
                if (TrySneak(source, actor, ability, use, now))
                    return true;
                continue;
            }

            var target = SelectTarget(source, ability);
            if (target == null || !Roll(ability, use))
                continue;

            if (TryCast(source, target, ability))
            {
                Cooldown(actor, ability, use, now);
                return true;
            }
        }
        return false;
    }

    internal static bool TryCast(BaseCreature source, Mobile target, NpcUoAbility ability)
    {
        if (target == null || ability?.Delivery is not (NpcUoDelivery.Cast or NpcUoDelivery.Ambush)
            || !CanAct(source) || !AllowedCaster(source, ability, ReviveNativeActivation.State(source)?.Order)
            || source.Spell != null || !CanArmStance(source, ability)
            || ability.Delivery == NpcUoDelivery.Ambush && !source.Hidden || !CanResolve(source, target, ability))
            return false;
        return new BankCast(source, target, ability).Cast();
    }

    private static bool CanResolve(BaseCreature source, Mobile target, NpcUoAbility ability, bool finishing = false) => ability.Target switch
    {
        NpcUoTarget.Self when finishing && ability.Effect == NpcUoEffect.Hide && source is YomotsuEncounter { IsPriest: true }
            => source == target && !source.Hidden,
        NpcUoTarget.Self => source == target && Useful(source, target, ability),
        NpcUoTarget.Ally or NpcUoTarget.AlliesAroundAlly => Ally(source, target, ability.Range) && Useful(source, target, ability),
        NpcUoTarget.Dispel => target is BaseCreature { Summoned: true, IsDispellable: true } && Enemy(source, target, ability.Range),
        NpcUoTarget.HiddenEnemy => target.Hidden && Enemy(source, target, ability.Range, visible: false),
        _ => Enemy(source, target, ability.Range) && Useful(source, target, ability)
    };

    private sealed class BankCast(BaseCreature source, Mobile target, NpcUoAbility ability) :
        Spell(source, null, ability.SpellId >= 0 && SpellRegistry.NewSpell(ability.SpellId, source, null) is { } original
            ? original.Info : new SpellInfo(ability.Name, "", 16))
    {
        private readonly Map _map = source.Map;
        private readonly long? _reviveOrder = ReviveNativeActivation.State(source)?.Order;
        private readonly Point3D _origin = source.Location;
        public override bool ClearHandsOnCast => false;
        public override bool ConsumeReagents() => true;
        public override bool CheckFizzle() => true;
        public override bool RevealOnCast => ability.Delivery != NpcUoDelivery.Ambush;
        public override bool BlockedByAnimalForm => false;
        public override bool BlockedByHorrificBeast => false;
        public override TimeSpan CastDelayBase => TimeSpan.FromMilliseconds(ability.WindupMs * (100 + CastingSlow(source)) / 100);
        public override TimeSpan GetCastDelay() => CastDelayBase;
        public override bool OnCastInTown(Region region) => false;
        public override int GetMana() => 0;
        public override void OnCasterHurt()
        {
            if (IsCasting && !Protected(source))
                Disturb(DisturbType.Hurt);
        }
        public override void OnBeginCast()
        {
            source.AIObject?.ClearMoveIntent();
            source.NextCombatTime = Math.Max(source.NextCombatTime, Core.TickCount + (long)GetCastDelay().TotalMilliseconds + 250);
            source.Direction = source.GetDirectionTo(target);
            if (!source.Body.IsHuman)
                source.Animate(4, 5, 1, true, false, 0);
        }
        public override void OnCast()
        {
            try
            {
                if (source.Map == _map && source.Location == _origin && CanAct(source)
                    && (ability.Delivery != NpcUoDelivery.Ambush || source.Hidden && source.AllowedStealthSteps > 0)
                    && AllowedCaster(source, ability, _reviveOrder)
                    && CanResolve(source, target, ability, finishing: true) && CheckSequence())
                    Resolve(source, target, ability, MercenaryCare.CompanionLevel(source) ?? CreatureProfiles.Level(source));
            }
            finally
            {
                FinishSequence();
            }
        }
    }
}
