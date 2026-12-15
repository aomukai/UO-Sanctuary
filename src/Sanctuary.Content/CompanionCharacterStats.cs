// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

internal static class CompanionCharacterStats
{
    private static readonly CombatAbility[] _iolo = [CombatAbility.MagicArrow, CombatAbility.ColdArrow, CombatAbility.GuidedArrow];
    private static readonly CombatAbility[] _wolfgang = [CombatAbility.IronSkin, CombatAbility.Shout, CombatAbility.SwordMastery, CombatAbility.HolyShield, CombatAbility.Stun, CombatAbility.Concentrate];
    private static readonly CombatAbility[] _celeste = [CombatAbility.HolyShield, CombatAbility.Charge, CombatAbility.Smite, CombatAbility.Fanaticism, CombatAbility.Zeal, CombatAbility.NaturalResistance];
    private static readonly CombatAbility[] _grind = [CombatAbility.Frenzy, CombatAbility.LeapAttack, CombatAbility.Stun,
        CombatAbility.NaturalResistance, CombatAbility.IncreasedSpeed, CombatAbility.BattleOrders];
    private static readonly CombatAbility[] _merydwen = [CombatAbility.GuidedArrow, CombatAbility.InnerSight, CombatAbility.Strafe, CombatAbility.Dodge, CombatAbility.Avoid, CombatAbility.Evade];
    private static readonly CombatAbility[] _nightwind = [CombatAbility.GuidedArrow, CombatAbility.MultipleShot, CombatAbility.Dodge, CombatAbility.Avoid, CombatAbility.Evade, CombatAbility.CriticalStrike];

    internal static int[] Snapshot(BaseCreature companion, IClassCompanion build, int level)
    {
        var weapon = companion.Weapon as BaseWeapon;
        var mastery = companion is Wolfgang ? Wolfgang.SwordMastery(weapon, level) : companion is RedMoon ? RedMoon.Mastery(weapon, level) : null;
        var (minimum, maximum, factor) = weapon is null or Fists || ClassGear.Broken(weapon)
            ? (0, 0, 0)
            : CompanionBuild.WeaponDamage(companion, weapon, level, (int)(mastery?.Eval("passivecalc2") ?? 0));
        int attack = CompanionBuild.Bonus(companion, "att%") + (int)(mastery?.Eval("passivecalc1") ?? 0);

        return
        [
            level, companion.Str + CompanionBuild.Bonus(companion, "str"), companion.Dex + CompanionBuild.Bonus(companion, "dex"),
            companion.Hits, companion.HitsMax, minimum * factor / 100, maximum * factor / 100,
            ClassStats.AttackRating(companion, attack), ClassStats.Defense(companion),
            CompanionBuild.AttackSpeedBonus(companion) + (companion is Fujimoto samurai ? samurai.ExecutionAttackRate : 0), CompanionBuild.Recovery(companion, build.CombatClass),
            companion.FireResistance, companion.ColdResistance, companion.PoisonResistance, companion.EnergyResistance,
            companion switch { Fujimoto ronin => ronin.ParryChance, RedMoon fox => fox.BlockChance, Wolfgang wolfgang => wolfgang.BlockChance, Celeste celeste => celeste.BlockChance, _ => 0 },
            companion is Merydwen ? AmazonAvoidance.CompanionChance(companion, CombatAbility.Dodge, level) : 0,
            companion is Merydwen ? AmazonAvoidance.CompanionChance(companion, CombatAbility.Avoid, level) : 0,
            companion is Merydwen ? AmazonAvoidance.CompanionChance(companion, CombatAbility.Evade, level) : 0
        ];
    }

    internal static CompanionSkillStat[] Skills(BaseCreature companion, int level)
    {
        if (companion is Zevior) return Zevior.SkillRows(level);
        if (companion is RedMoon)
            return [new(NinjaSkillRows.Smoke, 1), new(NinjaSkillRows.Jump, 1), new(NinjaSkillRows.Backstab, 1), new(NinjaSkillRows.Mirror, 1),
                SkillStat(CombatAbility.ClawMastery, CompanionBuild.Values(CombatAbility.ClawMastery, level), companion, level),
                SkillStat(CombatAbility.WeaponBlock, CompanionBuild.Values(CombatAbility.WeaponBlock, level), companion, level)];
        if (companion is Fujimoto) return Fujimoto.SkillRows(level);
        var abilities = companion switch
        {
            Iolo => _iolo,
            Wolfgang => _wolfgang,
            Celeste { GearRecovered: true } => _celeste,
            GrindHrodisson => _grind,
            Nightwind => _nightwind,
            Merydwen => _merydwen,
            _ => []
        };
        var result = new CompanionSkillStat[abilities.Length];
        for (int i = 0; i < abilities.Length; i++)
        {
            var ability = abilities[i];
            var values = companion is Iolo iolo ? Iolo.ShotValues(iolo, ability, level) : CompanionBuild.Values(companion, ability, level);
            result[i] = SkillStat(ability, values, companion, level);
        }
        return result;
    }

