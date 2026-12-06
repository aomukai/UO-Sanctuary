// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server.Mobiles;

namespace Sanctuary;

internal static class TalentDetails
{
    internal static string For(SkillDefinition skill)
    {
        if (skill == null)
        {
            return "";
        }
        var ability = skill.Ability;
        bool implemented = NecromancerCombat.Implemented(ability) || SorceressCombat.Implemented(ability)
            || PaladinCombat.Implemented(ability) || BarbarianCombat.Implemented(ability) || AmazonCombat.Implemented(ability)
            || AssassinCombat.Implemented(ability) || DruidCombat.Implemented(ability) || WarlockCombat.Implemented(ability);
        if (!implemented)
        {
            return "Coming later.";
        }

        string detail = skill.Passive ? "Passive"
            : ability == CombatAbility.BindDemon ? "Hold to bind • 9 mana per second"
            : ability == CombatAbility.SummonTainted ? "Stats apply to newly summoned succubi."
            : ability == CombatAbility.RaiseSkeletalMage ? "Stats apply to newly summoned mages in this area. Damage is per projectile."
            : PaladinCombat.IsAura(ability) ? ability == CombatAbility.Prayer ? "Right-slot aura • Costs mana to heal"
                : "Right-slot aura • No mana cost"
            : "";
        string milestones = ability switch
        {
            CombatAbility.RaiseSkeleton => "5 hard points · Sword\n10 hard points · Shield and Thorns (34 physical)\n20 hard points · Armour and Extra Fast",
            CombatAbility.RaiseSkeletalMage => "5 hard points · Hat and three-way spell spread\n10 hard points · Staff. 5% chance to cast Glacial Spike, Meteor or Chain Lightning, depending on element\n20 hard points · Robe. Cold gains Frozen Armor, fire casts Enchant, lightning can cast Static Field",
            CombatAbility.ClayGolem => "10 hard points   Stone Skin\n20 hard points   Magic Resistant",
            CombatAbility.BloodGolem => "10 hard points   Open Wounds on every eligible hit\n20 hard points   5% chance to cast Life Tap on hit",
            CombatAbility.IronGolem => "10 hard points   Extra Strong\n20 hard points   Spectral Hit",
            CombatAbility.FireGolem => "10 hard points   Cannot Be Frozen\n20 hard points   At least 100% cold resistance",
            CombatAbility.SummonSpiritWolf => "10 hard points   Open Wounds on every eligible hit\n20 hard points   At least 100% cold resistance",
            CombatAbility.SummonDireWolf => "10 hard points   Extra Fast\n20 hard points   Extra Strong",
            CombatAbility.SummonGrizzly => "10 hard points   Can stun on hit\n20 hard points   10% chance of Crushing Blow",
            CombatAbility.SummonTainted => "10 hard points   Frostfire. An additional 50% of the Fire Ball damage is added as cold\n20 hard points   Spell penetration. Fire Balls hit as if the target's fire resistance were 25% lower",
            _ => ""
        };
        if (milestones.Length == 0)
        {
            return detail;
        }
        return $"{detail}\nNew summon bonuses\n{milestones}".TrimStart();
    }

