// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Globalization;
using Server;
using Server.Mobiles;

namespace Sanctuary;

internal static class SanctuaryStatusEffects
{
    internal sealed record Entry(ushort Icon, byte Flags, DateTime? Until, string Name, string Description);

    private static readonly CombatAbility[] AuraSkills =
    [
        CombatAbility.Prayer, CombatAbility.ResistFire, CombatAbility.ResistCold, CombatAbility.ResistLightning,
        CombatAbility.Defiance, CombatAbility.Cleansing, CombatAbility.Vigor, CombatAbility.Meditation,
        CombatAbility.Redemption, CombatAbility.Salvation, CombatAbility.Might, CombatAbility.HolyFire,
        CombatAbility.Thorns, CombatAbility.BlessedAim, CombatAbility.Concentration, CombatAbility.HolyFreeze,
        CombatAbility.HolyShock, CombatAbility.Sanctuary, CombatAbility.Fanaticism
    ];

    internal static void Collect(List<Entry> entries, Mobile actor, DateTime now, bool onTarget)
    {
        if (actor is { Alive: true, Deleted: false })
        {
            new Collector(entries, actor, now, onTarget).Collect();
            NpcUoCombat.CollectStatuses(entries, actor, now, onTarget);
        }
    }

    private sealed class Collector(List<Entry> entries, Mobile actor, DateTime now, bool onTarget)
    {
        private void Add(CombatAbility skill, string description, DateTime? until = null, bool harmful = false,
            string name = null)
        {
            ushort icon = ClassSkillIcons.For(skill);
            if (until <= now || icon == 0 || description.Length == 0)
                return;
            name ??= SkillMechanics.For(skill).Name;
            byte flags = (byte)((harmful ? StatusEffectProtocol.Harmful : 0) | (onTarget ? StatusEffectProtocol.OnTarget : 0));
            entries.Add(new Entry(icon, flags, until, name, description));
        }

        internal void Collect()
        {
            Auras();
            Curses();
            Marks();
            TimedConditions();
            ClassEffects();
        }