    private static CompanionSkillStat SkillStat(CombatAbility ability, SkillValues values, BaseCreature companion, int level)
    {
        int rank = values.Rank;
        if (rank == 0)
            return new(ability, 0, Iolo.ShotUnlockLevel(ability));

        int Eval(string field) => (int)values.Eval(field);
        int Duration() => Eval("auralencalc") * ActionTiming.FrameMs;
        return ability switch
        {
            CombatAbility.IronSkin => new(ability, rank, Eval("passivecalc1")),
            CombatAbility.Concentrate => new(ability, rank, Eval("aurastatcalc1"), (int)values.Formula("toht"), Eval("calc1")),
            CombatAbility.Stun => new(ability, rank, values.DurationFrames * ActionTiming.FrameMs),
            CombatAbility.WeaponBlock or CombatAbility.CriticalStrike or CombatAbility.NaturalResistance or CombatAbility.IncreasedSpeed => new(ability, rank, Eval("passivecalc1")),
            CombatAbility.BattleOrders => new(ability, rank, Eval("aurastatcalc1")),
            CombatAbility.Shout => new(ability, rank, Eval("aurastatcalc1"), Duration()),
            CombatAbility.ClawMastery or CombatAbility.SwordMastery => new(ability, rank, Eval("passivecalc1"), Eval("passivecalc2"), Eval("passivecalc3")),
            CombatAbility.HolyShield => new(ability, rank, HolyShields.DefensePercent(values), HolyShields.BlockBonus(values)),
            CombatAbility.Charge => new(ability, rank, (int)values.Formula("toht"), Eval("calc1")),
            CombatAbility.Smite => new(ability, rank, Eval("calc1"), Eval("calc2") * ActionTiming.FrameMs),
            CombatAbility.Fanaticism => new(ability, rank, Eval("aurastatcalc1"), Eval("aurastatcalc2"), Eval("passivecalc1")),
            CombatAbility.Zeal => new(ability, rank, Eval("calc1"), (int)values.Formula("toht"), Eval("calc2")),
            CombatAbility.GuidedArrow => new(ability, rank, Eval("calc1")),
            CombatAbility.InnerSight => new(ability, rank, -Eval("aurastatcalc1"), Duration()),
            CombatAbility.Strafe => new(ability, rank, Eval("calc2"), AmazonStrafe.Count(values, 2, false), Eval("calc1")),
            CombatAbility.MultipleShot => new(ability, rank, 1 + rank),
            CombatAbility.Dodge or CombatAbility.Avoid or CombatAbility.Evade => new(ability, rank, AmazonAvoidance.CompanionChance(companion, ability, level)),
            CombatAbility.MagicArrow => new(ability, rank, Iolo.ArrowConversion(ability, rank), values.PhysicalDamage256(false) / 256, values.PhysicalDamage256(true) / 256),
            CombatAbility.ColdArrow => new(ability, rank, Iolo.ArrowConversion(ability, rank), values.Damage256(false) / 256, values.Damage256(true) / 256),
            _ => new(ability, rank)
        };
    }

    internal static void SendVitals(NetState net, BaseCreature companion)
    {
        const int length = CompanionStatProtocol.VitalsLength;
        var writer = new SpanWriter(stackalloc byte[length]);
        writer.Write((byte)0xBF);
        writer.Write((ushort)length);
        writer.Write(CompanionStatProtocol.SubCommand);
        writer.Write(CompanionStatProtocol.VitalsVersion);
        writer.Write(companion.Serial.Value);
        writer.Write(companion is IScriptedSpeaker speaker ? speaker.Portrait : (ushort)0);
        writer.Write(companion.Alive && !companion.IsDeadPet ? companion.Hits : 0);
        writer.Write(companion.HitsMax);
        writer.Write(companion.Mana);
        writer.Write(companion.ManaMax);
        writer.Write(companion.Stam);
        writer.Write(companion.StamMax);
        net.Send(writer.Span);
    }

    internal static void Send(NetState net, BaseCreature companion, IClassCompanion build, int level, byte version)
    {
        bool includeSkills = version == CompanionStatProtocol.Version;
        var skills = includeSkills ? Skills(companion, level) : [];
        int length = CompanionStatProtocol.SnapshotLength + (includeSkills ? 1 + skills.Length * CompanionStatProtocol.SkillLength : 0);
        var writer = new SpanWriter(stackalloc byte[length]);
        writer.Write((byte)0xBF);
        writer.Write((ushort)length);
        writer.Write(CompanionStatProtocol.SubCommand);
        writer.Write(version);
        writer.Write(companion.Serial.Value);
        writer.Write((byte)build.EquipmentStyle);
        foreach (int value in Snapshot(companion, build, level))
            writer.Write(value);
        if (includeSkills)
        {
            writer.Write((byte)skills.Length);
            foreach (var skill in skills)
            {
                writer.Write((byte)skill.Ability);
                writer.Write((byte)skill.Rank);
                writer.Write(skill.First);
                writer.Write(skill.Second);
                writer.Write(skill.Third);
            }
        }
        net.Send(writer.Span);
    }
}
