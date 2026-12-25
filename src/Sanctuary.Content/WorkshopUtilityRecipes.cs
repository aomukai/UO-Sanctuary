// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server;
using Server.Engines.Craft;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

internal static partial class WorkshopRecipes
{
    private sealed record UtilityRow(double Minimum, string Blueprint, string Note,
        Func<PlayerMobile, BaseTool, bool> Start, Func<PlayerMobile, bool> HasInputs, Func<PlayerMobile, BaseTool, object> Quote);
    private static readonly Dictionary<CraftItem, UtilityRow> UtilityRows = new();
    private static readonly Dictionary<(Type, string), CraftItem> UtilityItems = new();

    private static void AddUtilities(List<CraftGroup> groups, SkillName skill)
    {
        switch (skill)
        {
            case SkillName.Carpentry:
                foreach (var row in CarpentryCrafting.Recipes)
                {
                    var item = AddUtility(groups, skill, row.Category, EquipmentCrafting.Resolve(row.Type), row.Name,
                        row.Skill, (owner, tool) => CarpentryCrafting.Start(CarpentryCrafting.Quote(owner, tool, row)),
                        owner => CarpentryCrafting.CollectInputs(owner, row.Ingredients) != null,
                        quote: (owner, tool) => CarpentryCrafting.Quote(owner, tool, row));
                    AddIngredients(item, row.Ingredients);
                }
                break;
            case SkillName.Cartography:
                foreach (var row in MapSurveys.Recipes)
                {
                    var item = AddUtility(groups, skill, "Consumable maps", typeof(SurveyMap), row.Name, row.Skill,
                        (owner, tool) => tool is MapmakersPen pen && MapDrawing.Start(MapDrawing.Quote(owner, pen, row)),
                        owner => MapDrawing.CollectInputs(owner) != null,
                        maximum: row.Maximum, note: MapSurveys.Description(row),
                        quote: (owner, tool) => tool is MapmakersPen pen ? MapDrawing.Quote(owner, pen, row) : null);
                    item.AddRes(typeof(BlankMap), "Blank Map", 1, "Missing materials");
                }
                break;
            case SkillName.Inscribe:
                foreach (var row in InscriptionCrafting.Recipes)
                {
                    var item = AddUtility(groups, skill, row.Category, EquipmentCrafting.Resolve(row.Type), row.Name,
                        row.Skill, (owner, tool) => InscriptionCrafting.Start(InscriptionCrafting.Quote(owner, tool, row)),
                        owner => CarpentryCrafting.CollectInputs(owner, row.Ingredients) != null,
                        note: row.Charges > 1 ? $"Holds {row.Charges} charges." : null,
                        quote: (owner, tool) => InscriptionCrafting.Quote(owner, tool, row));
                    AddIngredients(item, row.Ingredients);
                }
                break;
            case SkillName.Cooking:
                foreach (var row in Meals.Recipes)
                {
                    var item = AddUtility(groups, skill, "Prepared meals", typeof(PreparedMeal), row.Name, row.Skill,
                        (owner, tool) => tool is Skillet skillet && MealCooking.Start(MealCooking.Quote(owner, skillet, row)),
                        owner => MealCooking.CollectInputs(owner, row) != null,
                        RareRecipes.Meal(row), Meals.Description(row), art: row.Graphic,
                        quote: (owner, tool) => tool is Skillet skillet ? MealCooking.Quote(owner, skillet, row) : null);
                    foreach (var ingredient in row.Ingredients)
                    {
                        item.AddRes(EquipmentCrafting.Resolve(ingredient.Type), ingredient.Name, ingredient.Amount, "Missing materials");
                    }
                    item.AddRes(typeof(WoodenChips), "Wooden chips", row.Chips, "Missing materials");
                }
                break;
            case SkillName.Alchemy:
                AddAlchemy(groups);
                break;
            case SkillName.Tinkering:
                AddKeys(groups);
                break;
        }
    }

