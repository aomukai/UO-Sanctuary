// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Engines.Craft;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class TailoringBeltChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(TailoringBeltChecks));
    private static void Require(bool condition, string message) => CraftingChecks.Require(condition, message);
    public static void Configure() => ConsoleInputHandler.RegisterCommand("tailoring-belt-check",
        "Exercise the sewing kit, potion belts, imbuing and socket eligibility", _ => Core.LoopContext.Post(() =>
        {
            try { Check(); Log.Information("tailoring-belt-check: passed"); }
            catch (Exception e) { Log.Error(e, "tailoring-belt-check: failed"); }
        }));

    private sealed class Success : Random { public override double NextDouble() => 0; }

    private static void Check()
    {
        var player = EquipmentCraftingChecks.Player("Sash tailor", EquipmentCraftingChecks.Row(nameof(LightPotionBodySash)));
        var tool = EquipmentCraftingChecks.Put(player, new SewingKit(100));
        var system = tool.CraftSystem;
        var offered = TradeSkillHooks.CatalogueGroups(player, system).SelectMany(g => g.CraftItems)
            .Where(r => TradeSkillHooks.OffersRecipe(player, r)).ToArray();
        foreach (var type in WorkshopRecipes.TailoredLegwear.Concat(new[] { typeof(Bag), typeof(Backpack), typeof(Pouch) }))
        {
            var matches = offered.Where(r => r.ItemType == type).ToArray();
            Require(matches.Length == (WorkshopRecipes.TailoredLegwear.Contains(type) ? 3 : 1), $"{type.Name} has {matches.Length} sewing-kit entries");
            var recipe = matches[0];
            if (!WorkshopRecipes.TailoredLegwear.Contains(type)) Require(TradeSkillHooks.CheckRecipe(player, system, recipe, tool), $"Sewing kit rejected {type.Name}");
        }
        foreach (var type in new[] { typeof(Pouch), typeof(Bag), typeof(Backpack) })
        {
            var recipe = offered.Single(r => r.ItemType == type);
            var leather = EquipmentCraftingChecks.Put(player, new Leather(recipe.Resources[0].Amount));
            recipe.CompleteCraft(1, false, player, system, null, tool, null);
            Require(leather.Deleted && player.Backpack.Items.Any(i => i.GetType() == type && i.Origin == ItemOrigin.Crafted),
                $"Sewing kit did not produce {type.Name}");
        }
        foreach (var type in new[] { typeof(LeatherSkirt), typeof(LeatherLegs) })
        {
            var row = EquipmentCraftingChecks.Row(type.Name);
            var leather = EquipmentCraftingChecks.Put(player, new Leather(row.Ingredients[0].Amount));
            Require(CraftTransactions.Complete(EquipmentCraftingChecks.Ticket(player, tool, row, leather), new Success()),
                $"Tailoring failed for {type.Name}");
        }
        var pouch = player.Backpack.Items.OfType<Pouch>().Single();
        pouch.DropItem(player.Backpack.Items.OfType<LeatherSkirt>().Single());
        Require(pouch.Items.Any(i => i is LeatherSkirt), "Crafted pouch did not hold the crafted skirt");

        var tinker = EquipmentCraftingChecks.Put(player, new TinkerTools(50));
        EquipmentCraftingChecks.Put(player, new ImbuingLadle { UsesRemaining = 50 });
        foreach (var skill in new[] { SkillName.Tinkering, SkillName.Imbuing })
        {
            player.Skills[skill].Cap = 120; player.Skills[skill].Base = 120;
            CraftFacilities.Register(new(skill, player.Map.Name, player.X, player.Y + 1, player.Z, CraftFacilities.DefaultGraphic(skill)));
        }
        foreach (var belt in PotionBeltCatalog.Belts)
        {
            foreach (var tier in Enum.GetValues<GearTier>())
            {
                var row = EquipmentCraftingChecks.Row(belt.Type, tier);
                ClassProfessions.Profiles.Select(player, SkillName.Tailoring);
                var primary = row.Ingredients[0];
                Item source = primary.Type == "Leather" ? new BarbedLeather(primary.Amount) : new Cloth(primary.Amount);
                player.Backpack.DropItem(source);
                foreach (var ingredient in row.Ingredients.Skip(1))
                    player.Backpack.DropItem(new Cloth(ingredient.Amount));
                var ticket = EquipmentCraftingChecks.Ticket(player, tool, row, source);
                Require(CraftTransactions.Complete(ticket, new Success()), $"Failed craft of {row.Id}");
                var item = player.Backpack.Items.Single(i => i.GetType().Name == row.Type);
                var state = ClassGear.State(item);
                Require(state.Roll.Rarity == GearRarity.Normal && state.Roll.Affixes.Length == 0 && state.MaterialRolls.Length == 0
                    && state.SocketCount == 0 && state.DurabilityPercent == 0 && !GearDetails.Socketable(item), $"Modified white belt {row.Id}");
                Require(ClassGear.Stat(item, ClassGearStat.StrengthRequirement) == EquipmentBalance.Base(row.BaseCode).Strength
                    && player.EquipItem(item) && PotionBelts.Rows(player) == belt.RowsFor(tier), $"Belt requirements or capacity wrong for {row.Id}");
                player.Backpack.DropItem(item);
                ClassProfessions.Profiles.Select(player, SkillName.Tinkering);
                Require(TinkeringSockets.Quote(player, tinker, item) == null, $"Tinkering offered sockets for {row.Id}");
                ClassProfessions.Profiles.Select(player, SkillName.Imbuing);
                var quote = EquipmentEconomy.Quote(player, item, EssenceAction.Imbue);
                Require(quote != null, $"Imbuing refused {row.Id}");
                player.Backpack.DropItem(new Gold(TieredImbuing.Cost(item).Gold));
                player.Backpack.DropItem(new MagicEssence(TieredImbuing.Cost(item).Essence));
                Require(EquipmentEconomy.Commit(player, quote, out _) && ClassGear.State(item).Roll.Affixes.Length > 0
                    && ClassGear.State(item).BaseCode == row.BaseCode && PotionBeltCatalog.Belt(item).RowsFor(ClassGear.State(item).Tier) == belt.RowsFor(tier),
                    $"Imbuing failed for {row.Id}");
                item.Delete();
            }
        }
        player.Delete();
    }
}
