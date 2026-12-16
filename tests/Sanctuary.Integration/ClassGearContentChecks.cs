// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

/// <summary>
/// Class-tome wearable-art/tint repair, shield stats, Warlock two-hander pairing, class-wand
/// caster-only itemization and Druid mask fixed grants.
///  (1) A class tome saved with a decorative (layer-0, non-wearable) art must be repaired to its
///      layer-1 wearable art and class tint when it is deserialized, without touching its serial.
///  (2) The three class wands must never roll melee-only affixes and must still be able to roll
///      generic caster effects (faster cast / mana / mana after kill).
///  (3) A Warlock's two-handed weapon pairs with the Warlock class tome (InfernalLedger) in either
///      equip order; ordinary shields, another class's tome and non-Warlock wearers stay refused.
///  (4) Druid masks carry fixed class grants (BearMask: Werebear + Shape Shifting; DeerMask: Oak
///      Sage + Summoning); worn ranks reach the skill sheet, non-Druid wearers are refused and a
///      save predating class-skill itemization re-grants on load.
/// The tome repair is exercised through the real Item.Serialize/Deserialize (i.e. load) path.
/// </summary>
public static class ClassGearContentChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(ClassGearContentChecks));
    private static void Require(bool ok, string why) { if (!ok) { throw new InvalidOperationException(why); } }

    // Independent copies of the production policy so the assertion does not tautologically read it.
    private static readonly string[] LegacyArt = { "FF1", "FF2" };
    private static readonly string[] MeleeOnly =
    {
        "att", "att%", "ignore-ac", "knock", "howl", "lifesteal", "manasteal",
        "dmg-pois", "dmg%", "fire-min", "fire-max", "ltng-min", "ltng-max",
        "cold-min", "cold-max", "cold-len",
    };
    private static readonly string[] Caster = { "cast1", "cast2", "cast3", "mana", "mana/lvl", "mana-kill", "regen-mana", "enr", "regen" };
    // Independent expectations for the Druid masks' fixed grants; not read back from data.
    private static readonly ClassSkillRoll[] BearMaskGrants = [new("druid.werebear", 1), new("tree:1", 1), new("class", 1)];
    private static readonly ClassSkillRoll[] DeerMaskGrants = [new("druid.oaksage", 1), new("tree:2", 1), new("class", 1)];

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("class-gear-content-check", "Class tome art/tint repair, Warlock two-hander pairing, class wand affixes + Druid mask grants",
            _ => Core.LoopContext.Post(() => { try { Scene(); Log.Information("{Tag}: passed", "class-gear-content-check"); } catch (Exception e) { Log.Error(e, "{Tag}: failed", "class-gear-content-check"); } }));
    }

    private static void Scene()
    {
        TomeRepair();
        TomeShields();
        TomePairing();
        StaffPairing();
        WandAffixes();
        Masks();
    }

    private static void TomeRepair()
    {
        Repair(new InfernalLedger(), 0xFF1, 0x2253, 0x0026, "InfernalLedger");
        Repair(new ElementalTome(), 0xFF2, 0x2D50, 0x0059, "ElementalTome");
        Repair(new NecroticGrimoire(), 0xFF1, 0xEFA, 0x0455, "NecroticGrimoire");
    }

    private static void Repair(Item tome, int legacyArt, int wearableArt, int hue, string name)
    {
        // A freshly built tome already carries the wearable art and its class tint.
        Require(tome.ItemID == wearableArt, $"{name} fresh art is not wearable 0x{wearableArt:X}");
        Require(tome.Hue == hue, $"{name} fresh hue is not 0x{hue:X}");
        var serial = tome.Serial;
        // Simulate a pre-fix save: decorative (non-wearable) art and no tint, then load it back.
        tome.ItemID = legacyArt;
        tome.Hue = 0;
        RoundTrip(tome);
        Require(tome.ItemID == wearableArt, $"{name} decorative art 0x{legacyArt:X} not repaired on load: 0x{tome.ItemID:X}");
        Require(tome.Hue == hue, $"{name} class tint not applied on load: 0x{tome.Hue:X}");
        Require(tome.Serial == serial, $"{name} serial changed across load");
        Log.Information("Tome {Name}: art 0x{Legacy:X} -> 0x{Art:X}, hue 0x{Hue:X}", name, legacyArt, wearableArt, hue);
        tome.Delete();
    }

    // The tomes are shields first: 4-6 defense and the Small Shield's base block of 5, on top of
    // the class block. A level-99 / dexterity-100 character therefore blocks (5 + class block) *
    // 85 / 198: Warlock 12%, Sorceress and Necromancer 10%. The Scribes skill grant must survive.
    private static void TomeShields()
    {
        var tomes = new (string Code, string Name, DiabloClass Class, int Block, Func<Item> Make)[]
        {
            ("iledg", "InfernalLedger", DiabloClass.Warlock, 12, () => new InfernalLedger()),
            ("etom", "ElementalTome", DiabloClass.Sorceress, 10, () => new ElementalTome()),
            ("ntgr", "NecroticGrimoire", DiabloClass.Necromancer, 10, () => new NecroticGrimoire()),
        };
        foreach (var (code, name, characterClass, block, make) in tomes)
        {
            var basis = EquipmentBalance.Base(code);
            Require(basis.Type == "shie", $"{code} is not a shield base");
            Require(basis is { MinDefense: 4, MaxDefense: 6 }, $"{code} defense is {basis.MinDefense}-{basis.MaxDefense}, not 4-6");
            Require(basis.Block == 5, $"{code} base block is {basis.Block}, not 5");
            var tome = make();
            Require(ClassGear.Base(tome)?.Block == 5, $"{name} item does not read the shield base block");
            Require(ClassGear.Slot(tome) == GearSlot.Shield, $"{name} is not in the shield gear slot");
            Require(ClassItemGrants.ClassOf(tome) == characterClass, $"{name} lost its inherent {characterClass} skill grant");
            BlockChance(name, characterClass, block, tome);
            tome.Delete();
        }
    }

    private static void BlockChance(string name, DiabloClass characterClass, int expected, Item tome)
    {
        var player = new PlayerMobile { Body = 0x190, Name = name + "BlockFixture", Player = true };
        player.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(player, characterClass);
        ClassCreation.Profiles.AdvanceLevel(player, 99);
        while (player.RawStr < 100)
        {
            Require(ClassCreation.Profiles.TrySpendStat(player, CharacterStat.Strength), $"{name} cannot spend strength");
        }
        while (player.RawDex < 100)
        {
            Require(ClassCreation.Profiles.TrySpendStat(player, CharacterStat.Dexterity), $"{name} cannot spend dexterity");
        }
        Require(player.EquipItem(tome), $"{name} did not equip on the shield layer");
        int chance = ClassGear.BlockChance(player);
        Require(chance == expected, $"{name} block chance is {chance}% at level 99/dex {player.Dex}, expected {expected}%");
        player.Backpack.AddItem(tome);
        Require(ClassGear.BlockChance(player) == 0, $"{name} still blocks with the tome off the shield slot");
        player.Delete();
    }

    // The Warlock class tome is the off-hand companion for an innate two-handed weapon, in either
    // equip order. Ordinary shields, another class's tome and a non-Warlock wearer stay refused,
    // and the paired weapon keeps its two-handed damage endpoints and shield-slot tome stats.
    private static void TomePairing()
    {
        var warlock = Fighter(DiabloClass.Warlock, "TomePairWarlock");
        try
        {
            var weapon = HalberdFor(warlock, "Warlock pair");
            var tome = LedgerFor(warlock, "Warlock pair");
            Require(warlock.EquipItem(weapon) && weapon.Layer == Layer.TwoHanded, "Warlock two-hander did not equip alone");
            Require(warlock.EquipItem(tome) && tome.Layer == Layer.TwoHanded && weapon.Layer == Layer.OneHanded,
                "InfernalLedger did not pair as the Warlock off-hand companion");
            AssertPair(warlock, weapon, tome);
            warlock.AddToBackpack(tome);
            Require(weapon.Layer == Layer.TwoHanded && WeaponHands.TwoHanded(weapon),
                "Removing the paired ledger did not restore the two-handed footprint");
            warlock.AddToBackpack(weapon);
            Require(warlock.EquipItem(tome) && tome.Layer == Layer.TwoHanded, "Ledger did not equip first");
            Require(warlock.EquipItem(weapon) && weapon.Layer == Layer.OneHanded && tome.Layer == Layer.TwoHanded,
                "Reversed Warlock tome pairing order failed");
            AssertPair(warlock, weapon, tome);
            warlock.AddToBackpack(tome);
            var grimoire = WarlockGrimoire.CreatePrepared(new("wa1", 99, GrimoirePrepared.Base("wa1").MaximumDefense, "of Shadows", []));
            Require(warlock.AddToBackpack(grimoire) && warlock.EquipItem(grimoire)
                && grimoire.Layer == Layer.TwoHanded && weapon.Layer == Layer.OneHanded,
                "Prepared WarlockGrimoire pairing regressed");
            Require(GrimoireEquipment.Ready(grimoire) && WarlockHands.CanPair(warlock, weapon, grimoire)
                && ClassGear.Active(warlock, grimoire)
                && ClassGear.Damage(weapon) == (ClassGear.Base(weapon).TwoHandMin, ClassGear.Base(weapon).TwoHandMax),
                "Prepared WarlockGrimoire lost its companion stats or two-handed damage");
        }
        finally
        {
            warlock.Delete();
        }

        var wand = new InfernalWand();
        try
        {
            Require(!GrimoireEquipment.Ready(wand), "Warlock class wand counted as an off-hand book");
        }
        finally
        {
            wand.Delete();
        }
        Refuse(DiabloClass.Warlock, new HeaterShield(), "Warlock two-hander with an ordinary shield");
        Refuse(DiabloClass.Warlock, new ElementalTome(), "Warlock two-hander with another class's tome");
        Refuse(DiabloClass.Sorceress, new InfernalLedger(), "Non-Warlock two-hander with the Warlock tome");
    }

    // Staves use the `staf` base (twoHanded true, oneOrTwoHanded false), which is the class of
    // weapon Andi reports failing in game. Prove both equip orders with a real GnarledStaff.
    private static void StaffPairing()
    {
        var warlock = Fighter(DiabloClass.Warlock, "StaffPairWarlock");
        try
        {
            var staff = new GnarledStaff();
            var tome = LedgerFor(warlock, "Warlock staff pair");
            Require(warlock.AddToBackpack(staff), "Warlock staff did not reach the backpack");
            Require(warlock.EquipItem(staff) && staff.Layer == Layer.TwoHanded,
                "Warlock staff did not equip alone as a two-hander");
            Require(warlock.EquipItem(tome) && tome.Layer == Layer.TwoHanded && staff.Layer == Layer.OneHanded,
                "InfernalLedger did not pair with a staff after the staff");
            AssertPair(warlock, staff, tome);
            warlock.AddToBackpack(tome);
            Require(staff.Layer == Layer.TwoHanded && WeaponHands.TwoHanded(staff),
                "Removing the ledger did not restore the staff's two-handed footprint");
            warlock.AddToBackpack(staff);
            Require(warlock.EquipItem(tome) && tome.Layer == Layer.TwoHanded, "Ledger did not equip first with a staff");
            Require(warlock.EquipItem(staff) && staff.Layer == Layer.OneHanded && tome.Layer == Layer.TwoHanded,
                "Reversed staff/tome pairing order failed");
            AssertPair(warlock, staff, tome);
        }
        finally
        {
            warlock.Delete();
        }
    }

    private static void AssertPair(PlayerMobile player, Item weapon, Item tome)
    {
        Require(WarlockHands.CanPair(player, weapon, tome) && WarlockHands.CanPair(player, tome, weapon),
            "InfernalLedger is not recognised as the Warlock off-hand companion");
        Require(ClassGear.Active(player, weapon) && ClassGear.Active(player, tome) && ClassGear.Slot(tome) == GearSlot.Shield,
            "Paired Warlock gear is inactive or left the shield slot");
        Require(WeaponHands.Pair(player) == null && WeaponHands.TwoHanded(weapon),
            "Warlock tome pairing leaked into the native dual-wield or one-handed damage path");
        var basis = ClassGear.Base(weapon);
        Require(ClassGear.Damage(weapon) == (basis.TwoHandMin, basis.TwoHandMax),
            "Paired Warlock two-hander used its one-handed damage endpoints");
        Require(ClassGear.Base(tome) is { MinDefense: 4, MaxDefense: 6, Block: 5 } && ClassGear.Defense(tome) is >= 4 and <= 6,
            "InfernalLedger lost its class-tome 4-6 defense / 5 block base");
        int block = Math.Clamp((5 + 25) * (player.Dex - 15) / (2 * 99), 0, 75);
        Require(ClassGear.BlockChance(player) == block, "Paired InfernalLedger block chance changed");
    }

    private static void Refuse(DiabloClass characterClass, Item offhand, string label)
    {
        var player = Fighter(characterClass, "TomePairRefuse");
        try
        {
            var weapon = HalberdFor(player, label);
            Require(player.AddToBackpack(offhand), label + ": off-hand did not reach the backpack");
            Require(player.EquipItem(weapon) && weapon.Layer == Layer.TwoHanded, label + ": two-hander did not equip");
            Require(!player.EquipItem(offhand) && offhand.Parent == player.Backpack && weapon.Layer == Layer.TwoHanded,
                label + ": off-hand was accepted beside the two-hander");
            player.AddToBackpack(weapon);
            Require(player.EquipItem(offhand) && offhand.Layer == Layer.TwoHanded, label + ": off-hand did not equip alone");
            Require(!player.EquipItem(weapon) && weapon.Parent == player.Backpack && offhand.Layer == Layer.TwoHanded,
                label + ": two-hander was accepted beside the off-hand");
        }
        finally
        {
            player.Delete();
        }
    }

    private static PlayerMobile Fighter(DiabloClass characterClass, string name)
    {
        var player = new PlayerMobile { Body = 0x190, Name = name, Player = true };
        player.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(player, characterClass);
        ClassCreation.Profiles.AdvanceLevel(player, 99);
        while (player.RawStr < 100)
        {
            Require(ClassCreation.Profiles.TrySpendStat(player, CharacterStat.Strength), name + " cannot spend strength");
        }
        while (player.RawDex < 100)
        {
            Require(ClassCreation.Profiles.TrySpendStat(player, CharacterStat.Dexterity), name + " cannot spend dexterity");
        }
        FixtureSpace.Place(player, new Point3D(6100, 1700, 0), Map.Trammel);
        player.Hits = player.HitsMax;
        ClassGear.Refresh(player);
        return player;
    }

    private static BaseWeapon HalberdFor(PlayerMobile player, string label)
    {
        var weapon = new Halberd();
        Require(player.AddToBackpack(weapon), label + ": two-hander did not reach the backpack");
        return weapon;
    }

    private static InfernalLedger LedgerFor(PlayerMobile player, string label)
    {
        var tome = new InfernalLedger();
        Require(player.AddToBackpack(tome), label + ": ledger did not reach the backpack");
        return tome;
    }

    // Druid masks are fixed-grant class items. BearMask carries Werebear rank 1 with its Shape
    // Shifting tree and all-Druid-skills bonus at rank 1; DeerMask the same for Oak Sage and
    // Summoning. Worn ranks must reach the skill sheet, a non-Druid wearer is refused, and a save
    // predating class-skill itemization re-grants its fixed rows deterministically on load. The
    // fighter trains no skills; cross-talent probes pass an explicit learned baseline because the
    // general +skills gate lifts only already learned or granted ranks.
    private static void Masks()
    {
        var bear = Fighter(DiabloClass.Druid, "MaskBearDruid");
        try
        {
            int werebearBefore = NamedSkills.Rank(bear, "druid.werebear");
            int oaksageBefore = NamedSkills.Rank(bear, "druid.oaksage", 1);
            var mask = new BearMask();
            Require(ClassItemGrants.ClassOf(mask) == DiabloClass.Druid, "BearMask is not keyed to the Druid class");
            ClassGear.Profiles.Ensure(mask);
            Require(bear.AddToBackpack(mask), "BearMask did not reach the backpack");
            Require(bear.EquipItem(mask), "BearMask did not equip on the head layer");
            Require(ClassGear.State(mask) is { Identified: true } state && state.ClassSkills.SequenceEqual(BearMaskGrants),
                "Equipped BearMask lost its fixed class grants");
            Require(ClassItemGrants.GeneralRank(mask, DiabloClass.Druid, "druid.werebear") == 2
                && ClassItemGrants.GeneralRank(mask, DiabloClass.Druid, "druid.oaksage") == 1,
                "BearMask does not sum tree plus class for Werebear and stops at its own tree");
            Require(NamedSkills.Rank(bear, "druid.werebear") - werebearBefore == 3,
                "Worn BearMask did not add its talent, tree and class ranks to the skill sheet");
            Require(NamedSkills.Rank(bear, "druid.oaksage", 1) - oaksageBefore == 1,
                "Worn BearMask leaked past its own tree into Oak Sage");
        }
        finally
        {
            bear.Delete();
        }

        var deer = Fighter(DiabloClass.Druid, "MaskDeerDruid");
        try
        {
            int werebearBefore = NamedSkills.Rank(deer, "druid.werebear", 1);
            int oaksageBefore = NamedSkills.Rank(deer, "druid.oaksage");
            var mask = new DeerMask();
            Require(ClassItemGrants.ClassOf(mask) == DiabloClass.Druid, "DeerMask is not keyed to the Druid class");
            ClassGear.Profiles.Ensure(mask);
            Require(deer.AddToBackpack(mask), "DeerMask did not reach the backpack");
            Require(deer.EquipItem(mask), "DeerMask did not equip on the head layer");
            Require(ClassGear.State(mask) is { Identified: true } state && state.ClassSkills.SequenceEqual(DeerMaskGrants),
                "Equipped DeerMask lost its fixed class grants");
            Require(ClassItemGrants.GeneralRank(mask, DiabloClass.Druid, "druid.oaksage") == 2
                && ClassItemGrants.GeneralRank(mask, DiabloClass.Druid, "druid.werebear") == 1,
                "DeerMask does not sum tree plus class for Oak Sage and stops at its own tree");
            Require(NamedSkills.Rank(deer, "druid.oaksage") - oaksageBefore == 3,
                "Worn DeerMask did not add its talent, tree and class ranks to the skill sheet");
            Require(NamedSkills.Rank(deer, "druid.werebear", 1) - werebearBefore == 1,
                "Worn DeerMask leaked past its own tree into Werebear");
        }
        finally
        {
            deer.Delete();
        }

        var sorceress = Fighter(DiabloClass.Sorceress, "MaskRefuseSorceress");
        try
        {
            var mask = new DeerMask();
            Require(sorceress.AddToBackpack(mask), "refusal fixture: DeerMask did not reach the backpack");
            Require(!sorceress.EquipItem(mask) && mask.Parent == sorceress.Backpack,
                "a non-Druid wearer equipped the Druid mask");
        }
        finally
        {
            sorceress.Delete();
        }

        // A world saved before class-skill itemization carries no grant on class equipment; the
        // load path (GearProfiles.PostDeserialize) repairs it through ClassItemGrants.Grant, which
        // re-grants a fixed row deterministically. The repaired state must pass store validation.
        var legacy = new BearMask();
        try
        {
            var current = ClassGear.Profiles.Ensure(legacy);
            var healed = ClassItemGrants.Grant(legacy, current with { ClassSkills = [] }, Random.Shared);
            Require(healed.ClassSkills.SequenceEqual(BearMaskGrants),
                "a pre-itemization BearMask save did not re-grant its fixed rows on load");
            ClassGear.Profiles.Store(legacy, healed);
            Require(ClassGear.State(legacy) is { } repaired && repaired.ClassSkills.SequenceEqual(BearMaskGrants),
                "the healed BearMask state did not survive store validation");
        }
        finally
        {
            legacy.Delete();
        }
    }

    private static void RoundTrip(Item item)
    {
        var writer = new BufferWriter(new byte[64 * 1024], true);
        item.Serialize(writer);
        item.Deserialize(new BufferReader(writer.Buffer[..(int)writer.Position]));
    }

    private static void WandAffixes()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (code, make) in new (string, Func<Item>)[]
                 {
                     ("iwnd", () => new InfernalWand()), ("ietm", () => new ElementalWand()), ("ngmd", () => new NecroticWand()),
                 })
        {
            for (int seed = 0; seed < 150; seed++)
            {
                foreach (var rarity in new[] { GearRarity.Magic, GearRarity.Rare })
                {
                    var wand = make();
                    var state = ClassGear.Profiles.Convert(wand, 99, rarity, new Random(seed));
                    Require(state.Roll.Affixes.Length > 0, $"{code} {rarity} rolled no affixes");
                    foreach (var modifier in state.Roll.Affixes.SelectMany(a => a.Definition.Modifiers))
                    {
                        Require(Array.IndexOf(MeleeOnly, modifier.Code) < 0, $"{code} {rarity} rolled melee-only affix {modifier.Code}");
                        seen.Add(modifier.Code);
                    }
                    wand.Delete();
                }
            }
        }
        var casterSeen = Caster.Where(seen.Contains).ToArray();
        Require(casterSeen.Length > 0, "class wands never rolled a generic caster effect: " + string.Join(",", seen.OrderBy(c => c)));
        Log.Information("Class wands rolled {Count} distinct codes, caster effects {Caster}", seen.Count, string.Join(",", casterSeen));
    }
}
