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
/// Two class-hook null-guard regressions plus the itemization reload backfill:
///  (1) An unarmed Necromancer carrying a class wand used to crash the reload on the
///      Necromancer army-limit timer: NamedSkills.Rank -> ClassGear.Active(player, null) -> NRE.
///  (2) Constructing a Warlock with class gear used to NRE in WarlockLevitation.TryRequirements
///      (ClassGear.CombatBase can return null). Must build cleanly.
/// On reload the grant-less class wand must still be backfilled by PostDeserialize (World.FindItem).
/// </summary>
public static class ItemizationBackfillChecks
{
    private static readonly Server.Logging.ILogger Log = Server.Logging.LogFactory.GetLogger(typeof(ItemizationBackfillChecks));
    private sealed record Saved(uint Owner, uint Wand, int Rarity, int Generation);
    private static string Manifest => Path.Join(Core.BaseDirectory, "itemization-backfill-fixtures.json");
    private static void Require(bool ok, string why) { if (!ok) { throw new InvalidOperationException(why); } }

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("itemization-backfill-check", "Seed an unarmed Necromancer + class wand, save for reload",
            _ => Core.LoopContext.Post(() => { try { Scene(); Log.Information("{Tag}: passed", "itemization-backfill-check"); } catch (Exception e) { Log.Error(e, "{Tag}: failed", "itemization-backfill-check"); } }));
        ConsoleInputHandler.RegisterCommand("itemization-backfill-reload-check", "Assert the reload backfills skills and survives the army timer",
            _ => Core.LoopContext.Post(() => { try { Reload(); Log.Information("{Tag}: passed", "itemization-backfill-reload-check"); } catch (Exception e) { Log.Error(e, "{Tag}: failed", "itemization-backfill-reload-check"); } }));
    }

    private static PlayerMobile Player(DiabloClass type)
    {
        var p = new PlayerMobile { Body = 0x191, Female = true, Player = true, Name = "ItemizationBackfillFixture" }; p.AddItem(new Backpack());
        ClassCreation.Profiles.Assign(p, type); ClassCreation.Profiles.AdvanceLevel(p, 99);
        foreach (var stat in new[] { CharacterStat.Strength, CharacterStat.Dexterity, CharacterStat.Energy })
        { while ((stat == CharacterStat.Strength ? p.RawStr : stat == CharacterStat.Dexterity ? p.RawDex : p.RawInt) < 100) { Require(ClassCreation.Profiles.TrySpendStat(p, stat), "Ordinary stat allocation"); } }
        FixtureSpace.Corridor(p, 6900, 34, 2450); ClassGear.Refresh(p); p.Hits = p.HitsMax; p.Mana = p.ManaMax; return p;
    }

    private static void Scene()
    {
        // (fix 2) A Warlock wielding class gear must construct without the CombatBase null NRE.
        var w = Player(DiabloClass.Warlock);
        var warlockWand = new InfernalWand(); w.AddToBackpack(warlockWand);
        ClassGear.Profiles.Convert(warlockWand, ClassItemGrants.Level, GearRarity.Rare);
        ClassGear.Refresh(w);
        w.Delete(); // only needed to prove construction; keep the save player-free of the warlock

        // (fix 1 + backfill) Unarmed Necromancer carrying a grant-less class wand.
        var p = Player(DiabloClass.Necromancer);
        var wand = new NecroticWand(); p.AddToBackpack(wand);   // in backpack, no weapon equipped => Equipped==null
        Require(ClassItemGrants.ClassOf(wand) != null, "NecroticWand not recognized as a class item");
        var rolled = ClassGear.Profiles.Convert(wand, ClassItemGrants.Level, GearRarity.Rare);
        // Seed a grant-less state via a direct _items write (bypasses the validating Store),
        // exactly like a pre-itemization (version < 10) save that Deserialize reconstructs.
        var field = typeof(GearProfiles).GetField("_items", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var items = (System.Collections.Generic.Dictionary<Serial, GearState>)field!.GetValue(ClassGear.Profiles)!;
        items[wand.Serial] = rolled with { ClassSkills = Array.Empty<ClassSkillRoll>() };
        Require(ClassGear.State(wand).ClassSkills.Length == 0, "Seeded class item still carried a grant");
        var stag = new DeerMask();
        p.AddToBackpack(stag);
        items[stag.Serial] = ClassGear.Profiles.Ensure(stag) with
        {
            ClassSkills = [new("druid.oaksage", 1), new("tree:2", 1), new("class", 1)]
        };
        var rarity = (int)rolled.Roll.Rarity;
        File.WriteAllText(Manifest, JsonSerializer.Serialize(new Saved(p.Serial.Value, wand.Serial.Value, rarity, 0)));
        Log.Information("Class-hook guard: Warlock constructed; unarmed Necromancer {Owner} seeded {Wand} rarity {Rarity}", p.Serial.Value, wand.Serial.Value, rarity);
    }

    private static void Reload()
    {
        var s = JsonSerializer.Deserialize<Saved>(File.ReadAllText(Manifest)); Require(s.Generation < 2, "Too many backfill reloads");
        var p = (PlayerMobile)World.FindMobile((Serial)s.Owner);
        var wand = World.FindItem((Serial)s.Wand);
        Require(p != null, "Unarmed Necromancer did not survive reload (army-limit timer crashed?)");
        Require(wand != null, "Seeded class wand did not survive reload");
        var stag = p.Backpack.Items.OfType<DeerMask>().Single();
        var bonus = ClassGear.State(stag).ClassSkills.Single();
        Require(ClassItemGrants.ClassOf(stag) == DiabloClass.Barbarian, "Stag migration");
        var path = Manifest + ".stag";
        if (s.Generation == 0) { File.WriteAllText(path, bonus.ToString()); }
        else { Require(File.ReadAllText(path) == bonus.ToString(), "Stag rerolled on reload"); }
        var st = ClassGear.State(wand);
        Require(st.ClassSkills.Length > 0, "Backfill did NOT roll class skills on load");
        int cap = s.Rarity switch { 0 => 3, 1 => 3, 2 => 2, 4 => 5, _ => 5 };
        Require(st.ClassSkills.All(r => r.Rank >= 1 && r.Rank <= cap), $"Backfilled rank outside rarity {s.Rarity} cap {cap}");
        Require(st.ClassSkills.Length is >= 1 and <= 5, "Backfilled skill count outside 1..5");
        Require(st.ClassSkills.Select(r => r.TalentId).Distinct().Count() == st.ClassSkills.Length, "Duplicate talents in backfill");
        Log.Information("Class-hook guard: reload survived army timer and backfilled {Count} skills (ranks {Ranks}) within rarity {Rarity} cap {Cap}; World.FindItem path OK",
            st.ClassSkills.Length, string.Join(",", st.ClassSkills.Select(r => r.Rank)), s.Rarity, cap);
        File.WriteAllText(Manifest, JsonSerializer.Serialize(s with { Generation = s.Generation + 1 }));
    }
}
