// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

internal interface IClassCompanion
{
    DiabloClass CombatClass { get; }
    CompanionEquipmentStyle EquipmentStyle { get; }
}

internal static class CompanionBuild
{
    internal static SkillValues Values(CombatAbility ability, int level)
    {
        var skill = SkillMechanics.For(ability);
        int Rank(string key) => key == skill.SourceKey ? Math.Min(20, 1 + (level - 1) / 4) : 0;
        return new(skill, Rank, Rank, level);
    }

    internal static SkillValues Values(BaseCreature actor, CombatAbility ability, int level)
    {
        var skill = SkillMechanics.For(ability);
        int Rank(string key) => key == skill.SourceKey ? Math.Min(20, 1 + (level - 1) / 4) + WeaponRanks(actor, skill.TalentId) : 0;
        return new(skill, Rank, Rank, level);
    }

    private static int WeaponRanks(BaseCreature actor, string talentId)
    {
        if (actor is IClassCompanion build && actor is not Nightwind)
        {
            return WeaponSkillRanks(actor.Weapon as BaseWeapon, build.CombatClass, talentId);
        }
        return 0;
    }

    // Native-class weapon grants for the wielded item only: starter grant, class-item ranks and
    // named/affix properties — NamedSkills.Rank's equipment path without a player.
    internal static int WeaponSkillRanks(Item weapon, DiabloClass characterClass, string talentId)
    {
        if (weapon is null || !Worn(weapon)) { return 0; }
        int direct = ClassEquipment.GrantedTalents(weapon, characterClass).Contains(talentId) ? 1 : 0;
        if (ClassItemGrants.ClassOf(weapon) == characterClass) { direct += ClassItemGrants.Rank(weapon, characterClass, talentId); }
        var binding = NamedSkills.Binding(talentId);
        int general = 0;
        foreach (var (property, roll) in EquipmentIntrinsicProperties.For(weapon))
        {
            if (property.Code == "allskills") { general += roll.Value; continue; }
            if (binding is null) { continue; }
            if (NamedSkills.DirectGrant(property, roll)?.TalentId == talentId) { direct += roll.Value; }
            else if (property.Code == "fireskill" && binding.Element == "fire"
                || property.Code == binding.ClassCode
                || property.Code == "skilltab" && NamedPropertyRuntime.Parameter(property) == binding.SourceTab
                || property.Code == "skilltab-war" && roll.Maximum == binding.SourceTab) { general += roll.Value; }
        }
        return direct + general;
    }

    internal static void Apply(BaseCreature actor, DiabloClass characterClass, int level, bool joining)
    {
        var basis = ClassStats.For(characterClass);
        int gained = level - 1;
        int strength = basis.Strength, dexterity = basis.Dexterity, energy = basis.Energy;
        switch (characterClass)
        {
            case DiabloClass.Amazon or DiabloClass.Assassin: dexterity += 3 * gained; break;
            case DiabloClass.Sorceress or DiabloClass.Necromancer or DiabloClass.Warlock: energy += 3 * gained; break;
            default: strength += 3 * gained; break;
        }
        int life = basis.Life + gained * (basis.LifeLevel4 + 2 * basis.LifeVitality4) / 4;
        if (!joining && actor.RawStr == strength && actor.RawDex == dexterity && actor.RawInt == energy && actor.HitsMaxSeed == life)
            return;

        int hits = actor.Hits, maxHits = actor.HitsMax;
        actor.RawStr = strength;
        actor.RawDex = dexterity;
        actor.RawInt = energy;
        actor.HitsMaxSeed = life;
        if (actor.Alive && !actor.IsDeadBondedPet)
            actor.Hits = joining ? actor.HitsMax : Math.Max(1, CharacterProfiles.CarryPool(hits, maxHits, actor.HitsMax));
        ClassStats.Refresh(actor);
    }

    internal static bool Worn(Item item) => ClassGear.Converted(item)
        && ClassGear.State(item) is not { Identified: false } && !ClassGear.Broken(item)
        && (ClassGear.Slot(item) != GearSlot.Legs || item.Parent is Mobile wearer && WearableSlots.ActiveLegs(wearer, item));

    internal static int Bonus(BaseCreature actor, string code, Item except = null)
    {
        int total = 0, level = MercenaryCare.CompanionLevel(actor) ?? 1;
        foreach (var item in actor.Items)
            if (item != except && Worn(item))
                total += ClassGear.Bonus(item, code, level);
        return total;
    }

    internal static int AttackRating(BaseCreature actor, DiabloClass characterClass) =>
        Math.Max(1, 5 * (actor.Dex + Bonus(actor, "dex")) - 35 + ClassStats.For(characterClass).AttackBonus + Bonus(actor, "att")
            + 5 * ((MercenaryCare.CompanionLevel(actor) ?? 1) - 1));

