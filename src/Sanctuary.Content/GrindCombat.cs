// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public partial class GrindHrodisson
{
    private TimerExecutionToken _swing;
    private long _nextLeap, _nextStun, _nextOrders;

    public override int GetResistance(ResistanceType type) =>
        CompanionBuild.Resistance(this, type, base.GetResistance(type), naturalResistance: true);

    private bool CanFight(PlayerMobile owner, Mobile target, int range) =>
        Alive && !IsDeadBondedPet && !Frozen && !Paralyzed && CombatStuns.Remaining(this) == 0
        && target is { Alive: true, Deleted: false } && MercenaryCare.IsCompanion(owner, this)
        && MercenaryCare.WithinCompanionLeash(owner, this, target) && InRange(target, range)
        && Math.Abs(Z - target.Z) < 16 && InLOS(target) && ClassCombat.IsHostile(owner, target);

    public override void OnThink()
    {
        base.OnThink();
        if (!Recruited || !Alive || IsDeadBondedPet || ControlMaster is not PlayerMobile owner
            || GrindQuest.Present(owner) != this || MercenaryCare.CompanionLevel(this) is not { } level)
            return;

        int speed = (int)CompanionBuild.Values(CombatAbility.IncreasedSpeed, level).Eval("passivecalc1")
            + BarbarianFrenzyEffects.Velocity(this);
        ActiveMoveSpeed = 0.18 * 100 / (100 + Math.Max(0, speed));
        TryStartConversation(owner);

        long now = Core.TickCount;
        if (now >= _nextOrders)
        {
            _nextOrders = now + 750;
            var orders = CompanionBuild.Values(CombatAbility.BattleOrders, level);
            foreach (var ally in Map.GetMobilesInRange<Mobile>(Location, 5))
            {
                var member = ally is BaseCreature creature ? creature.GetMaster() : ally;
                if ((ally == this || member == owner || owner.Party is { } party && member?.Party == party)
                    && Math.Abs(ally.Z - Z) < 16 && InLOS(ally))
                    BattleOrders.KeepCompanionSupply(this, ally, orders, TimedEffects.Now);
            }
        }

        if (now >= _nextLeap && !_swing.Running && Combatant is { } target && !InRange(target, 1)
            && Weapon is BaseWeapon sword && CanPair(sword) && Usable(sword) && CanFight(owner, target, 6))
            BeginLeap(owner, target, sword, level);
    }

    private void BeginLeap(PlayerMobile owner, Mobile target, BaseWeapon sword, int level)
    {
        var map = Map;
        int x = target.X + Math.Sign(X - target.X), y = target.Y + Math.Sign(Y - target.Y);
        if (!LeapTerrain.Ground(this, map, x, y, target.Z, out var landing) || !LeapTerrain.Flying(map, Location, landing))
            return;

        _nextLeap = Core.TickCount + 8_000;
        Direction = GetDirectionTo(target);
        BarbarianMotionVisuals.Takeoff(this);
        Timer.StartTimer(TimeSpan.FromMilliseconds(400), () =>
        {
            if (Map != map || !CanFight(owner, target, 6) || !Utility.InRange(landing, target.Location, 1)
                || !LeapTerrain.Clear(this, map, landing) || !LeapTerrain.Flying(map, Location, landing))
                return;

            MoveToWorld(landing, map);
            BarbarianMotionVisuals.Landing(this, SkillGeometry.Tiles(7), attack: true);
            var values = CompanionBuild.Values(CombatAbility.LeapAttack, level);
            foreach (var foe in map.GetMobilesInRange<BaseCreature>(landing, 2))
            {
                if (!CanFight(owner, foe, 2))
                    continue;
                DoHarmful(foe);
                double physical = Utility.RandomMinMax(values.PhysicalDamage256(false), values.PhysicalDamage256(true)) / 256.0;
                Damage(foe, physical);
                BarbarianMotionVisuals.LeapAreaContact(foe.Location, map);
            }
            Strike(owner, target, sword, values, frenzy: false);
        }, out _swing);
    }

    internal TimeSpan BeginMelee(Mobile target)
    {
        if (_swing.Running || ControlMaster is not PlayerMobile owner || !CanFight(owner, target, 1)
            || MercenaryCare.CompanionLevel(this) is not { } level || Weapon is not BaseWeapon sword || !Usable(sword))
            return TimeSpan.FromMilliseconds(100);

        long now = Core.TickCount;
        bool stun = now >= _nextStun && target is BaseCreature foe && CombatStuns.Rules(foe, out _, out _);
        var secondary = FindItemOnLayer(Layer.TwoHanded) as BaseWeapon;
        bool frenzy = !stun && WieldingPair;
        var ability = stun ? CombatAbility.Stun : frenzy ? CombatAbility.Frenzy : CombatAbility.BasicAttack;
        var values = ability == CombatAbility.BasicAttack ? null : CompanionBuild.Values(ability, level);
        var timing = CompanionBuild.Timing(this, DiabloClass.Barbarian, stun ? CombatAbility.Stun : CombatAbility.BasicAttack, sword);
        if (stun)
            _nextStun = now + 5_000;

        Direction = GetDirectionTo(target);
        sword.PlaySwingAnimation(this);
        if (frenzy)
            BarbarianPairedVisuals.Swing(this, CombatAbility.Frenzy, secondary: false);
        Timer.StartTimer(TimeSpan.FromMilliseconds(timing.EffectMs), () =>
        {
            Strike(owner, target, sword, values, frenzy);
            if (frenzy && CanFight(owner, target, 1) && Usable(secondary))
            {
                BarbarianPairedVisuals.Swing(this, CombatAbility.Frenzy, secondary: true);
                Timer.StartTimer(TimeSpan.FromMilliseconds(160), () => Strike(owner, target, secondary, values, frenzy: true), out _swing);
            }
        }, out _swing);
        return TimeSpan.FromMilliseconds(Math.Max(timing.DurationMs, timing.EffectMs + (frenzy ? 200 : 0)));
    }

    private bool WieldingPair =>
        FindItemOnLayer(Layer.OneHanded) is BaseWeapon main && CanPair(main) && Usable(main)
        && FindItemOnLayer(Layer.TwoHanded) is BaseWeapon off && CanPair(off) && Usable(off);

    internal (int Min, int Max, int Factor) WeaponDamage(BaseWeapon weapon, int level, int bonus) =>
        CompanionBuild.WeaponDamage(this, weapon, level, bonus, sourceTwoHanded: WieldingPair ? false : null);

    private bool Usable(BaseWeapon weapon) => weapon != null && !weapon.Deleted && weapon.Parent == this && !ClassGear.Broken(weapon)
        && ClassGear.State(weapon) is not { Identified: false };

    private void Strike(PlayerMobile owner, Mobile target, BaseWeapon weapon, SkillValues values, bool frenzy)
    {
        if (!CanFight(owner, target, 1) || !Usable(weapon) || MercenaryCare.CompanionLevel(this) is not { } level)
            return;

        int attack = CompanionBuild.Bonus(this, "att%");
        int bonus = 0;
        if (values?.Ability is CombatAbility.Frenzy or CombatAbility.Stun or CombatAbility.LeapAttack)
        {
            attack += (int)values.Formula("toht");
            bonus = (int)values.Eval("calc1");
        }
        DoHarmful(target);
        if (ClassStats.CheckHit(this, target, attack) != true)
            return;

        var (min, max, factor) = WeaponDamage(weapon, level, bonus);
        Damage(target, Utility.RandomMinMax(min, max) * factor / 100.0, weapon);
        if (frenzy)
            BarbarianFrenzyEffects.Gain(this, values, TimedEffects.Now);
        if (values?.Ability == CombatAbility.Stun && target is BaseCreature creature)
            CombatStuns.Apply(creature, values.DurationFrames);
    }

    private void Damage(Mobile target, double physical, BaseWeapon weapon = null)
    {
        var parts = DefensiveArmors.Absorb(target, new GearDamage(physical, 0, 0, 0, 0), this);
        parts = parts with { Physical = GemCombat.Component(target, parts.Physical, target.PhysicalResistance, false) };
        var settled = DirectDamageParts.From(parts);
        CompanionBuild.MeleeHit(this, target, weapon, settled);
    }
}
