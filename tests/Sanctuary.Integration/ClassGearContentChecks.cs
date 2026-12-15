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
/// Class-tome wearable-art/tint repair and class-wand caster-only itemization.
///  (1) A class tome saved with a decorative (layer-0, non-wearable) art must be repaired to its
///      layer-1 wearable art and class tint when it is deserialized, without touching its serial.
///  (2) The three class wands must never roll melee-only affixes and must still be able to roll
///      generic caster effects (faster cast / mana / mana after kill).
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

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("class-gear-content-check", "Class tome art/tint repair on load + class wand caster-only affixes",
            _ => Core.LoopContext.Post(() => { try { Scene(); Log.Information("{Tag}: passed", "class-gear-content-check"); } catch (Exception e) { Log.Error(e, "{Tag}: failed", "class-gear-content-check"); } }));
    }

    private static void Scene()
    {
        TomeRepair();
        TomeShields();
        WandAffixes();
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