    internal static int Defense(BaseCreature actor)
    {
        int level = MercenaryCare.CompanionLevel(actor) ?? 1;
        int defense = (actor.Dex + Bonus(actor, "dex")) / 4;
        foreach (var item in actor.Items)
            if (Worn(item))
                defense += ClassGear.Defense(item, level);
        return defense;
    }

    internal static int Resistance(BaseCreature actor, ResistanceType type, int native, bool naturalResistance = false)
    {
        if (MercenaryCare.CompanionLevel(actor) is not { } level)
            return native;
        // Mobile.ComputeResistances folds equipped items UO resistances into the
        // native cache. The player class path replaces them wholesale through
        // ClassGearHooks.Resistance (PlayerMobile.GetResistance), so subtract the
        // appearance contribution here and let D2 gear rules be the only source of
        // equipment resistance - the same replacement NpcEquipmentResistances.Resolve
        // performs for summon equipment.
        native -= Appearance(actor, type);
        if (naturalResistance && type != ResistanceType.Physical)
            native += (int)Values(CombatAbility.NaturalResistance, level).Eval("passivecalc1");
        string code = type switch
        {
            ResistanceType.Fire => "res-fire", ResistanceType.Cold => "res-cold", ResistanceType.Energy => "res-ltng",
            ResistanceType.Poison => "res-pois", _ => "res-physical"
        };
        return Math.Clamp(native + Bonus(actor, code)
            + (type == ResistanceType.Physical ? 0 : Bonus(actor, "res-all")), -100, CompanionStatProtocol.ResistanceCap);
    }

    private static int Appearance(BaseCreature actor, ResistanceType type)
    {
        int total = 0;
        foreach (var item in actor.Items)
        {
            if (item.CheckPropertyConflict(actor)) { continue; }
            total += type switch
            {
                ResistanceType.Physical => item.PhysicalResistance, ResistanceType.Fire => item.FireResistance,
                ResistanceType.Cold => item.ColdResistance, ResistanceType.Poison => item.PoisonResistance,
                ResistanceType.Energy => item.EnergyResistance, _ => 0
            };
        }
        return total;
    }

    internal static int AttackSpeedBonus(BaseCreature actor) =>
        Math.Clamp(Bonus(actor, "swing1") + Bonus(actor, "swing2") + Bonus(actor, "swing3"), 0, 10000);

    internal static ActionTiming Timing(BaseCreature actor, DiabloClass characterClass, CombatAbility ability, BaseWeapon weapon) =>
        CombatTiming.Calculate(characterClass, ability, CombatTiming.Weapon(weapon), AttackSpeedBonus(actor),
            chill: GearEffects.AttackSlowTotal(actor), skillAttackRate: CombatTiming.SkillAttackRate(actor));

    internal static bool AllowedArcherGear(Item item, AttackFamily family) => item switch
    {
        BeltLantern or BaseQuiver => true,
        BaseWeapon weapon => CombatTiming.Weapon(weapon).Family == family,
        _ => ClassGear.Definition(item) is { Slot: GearSlot.Cosmetic or GearSlot.Belt or GearSlot.Ring or GearSlot.Amulet or GearSlot.Earrings }
            || ClassGear.Definition(item) is { Slot: GearSlot.Head or GearSlot.Body or GearSlot.Hands or GearSlot.Feet or GearSlot.Arms or GearSlot.Legs or GearSlot.Gorget }
                && EquipmentBalance.EffectiveWeight(item) is GearWeight.Light or GearWeight.Medium
    };

    internal static string ArcherGearRefusal(Item item, string weaponType) => item switch
    {
        BaseWeapon => $"I can only use {weaponType}.",
        _ when ClassGear.Definition(item) is { Slot: GearSlot.Head or GearSlot.Body or GearSlot.Hands or GearSlot.Feet or GearSlot.Arms or GearSlot.Legs or GearSlot.Gorget }
            && EquipmentBalance.EffectiveWeight(item) == GearWeight.Heavy => "I can only wear light or medium armour.",
        _ => "I can't use that."
    };

    internal static (int Min, int Max, int Factor) WeaponDamage(BaseCreature actor, BaseWeapon weapon, int level, int skillPercent = 0, bool? sourceTwoHanded = null)
    {
        var (minimum, maximum) = ClassGear.Damage(weapon, level, sourceTwoHanded);
        var basis = ClassGear.Base(weapon);
        int strength = actor.Str + Bonus(actor, "str"), dexterity = actor.Dex + Bonus(actor, "dex");
        // Her ninja weapons all use the Assassin's claw Strength/Dexterity coefficients.
        if (actor is RedMoon && RedMoon.NinjaWeapon(weapon)) basis = EquipmentBalance.Base("clw");
        int damagePercent = (basis == null ? (weapon is BaseRanged ? 0 : strength)
            : ClassStats.WeaponStatPercent(strength, dexterity, basis.StrengthBonus, basis.DexterityBonus))
            + Bonus(actor, "dmg%", except: weapon) + CombatAuras.DamagePercent(actor) + skillPercent;
        return (minimum, maximum, 100 + Math.Max(-90, damagePercent));
    }