    internal static string Preview(PlayerMobile player, SkillDefinition skill, IReadOnlyDictionary<string, int> draft,
        IReadOnlyDictionary<string, int> next)
    {
        if (skill == null)
        {
            return "";
        }

        var current = Values(player, skill, draft);
        var increased = next == null ? null : Values(player, skill, next);
        var lines = new List<string>();

        void Add(string label, Func<SkillValues, string> measure, bool availableAtZero = false)
        {
            string Read(SkillValues v) => v.Rank > 0 || availableAtZero ? measure(v) : "—";
            lines.Add($"{label}\t{Read(current)}" + (increased == null ? "" : $"\t{Read(increased)}"));
        }

        int Hard(SkillDefinition talent, IReadOnlyDictionary<string, int> pending) =>
            ClassCreation.Profiles.GetRank(player.Serial, talent.TalentId) + pending.GetValueOrDefault(talent.TalentId);
        IReadOnlyDictionary<string, int> Pending(SkillValues values) => values == current ? draft : next;
        SkillValues Related(SkillValues values, SkillDefinition talent) => talent == skill ? values : Values(player, talent, Pending(values));
        if (current.Rank != Hard(skill, draft) || increased != null && increased.Rank != Hard(skill, next))
            Add("Effective", v => v.Rank.ToString(), true);
        var ability = skill.Ability;
        if (ability is CombatAbility.RaiseSkeleton or CombatAbility.SkeletonMastery)
        {
            var summon = SkillMechanics.For(CombatAbility.RaiseSkeleton);
            int Rank(SkillValues v, string key) => (int)v.Formula($"skill('{key}'.lvl)");
            int SummonRank(SkillValues v) => Rank(v, summon.SourceKey);
            int level = ClassStats.Level(player);
            var difficulty = SummonDifficulties.For(player);
            var births = new Dictionary<(int, int), SkeletonBirthStats>();
            SkeletonBirthStats Birth(SkillValues v)
            {
                int rank = SummonRank(v), mastery = Rank(v, "Skeleton Mastery");
                if (!births.TryGetValue((rank, mastery), out var birth))
                {
                    births[(rank, mastery)] = birth = NecromancerSkeletonBirth.Warrior(level, rank, mastery, difficulty);
                }
                return birth;
            }
            Add("Skeletons", v => SummonRank(v) == 0 ? "0"
                : NecromancerSkeletons.Limit(player, CombatAbility.RaiseSkeleton, SummonRank(v)).ToString(), true);
            Add("Life each", v => SummonRank(v) == 0 ? "—" : $"{Birth(v).Life256 / 256.0:0.#}", true);
            Add("Damage", v =>
            {
                if (SummonRank(v) == 0)
                    return "—";
                var damage = NecromancerSkeletonBirth.Damage(Birth(v), difficulty);
                return $"{damage.Min}–{damage.Max}";
            }, true);
            Add("Attack", v => SummonRank(v) == 0 ? "—" : Birth(v).Attack.ToString(), true);
            Add("Defense", v => SummonRank(v) == 0 ? "—" : Birth(v).Armor.ToString(), true);
            if (ability == CombatAbility.RaiseSkeleton)
            {
                Add("Mana", v => (5 + v.Rank).ToString());
                return string.Join('\n', lines);
            }
        }

        if (ability is CombatAbility.RaiseSkeletalMage or CombatAbility.SkeletonMastery)
        {
            var mage = SkillMechanics.For(CombatAbility.RaiseSkeletalMage);
            var resist = SkillMechanics.For(CombatAbility.SummonResist);
            var mageValues = Related(current, mage);
            var nextMageValues = increased == null ? null : Related(increased, mage);
            if (mageValues.Rank > 0 || nextMageValues is { Rank: > 0 })
            {
                int level = ClassStats.Level(player);
                var difficulty = SummonDifficulties.For(player);
                var birth = mageValues.Rank > 0 ? NecromancerMageBirth.Prepare(mageValues, level, difficulty) : null;
                var nextBirth = nextMageValues is { Rank: > 0 }
                    ? NecromancerMageBirth.Prepare(nextMageValues, level, difficulty) : null;

                MageBirthStats Birth(SkillValues values) => values == current ? birth : nextBirth;
                int Rank(SkillValues values) => (values == current ? mageValues : nextMageValues).Rank;
                void MageStat(string label, Func<SkillValues, MageBirthStats, string> measure) =>
                    Add(label, v => Birth(v) is { } b ? measure(v, b) : "—", true);
                string Damage(SkillValues values, MageBirthStats b, int element)
                {
                    var packet = MageBasicSkills.Packet(element, Rank(values), level, b.MissileRank);
                    return $"{packet.Minimum256 / 256.0:0.#}–{packet.Maximum256 / 256.0:0.#}";
                }

                Add("Mages", v => Rank(v) == 0 ? "0" : NecromancerArmyLimits.ForRank(mage.Ability, Rank(v)).ToString(), true);
                MageStat("Mage life", (_, b) => $"{b.Life256 / 256.0:0.#}");
                MageStat("Mage defense", (_, b) => b.Armor.ToString());
                MageStat("Cold bolt damage", (v, b) => Damage(v, b, 1));
                MageStat("Fire bolt damage", (v, b) => Damage(v, b, 2));
                MageStat("Charged bolt damage", (v, b) => Damage(v, b, 3));
                if (ability == CombatAbility.RaiseSkeletalMage)
                {
                    int Spread(SkillValues v) => MageBasicSkills.Copies(Hard(mage, Pending(v)));
                    MageStat("Cold / fire bolts", (v, _) => Spread(v).ToString());
                    MageStat("Lightning bolts", (v, _) => (Spread(v) * MageBasicSkills.Count(3, Rank(v), level)).ToString());
                    MageStat("Elem. resist bonus", (v, _) => $"+{Related(v, resist).Diminishing(1, 2)}%");
                }
            }
        }

        string passive = ability switch
        {
            CombatAbility.CriticalStrike => "Crit chance",
            CombatAbility.Penetrate => "Attack",
            CombatAbility.Pierce => "Pierce chance",
            CombatAbility.Warmth => "Mana regen",
            CombatAbility.FireMastery => "Fire damage",
            CombatAbility.LightningMastery => "Lightning",
            CombatAbility.ColdMastery => "Cold pierce",
            CombatAbility.IncreasedStamina => "Stamina",
            CombatAbility.IncreasedSpeed => "Move speed",
            CombatAbility.IronSkin => "Defense",
            CombatAbility.NaturalResistance => "Elem. resist",
            CombatAbility.WeaponBlock => "Dual-claw block",
            CombatAbility.Dodge => "Melee dodge",
            CombatAbility.Avoid => "Missile avoidance",
            CombatAbility.Evade => "Moving evasion",
            _ => null
        };
        if (passive != null)
            Add(passive, v => $"{v.Eval("passivecalc1")}%");
        if (ability is CombatAbility.Revive)
            Add("Summon limit", v => NecromancerArmyLimits.ForRank(ability, v.Rank).ToString());
        if (ability == CombatAbility.SummonResist)
            Add("Summon elem. resist", v => $"+{v.Diminishing(1, 2)}%");
        if (ability == CombatAbility.SummonTainted)
        {
            var currentBirth = current.Rank > 0 ? TaintedPrepared.Birth(player, current) : null;
            var nextBirth = increased is { Rank: > 0 } ? TaintedPrepared.Birth(player, increased) : null;
            TaintedBirth Birth(SkillValues values) => values == current ? currentBirth : nextBirth;

            Add("Life", v => ((Birth(v).MaximumLife256 + 255) / 256).ToString());
            Add("Fireball dmg", v =>
            {
                var damage = TaintedNpcSkills.FireBall(Birth(v).Suppliers);
                return $"{damage.Minimum256 / 256.0:0.#}–{damage.Maximum256 / 256.0:0.#}";
            });
            Add("Defense", v => Birth(v).ProjectedArmor.ToString());
            Add("Fire resist aura", v => $"+{TaintedNpcSkills.ResistFire(Birth(v).Suppliers).Percent}%");
        }
        if (ability is CombatAbility.FrozenArmor or CombatAbility.ShiverArmor or CombatAbility.ChillingArmor
            or CombatAbility.Shout or CombatAbility.Defiance)
            Add("Defense", v => $"{v.Eval("aurastatcalc1")}%");
        if (ability is CombatAbility.AmplifyDamage or CombatAbility.Decrepify)
            Add("Phys. resist", v => $"-{Math.Abs(v.Param(5))}%");
        if (ability == CombatAbility.LowerResist)
            Add("Elem. resist", v => $"-{v.Diminishing(5, 6)}%");
        if (ability == CombatAbility.LifeTap)
            Add("Life return", v => $"{v.Linear(5, 6)}%");
        if (ability is CombatAbility.Might or CombatAbility.Concentration)
            Add("Phys. dmg", v => $"{v.Eval("aurastatcalc1")}%");
        if (ability == CombatAbility.BlessedAim)
            Add("Attack", v => $"{v.Eval("aurastatcalc1")}%");

        if (ability == CombatAbility.EnergyShield)
            Add("Absorbed", v => $"{v.Eval("calc1")}%");
        if (ability == CombatAbility.CycloneArmor)
            Add("Elemental absorb", v => $"{v.Eval("aurastatcalc1") / 256.0:0.#}");
        if (ability == CombatAbility.BattleOrders)
            Add("Life, mana, stamina", v => $"+{v.Eval("aurastatcalc1")}%");
        if (ability == CombatAbility.StaticField)
            Add("Current life damage", v => $"{v.Eval("calc1")}%");
        if (ability == CombatAbility.SlowMissiles)
        {
            Add("Missile speed", v => $"{v.Eval("aurastatcalc1")}%");
            Add("Missile damage", v => $"{v.Eval("aurastatcalc2")}%");
        }
        if (ability is CombatAbility.FrozenArmor or CombatAbility.ShiverArmor or CombatAbility.ChillingArmor
            or CombatAbility.Shout or CombatAbility.EnergyShield or CombatAbility.BattleOrders or CombatAbility.SlowMissiles
            || NecromancerCurseCasts.Handles(ability))
            Add("Duration", v => $"{v.Eval("auralencalc") / 25.0:0.#}s");
        if (ability == CombatAbility.StaticField || NecromancerCurseCasts.Handles(ability))
            Add("Radius", v => $"{SkillGeometry.Tiles(v.Eval("aurarangecalc")):0.#} tiles");
        string damageLabel = ability switch
        {
            CombatAbility.Blizzard => "Base damage / shard",
            CombatAbility.ChargedBolt or CombatAbility.FrozenOrb or CombatAbility.LightningFury
                or CombatAbility.ChargedBoltSentry => "Base damage / bolt",
            CombatAbility.PowerStrike or CombatAbility.FireClaws => "Base elemental damage",
            CombatAbility.FireBolt or CombatAbility.Fireball or CombatAbility.Meteor or CombatAbility.FireWall
                or CombatAbility.IceBolt or CombatAbility.IceBlast or CombatAbility.GlacialSpike or CombatAbility.FrostNova
                or CombatAbility.Lightning or CombatAbility.ChainLightning or CombatAbility.Nova
                or CombatAbility.FireBlast or CombatAbility.FlameWave or CombatAbility.ShockWeb or CombatAbility.LightningSentry
                or CombatAbility.WakeOfFire or CombatAbility.EldritchBlast or CombatAbility.MiasmaChain => "Base damage",
            _ => null
        };
        if (damageLabel != null)
            Add(damageLabel, v => $"{v.Damage(false):0.#}–{v.Damage(true):0.#}");
        if (ability == CombatAbility.Teleport)
            Add("Mana", v => Teleportation.ManaCost(v.Rank).ToString());
        else if (!skill.Passive && ability is not (CombatAbility.Teeth or CombatAbility.BindDemon)
            && (skill.Number("mana") > 0 || skill.Number("lvlmana") > 0))
        {
            Add(ability == CombatAbility.Prayer ? "Pulse mana" : "Base mana", v => $"{v.Mana256 / 256.0:0.##}");
        }
        return string.Join('\n', lines);
    }

    private static SkillValues Values(PlayerMobile player, SkillDefinition skill, IReadOnlyDictionary<string, int> draft)
    {
        int Hard(string key)
        {
            var definition = SkillMechanics.Source(key);
            return ClassCreation.Profiles.GetRank(player.Serial, definition.TalentId) + draft.GetValueOrDefault(definition.TalentId);
        }
        int Effective(string key)
        {
            var definition = SkillMechanics.Source(key);
            return definition.Ability == CombatAbility.Teeth ? ClassCombat.TeethRank(player, Hard(key))
                : NamedSkills.Rank(player, definition.TalentId, Hard(key));
        }
        return new SkillValues(skill, Effective, Hard, ClassStats.Level(player));
    }
}
