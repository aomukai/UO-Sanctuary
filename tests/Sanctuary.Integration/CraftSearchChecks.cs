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

public static class CraftSearchChecks
{
    // Mirrors the private CraftGump button bases: search rows and their detail buttons.
    private const int SearchRowButton = 300000;
    private const int SearchDetailButton = 400000;
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(CraftSearchChecks));
    private static PlayerMobile _p;
    private static Saw _tool;
    private static string _query;
    private static Type _expectedType;
    private static BaseGump _staleMenu;

    public static void Configure()
    {
        Register("setup", () =>
        {
            _p = Accounts.GetAccount("combatui")?[0] as PlayerMobile;
            Require(_p?.NetState != null, "Actual crafting client missing");
            ClassCombat.Stop(_p); _p.Target = null;
            foreach (var i in _p.Backpack.Items.ToArray()) { i.Delete(); }
            ClassCreation.Profiles.AdvanceLevel(_p, 99); _p.RawStr = 1000; TimedEffects.Clear(_p);
            ClassProfessions.Profiles.Select(_p, SkillName.Carpentry); _p.Skills.Carpentry.Cap = 120; _p.Skills.Carpentry.Base = 120; _p.Skills.Carpentry.SetLockNoRelay(SkillLock.Locked);
            _p.MoveToWorld(CombatPractice.FindFloor(Map.Trammel, 5650, 1160), Map.Trammel);
            CraftFacilities.Register(new(SkillName.Carpentry, "Trammel", _p.X + 1, _p.Y, _p.Z, 0xB4A));
            _tool = new Saw(20); _p.Backpack.DropItem(_tool);
            for (int i = 0; i < 30; i++) { _p.Backpack.DropItem(new Board()); }
            CraftItem.ShowCraftMenu(_p, _tool.CraftSystem, _tool);
            var context = _tool.CraftSystem.GetContext(_p);
            Require(_p.FindGump<CraftGump>() != null && context != null && context.SearchQuery == null, "Carpentry menu did not open without a search");
            _query = UniqueOfferedName();
            Require(_query != null, "No uniquely named offered carpentry recipe for the search test");
        });
        Register("empty", () =>
        {
            var menu = _p.FindGump<CraftGump>();
            Search(menu, _p.NetState, "");
            Require(_tool.CraftSystem.GetContext(_p).SearchQuery == null, "Empty search stored a query");
            Search(menu, _p.NetState, "   ");
            Require(_tool.CraftSystem.GetContext(_p).SearchQuery == null, "Whitespace-only search stored a query");
            menu.OnResponse(_p.NetState, new RelayInfo(SearchRowButton, [], [], [], []));
            Require(_p.FindGump<CraftGumpItem>() == null, "Search row acted while no query was active");
        });
        Register("miss", () =>
        {
            var menu = _p.FindGump<CraftGump>();
            int boards = _p.Backpack.GetAmount(typeof(Board));
            Search(menu, _p.NetState, "zzq-no-such-recipe");
            Require(_tool.CraftSystem.GetContext(_p).SearchQuery == "zzq-no-such-recipe", "Unmatched search did not store its query");
            menu.OnResponse(_p.NetState, new RelayInfo(SearchRowButton, [], [], [], []));
            menu.OnResponse(_p.NetState, new RelayInfo(SearchDetailButton, [], [], [], []));
            Require(_p.FindGump<CraftGumpItem>() == null && _p.Backpack.GetAmount(typeof(Board)) == boards, "Missed search resolved a phantom row");
        });
        Register("hit", () =>
        {
            var menu = _p.FindGump<CraftGump>();
            Search(menu, _p.NetState, _query);
            Require(_tool.CraftSystem.GetContext(_p).SearchQuery == _query, "Search query was not stored verbatim");
            _staleMenu = menu;
            menu.OnResponse(_p.NetState, new RelayInfo(SearchDetailButton, [], [], [], []));
            Require(_p.FindGump<CraftGumpItem>() != null, "Search detail button did not open the recipe confirmation");
            var preMenu = _p.FindGump<CraftGump>();
            menu.OnResponse(_p.NetState, new RelayInfo(SearchRowButton, [], [], [], []));
            int crafted = _p.Backpack.Items.Count(i => i.GetType() == _expectedType);
            bool swapped = !ReferenceEquals(preMenu, _p.FindGump<CraftGump>());
            Require(_tool.CraftSystem.GetContext(_p).SearchQuery == _query, "Search row cleared the active query");
            Require(crafted > 0 || swapped, $"Search row did not act: crafted={crafted} menuSwapped={swapped}");
        });
        Register("navigate-clears", () =>
        {
            Require(_tool.CraftSystem.GetContext(_p).SearchQuery == _query, "Active query was lost before navigation");
            var menu = _p.FindGump<CraftGump>();
            menu.OnResponse(_p.NetState, new RelayInfo(CraftGump.GetButtonID(6, 3), [], [], [], [])); // Last ten
            Require(_tool.CraftSystem.GetContext(_p).SearchQuery == null, "Last-ten navigation kept the search query");
            _p.CloseGump<CraftGumpItem>();
            _staleMenu.OnResponse(_p.NetState, new RelayInfo(SearchRowButton, [], [], [], []));
            Require(_p.FindGump<CraftGumpItem>() == null, "Stale search row acted after navigation cleared the query");
        });
        Register("filter-keeps", () =>
        {
            var menu = _p.FindGump<CraftGump>();
            Search(menu, _p.NetState, _query);
            Require(_tool.CraftSystem.GetContext(_p).SearchQuery == _query, "Re-search did not restore the query");
            menu.OnResponse(_p.NetState, new RelayInfo(CraftGump.GetButtonID(6, 9), [], [], [], [])); // Toggle skill filter
            var context = _tool.CraftSystem.GetContext(_p);
            Require(context.FilterBySkill && context.SearchQuery == _query, "Skill filter toggle lost or failed to keep the query");
            Search(menu, _p.NetState, "");
            Require(_tool.CraftSystem.GetContext(_p).SearchQuery == null, "Empty search did not clear an active query");
        });
        Register("final", () =>
        {
            Require(_p.FindGump<CraftGump>() != null && _tool.CraftSystem.GetContext(_p).SearchQuery == null, "Final menu or cleared state wrong");
        });
    }

    private static string UniqueOfferedName()
    {
        var groups = TradeSkillHooks.CatalogueGroups?.Invoke(_p, _tool.CraftSystem) ?? _tool.CraftSystem.CraftGroups;
        var items = groups.SelectMany(group => group.CraftItems).ToArray();

        // Prefer a recipe this account can actually work on so the hit step exercises real crafting.
        return UniqueName(items, true) ?? UniqueName(items, false);
    }

    private static string UniqueName(CraftItem[] items, bool requireCraftable)
    {
        foreach (var item in items)
        {
            if (!TradeSkillHooks.OffersRecipe(_p, item)) { continue; }
            var name = DisplayName(item);
            if (string.IsNullOrWhiteSpace(name)) { continue; }
            if (requireCraftable && !(TradeSkillHooks.CatalogueDetails(_p, _tool.CraftSystem, item, null)?.SuccessChance > 0
                && TradeSkillHooks.CatalogueMaterials(_p, item, null) == true)) { continue; }
            var query = name.ToLowerInvariant();
            if (items.Count(other => DisplayName(other)?.Contains(query, StringComparison.OrdinalIgnoreCase) == true) == 1)
            {
                _expectedType = item.ItemType;
                return query;
            }
        }
        return null;
    }

    private static string DisplayName(CraftItem item) => item.NameNumber > 0 ? Localization.GetText(item.NameNumber) : item.NameString;

    private static void Search(BaseGump menu, Server.Network.NetState ns, string text)
    {
        var bytes = Encoding.BigEndianUnicode.GetBytes(text);
        menu.OnResponse(ns, new RelayInfo(CraftGump.GetButtonID(6, 11), [], [0], [0..bytes.Length], bytes));
    }

    private static void Require(bool v, string why) => CraftingChecks.Require(v, why);
    private static void Register(string suffix, Action action)
    {
        string name = "craft-search-" + suffix;
        ConsoleInputHandler.RegisterCommand(name, "Crafting gump recipe search field", _ => Core.LoopContext.Post(() =>
        {
            try { action(); File.WriteAllText(Environment.GetEnvironmentVariable("SANCTUARY_TEST_UI_STATE"), JsonSerializer.Serialize(new { query = _tool?.CraftSystem.GetContext(_p)?.SearchQuery, boards = _p?.Backpack.GetAmount(typeof(Board)) ?? 0, uses = _tool?.UsesRemaining ?? 0 })); _logger.Information("{Command}: passed", name); }
            catch (Exception e) { _logger.Error(e, "{Command}: failed", name); }
        }));
    }
}