        private void Auras()
        {
            foreach (var skill in AuraSkills)
            {
                if (PaladinAuras.Effect(actor, skill) is not { } aura)
                    continue;
                string description = skill switch
                {
                    CombatAbility.Might => $"Weapon damage {Percent(aura.Percent)}.",
                    CombatAbility.Defiance => $"Defense {Percent(aura.Percent)}.",
                    CombatAbility.BlessedAim => $"Attack rating {Percent(aura.Percent)}.",
                    CombatAbility.Vigor => $"Movement speed {Percent(aura.VelocityPercent)}, stamina recovery {Percent(aura.Percent)}, maximum stamina {Percent(aura.StaminaPercent)}.",
                    CombatAbility.Concentration => $"Weapon damage {Percent(aura.Percent)}. Attacks have a {aura.UninterruptChance}% chance to resist interruption.",
                    CombatAbility.Fanaticism => $"Weapon damage {Percent(aura.DamagePercent)}, attack rating {Percent(aura.AttackPercent)}, attack speed {Percent(aura.Percent)}.",
                    CombatAbility.Prayer when aura.Percent > 0 => "Periodically restores life to allies.",
                    CombatAbility.Cleansing when aura.Percent > 0 => $"Reduces remaining poison and curable curse duration by {100 - aura.Percent}% each pulse.",
                    CombatAbility.Meditation => $"Mana recovery {Percent(aura.Percent)}.",
                    CombatAbility.ResistFire => Resistance("Fire", aura),
                    CombatAbility.ResistCold => Resistance("Cold", aura),
                    CombatAbility.ResistLightning => Resistance("Lightning", aura),
                    CombatAbility.Salvation => $"Fire, cold and lightning resistance {Points(aura.Percent)}.",
                    CombatAbility.Thorns => $"Reflects {aura.Percent}% of melee damage and returns {aura.DamagePercent} flat damage.",
                    CombatAbility.Redemption => "Periodically consumes nearby corpses to restore life and mana.",
                    CombatAbility.Sanctuary => "Damages and repels nearby undead. Attacks can bypass their positive physical resistance.",
                    CombatAbility.HolyFire => "Adds fire damage to attacks and periodically burns nearby enemies.",
                    CombatAbility.HolyShock => "Adds lightning damage to attacks and periodically strikes nearby enemies.",
                    CombatAbility.HolyFreeze => "Adds cold damage to attacks and periodically damages and slows nearby enemies.",
                    _ => ""
                };
                // Aura leases renew while in range. Show their active state instead of a looping countdown.
                Add(skill, description);
            }
            if (actor is PlayerMobile paladin && PaladinAuras.Selected(paladin) == CombatAbility.Conviction)
                Add(CombatAbility.Conviction, "Lowers nearby enemies' defense and fire, cold and lightning resistance.");
            if (PaladinConviction.Effect(actor) is { } conviction)
                Add(CombatAbility.Conviction,
                    $"Defense {Percent(conviction.DefensePercent)}. Fire {Points(conviction.Fire)}, cold {Points(conviction.Cold)}, lightning {Points(conviction.Lightning)} resistance.", harmful: true);
            else if (EliteAuras.Level(actor, EliteAura.Conviction, true) is > 0)
                Add(CombatAbility.Conviction, "Lowers defense and fire, cold and lightning resistance.", harmful: true);
            if (PaladinHolyFreeze.Effect(actor) is { } freeze)
                Add(CombatAbility.HolyFreeze, Slow(freeze.Velocity, freeze.Attack), harmful: true);
            else if (EliteAuras.Slow(actor) is > 0 and var slow)
                Add(CombatAbility.HolyFreeze, $"Deals periodic cold damage. {Slow(slow, slow)}", harmful: true);
            if (!onTarget)
            {
                if (EliteAuras.Level(actor, EliteAura.HolyFire, true) > 0)
                    Add(CombatAbility.HolyFire, "A nearby enemy's aura periodically deals fire damage.", harmful: true);
                if (EliteAuras.Level(actor, EliteAura.HolyShock, true) > 0)
                    Add(CombatAbility.HolyShock, "A nearby enemy's aura periodically deals lightning damage.", harmful: true);
            }

            int oak = Oak(DruidOakAuras.State(actor)) + Oak(DruidOakAuras.State(actor, true));
            if (oak != 0)
                Add(CombatAbility.OakSage, $"Maximum life {Percent(oak)}.");
            var heart = Active(DruidWolverineAuras.State(actor));
            var controlHeart = Active(DruidWolverineAuras.State(actor, true));
            if (heart != null || controlHeart != null)
                Add(CombatAbility.HeartOfWolverine,
                    $"Weapon damage {Percent((heart?.DamagePercent ?? 0) + (controlHeart?.DamagePercent ?? 0))}, attack rating {Percent((heart?.AttackPercent ?? 0) + (controlHeart?.AttackPercent ?? 0))}.");
            var barbs = Active(DruidWolverineAuras.State(actor, ability: CombatAbility.SpiritOfBarbs));
            var controlBarbs = Active(DruidWolverineAuras.State(actor, true, CombatAbility.SpiritOfBarbs));
            if (barbs != null || controlBarbs != null)
                Add(CombatAbility.SpiritOfBarbs, $"Returns {(barbs?.FlatDamage ?? 0) + (controlBarbs?.FlatDamage ?? 0)} damage to melee attackers.");

            int Oak(OakLease lease) => lease?.UntilUtc > now ? lease.Percent : 0;
            WolverineLease Active(WolverineLease lease) => lease?.UntilUtc > now ? lease : null;
        }

