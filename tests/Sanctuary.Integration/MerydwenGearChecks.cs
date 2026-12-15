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
using Server.Network;

namespace Sanctuary.Integration;

public static class MerydwenGearChecks
{
    private static readonly ILogger _log = LogFactory.GetLogger(typeof(MerydwenGearChecks));

    public static void Configure()
    {
        Register("meredydwen-ama-loadout-check", Loadout);
        Register("meredydwen-ama-pair-check", CrossbowAndShield);
        Register("meredydwen-ama-skill-check", SkillParity);
    }

    private static void Register(string name, Action action) => ConsoleInputHandler.RegisterCommand(name,
        "Disposable Merydwen Amazon loadout and skill-parity checks", _ => Core.LoopContext.Post(() =>
        { try { action(); _log.Information("{Name}: passed", name); } catch (Exception e) { _log.Error(e, "{Name}: failed", name); } }));

    private static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }

    private static PlayerMobile Owner(string name)
    {
        var owner = new PlayerMobile { Body = 0x190, Player = true, Name = name };
        owner.AddItem(new Backpack());
        owner.Backpack.DropItem(new Gold(5000));
        ClassCreation.Profiles.Assign(owner, DiabloClass.Necromancer);
        ClassCreation.Profiles.AdvanceLevel(owner, 99);
        FixtureSpace.Corridor(owner, 6200, 24, 2300);
        return owner;
    }

    // Mirrors AmazonAvoidChecks.Train: prerequisites first, then spend points one rank at a time.
    private static void Train(PlayerMobile owner, string id, int rank = 1)
    {
        while (ClassCreation.Profiles.GetRank(owner.Serial, id) < rank)
        {
            Require(TalentCatalog.TryGet(DiabloClass.Amazon, id, out var talent), "Talent " + id);
            foreach (var prerequisite in talent.Prerequisites) { Train(owner, prerequisite); }
            Require(ClassCreation.Profiles.TryTrain(owner.Serial, id, out _), "Train " + id);
        }
    }

    private static void Loadout()
    {
        PlayerMobile owner = null; Merydwen archer = null; Nightwind nightwind = null;
        var gear = new List<Item>();
        try
        {
            owner = Owner("Merydwen loadout fixture");
            archer = Merydwen.Hire(owner, out _);
            Require(archer != null, "Could not hire Merydwen for the loadout check");
            archer.AIObject.AITimer.Stop();

            var weapon = archer.Weapon as BaseWeapon;
            Require(weapon is Crossbow, $"Hired Merydwen should wield an Amazon crossbow, found {archer.Weapon?.GetType().Name ?? "nothing"}");
            Require(CombatTiming.Weapon(weapon).Family == AttackFamily.Crossbow, "The hired crossbow is not of the crossbow family");
            Require(archer.FindItemOnLayer(Layer.OneHanded) is Crossbow, "The Amazon crossbow is not on the one-handed layer");
            Require(archer.FindItemOnLayer(Layer.TwoHanded) is Buckler, $"The buckler is not on the two-handed layer, found {archer.FindItemOnLayer(Layer.TwoHanded)?.GetType().Name ?? "nothing"}");
            Require(archer.Items.OfType<BaseRanged>().Count() == 1, "Hired Merydwen should carry exactly one ranged weapon");

            // Nightwind keeps her inherited bow and refuses anything else.
            nightwind = new Nightwind();
            typeof(Merydwen).GetMethod("PrepareRangedCompanion", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(nightwind, null);
            Require(nightwind.Recruited, "Could not prepare Nightwind for the loadout check");
            var inherited = nightwind.Items.OfType<BaseRanged>().ToArray();
            Require(inherited.Length == 1, $"Nightwind should keep exactly one inherited ranged weapon, found {inherited.Length}");
            Require(inherited[0] is Bow bow && CombatTiming.Weapon(bow).Family == AttackFamily.Bow, "Nightwind's inherited weapon should be a bow-family bow");
            Require(nightwind.FindItemOnLayer(Layer.TwoHanded) is not Buckler, "Nightwind should not carry a buckler");

            // The carried inherited bow occupies Layer.TwoHanded for equip checks (FindItemOnLayer scans every
            // carried item), so set it aside before testing what her gear gate accepts.
            inherited[0].Delete();

            var crossbow = new Crossbow(); var shield = new Buckler(); var gateBow = new Bow();
            gear.AddRange([crossbow, shield, gateBow]);
            owner.Backpack.DropItem(crossbow); owner.Backpack.DropItem(shield); owner.Backpack.DropItem(gateBow);
            Require(!nightwind.EquipItem(crossbow) && crossbow.Parent != nightwind, "Nightwind accepted a crossbow");
            Require(!nightwind.EquipItem(shield) && shield.Parent != nightwind, "Nightwind accepted a buckler");
            Require(nightwind.EquipItem(gateBow) && gateBow.Parent == nightwind, "Nightwind refused a bow");

            // Plain Merydwen accepts bows, crossbows and shields. Her hired crossbow and buckler occupy both weapon
            // layers; clear them, then equip each spare against an empty layer one at a time.
            archer.FindItemOnLayer(Layer.OneHanded)?.Delete();
            archer.FindItemOnLayer(Layer.TwoHanded)?.Delete();

            var spareBow = new Bow(); var spareCrossbow = new Crossbow(); var spareShield = new Buckler();
            gear.AddRange([spareBow, spareCrossbow, spareShield]);
            owner.Backpack.DropItem(spareBow); owner.Backpack.DropItem(spareCrossbow); owner.Backpack.DropItem(spareShield);
            Require(archer.AllowEquipFrom(owner) && archer.EquipItem(spareBow) && spareBow.Parent == archer, "Merydwen refused a spare bow");
            spareBow.Delete(); // Free her weapon layer for the next test.
            Require(archer.EquipItem(spareCrossbow) && spareCrossbow.Parent == archer, "Merydwen refused a spare crossbow");
            spareCrossbow.Delete();
            Require(archer.EquipItem(spareShield) && spareShield.Parent == archer, "Merydwen refused a buckler shield");
        }
        finally
        {
            foreach (var item in gear) { if (!item.Deleted) { item.Delete(); } }
            nightwind?.Delete();
            archer?.Delete();
            owner?.Delete();
        }
    }

    // The reported fault: a one-handed Amazon crossbow and a buckler must share the weapon layers the way player
    // DualEquip normalizes them. Companions have no DualEquip hook, so Merydwen.EquipItem places the pair.
    private static void CrossbowAndShield()
    {
        PlayerMobile owner = null; Merydwen archer = null; Nightwind nightwind = null;
        var gear = new List<Item>();
        try
        {
            owner = Owner("Merydwen pair fixture");
            archer = Merydwen.Hire(owner, out _);
            Require(archer != null, "Could not hire Merydwen for the crossbow-and-shield check");
            archer.AIObject.AITimer.Stop();
            ClearHands(archer);

            // A repeating crossbow is a one-handed basis: it takes Layer.OneHanded, leaving Layer.TwoHanded for a shield.
            var rxb = new RepeatingCrossbow();
            gear.Add(rxb);
            owner.Backpack.DropItem(rxb);
            Require(archer.AllowEquipFrom(owner) && archer.EquipItem(rxb) && rxb.Parent == archer, "Merydwen refused a repeating crossbow");

            var buckler = new Buckler();
            gear.Add(buckler);
            owner.Backpack.DropItem(buckler);
            Require(archer.EquipItem(buckler) && buckler.Parent == archer, "Merydwen refused a buckler while holding a repeating crossbow");
            Require(archer.FindItemOnLayer(Layer.OneHanded) == rxb,
                $"The repeating crossbow is not on the one-handed layer, found {archer.FindItemOnLayer(Layer.OneHanded)?.GetType().Name ?? "nothing"}");
            Require(ReferenceEquals(archer.Weapon, rxb), "The repeating crossbow did not become her weapon");
            Require(archer.FindItemOnLayer(Layer.TwoHanded) == buckler, "The buckler did not take the two-handed layer");

            // A crossbow left on Layer.TwoHanded by an older save steps aside for the shield.
            ClearHands(archer);
            var legacy = new RepeatingCrossbow { Layer = Layer.TwoHanded };
            gear.Add(legacy);
            archer.AddItem(legacy);
            Require(archer.FindItemOnLayer(Layer.TwoHanded) == legacy, "Could not stage a legacy two-handed repeating crossbow");
            var secondBuckler = new Buckler();
            gear.Add(secondBuckler);
            owner.Backpack.DropItem(secondBuckler);
            Require(archer.EquipItem(secondBuckler) && secondBuckler.Parent == archer,
                "Merydwen refused a buckler while a repeating crossbow occupied the two-handed layer");
            Require(archer.FindItemOnLayer(Layer.OneHanded) == legacy && archer.FindItemOnLayer(Layer.TwoHanded) == secondBuckler,
                "The legacy repeating crossbow did not move to the one-handed layer for the buckler");

            // A two-handed basis keeps both hands: a shield is still refused.
            ClearHands(archer);
            var heavy = new HeavyCrossbow();
            gear.Add(heavy);
            owner.Backpack.DropItem(heavy);
            Require(archer.EquipItem(heavy) && heavy.Parent == archer, "Merydwen refused a heavy crossbow");
            Require(archer.FindItemOnLayer(Layer.TwoHanded) == heavy, "The heavy crossbow did not take the two-handed layer");
            var refused = new Buckler();
            gear.Add(refused);
            owner.Backpack.DropItem(refused);
            Require(!archer.EquipItem(refused) && refused.Parent != archer, "Merydwen paired a buckler with a two-handed heavy crossbow");

            // Nightwind keeps her bow-only rule.
            nightwind = new Nightwind();
            typeof(Merydwen).GetMethod("PrepareRangedCompanion", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(nightwind, null);
            ClearHands(nightwind);
            var nightRxb = new RepeatingCrossbow(); var nightShield = new Buckler();
            gear.AddRange([nightRxb, nightShield]);
            owner.Backpack.DropItem(nightRxb); owner.Backpack.DropItem(nightShield);
            Require(!nightwind.EquipItem(nightRxb) && nightRxb.Parent != nightwind, "Nightwind accepted a repeating crossbow");
            Require(!nightwind.EquipItem(nightShield) && nightShield.Parent != nightwind, "Nightwind accepted a buckler");
        }
        finally
        {
            foreach (var item in gear) { if (!item.Deleted) { item.Delete(); } }
            nightwind?.Delete();
            archer?.Delete();
            owner?.Delete();
        }
    }

    private static void ClearHands(Mobile mobile)
    {
        mobile.FindItemOnLayer(Layer.OneHanded)?.Delete();
        mobile.FindItemOnLayer(Layer.TwoHanded)?.Delete();
    }

    private static void SkillParity()
    {
        var ability = CombatAbility.MagicArrow;
        var talentId = SkillMechanics.For(ability).TalentId;
        Require(talentId == "amazon.magicarrow", $"Unexpected magic-arrow talent id '{talentId}'");
        Require(NamedSkills.Binding(talentId) is { ClassCode: "ama" }, "The magic-arrow binding is not coded to the Amazon class");

        var definition = NamedGear.Catalog.Items.First(d => d.Name == "Doomslinger");
        Require(definition.Id == "unique/70" && definition.BaseCode == "rxb", $"Doomslinger's catalog entry changed: {definition.Id} {definition.BaseCode}");

        PlayerMobile owner = null; Merydwen archer = null; PlayerMobile amazon = null; Nightwind nightwind = null;
        var gear = new List<Item>();
        try
        {
            owner = Owner("Merydwen skill fixture");
            archer = Merydwen.Hire(owner, out _);
            Require(archer != null, "Could not hire Merydwen for the skill check");
            archer.AIObject.AITimer.Stop();

            // The ama-gated named repeating crossbow equips through the companion (PR#55 path). Her hired
            // crossbow and buckler occupy both weapon layers; clear them so the named weapon can take a slot.
            var held = archer.FindItemOnLayer(Layer.OneHanded);
            Require(held is Crossbow, "Hired Merydwen should hold her Amazon crossbow before the weapon swap");
            held.Delete();
            archer.FindItemOnLayer(Layer.TwoHanded)?.Delete();

            var doom = NamedGear.Create(definition.Id, 99, new Random(4242));
            gear.Add(doom);
            owner.Backpack.DropItem(doom);
            Require(archer.AllowEquipFrom(owner) && archer.EquipItem(doom) && doom.Parent == archer,
                "Merydwen could not equip the Amazon named repeating crossbow");
            var wielded = archer.Weapon as BaseWeapon;
            Require(wielded is RepeatingCrossbow,
                $"The equipped named weapon did not become her weapon (weapon={archer.Weapon?.GetType().Name ?? "none"}, oneHanded={archer.FindItemOnLayer(Layer.OneHanded)?.GetType().Name ?? "none"})");

            int rolled = NamedGear.IntrinsicProperties(wielded).Where(entry => entry.Property.Code == "ama").Sum(entry => entry.Roll.Value);
            Require(rolled == 1, $"Doomslinger's Amazon roll should be fixed at 1, computed {rolled}");

            int weaponRanks = CompanionBuild.WeaponSkillRanks(wielded, ((IClassCompanion)archer).CombatClass, talentId);
            Require(weaponRanks >= rolled, "The wielded Amazon weapon grants fewer magic-arrow ranks than its own roll");

            const int level = 10;
            var values = CompanionBuild.Values(archer, ability, level);
            Require(values.Rank == Math.Min(20, 1 + (level - 1) / 4) + weaponRanks,
                $"Companion magic-arrow rank {values.Rank} did not include the wielded weapon's ranks");

            // A player Amazon gains the same ranks from the same weapon: cross-path parity. Mirror the
            // InsuranceChecks.Player / NamedGearChecks.WearerFor fixture: account + maxed attributes, because a
            // level-99 profile keeps class base stats (Amazon STR 20 / DEX 25) and rxb needs STR 40 / DEX 50.
            amazon = new PlayerMobile { Body = 0x190, Player = true, Name = "Amazon parity fixture" };
            new Account("meredydwen-parity-" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"))[0] = amazon;
            ClassCreation.Profiles.Assign(amazon, DiabloClass.Amazon);
            ClassCreation.Profiles.AdvanceLevel(amazon, 99);
            amazon.AddItem(new Backpack());
            FixtureSpace.Place(amazon, new Point3D(5552, 1151, 0), Map.Trammel);
            amazon.RawStr = amazon.RawDex = amazon.RawInt = 1000;
            // The player rule applies a weapon's general class bonus only to a learned talent; Merydwen's
            // level-based baseline always satisfies that rule, so parity compares against a trained Amazon.
            Train(amazon, talentId);
            var playerDoom = NamedGear.Create(definition.Id, 99, new Random(4242));
            gear.Add(playerDoom);
            amazon.Backpack.DropItem(playerDoom);
            int before = NamedSkills.Rank(amazon, talentId);
            Require(amazon.EquipItem(playerDoom) && playerDoom.Parent == amazon, "An Amazon player could not equip the named repeating crossbow");
            int after = NamedSkills.Rank(amazon, talentId);
            Require(after - before == CompanionBuild.WeaponSkillRanks(playerDoom, DiabloClass.Amazon, talentId),
                $"The player's equipment delta {after - before} did not match the companion weapon computation");

            // Nightwind keeps her baseline: no wielded-weapon ranks.
            nightwind = new Nightwind();
            typeof(Merydwen).GetMethod("PrepareRangedCompanion", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(nightwind, null);
            Require(nightwind.Recruited, "Could not prepare Nightwind for the skill check");
            Require(CompanionBuild.Values(nightwind, ability, level).Rank == CompanionBuild.Values(ability, level).Rank,
                "Nightwind should not gain wielded-weapon skill ranks");
        }
        finally
        {
            foreach (var item in gear) { if (!item.Deleted) { item.Delete(); } }
            nightwind?.Delete();
            amazon?.Delete();
            archer?.Delete();
            owner?.Delete();
        }
    }
}