// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Server;
using Server.Engines.Craft;
using Server.Gumps;
using Server.Items;
using Server.Logging;
using Server.Network;

namespace Sanctuary.Integration;

public static class EngravingChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(EngravingChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "engraving-test.json");

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("engraving-check", "Craft and use the engraver on a fixture connection",
            _ => Core.LoopContext.Post(() => FixtureNetwork.Connected("engraving-check", Check)));
        ConsoleInputHandler.RegisterCommand("engraving-reload-check", "Check the saved inscription and charges",
            _ => Core.LoopContext.Post(() =>
            {
                try
                {
                    var ids = JsonSerializer.Deserialize<uint[]>(File.ReadAllText(Manifest));
                    CraftingChecks.Require(World.FindItem((Serial)ids[0]) is WeaponEngravingTool { UsesRemaining: 9 }
                        && World.FindItem((Serial)ids[1]) is Longsword { EngravedText: "New Haven" }, "Engraving reload failed");
                    Log.Information("engraving-reload-check: passed");
                }
                catch (Exception e) { Log.Error(e, "engraving-reload-check: failed"); }
            }));
    }

    private static void Check(NetState connection)
    {
        var p = ImbuingChecks.Player(SkillName.Tinkering);
        FixtureNetwork.Authenticate(connection, p, "engraver");
        var tools = SocketChecks.Put(p, new TinkerTools(50));
        var system = tools.CraftSystem;
        var recipe = TradeSkillHooks.CatalogueGroups(p, system).SelectMany(g => g.CraftItems)
            .Single(r => r.ItemType == typeof(WeaponEngravingTool));
        p.Skills.Tinkering.Base = 74.9;
        recipe.GetSuccessChance(p, null, system, false, out bool below);
        p.Skills.Tinkering.Base = 75;
        CraftingChecks.Require(!below && recipe.GetSuccessChance(p, null, system, false, out bool atSkill) > 0 && atSkill
            && TradeSkillHooks.OffersRecipe(p, recipe) && TradeSkillHooks.CheckRecipe(p, system, recipe, tools), "Engraver skill or menu gate failed");
        p.Skills.Tinkering.Base = 120;
        var ingots = SocketChecks.Put(p, new IronIngot(4));
        var tip = SocketChecks.Put(p, new BlueDiamond());
        recipe.CompleteCraft(1, false, p, system, null, tools, null);
        var engraver = p.Backpack.Items.OfType<WeaponEngravingTool>().Single();
        CraftingChecks.Require(ingots.Deleted && tip.Deleted && engraver.UsesRemaining == 10 && engraver.Origin == ItemOrigin.Crafted,
            "Wrong resources, charges or origin on crafted engraver");
        var sword = SocketChecks.Put(p, new Longsword());
        BaseGump Open()
        {
            engraver.OnDoubleClick(p);
            p.Target.Invoke(p, sword);
            foreach (var gump in connection.GetGumps())
                if (gump.GetType().Name == "WeaponEngravingToolGump") return gump;
            throw new InvalidOperationException("Engraving prompt missing");
        }
        void Submit(BaseGump gump, string text)
        {
            var bytes = Encoding.BigEndianUnicode.GetBytes(text);
            gump.OnResponse(connection, new RelayInfo(1, [], [2], [0..bytes.Length], bytes));
        }
        var stale = Open();
        p.BankBox.DropItem(sword);
        Submit(stale, "Wrong owner");
        CraftingChecks.Require(sword.EngravedText == null && engraver.UsesRemaining == 10, "Stale engraving spent a charge");
        p.Backpack.DropItem(sword);
        Submit(Open(), new string('a', 70));
        CraftingChecks.Require(sword.EngravedText?.Length == 64 && engraver.UsesRemaining == 9, "Inscription length or charge handling failed");
        Submit(Open(), "");
        CraftingChecks.Require(string.IsNullOrEmpty(sword.EngravedText) && engraver.UsesRemaining == 9, "Clearing spent a charge");
        engraver.UsesRemaining = 0;
        var spare = SocketChecks.Put(p, new BlueDiamond(2));
        p.Skills.Tinkering.Base = 74.9;
        engraver.Recharge(p, null);
        CraftingChecks.Require(spare.Amount == 2 && engraver.UsesRemaining == 0, "Under-skilled recharge spent a diamond");
        p.Skills.Tinkering.Base = 100;
        engraver.Recharge(p, null);
        engraver.Recharge(p, null);
        CraftingChecks.Require(spare.Amount == 1 && engraver.UsesRemaining == 10, "Recharge consumed the wrong number of diamonds");
        Submit(Open(), "New Haven");
        File.WriteAllText(Manifest, JsonSerializer.Serialize(new[] { engraver.Serial.Value, sword.Serial.Value }));
        Log.Information("engraving-check: passed");
    }
}