        private void Curses()
        {
            var eliteCurse = EliteAuras.Curses?.Metadata(actor.Serial);
            var curse = eliteCurse ?? NecromancerEffects.Curse(actor);
            if (curse != null)
            {
                var values = NecromancerEffects.Values(curse);
                string description = curse.Ability switch
                {
                    CombatAbility.AmplifyDamage => $"Physical resistance {Points(curse.PhysicalDelta ?? -100)}.",
                    CombatAbility.LowerResist when curse.ElementDeltas is { } delta =>
                        $"Resistance changes: fire {Points(delta.Fire ?? 0)}, cold {Points(delta.Cold)}, lightning {Points(delta.Lightning)}, poison {Points(delta.Poison)}.",
                    CombatAbility.LowerResist => $"Fire, cold, lightning and poison resistance {Points(-values.Diminishing(5, 6))}.",
                    CombatAbility.Weaken => $"Weapon damage {Percent(values.Linear(5, 6))}.",
                    CombatAbility.Decrepify => $"Weapon damage {Percent(values.Param(5))}, physical resistance {Points(curse.PhysicalDelta ?? -50)}. {Slow(-values.Param(5), -values.Param(5))}",
                    CombatAbility.IronMaiden => "Melee attackers take reflected damage when they land a hit.",
                    CombatAbility.LifeTap => "Physical attackers regain life when they hit the cursed target.",
                    CombatAbility.DimVision => "Restricts vision and limits which targets can be attacked.",
                    CombatAbility.Terror => "Forces the target to flee and interrupts attacks.",
                    CombatAbility.Confuse => "Confuses the target, causing it to attack nearby creatures.",
                    CombatAbility.Attract => "Draws the attacks of nearby monsters to the marked creature.",
                    CombatAbility.BattleCry => $"Defense {Percent((int)values.Eval("aurastatcalc1"))}, weapon damage {Percent((int)values.Eval("aurastatcalc2"))}.",
                    CombatAbility.Taunt => $"Attack rating {Percent((int)values.Eval("aurastatcalc1"))}, weapon damage {Percent((int)values.Eval("aurastatcalc2"))}.",
                    CombatAbility.CloakOfShadows => $"Defense {Percent((int)values.Eval("aurastatcalc1"))}." + (curse.CloakBlind ? " Also obscures distant targets." : ""),
                    CombatAbility.GrimWard => $"Physical resistance {Points(curse.PhysicalDelta ?? curse.Ward?.FullPhysical ?? 0)}. "
                        + (curse.Ward is { } ward ? Slow(-ward.Velocity, -ward.Attack) : "Drives enemies away from the ward."),
                    _ => ""
                };
                Add(curse.Ability, description, curse.UntilUtc, harmful: true);
            }
            else if (EliteAuras.Curses is { } legacy && legacy.Expires(actor.Serial) > now)
                Add(CombatAbility.AmplifyDamage, $"Physical resistance {Points(EliteAuras.AmplifyOffset(actor))}.",
                    legacy.Expires(actor.Serial), harmful: true);
        }

        private void Marks()
        {
            // The field refreshes these two marks every pulse. Show presence rather than a strobing timer.
            if (SigilLethargy.State(actor, now) != null)
                Add(CombatAbility.SigilLethargy,
                    $"Defense {Percent(SigilLethargy.Defense(actor))}. {Slow(50, 50)}", harmful: true);
            if (SigilRancorPrimary.State(actor, now) is { } rancor)
                Add(CombatAbility.SigilRancor,
                    $"Weapon damage {Percent(rancor.DamagePercent)}, attack speed {Percent(rancor.AttackRate)}. The sigil can also sow confusion.", rancor.UntilUtc, harmful: true);
            if (SigilDeathProposal.State(actor, now) != null)
                Add(CombatAbility.SigilDeath, "If this creature dies while marked, its corpse explodes for physical and fire damage.", harmful: true);
            if (DeathMarkDebuffs.State(actor, now) is { } deathMark)
                Add(CombatAbility.DeathMark,
                    $"Defense {Points(DeathMarkDebuffs.Armor(actor))}, damage reduction {Points(DeathMarkDebuffs.Reduction(actor))}.",
                    deathMark.UntilUtc, harmful: true);
            if (HexBane.Debuff(actor) is { } bane)
                Add(CombatAbility.HexBane, $"Defense {Percent(bane.DefensePercent)}, attack rating {Percent(bane.AttackPercent)}.", bane.UntilUtc, harmful: true);
            if (HexPurge.Debuff(actor) is { } purge)
                Add(CombatAbility.HexPurge, "The mark can release a damaging blast when the marked creature is hit.", purge.UntilUtc, harmful: true);
            if (HexSiphon.Debuff(actor) is { } siphon)
                Add(CombatAbility.HexSiphon, $"Weapon damage {Percent(siphon.DamagePercent)}.", siphon.UntilUtc, harmful: true);
            if (AmazonInnerSight.State(actor) is { } sight)
                Add(CombatAbility.InnerSight, $"Defense reduced by {sight.Reduction}.", sight.UntilUtc, harmful: true);
            if (AmazonSlowMissiles.State(actor) is { } missiles)
                Add(CombatAbility.SlowMissiles, $"Projectiles travel slower and deal less damage (speed {missiles.VelocityPercent}%, damage {missiles.DamagePercent}%).", missiles.UntilUtc, harmful: true);
            if (ImpaleSlow.Effect(actor) is { } impale)
                Add(CombatAbility.Impale, Slow(impale.Velocity, impale.Attack), impale.UntilUtc, harmful: true);
        }

