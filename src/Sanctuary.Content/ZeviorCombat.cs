// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Mobiles;

namespace Sanctuary;

public partial class Zevior
{
    private static readonly FirestormModifiers UnmodifiedStorm = new(0, 0, 0, 0, 0);
    private ThunderStormState _storm;
    private ColdArmorState _armor;
    private int _armorLevel;
    protected override string[] BattleLines { get; } = ["Stand clear of the dark stone.", "The air is turning. Stay close."];
    protected override string[] HealingLines { get; } = ["My hands are shaking. A potion, if you have one."];
    protected override string[] ResurrectionLines { get; } = ["I could hear thunder the whole time."];

    internal PlayerMobile ActiveOwner => Alive && !Deleted && !Mounted && !IsDeadPet && ControlMaster is PlayerMobile owner
        && MercenaryCare.IsCompanion(owner, this) && MercenaryCare.WithinCompanionLeash(owner, this, this) ? owner : null;
    internal bool Hostile(Mobile target) => ControlOrder is OrderType.Attack or OrderType.Guard && ActiveOwner is { } owner
        && MercenaryCare.WithinCompanionLeash(owner, this, target) && ClassCombat.IsHostile(owner, target);
    internal bool Allied(Mobile target) => ActiveOwner is { } owner && !target.IsDeadBondedPet
        && MercenaryCare.WithinCompanionLeash(owner, this, target)
        && (target == owner || target == this || target is BaseCreature ally && ally.GetMaster() == owner);
    internal static bool Knows(NpcUoAbility ability) => ability.Name is "Nether Bolt" or "Bombard" or "Hail Storm" or "Cleansing Winds";

    internal ColdArmorState InnateArmor
    {
        get
        {
            if (!Alive || IsDeadPet || Deleted || MercenaryCare.CompanionLevel(this) is not { } level) return null;
            if (_armorLevel != level)
            {
                _armor = SorceressEffects.PrepareColdArmor(CombatAbility.FrozenArmor,
                    CompanionBuild.Values(CombatAbility.FrozenArmor, level), DateTime.MaxValue);
                _armorLevel = level;
            }
            return _armor;
        }
    }

    public override void OnThink()
    {
        base.OnThink();
        if (ActiveOwner == null) { _storm = null; return; }
        // Old saves predate the ranged fighting distance.
        RangeFight = 6;
        SorceressWardVisuals.Track(this, SorceressEffects.Profiles.Find(this));
        if (WoundedWing) VisitHealer();
        NpcUoCombat.ThinkMystic(this);
    }

    internal void StormTick(int level)
    {
        var now = TimedEffects.Now;
        if (!NpcUoCombat.Enemy(this, Combatant, MercenaryCare.CompanionCombatRange))
        {
            _storm = null;
            return;
        }
        if (_storm == null || _storm.UntilUtc <= now)
        {
            _storm = ThunderStorm.Prepare(CompanionBuild.Values(CombatAbility.ThunderStorm, level), now);
            ThunderStorm.Charge(this);
            PlaySound(SorceressVisuals.CastSound(CombatAbility.ThunderStorm));
            return;
        }
        if (now < _storm.NextStrikeUtc) return;
        double radius = SkillGeometry.Tiles(_storm.RadiusSubtiles);
        var candidates = SkillCombat.Targets(this, ActiveOwner, Location, radius)
            .Where(target => NpcUoCombat.Enemy(this, target, (int)Math.Ceiling(radius)));
        var selected = ThunderStorm.NextTarget(candidates, _storm.LastTarget);
        _storm = _storm with { NextStrikeUtc = now.AddMilliseconds(ThunderStorm.IntervalMs(_storm)), LastTarget = selected?.Serial.Value ?? 0 };
        if (selected != null)
            ThunderStorm.Strike(this, selected, MagePetBuffs.Values(CombatAbility.ThunderStorm, _storm.Rank, level),
                UnmodifiedStorm, AmazonSlowMissiles.Capture(this, false), now);
    }

    internal static CompanionSkillStat[] SkillRows(int level)
    {
        CompanionSkillStat Mystic(CompanionMysticismSpell spell, string name) => new(MysticSkillRows.Mysticism,
            1, (int)spell, NpcUoAbilityBank.Damage(level, NpcUoAbilityBank.Find(name).Power));
        var armor = CompanionBuild.Values(CombatAbility.FrozenArmor, level);
        var storm = CompanionBuild.Values(CombatAbility.ThunderStorm, level);
        return [Mystic(CompanionMysticismSpell.NetherBolt, "Nether Bolt"), Mystic(CompanionMysticismSpell.Bombard, "Bombard"),
            Mystic(CompanionMysticismSpell.CleansingWinds, "Cleansing Winds"), Mystic(CompanionMysticismSpell.HailStorm, "Hail Storm"),
            new(CombatAbility.FrozenArmor, armor.Rank, (int)armor.Eval("aurastatcalc1")),
            new(CombatAbility.ThunderStorm, storm.Rank, storm.Damage256(false) / 256, storm.Damage256(true) / 256)];
    }
}

internal static partial class NpcUoCombat
{
    internal static void ThinkMystic(Zevior mystic)
    {
        if (!CanAct(mystic) || MercenaryCare.CompanionLevel(mystic) is not { } level) return;
        mystic.StormTick(level);
        var actor = _actors.GetValue(mystic, static _ => new());
        long now = Core.TickCount;
        if (mystic.Spell != null || now < actor.NextDecision) return;
        actor.NextDecision = now + DecisionInterval;
        bool Cast(string name)
        {
            var ability = NpcUoAbilityBank.Find(name);
            if (!Ready(actor, ability, now) || !TryCast(mystic, SelectTarget(mystic, ability), ability)) return false;
            actor.ReadyAt[ability] = now + ability.CooldownMs;
            return true;
        }
        if (Cast("Cleansing Winds") || !Enemy(mystic, mystic.Combatant, 10)) return;
        var foe = mystic.Combatant;
        var hail = NpcUoAbilityBank.Find("Hail Storm");
        if (Ready(actor, hail, now) && SkillCombat.NearbySnapshot<BaseCreature>(mystic.Map, foe.Location, hail.Radius)
            .Any(other => other != foe && Enemy(mystic, other, hail.Range + hail.Radius)) && Cast(hail.Name)) return;
        if (!Cast("Bombard") && !Cast("Nether Bolt")) Cast(hail.Name);
    }
}