    internal static bool WeaponHit(BaseCreature actor, Mobile target, BaseWeapon weapon, int level, SkillValues mastery = null, int accuracy = 0, int damagePercent = 100, int skillBonus = 0)
    {
        // Secondary strikes and ripostes share this path and must preserve the main opponent.
        actor.DoHarmful(target, indirect: true);

        int attack = accuracy + Bonus(actor, "att%") + (int)(mastery?.Eval("passivecalc1") ?? 0);
        if (ClassStats.CheckHit(actor, target, attack) != true)
            return false;

        var (minimum, maximum, factor) = WeaponDamage(actor, weapon, level, skillBonus + (int)(mastery?.Eval("passivecalc2") ?? 0));
        double physical = Utility.RandomMinMax(minimum, maximum) * (factor / 100.0) * damagePercent / 100.0;
        if (mastery != null && Utility.Random(100) < mastery.Eval("passivecalc3"))
            physical *= 2;

        var parts = DefensiveArmors.Absorb(target, new GearDamage(physical, 0, 0, 0, 0), actor);
        parts = parts with { Physical = GemCombat.Component(target, parts.Physical, target.PhysicalResistance, false) };
        var settled = DirectDamageParts.From(parts);
        MeleeHit(actor, target, weapon, settled);
        return true;
    }

    internal static void MeleeHit(BaseCreature actor, Mobile target, BaseWeapon weapon, DirectDamageParts parts)
    {
        // A shield bash or leap landing can deal physical damage without a weapon hit.
        var otherWeapon = weapon?.Layer == Layer.TwoHanded ? Layer.OneHanded : Layer.TwoHanded;
        int percent = weapon != null && parts.Physical256 > 0
            ? Bonus(actor, "life-steal%", actor.FindItemOnLayer(otherWeapon) as BaseWeapon) : 0;
        if (percent <= 0 || target is not BaseCreature victim)
        {
            SkillHealth.TypedDamage(actor, target, checked((int)parts.Total), parts);
            return;
        }

        int lifeBefore = SkillHealth.Balance256(victim);
        int drain = GemCombat.Drain(victim), divisor = WeaponLeech.DifficultyDivisor(victim);
        SkillHealth.TypedDamage(actor, victim, checked((int)parts.Total), parts);
        int lifeAfter = victim.Alive && !victim.Deleted ? SkillHealth.Balance256(victim) : 0;
        var recovery = WeaponLeech.Calculate(parts.Physical256, lifeBefore - lifeAfter, 0, percent, 0, drain, divisor, divisor);
        SkillHealth.Heal(actor, recovery.Life256);
    }

    internal static double BowPhysicalDamage(BaseCreature actor, BaseRanged weapon, int level, int skillPercent = 0)
    {
        var (minimum, maximum, factor) = WeaponDamage(actor, weapon, level, skillPercent);
        return Utility.RandomMinMax(minimum, maximum) * factor / 100.0;
    }

    internal static GearDamage BowHit(BaseCreature actor, Mobile target, GearDamage damage)
    {
        var converted = QuiverEquipment.Convert(damage, QuiverEquipment.Element(actor));
        var parts = DefensiveArmors.Absorb(target, converted with { Poison = converted.Poison + converted.ImpactPoison }, actor);
        parts = parts with
        {
            Physical = GemCombat.Component(target, parts.Physical, target.PhysicalResistance, false),
            Fire = NamedElements.Damage(actor, target, parts.Fire, "fire"),
            Cold = NamedElements.Damage(actor, target, parts.Cold, "cold"),
            Lightning = NamedElements.Damage(actor, target, parts.Lightning, "ltng"),
            Poison = NamedElements.Damage(actor, target, parts.Poison, "pois"),
            Magic = NamedElements.Damage(actor, target, parts.Magic, "mag")
        };
        var settled = DirectDamageParts.From(parts);
        SkillHealth.TypedDamage(actor, target, checked((int)(settled.Total + NamedElements.To256(parts.Poison))), settled);
        return parts;
    }

    internal static int Recovery(BaseCreature actor, DiabloClass characterClass) =>
        HitRecovery.Frames(characterClass, Bonus(actor, "balance1") + Bonus(actor, "balance2") + Bonus(actor, "balance3"),
            actor.Weapon as BaseWeapon);
}
