using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Server;
using Server.Accounting;
using Server.Engines.Craft;
using Server.Gumps;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class BulkCraftChecks
{
    // Mirrors the private CraftGumpItem bulk button bases and its count entry id.
    private const int BulkCraftButton = 500000;
    private const int BulkMaxButton = 600000;
    private const int BulkCountEntry = 1;
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(BulkCraftChecks));
    private static PlayerMobile _p;
    private static Saw _saw;
    private static SmithHammer _hammer;
    private static SewingKit _needle;

    public static void Configure()
    {
        Register("setup", () =>
        {
            _p = Accounts.GetAccount("combatui")?[0] as PlayerMobile;
            Require(_p?.NetState != null, "Actual crafting client missing");
            Require(TradeSkillHooks.CraftBulk != null, "The bulk crafting hook is not wired");
            ClassCombat.Stop(_p); _p.Target = null;
            foreach (var i in _p.Backpack.Items.ToArray()) { i.Delete(); }
            ClassCreation.Profiles.AdvanceLevel(_p, 99); _p.RawStr = 1000; TimedEffects.Clear(_p);
            ClassProfessions.Profiles.Select(_p, SkillName.Carpentry); _p.Skills.Carpentry.Cap = 120; _p.Skills.Carpentry.Base = 120; _p.Skills.Carpentry.SetLockNoRelay(SkillLock.Locked);
            _p.MoveToWorld(CombatPractice.FindFloor(Map.Trammel, 5650, 1160), Map.Trammel);
            CraftFacilities.Register(new(SkillName.Carpentry, "Trammel", _p.X + 1, _p.Y, _p.Z, 0xB4A));
            _saw = new Saw(20); _p.Backpack.DropItem(_saw);
            Require(_saw.UsesRemaining == 20 && !_saw.Deleted, "Carpentry tool fixture missing");
        });
        Register("utility-count", () =>
        {
            var item = CatalogueItem(_saw.CraftSystem, typeof(BarrelStaves), typeof(Board));
            Require(item != null, "No board-input Barrel Staves utility recipe in the carpentry catalogue");
            for (int i = 0; i < 10; i++) { _p.Backpack.DropItem(new Board()); }
            int boards = _p.Backpack.GetAmount(typeof(Board));
            int staves = _p.Backpack.GetAmount(typeof(BarrelStaves));
            int uses = _saw.UsesRemaining;
            var gump = new CraftGumpItem(_p, _saw.CraftSystem, item, _saw);
            Bulk(gump, _p.NetState, "2");
            int made = _p.Backpack.GetAmount(typeof(BarrelStaves)) - staves;
            Require(made == 2, $"The two-attempt utility bulk produced {made} Barrel Staves, expected 2");
            Require(_p.Backpack.GetAmount(typeof(Board)) == boards - 10, "Boards were not fully consumed by the two-attempt utility bulk");
            Require(uses - _saw.UsesRemaining == 2, $"The saw was used {uses - _saw.UsesRemaining} times across two utility attempts, expected 2");
        });
        Register("stock", () =>
        {
            ClassProfessions.Profiles.Select(_p, SkillName.Tailoring); _p.Skills.Tailoring.Cap = 120; _p.Skills.Tailoring.Base = 120; _p.Skills.Tailoring.SetLockNoRelay(SkillLock.Locked);
            CraftFacilities.Register(new(SkillName.Tailoring, "Trammel", _p.X + 1, _p.Y, _p.Z, 0xB4A));
            _needle = new SewingKit(20); _p.Backpack.DropItem(_needle);
            Require(_needle.UsesRemaining == 20 && !_needle.Deleted, "Tailoring tool fixture missing");
            var item = _needle.CraftSystem.CraftItems.SearchFor(typeof(Doublet));
            Require(item != null && item.Resources.Count == 1 && item.Resources[0].ItemType == typeof(Cloth), "The native Doublet-from-Cloth recipe is missing");
            for (int i = 0; i < 24; i++) { _p.Backpack.DropItem(new Cloth()); }
            int doublets = _p.Backpack.GetAmount(typeof(Doublet));
            int cloth = _p.Backpack.GetAmount(typeof(Cloth));
            var gump = new CraftGumpItem(_p, _needle.CraftSystem, item, _needle);
            Bulk(gump, _p.NetState, "3");
            int made = _p.Backpack.GetAmount(typeof(Doublet)) - doublets;
            Require(made == 3, $"The stock bulk count produced {made} Doublets from twenty-four Cloths, expected 3");
            Require(_p.Backpack.GetAmount(typeof(Cloth)) == cloth - 24, "Cloth was not fully consumed by the stock bulk");
        });
        Register("max", () =>
        {
            var item = _needle.CraftSystem.CraftItems.SearchFor(typeof(Doublet));
            Require(item != null && item.Resources.Count == 1 && item.Resources[0].ItemType == typeof(Cloth), "The native Doublet-from-Cloth recipe is missing");
            for (int i = 0; i < 40; i++) { _p.Backpack.DropItem(new Cloth()); }
            int doublets = _p.Backpack.GetAmount(typeof(Doublet));
            new CraftGumpItem(_p, _needle.CraftSystem, item, _needle).OnResponse(_p.NetState, new RelayInfo(BulkMaxButton, [], [], [], []));
            int made = _p.Backpack.GetAmount(typeof(Doublet)) - doublets;
            Require(made >= 1, $"The max bulk produced {made} Doublets, expected at least one");
            Require(_p.Backpack.GetAmount(typeof(Cloth)) == 0, "The max bulk left Cloth unconsumed");
        });
        Register("equipment", () =>
        {
            ClassProfessions.Profiles.Select(_p, SkillName.Blacksmith); _p.Skills.Blacksmith.Cap = 120; _p.Skills.Blacksmith.Base = 120; _p.Skills.Blacksmith.SetLockNoRelay(SkillLock.Locked);
            FixtureSpace.Place(_p, new Point3D(5750, 1151, 0), Map.Trammel);
            CraftFacilities.Register(new(SkillName.Blacksmith, "Trammel", _p.X + 1, _p.Y, _p.Z, 0xFAF));
            CraftFacilities.Register(new(SkillName.Blacksmith, "Trammel", _p.X + 1, _p.Y + 1, _p.Z, 0xFB1));
            CraftFacilities.Register(new(SkillName.Carpentry, "Trammel", _p.X + 2, _p.Y, _p.Z, 0xB4A));
            _hammer = new SmithHammer(20); _p.Backpack.DropItem(_hammer);
            Require(_hammer.UsesRemaining == 20 && !_hammer.Deleted, "Blacksmith tool fixture missing");
            var item = CatalogueItem(_hammer.CraftSystem, typeof(Longsword), typeof(IronIngot));
            Require(item != null, "No iron-input Longsword equipment recipe in the blacksmith catalogue");
            _p.Backpack.DropItem(new IronIngot(36));
            int ingots = _p.Backpack.GetAmount(typeof(IronIngot));
            int swords = _p.Backpack.GetAmount(typeof(Longsword));
            int uses = _hammer.UsesRemaining;
            var gump = new CraftGumpItem(_p, _hammer.CraftSystem, item, _hammer);
            Bulk(gump, _p.NetState, "3");
            Require(_p.Backpack.GetAmount(typeof(Longsword)) == swords + 3, $"The three-attempt equipment bulk produced {_p.Backpack.GetAmount(typeof(Longsword)) - swords} Longswords, expected 3");
            Require(_p.Backpack.GetAmount(typeof(IronIngot)) == ingots - 36, "Iron Ingots were not fully consumed by the three-attempt equipment bulk");
            Require(uses - _hammer.UsesRemaining == 3, $"The hammer was used {uses - _hammer.UsesRemaining} times across three equipment attempts, expected 3");
        });
        Register("cancel", () =>
        {
            var item = _saw.CraftSystem.CraftItems.SearchFor(typeof(BarrelStaves));
            Require(item != null, "The native Barrel Staves recipe is missing");
            int staves = _p.Backpack.GetAmount(typeof(BarrelStaves));
            var gump = new CraftGumpItem(_p, _saw.CraftSystem, item, _saw);
            Bulk(gump, _p.NetState, "twelve");
            Require(_p.Backpack.GetAmount(typeof(BarrelStaves)) == staves, "An unreadable count bulk changed the backpack");
            new CraftGumpItem(_p, _saw.CraftSystem, item, _saw).OnResponse(_p.NetState, new RelayInfo(0, [], [], [], []));
            Require(_p.FindGump<CraftGump>() != null, "The craft menu did not reopen after the cancel button");
        });
        Register("final", () =>
        {
            Require(_p.FindGump<CraftGump>() != null, "The craft menu did not survive the bulk operations");
            Require(_saw is { Deleted: false } && _saw.UsesRemaining > 0, "The saw was depleted or deleted during bulk crafting");
            Require(_hammer is { Deleted: false } && _hammer.UsesRemaining > 0, "The hammer was depleted or deleted during bulk crafting");
            Require(_needle is { Deleted: false } && _needle.UsesRemaining > 0, "The sewing kit was depleted or deleted during bulk crafting");
        });
        Register("reload", () =>
        {
            var survivor = Accounts.GetAccount("combatui")?[0] as PlayerMobile;
            Require(survivor != null && survivor.Backpack.GetAmount(typeof(Longsword)) == 3
                && survivor.Backpack.GetAmount(typeof(IronIngot)) == 0 && survivor.Backpack.GetAmount(typeof(Cloth)) == 0
                && survivor.Backpack.GetAmount(typeof(SmithHammer)) == 1,
                "Bulk-crafted gear and consumed stock did not survive the world reload");
        });
    }

    private static CraftItem CatalogueItem(CraftSystem system, Type output, Type material)
    {
        var groups = TradeSkillHooks.CatalogueGroups?.Invoke(_p, system) ?? system.CraftGroups;
        return groups.SelectMany(group => group.CraftItems).FirstOrDefault(item => item.ItemType == output && item.Resources.Count > 0 && item.Resources[0].ItemType == material);
    }

    private static void Bulk(Server.Gumps.BaseGump menu, Server.Network.NetState ns, string text)
    {
        var bytes = Encoding.BigEndianUnicode.GetBytes(text);
        menu.OnResponse(ns, new RelayInfo(BulkCraftButton, [], [BulkCountEntry], [0..bytes.Length], bytes));
    }

    private static void Require(bool v, string why) => CraftingChecks.Require(v, why);

    private static void Register(string suffix, Action action)
    {
        string name = "bulk-craft-" + suffix;
        ConsoleInputHandler.RegisterCommand(name, "Workshop bulk crafting", _ => Core.LoopContext.Post(() =>
        {
            try { action(); File.WriteAllText(Environment.GetEnvironmentVariable("SANCTUARY_TEST_UI_STATE"), JsonSerializer.Serialize(new { boards = _p?.Backpack.GetAmount(typeof(Board)) ?? 0, staves = _p?.Backpack.GetAmount(typeof(BarrelStaves)) ?? 0, logs = _p?.Backpack.GetAmount(typeof(Log)) ?? 0, ingots = _p?.Backpack.GetAmount(typeof(IronIngot)) ?? 0, longswords = _p?.Backpack.GetAmount(typeof(Longsword)) ?? 0, sawUses = _saw?.UsesRemaining ?? 0, hammerUses = _hammer?.UsesRemaining ?? 0, doublets = _p?.Backpack.GetAmount(typeof(Doublet)) ?? 0, cloth = _p?.Backpack.GetAmount(typeof(Cloth)) ?? 0, needleUses = _needle?.UsesRemaining ?? 0 })); _logger.Information("{Command}: passed", name); }
            catch (Exception e) { _logger.Error(e, "{Command}: failed", name); }
        }));
    }
}