        private void TimedConditions()
        {
            if (TimedEffects.TryActor(actor, out var timed))
            {
                if (timed.ChillPercent > 0)
                    Add(CombatAbility.IceBolt, Slow(timed.ChillPercent, timed.ChillPercent), timed.ChillUntil, true, "Chilled");
                if (timed.SlowPercent > 0)
                    Add(CombatAbility.Decrepify, Slow(timed.SlowPercent, timed.SlowAttackPercent ?? timed.SlowPercent), timed.SlowUntil, true, "Slowed");
                if (timed.Control is { } control)
                {
                    Add(CombatAbility.FreezingArrow, "Prevents movement and attacks.", control.FreezeUntil, true, "Frozen");
                    Add(CombatAbility.DimVision, "Restricts vision and limits which targets can be attacked.", control.BlindUntil, true, "Blinded");
                    Add(CombatAbility.Howl, "Prevents normal attacks while fleeing.", control.FearUntil, true, "Feared");
                }
                int poison = Math.Max(timed.PoisonMs, timed.SpellPoison?.RemainingMs ?? 0);
                if (poison > 0)
                    Add(CombatAbility.PoisonNova, "Deals poison damage over time.", timed.Updated.AddMilliseconds(poison), true, "Poisoned");
                if (timed.BleedMs > 0)
                    Add(CombatAbility.Bash, "Deals damage over time and prevents natural life recovery.",
                        timed.Updated.AddMilliseconds(timed.BleedMs), true, "Open Wounds");
                Add(CombatAbility.Weaken, "Prevents natural life recovery.", timed.HealBlockedUntil, true, "Healing Blocked");
                if (timed.Life.Duration > 0)
                    Add(CombatAbility.Prayer, "A potion is restoring life over time.", timed.Updated.AddMilliseconds(timed.Life.Duration), name: "Life Potion");
                if (timed.Mana.Duration > 0)
                    Add(CombatAbility.Meditation, "A potion is restoring mana over time.", timed.Updated.AddMilliseconds(timed.Mana.Duration), name: "Mana Potion");
            }
            if (CombatStuns.Remaining(actor) is > 0 and var remaining)
                Add(CombatAbility.Stun, "Prevents movement and attacks.", now.AddMilliseconds(remaining), true, "Stunned");
            if (TimedEffects.Buff(actor, TimedEffectCategory.Potion, now) is { } potion
                && CombatPotions.Tier(potion.Id) is > 0 and var tier)
            {
                var definition = PotionBeltCatalog.Potion(RestorationKind.CombatBuff, tier);
                Add(CombatAbility.FindPotion, CombatPotions.Description(tier), potion.ExpiresUtc, name: definition.Name);
            }
            if (TimedEffects.Buff(actor, TimedEffectCategory.Food, now) is { } food)
            {
                string description = food.Id switch
                {
                    "food-light" => "Lights the area around you.",
                    "food-capacity" => $"Increases carrying capacity by {food.Magnitude} stones.",
                    "food-resources" => $"Harvesting has a 10% chance to yield {food.Magnitude} extra resources.",
                    "food-speed" => $"Reduces gathering time by up to {food.Magnitude} seconds.",
                    "food-carving" => $"Increases the yield from carving by {food.Magnitude}.",
                    "food-quiet" => $"Delays hostile creatures noticing you for up to {food.Magnitude} seconds.",
                    _ => ""
                };
                Add(CombatAbility.FindPotion, description, food.ExpiresUtc, name: "Meal");
            }
        }

