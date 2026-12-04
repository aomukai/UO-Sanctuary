// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Text;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class WearableSlotChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(WearableSlotChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "wearable-slot-check.txt");
    public static void Configure()
    {
        Register("wearable-slot-check", Check);
        Register("wearable-slot-reload-check", Reload);
    }
    private static void Register(string name, Action check) => ConsoleInputHandler.RegisterCommand(name, name,
        _ => Core.LoopContext.Post(() =>
        {
            try { check(); Log.Information("{Check}: passed", name); }
            catch (Exception ex) { Log.Error(ex, "{Check}: failed", name); }
        }));
    private static void Require(bool ok, string reason) => CraftingChecks.Require(ok, reason);
    private static void Set(Item item, string id)
    {
        var before = ClassGear.Profiles.Convert(item, 99);
        var basis = ClassGear.Base(item);
        var source = AffixBalance.Find(id);
        var roll = AffixBalance.Roll(basis, 99, GearRarity.Magic, new Random(12), ClassGear.Implemented, source);
        ClassGear.Profiles.Store(item, before with { Roll = roll });
    }
    private static void RequireTooltip(Item item, string expected)
    {
        Require(item.PropertyList.Buffer.AsSpan().IndexOf(Encoding.Unicode.GetBytes(expected)) >= 0,
            $"Missing tooltip on {item}: {expected}");
    }
    private static void Check()
    {
        var p = EquipmentCraftingChecks.Player("Wearable tester", EquipmentCraftingChecks.Row(nameof(LeatherArms)));
        var random = new Random(7611);
        foreach (Item item in new Item[] { new LeatherArms(), new PlateLegs(), new ShortPants(), new StuddedGorget(), new SilverEarrings() })
        {
            var basis = ClassGear.Base(item);
            var donor = EquipmentBalance.Base(basis.Code);
            Require(!GearDetails.Socketable(item) && basis.MaxDefense == (item is StuddedGorget ? 3 * donor.MaxDefense / 4 : donor.MaxDefense),
                "Defence or socket limit for " + item);
            var generated = Enumerable.Range(0, 120).Select(_ => GearDrops.GenerateMagic(GearDrops.Base(basis.Code), 99, random)).ToArray();
            Require(generated.Any(drop => ClassGear.Slot(drop) == ClassGear.Slot(item) && ClassGear.State(drop).Roll.Rarity == GearRarity.Magic),
                "Missing real drop family " + basis.Type);
            foreach (var drop in generated) drop.Delete();
            var rolls = Enumerable.Range(0, 240).Select(_ => AffixBalance.Roll(basis, 99, GearRarity.Rare, random, ClassGear.Implemented));
            Require(rolls.Any(r => r.Affixes.Any(a => a.Modifiers.Any(m => m.Code == "mag%"))), "Missing Magic Find " + basis.Type);
            item.Delete();
        }
        var ring = new GoldRing();
        var amulet = new SilverNecklace();
        var ears = new SilverEarrings();
        foreach (Item item in new Item[] { ring, amulet })
        {
            var basis = ClassGear.Base(item);
            for (int i = 0; i < 500; i++)
            {
                var roll = AffixBalance.Roll(basis, 99, i % 2 == 0 ? GearRarity.Magic : GearRarity.Rare, random, ClassGear.Implemented);
                Require(!roll.Affixes.SelectMany(a => a.Modifiers).Any(m => m.Code.StartsWith("res-") || m.Code == "allskills"), "Jewellery roll leaked");
            }
        }
        var legacy = AffixBalance.All.First(a => a.Modifiers.Any(m => m.Code == "res-all") && ClassGear.Implemented(a)
            && AffixBalance.Eligible(a, "ring", 99, GearRarity.Magic));
        // A saved historical resistance is legal to load although it cannot be freshly rolled.
        var blank = ClassGear.Profiles.Convert(ring, 99);
        var mod = legacy.Modifiers.Single();
        var persisted = new RolledAffix(legacy, [new(mod.Code, mod.Parameter, mod.Min, mod.Max, mod.Mode, mod.Min)]);
        ClassGear.Profiles.Store(ring, blank with { Roll = blank.Roll with { Rarity = GearRarity.Magic,
            RequiredLevel = Math.Max(blank.Roll.RequiredLevel, legacy.RequiredLevel), Affixes = [persisted] } });
        p.Backpack.DropItem(ring);
        foreach (var (tab, tree) in new[] { (15, "Summoning"), (16, "Shape Shifting"), (17, "Elemental") })
        {
            Set(ears, $"Wearable:skilltab:{tab}:1");
            RequireTooltip(ears, $"+1 to {tree} (Druid only)");
        }
        Set(ears, "Wearable:skilltab:7:2"); Set(amulet, "Wearable:nec::1");
        RequireTooltip(ears, "+2 to Poison and Bone Spells (Necromancer only)");
        Require(p.EquipItem(ears) && p.EquipItem(amulet), "Failed to equip skill pieces");
        Require(NamedSkills.Rank(p, "necromancer.teeth", 1) == 4 && NamedSkills.Rank(p, "necromancer.teeth", 0) == 0
            && NamedSkills.Rank(p, "necromancer.amplifydamage", 1) == 2, "Class/tree skill scope");
        var skills = AffixBalance.All.Where(a => a.Id.StartsWith("Wearable:") && a.Group == 125).ToArray();
        foreach (var type in new[] { "amul", "earrings" })
        {
            var mods = skills.Where(a => AffixBalance.Eligible(a, type, 99, GearRarity.Magic)).Select(a => a.Modifiers.Single()).ToArray();
            Require(mods.Where(m => m.Code == "skilltab").Select(m => m.Parameter).Distinct().Count() == 24
                && mods.Where(m => m.Code != "skilltab").Select(m => m.Code).Distinct().Count() == 8
                && !skills.Any(a => a.Modifiers[0].Max == 3 && AffixBalance.Eligible(a, type, 99, GearRarity.Rare)), "Skill pool bounds");
        }
        var pants = new ShortPants();
        Set(pants,"Wearable:of-Frost-Nova-2");
        Require(p.EquipItem(pants), "Could not equip nova pants");
        PlayerItemProcs.Refresh(p);
        if (!PlayerItemProcs.Initialized(p)) PlayerItemProcs.InitializeActor(p, SourceRandom.InitLow(29));
        Require(PlayerItemProcs.Chance(p, 201, (44 << 6) | 5) == 8, "Missing 8% rank-five on-struck subscription");
        var enemy = new Ogre(); enemy.MoveToWorld(new(p.X + 1, p.Y, p.Z), p.Map);
        using var proof = PlayerItemProcWorld.Candidate(p);
        int casts = 0;
        var previous = PlayerItemProcWorld.Observed;
        try
        {
            PlayerItemProcWorld.Observed = visit => casts += visit.Outcomes.Sum(o => o.CastAttempts);
            for (int i = 0; i < 160 && casts == 0; i++)
                PlayerItemProcWorld.ReceiveWeaponHit(enemy, p, false, TimedEffects.Now);
            Require(casts > 0, "No spell fired on incoming hits");
        }
        finally { PlayerItemProcWorld.Observed = previous; }
        var skirt = new Skirt();
        Set(skirt, "Wearable:of-Reprisal-2");
        Require(p.EquipItem(skirt) && !ClassGear.Active(p, skirt) && ClassGear.Active(p, pants), "Leg layers stacked");
        p.Backpack.DropItem(pants);
        Require(ClassGear.Active(p, skirt) && ClassGear.Bonus(p, "return-hit") >= 5, "Outer leg piece did not activate");
        int hp = SkillHealth.Balance256(enemy);
        PreparedWeaponEvents.BeforeReturn(enemy, p, 256, false);
        Require(SkillHealth.Balance256(enemy) < hp, "A landed hit did not return damage");
        p.Backpack.DropItem(skirt);
        Require(p.EquipItem(pants), "Failed to re-equip the saved proc");
        PlayerItemProcs.Refresh(p);
        enemy.Delete();
        File.WriteAllLines(Manifest, new Item[] { ring, amulet, ears, pants }.Select(i => i.Serial.Value.ToString()));
    }
    private static void Reload()
    {
        var items = File.ReadAllLines(Manifest).Select(s => World.FindItem((Serial)uint.Parse(s))).ToArray();
        foreach (var item in items) GearProfiles.Validate(item, ClassGear.State(item));
        RequireTooltip(items[2], "+2 to Poison and Bone Spells (Necromancer only)");
        Require(ClassGear.Bonus(items[0], "res-all") > 0 && items[2].Parent is PlayerMobile p
            && NamedSkills.Rank(p, "necromancer.teeth", 1) == 4 && PlayerItemProcs.Chance(p, 201, (44 << 6) | 5) == 8,
            "Historical resistance, new equipment or spell subscription lost on reload");
    }
}
