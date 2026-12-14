// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Engines.Craft;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class KimonoChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(KimonoChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("kimono-craft-check",
        "Verify Stygian Abyss kimonos are offered and craftable through the tailoring workshop", _ => Core.LoopContext.Post(() =>
        {
            try { Check(); Log.Information("kimono-craft-check: passed"); }
            catch (Exception e) { Log.Error(e, "kimono-craft-check: failed"); }
        }));

    private static void Check()
    {
        var player = ImbuingChecks.Player(SkillName.Tailoring);
        var tool = EquipmentCraftingChecks.Put(player, new SewingKit(50));
        var system = DefTailoring.CraftSystem;
        foreach (var type in new[] { typeof(MaleKimono), typeof(FemaleKimono) })
        {
            var recipe = system.CraftItems.Single(item => item.ItemType == type);
            CraftingChecks.Require(recipe.Recipe == null && recipe.RequiredExpansion <= Core.Expansion, $"{type.Name} lost its native recipe");
            var offered = TradeSkillHooks.CatalogueGroups(player, system).SelectMany(group => group.CraftItems)
                .Where(item => item.ItemType == type && TradeSkillHooks.OffersRecipe(player, item)).ToArray();
            CraftingChecks.Require(offered.Length == 1, $"{type.Name} is offered {offered.Length} times in the workshop catalogue");
            CraftingChecks.Require(TradeSkillHooks.CheckRecipe(player, system, recipe, tool), $"Sewing kit rejected {type.Name}");
            var resource = recipe.Resources[0];
            var material = (Item)resource.ItemType.CreateInstance<Item>();
            material.Amount = resource.Amount;
            EquipmentCraftingChecks.Put(player, material);
            recipe.CompleteCraft(1, false, player, system, null, tool, null);
            CraftingChecks.Require(material.Deleted && player.Backpack.Items.Any(item => item.GetType() == type),
                $"{type.Name} craft did not consume {resource.Amount} {type.Name} materials and produce the garment");
        }
    }
}