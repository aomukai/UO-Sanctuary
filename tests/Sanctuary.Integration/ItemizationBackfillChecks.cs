// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary.Integration;

/// <summary>
/// Proves a pre-itemization save upgrades on boot: a class item saved with NO class-skill grant
/// gets one rolled by GearProfiles.PostDeserialize (the World.FindItem branch) when the world
/// reloads. The item is seeded grant-less without a validating Store and left on the ground with
/// no owning player, so only the pure item-backfill path is exercised (no class timers/hooks).
/// </summary>
public static class ItemizationBackfillChecks
{
    private static readonly Server.Logging.ILogger Log = Server.Logging.LogFactory.GetLogger(typeof(ItemizationBackfillChecks));
    private sealed record Saved(uint Wand, int Rarity, int Generation);
    private static string Manifest => Path.Join(Core.BaseDirectory, "itemization-backfill-fixtures.json");
    private static void Require(bool ok, string why) { if (!ok) { throw new InvalidOperationException(why); } }

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("itemization-backfill-check", "Seed a class item with no grant, save for reload",
            _ => Core.LoopContext.Post(() => { try { Scene(); Log.Information("{Tag}: passed", "itemization-backfill-check"); } catch (Exception e) { Log.Error(e, "{Tag}: failed", "itemization-backfill-check"); } }));
        ConsoleInputHandler.RegisterCommand("itemization-backfill-reload-check", "Assert the reload granted skills via backfill",
            _ => Core.LoopContext.Post(() => { try { Reload(); Log.Information("{Tag}: passed", "itemization-backfill-reload-check"); } catch (Exception e) { Log.Error(e, "{Tag}: failed", "itemization-backfill-reload-check"); } }));
    }

    // A throwaway player only to mint a valid, saved map location for the ground item.
    private static PlayerMobile Locator()
    {
        var p = new PlayerMobile { Body = 0x191, Female = true, Player = true, Name = "ItemizationBackfillLocator" }; p.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(p, DiabloClass.Necromancer); ClassCreation.Profiles.AdvanceLevel(p, 99);
        FixtureSpace.Corridor(p, 6900, 34, 2450); return p;
    }

    private static void Scene()
    {
        var p = Locator();
        var wand = new NecroticWand();
        wand.MoveToWorld(p.Location, p.Map);
        Require(ClassItemGrants.ClassOf(wand) != null, "NecroticWand not recognized as a class item");
        var rolled = ClassGear.Profiles.Convert(wand, ClassItemGrants.Level, GearRarity.Rare);
        // Seed a grant-less state through a direct _items write (bypasses the validating Store),
        // exactly like a pre-itemization (version < 10) save that Deserialize reconstructs.
        var field = typeof(GearProfiles).GetField("_items", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var items = (System.Collections.Generic.Dictionary<Serial, GearState>)field!.GetValue(ClassGear.Profiles)!;
        items[wand.Serial] = rolled with { ClassSkills = Array.Empty<ClassSkillRoll>() };
        Require(ClassGear.State(wand).ClassSkills.Length == 0, "Seeded class item still carried a grant");
        var rarity = (int)rolled.Roll.Rarity;
        p.Delete(); // no owning player in the save => no class timers fire on reload
        File.WriteAllText(Manifest, JsonSerializer.Serialize(new Saved(wand.Serial.Value, rarity, 0)));
        Log.Information("Itemization backfill: seeded {Type} {Wand} rarity {Rarity} with no grant; saving for reload", wand.GetType().Name, wand.Serial.Value, rarity);
    }

    private static void Reload()
    {
        var s = JsonSerializer.Deserialize<Saved>(File.ReadAllText(Manifest)); Require(s.Generation < 2, "Too many backfill reloads");
        var wand = World.FindItem((Serial)s.Wand);
        Require(wand != null, "Seeded class item did not survive reload");
        Require(ClassItemGrants.ClassOf(wand) != null, "Class item lost its class after reload");
        var st = ClassGear.State(wand);
        Require(st.ClassSkills.Length > 0, "Backfill did NOT roll class skills on load");
        int cap = s.Rarity switch { 0 => 3, 1 => 3, 2 => 2, 4 => 5, _ => 5 };
        Require(st.ClassSkills.All(r => r.Rank >= 1 && r.Rank <= cap), $"Backfilled rank outside rarity {s.Rarity} cap {cap}");
        Require(st.ClassSkills.Length is >= 1 and <= 5, "Backfilled skill count outside 1..5");
        Require(st.ClassSkills.Select(r => r.TalentId).Distinct().Count() == st.ClassSkills.Length, "Duplicate talents in backfill");
        Log.Information("Itemization backfill: reload granted {Count} class skills (ranks {Ranks}) within rarity {Rarity} cap {Cap}; World.FindItem path OK",
            st.ClassSkills.Length, string.Join(",", st.ClassSkills.Select(r => r.Rank)), s.Rarity, cap);
        File.WriteAllText(Manifest, JsonSerializer.Serialize(s with { Generation = s.Generation + 1 }));
    }
}
