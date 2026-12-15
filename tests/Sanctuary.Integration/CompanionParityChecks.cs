// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Server;
using Server.Accounting;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class CompanionParityChecks
{
    private static readonly ILogger _log = LogFactory.GetLogger(typeof(CompanionParityChecks));

    public static void Configure()
    {
        Register("companion-parity-ar-check", AttackRating);
        Register("companion-parity-resistance-check", Resistance);
        Register("companion-parity-weap-ranks-check", WeaponRanks);
    }

    private static void Register(string name, Action action) => ConsoleInputHandler.RegisterCommand(name,
        "Disposable companion class-rule parity checks", _ => Core.LoopContext.Post(() =>
        { try { action(); _log.Information("{Name}: passed", name); } catch (Exception e) { _log.Error(e, "{Name}: failed", name); } }));

    private static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }

    // MerydwenGearChecks.Owner with the level parameterized so the attack-rating check registers two levels.
    private static PlayerMobile Owner(string name, int level = 99)
    {
        var owner = new PlayerMobile { Body = 0x190, Player = true, Name = name };
        owner.AddItem(new Backpack());
        owner.Backpack.DropItem(new Gold(5000));
        ClassCreation.Profiles.Assign(owner, DiabloClass.Necromancer);
        ClassCreation.Profiles.AdvanceLevel(owner, level);
        FixtureSpace.Corridor(owner, 6200, 24, 2300);
        return owner;
    }

    private static void AttackRating()
    {
        PlayerMobile ownerHigh = null, ownerLow = null, amazon = null;
        Merydwen high = null, low = null;
        try
        {
            ownerHigh = Owner("Companion AR fixture 99");
            high = Merydwen.Hire(ownerHigh, out _);
            Require(high != null, "Could not hire the level-99 Merydwen for the attack-rating check");
            high.AIObject.AITimer.Stop();
            Require(MercenaryCare.CompanionLevel(high) == 99, $"The hired companion registered at level {MercenaryCare.CompanionLevel(high)}");

            ownerLow = Owner("Companion AR fixture 40", 40);
            low = Merydwen.Hire(ownerLow, out _);
            Require(low != null, "Could not hire the level-40 Merydwen for the attack-rating check");
            low.AIObject.AITimer.Stop();
            Require(MercenaryCare.CompanionLevel(low) == 40, $"The second companion registered at level {MercenaryCare.CompanionLevel(low)}");

            // Independently recompute the player-shaped rating ClassStats.PlayerAttackBase returns:
            // 5 * effective dex - 35 + class attack bonus + gear attack + 5 per level above one.
            int Mirrored(BaseCreature companion, int level) => Math.Max(1,
                5 * (companion.Dex + CompanionBuild.Bonus(companion, "dex")) - 35
                + ClassStats.For(DiabloClass.Amazon).AttackBonus + CompanionBuild.Bonus(companion, "att")
                + 5 * (level - 1));

            int highAr = Mirrored(high, 99), lowAr = Mirrored(low, 40);
            Require(CompanionBuild.AttackRating(high, DiabloClass.Amazon) == highAr,
                $"The companion attack rating {CompanionBuild.AttackRating(high, DiabloClass.Amazon)} did not match the player-shaped {highAr}");
            Require(CompanionBuild.AttackRating(low, DiabloClass.Amazon) == lowAr,
                $"The level-40 companion rating did not match its own level term: {CompanionBuild.AttackRating(low, DiabloClass.Amazon)} vs {lowAr}");

            // The combat pipeline must hand the same number to hit rolls.
            Require(ClassStats.AttackRating(high) == CompanionBuild.AttackRating(high, DiabloClass.Amazon),
                "The creature attack-rating pipeline diverged from the companion build rating");

            // Non-vacuity: without the per-level term the two hires would differ only by their dex/gear spread.
            int withoutLevelTerm = 5 * ((high.Dex + CompanionBuild.Bonus(high, "dex")) - (low.Dex + CompanionBuild.Bonus(low, "dex")))
                + CompanionBuild.Bonus(high, "att") - CompanionBuild.Bonus(low, "att");
            Require(highAr - lowAr == withoutLevelTerm + 5 * (99 - 40),
                $"The level term did not contribute {5 * (99 - 40)}: observed delta {highAr - lowAr}");

            // Cross-path parity: a bare Amazon player carrying the companion's effective dex at the same
            // level computes the same attack base as the registered companion.
            amazon = new PlayerMobile { Body = 0x190, Player = true, Name = "Amazon AR parity fixture" };
            new Account("companion-parity-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"))[0] = amazon;
            ClassCreation.Profiles.Assign(amazon, DiabloClass.Amazon);
            ClassCreation.Profiles.AdvanceLevel(amazon, 99);
            amazon.AddItem(new Backpack());
            FixtureSpace.Place(amazon, new Point3D(5552, 1151, 0), Map.Trammel);
            foreach (var item in amazon.Items.ToArray()) { if (item != amazon.Backpack) { item.Delete(); } }
            amazon.RawStr = amazon.RawDex = amazon.RawInt = 1000;
            int target = high.Dex + CompanionBuild.Bonus(high, "dex");
            amazon.RawDex += target - amazon.Dex;
            Require(amazon.Dex == target, $"The player fixture dex {amazon.Dex} did not mirror the companion's effective dex {target}");
            Require(ClassGear.Bonus(amazon, "att") == 0, "The bare player fixture should carry no attack-bonus gear");
            int playerBase = ClassStats.PlayerAttackBase(amazon);
            Require(playerBase == 5 * amazon.Dex - 35 + ClassStats.For(DiabloClass.Amazon).AttackBonus + 5 * (99 - 1),
                "PlayerAttackBase deviated from the mirrored shape");
            Require(highAr == playerBase, $"Companion attack rating {highAr} diverged from the player attack base {playerBase}");
        }
        finally
        {
            amazon?.Delete();
            high?.Delete();
            low?.Delete();
            ownerHigh?.Delete();
            ownerLow?.Delete();
        }
    }

    private static void Resistance()
    {
        var owners = new List<PlayerMobile>();
        var allies = new List<BaseCreature>();
        var gear = new List<Item>();
        try
        {
            foreach (var ally in new BaseCreature[] { new RedMoon(), new Zevior() })
            {
                // Mirrors StoryCombatCompanion.JoinOwner without its dialogue gates; one owner each so the
                // replacement path stays out of the way.
                var owner = Owner($"Companion resistance fixture {ally.Name}");
                owners.Add(owner);
                ally.AI = AIType.AI_Melee;
                ally.CantWalk = false;
                ally.AddItem(new Backpack { Movable = false });
                Require(ally.SetControlMaster(owner), $"Could not set the control master for {ally.Name}");
                Require(MercenaryCare.Register(owner, ally, ClassStats.Level(owner)), $"Could not register {ally.Name} as a companion");
                allies.Add(ally);
                ally.MoveToWorld(PersistentMinions.FindPosition(owner, out var point) ? point : owner.Location, owner.Map);
                ally.ControlTarget = owner;
                ally.ControlOrder = OrderType.Guard;
                ally.AIObject.AITimer.Stop();

                int before = ally.GetResistance(ResistanceType.Fire);
                Require(before >= -100 && before <= CompanionStatProtocol.ResistanceCap,
                    $"{ally.Name}'s native fire resistance {before} sits outside the protocol range");
                (Item item, int bonus) = FireResistanceGear(owner, ally, gear);
                // The circlet path carries intrinsic engine resistances (upstream Circlet overrides);
                // require the equipped piece to contribute appearance resistance so the parity check
                // below actually exercises the subtraction. A boots fallback contributes none by design.
                Require(item.FireResistance > 0,
                    $"{ally.Name}'s equipped {item.GetType().Name} contributed no engine fire resistance ({item.FireResistance}); the gear-resistance parity check would be vacuous");
                Require(before + bonus <= CompanionStatProtocol.ResistanceCap,
                    $"{ally.Name}'s pre-clamp fire resistance {before + bonus} would mask the gear delta at the cap");
                int after = ally.GetResistance(ResistanceType.Fire);
                Require(after - before == bonus && bonus > 0,
                    $"{ally.Name} gained {after - before} fire resistance from gear worth {bonus}: before={before} after={after} level={MercenaryCare.CompanionLevel(ally) ?? -1} compFire={CompanionBuild.Bonus(ally, "res-fire")} compAll={CompanionBuild.Bonus(ally, "res-all")} itemFire={ClassGear.Bonus(item, "res-fire", 99)} itemAll={ClassGear.Bonus(item, "res-all", 99)} itemType={item.GetType().Name} engineFire={item.FireResistance}");
            }
        }
        finally
        {
            foreach (var item in gear) { if (!item.Deleted) { item.Delete(); } }
            foreach (var ally in allies) { ally.Delete(); }
            foreach (var owner in owners) { owner.Delete(); }
        }
    }

    // Rings and amulets never roll resistances (AffixBalance.CanRoll excludes res-* on ring and amul types),
    // so fire resistance is rolled on head-or-foot armor instead: a circlet first, plain boots as fallback.
    // Both story paperdolls keep the head slot free; the boots factory clears a worn pair before equipping.
    private static (Item, int) FireResistanceGear(PlayerMobile owner, BaseCreature ally, List<Item> gear)
    {
        foreach (var (factory, layer) in new (Func<Item>, Layer)[]
            { (() => new Circlet(), Layer.Helm), (() => new Boots(), Layer.Shoes) })
        {
            for (int seed = 0; seed < 500; seed++)
            {
                var item = factory();
                ClassGear.Profiles.Convert(item, 99, GearRarity.Magic, new Random(seed));
                int fire = ClassGear.Bonus(item, "res-fire", 99);
                if (fire <= 0) { item.Delete(); continue; }
                gear.Add(item);
                owner.Backpack.DropItem(item);
                ally.FindItemOnLayer(layer)?.Delete();
                if (ally.AllowEquipFrom(owner) && ally.EquipItem(item) && item.Parent == ally)
                {
                    return (item, ClassGear.Bonus(item, "res-fire", 99) + ClassGear.Bonus(item, "res-all", 99));
                }
                item.Delete();
            }
        }
        throw new InvalidOperationException($"{ally.Name} could not be given fire-resistant magic gear");
    }

    private static void WeaponRanks()
    {
        var ability = CombatAbility.MagicArrow;
        var mechanics = SkillMechanics.For(ability);
        Require(mechanics.TalentId == "amazon.magicarrow", $"Unexpected magic-arrow talent id '{mechanics.TalentId}'");

        var definition = NamedGear.Catalog.Items.First(d => d.Name == "Doomslinger");
        Require(definition.Id == "unique/70" && definition.BaseCode == "rxb", $"Doomslinger's catalog entry changed: {definition.Id} {definition.BaseCode}");

        PlayerMobile owner = null; Iolo iolo = null; Item doom = null;
        try
        {
            owner = Owner("Iolo weapon-rank fixture");
            iolo = (Iolo)typeof(Iolo).GetMethod("Recruit", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { owner });
            Require(iolo != null, "Could not recruit Iolo for the weapon-rank check");
            iolo.AIObject.AITimer.Stop();

            // Clear carried weapons so the named crossbow takes a slot (mirrors the SkillParity swap).
            foreach (var ranged in iolo.Items.OfType<BaseRanged>().ToArray()) { ranged.Delete(); }
            iolo.FindItemOnLayer(Layer.OneHanded)?.Delete();
            iolo.FindItemOnLayer(Layer.TwoHanded)?.Delete();

            doom = NamedGear.Create(definition.Id, 99, new Random(4242));
            owner.Backpack.DropItem(doom);
            Require(iolo.AllowEquipFrom(owner) && iolo.EquipItem(doom) && doom.Parent == iolo,
                "Iolo could not equip the Amazon named repeating crossbow");
            var wielded = iolo.Weapon as BaseWeapon;
            Require(wielded is RepeatingCrossbow,
                $"The equipped named weapon did not become Iolo's weapon (weapon={iolo.Weapon?.GetType().Name ?? "none"})");

            int rolled = NamedGear.IntrinsicProperties(wielded).Where(entry => entry.Property.Code == "ama").Sum(entry => entry.Roll.Value);
            Require(rolled == 1, $"Doomslinger's Amazon roll should be fixed at 1, computed {rolled}");

            int weaponRanks = CompanionBuild.WeaponSkillRanks(wielded, Iolo.CombatClass, mechanics.TalentId);
            Require(weaponRanks >= rolled && rolled > 0,
                $"The wielded weapon grants {weaponRanks} magic-arrow ranks against its own roll of {rolled}");

            const int level = 99;
            var shotValues = Iolo.ShotValues(iolo, ability, level);
            Require(shotValues.Rank == Math.Min(20, 1 + (level - Iolo.ShotUnlockLevel(ability)) / 4) + weaponRanks,
                $"Iolo's magic-arrow rank {shotValues.Rank} did not include the wielded weapon's ranks");
            var buildValues = CompanionBuild.Values(iolo, ability, level);
            Require(buildValues.Rank == Math.Min(20, 1 + (level - 1) / 4) + weaponRanks,
                $"The generic companion build lost the wielded weapon's ranks: {buildValues.Rank} vs {Math.Min(20, 1 + (level - 1) / 4) + weaponRanks}");
            Require(shotValues.Rank == buildValues.Rank,
                $"Iolo rank {shotValues.Rank} diverged from the companion build rank {buildValues.Rank} at level {level}");
        }
        finally
        {
            if (doom is { Deleted: false }) { doom.Delete(); }
            iolo?.Delete();
            owner?.Delete();
        }
    }
}