        private void ClassEffects()
        {
            if (BattleOrders.State(actor) is { } orders)
                Add(CombatAbility.BattleOrders, $"Maximum life, mana and stamina {Percent(orders.Percent)}.", orders.UntilUtc);
            if (BattleCommand.State(actor) is { } command)
                Add(CombatAbility.BattleCommand, $"All skills +{command.SkillBonus}.", command.UntilUtc);
            if (BarbarianShout.State(actor) is { } shout)
                Add(CombatAbility.Shout, $"Defense {Percent(shout.DefensePercent)}.", shout.UntilUtc);
            if (BarbarianFrenzyEffects.State(actor) is { } frenzy)
                Add(CombatAbility.Frenzy, $"{frenzy.Charges} charges. Movement speed {Percent(BarbarianFrenzyEffects.Velocity(actor))}, attack speed {Percent(BarbarianFrenzyEffects.AttackRate(actor))}.", frenzy.UntilUtc);
            if (CloakShadows.State(actor) is { } cloak)
                Add(CombatAbility.CloakOfShadows, $"Defense {Percent(cloak.Defense)}.", cloak.UntilUtc);
            if (AssassinBuffs.State(actor) is { } assassin)
                Add(assassin.Ability, assassin.Ability == CombatAbility.Fade
                    ? $"Elemental resistance {Points(assassin.ElementResistance)}, physical resistance {Points(assassin.PhysicalResistance)}. Curse duration reduced by {assassin.CurseResistance}%."
                    : $"Movement speed {Percent(assassin.Velocity)}, attack speed {Percent(assassin.AttackRate)}.", assassin.UntilUtc);
            if (BladeShields.State(actor) is { } blades)
                Add(CombatAbility.BladeShield, "Circling blades periodically strike nearby enemies.", blades.UntilUtc);
            if (Venoms.State(actor) is { } venom)
                Add(CombatAbility.Venom, "Weapon hits inflict poison damage over a short duration.", venom.UntilUtc);

            if (NecromancerEffects.Armor256(actor) is > 0 and var bone)
                Add(CombatAbility.BoneArmor, $"Absorbs physical damage. {Amount(bone)} absorption left.");
            if (DruidCycloneArmor.State(actor) is { Remaining256: > 0 } cyclone)
                Add(CombatAbility.CycloneArmor, $"Absorbs fire, cold and lightning damage. {Amount(cyclone.Remaining256)} of {Amount(cyclone.Maximum256)} left.");
            if (PsychicWard.State(actor) is { Remaining256: > 0 } ward)
                Add(CombatAbility.PsychicWard, $"Absorbs damage. {Amount(ward.Remaining256)} of {Amount(ward.Maximum256)} left.");
            if (actor is PlayerMobile player && HolyShields.State(player) is { } shield)
                Add(CombatAbility.HolyShield, HolyShields.Shield(player) == null ? "Equip a shield to gain the bonuses."
                    : $"Block chance {Points(shield.BlockBonus)}, defense {Percent(HolyShields.DefensePercent(player))}. Increases Smite damage.", shield.UntilUtc);
            if (SorceressEffects.Armor(actor) is { } armor)
                Add(armor.Ability, $"Defense {Percent(armor.Defense)}. " + (armor.Ability switch
                {
                    CombatAbility.FrozenArmor => "Can freeze attackers that land a melee hit.",
                    CombatAbility.ShiverArmor => "Deals cold damage when an enemy attempts a melee attack.",
                    _ => "Fires a cold bolt in response to ranged attacks."
                }), armor.UntilUtc);
            if (SorceressEffects.Shield(actor) is { } energy)
                Add(CombatAbility.EnergyShield, $"Spends mana to absorb up to {energy.AbsorbPercent}% of incoming damage.", energy.UntilUtc);
            if (SorceressEffects.Enchantment(actor) is { } enchant)
                Add(CombatAbility.Enchant, $"Attack rating {Percent(enchant.AttackPercent)} and {Amount(enchant.Min256)}–{Amount(enchant.Max256)} fire damage on weapon hits.", enchant.UntilUtc);
            if (SorceressEffects.Profiles?.Find(actor) is { } sorceress)
            {
                if (sorceress.Storm is { } storm)
                    Add(CombatAbility.ThunderStorm, "Periodically calls lightning down on a nearby enemy.", storm.UntilUtc);
                if (sorceress.Blaze is { } blaze)
                    Add(CombatAbility.Blaze, $"Movement speed {Percent(blaze.Speed)}. Leaves burning ground as the caster moves.", blaze.UntilUtc);
            }
            if (DruidHurricane.State(actor) is { } hurricane)
                Add(CombatAbility.Hurricane, "Periodically deals cold damage to nearby enemies.", hurricane.UntilUtc);
            if (DruidPlayerForms.State(actor) is { } form)
            {
                var stats = form.Form.Modifiers;
                Add(form.Form.Ability, $"Shapeshifted. Maximum life {Percent(stats.LifePercent)}, stamina {Percent(stats.StaminaPercent)}, "
                    + $"attack rating {Percent(stats.AttackPercent)}, weapon damage {Percent(stats.DamagePercent)}, defense {Percent(stats.ArmorPercent)}.", form.UntilUtc);
            }
            if (actor is PlayerMobile druid)
            {
                if (DruidAttackCharges.State(druid, CombatAbility.FeralRage) is { } feral)
                    Add(CombatAbility.FeralRage, $"{feral.Count} charges. Movement speed {Percent(feral.VelocityPercent)}, life steal {feral.LifeDrainMinimum}–{feral.LifeDrainMaximum}%.", feral.UntilUtc);
                if (DruidAttackCharges.State(druid, CombatAbility.Maul) is { } maul)
                    Add(CombatAbility.Maul, $"{maul.Count} charges. Weapon damage {Percent(maul.DamagePercent)}, attack speed {Percent(maul.AttackRate)}. Attacks can stun.", maul.UntilUtc);
            }
            if (HexBane.Buff(actor) is { } bane)
                Add(CombatAbility.HexBane, $"Attack rating {Percent(bane.Values.AttackPercent)}. Hits can lower the enemy's defense and attack rating.", bane.UntilUtc);
            if (HexPurge.Buff(actor) is { } purge)
                Add(CombatAbility.HexPurge, $"Attack rating {Percent(purge.Values.AttackPercent)}, attack speed {Percent(purge.Values.AttackRate)}. Hits can apply a mark that releases a damaging blast.", purge.UntilUtc);
            if (HexSiphon.Buff(actor) is { } siphon)
                Add(CombatAbility.HexSiphon, $"Attack rating {Percent(siphon.Values.AttackPercent)}. Hits can reduce enemy weapon damage. Kills grant {siphon.Values.LifeAfterKill} life and {siphon.Values.ManaAfterKill} mana.", siphon.UntilUtc);
            if (ConsumeEffects.State(actor) is { } consume && actor is PlayerMobile warlock)
                Add(CombatAbility.Consume, $"Maximum life {Percent(ConsumeEffects.LifePercent(warlock))}, movement speed {Percent(ConsumeEffects.Velocity(warlock))}. The consumed demon also grants its own bonuses.", consume.UntilUtc);
        }
    }

    private static string Slow(int movement, int attack) => $"Movement speed {Percent(-movement)}, attack speed {Percent(-attack)}.";

    private static string Resistance(string element, PaladinAuraLease aura) => $"{element} resistance {Points(aura.Percent)}."
        + (aura.MaximumResistance == 0 ? "" : $" Maximum {element.ToLowerInvariant()} resistance {Points(aura.MaximumResistance)}.");

    private static string Percent(int value) => value.ToString("+0;-0;0", CultureInfo.InvariantCulture) + "%";
    private static string Points(int value) => value.ToString("+0;-0;0", CultureInfo.InvariantCulture) + " points";
    private static string Amount(int value256) => (value256 / 256.0).ToString("0.#", CultureInfo.InvariantCulture);
}