    private static void AddAlchemy(List<CraftGroup> groups)
    {
        foreach (var row in AlchemyRestoratives.Recipes)
        {
            var potion = PotionBeltCatalog.Potion(row.Kind, row.Tier);
            var item = AddUtility(groups, SkillName.Alchemy,
                row.Kind == RestorationKind.CombatBuff ? "Combat potions" : "Restoratives", typeof(RestorationPotion),
                potion.Name, row.Skill, (owner, tool) => tool is MortarPestle mortar && AlchemyRestoratives.Start(AlchemyRestoratives.Quote(owner, mortar, row)),
                owner => AlchemyRestoratives.CollectInputs(owner, row) != null,
                RareRecipes.Alchemy(row), maximum: row.Skill == 120 ? 120 : null, chanceMinimum: row.Skill == 120 ? 119.9 : null,
                art: potion.Graphic,
                quote: (owner, tool) => tool is MortarPestle mortar ? AlchemyRestoratives.Quote(owner, mortar, row) : null);
            item.ItemHue = potion.Hue;
            if (row.Healing > 0)
            {
                item.AddRes(typeof(RestorationPotion), PotionBeltCatalog.Potion(RestorationKind.Healing, row.HealingTier).Name, row.Healing, "Missing materials");
            }
            if (row.Mana > 0)
            {
                item.AddRes(typeof(RestorationPotion), PotionBeltCatalog.Potion(RestorationKind.Mana, row.ManaTier).Name, row.Mana, "Missing materials");
            }
            if (row.Reagents != null)
            {
                foreach (var reagent in row.Reagents)
                {
                    item.AddRes(EquipmentCrafting.Resolve(reagent.Type), reagent.Name, reagent.Amount, "Missing materials");
                }
            }
            item.AddRes(typeof(Bottle), "Bottle", row.Bottles, "Missing materials");
        }
        var rules = Fortification.Settings;
        var powder = AddUtility(groups, SkillName.Alchemy, "Crafting materials", typeof(FortifyingPowder), "powder of fortification",
            rules.RequiredSkill, (owner, tool) => tool is MortarPestle mortar && FortificationCrafting.Start(FortificationCrafting.Quote(owner, mortar)),
            owner => FortificationCrafting.CollectInputs(owner, rules.ChitinCost) != null,
            quote: (owner, tool) => tool is MortarPestle mortar ? FortificationCrafting.Quote(owner, mortar) : null);
        powder.AddRes(typeof(Chitin), "Chitin", rules.ChitinCost, "Missing materials");
    }

    private static void AddKeys(List<CraftGroup> groups)
    {
        foreach (bool dungeon in new[] { false, true })
        {
            for (int tier = 1; tier <= 5; tier++)
            {
                var row = TreasureKeys.Recipe(tier, dungeon);
                var item = AddUtility(groups, SkillName.Tinkering, dungeon ? "Dungeon keys" : "Skeleton keys",
                    dungeon ? typeof(WorldChestKey) : typeof(TreasureSkeletonKey), row.Name, row.Skill,
                    (owner, tool) => tool is TinkerTools tinker && TreasureKeys.Start(TreasureKeys.Quote(owner, tinker, row.Tier, row.WorldLoot)),
                    owner => TreasureKeys.FindInput(owner, row) != null,
                    row.RequiresRareRecipe ? "key/splendid" : null, row.ChestName,
                    quote: (owner, tool) => tool is TinkerTools tinker ? TreasureKeys.Quote(owner, tinker, row.Tier, row.WorldLoot) : null);
                item.AddRes(row.Material, row.MaterialName, 1, "Missing materials");
            }
        }
    }

    private static CraftItem AddUtility(List<CraftGroup> groups, SkillName skill, string category, Type type, string name,
        double minimum, Func<PlayerMobile, BaseTool, bool> start, Func<PlayerMobile, bool> hasInputs, string blueprint = null, string note = null,
        double? maximum = null, double? chanceMinimum = null, int art = -1, Func<PlayerMobile, BaseTool, object> quote = null)
    {
        var group = groups.Find(entry => entry.NameString == category);
        if (group == null)
        {
            group = new CraftGroup(category);
            groups.Add(group);
        }
        var item = new CraftItem(type, category, name, art) { ForceNonExceptional = true };
        item.AddSkill(skill, chanceMinimum ?? minimum, maximum ?? minimum + 50);
        group.AddCraftItem(item);
        UtilityRows.Add(item, new(minimum, blueprint, note, start, hasInputs, quote));
        UtilityItems.Add((type, name), item);
        return item;
    }

    private static void AddIngredients(CraftItem item, CarpentryIngredient[] ingredients)
    {
        foreach (var ingredient in ingredients)
        {
            item.AddRes(EquipmentCrafting.Resolve(ingredient.Type), EquipmentCrafting.AppearanceName(ingredient.Type), ingredient.Amount, "Missing materials");
        }
    }
}
