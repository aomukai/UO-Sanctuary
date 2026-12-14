// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Engines.Craft;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

internal static partial class WorkshopRecipes
{
    // Only stock recipes supported by Sanctuary belong alongside the authored recipes.
    internal static readonly HashSet<Type> StockOutputs =
    [
        typeof(LeatherDyePot), typeof(MetalDyePot), typeof(WoodDyePot),
        typeof(Kindling), typeof(Shaft), typeof(Arrow), typeof(Bolt),
        typeof(FishingPole), typeof(BarrelStaves), typeof(BarrelLid), typeof(BarrelTap), typeof(BarrelHoops),
        typeof(WeaponEngravingTool), typeof(Scissors), typeof(Hatchet), typeof(Shovel), typeof(Pickaxe), typeof(Lockpick),
        typeof(BeltLantern), typeof(Lantern), typeof(HeatingStand), typeof(KeyRing),
        typeof(ClockFrame), typeof(Axle), typeof(Gears), typeof(AxleGears), typeof(Springs), typeof(Hinge),
        typeof(ClockParts), typeof(SextantParts), typeof(ClockLeft), typeof(ClockRight), typeof(Sextant),
        typeof(Doublet), typeof(Shirt), typeof(FancyShirt), typeof(Tunic), typeof(Surcoat), typeof(PlainDress),
        typeof(FancyDress), typeof(Cloak), typeof(Robe), typeof(JesterSuit), typeof(MaleKimono), typeof(FemaleKimono), typeof(ShortPants), typeof(LongPants),
        typeof(Pouch), typeof(Bag), typeof(Backpack), typeof(Kilt), typeof(Skirt), typeof(BodySash), typeof(FullApron), typeof(OilCloth),
        typeof(LocalMap), typeof(CityMap), typeof(SeaChart), typeof(WorldMap),
        typeof(SackFlour), typeof(Dough), typeof(SweetDough), typeof(CakeMix), typeof(CookieMix),
        typeof(UnbakedQuiche), typeof(UnbakedMeatPie), typeof(UncookedSausagePizza), typeof(UncookedCheesePizza),
        typeof(UnbakedFruitPie), typeof(UnbakedPeachCobbler), typeof(UnbakedApplePie), typeof(UnbakedPumpkinPie),
        typeof(BreadLoaf), typeof(Cookies), typeof(Cake), typeof(Muffins), typeof(Quiche), typeof(MeatPie),
        typeof(SausagePizza), typeof(CheesePizza), typeof(FruitPie), typeof(PeachCobbler), typeof(ApplePie),
        typeof(PumpkinPie), typeof(CookedBird), typeof(ChickenLeg), typeof(FishSteak), typeof(FriedEggs),
        typeof(LambLeg), typeof(Ribs)
    ];

    // The native recipes retain their expansion, race, material and skill checks.
    internal static readonly HashSet<Type> TailoredLegwear =
    [
        typeof(LeatherLegs), typeof(LeatherShorts), typeof(LeatherSkirt), typeof(StuddedLegs), typeof(BoneLegs),
        typeof(FurSarong), typeof(Hakama), typeof(TattsukeHakama), typeof(LeatherNinjaPants), typeof(LeatherHaidate),
        typeof(LeatherSuneate), typeof(StuddedHaidate), typeof(StuddedSuneate), typeof(ElvenPants),
        typeof(LeafLegs), typeof(LeafTonlet), typeof(HidePants),
        typeof(GargishClothLegsType1), typeof(GargishClothLegsType2),
        typeof(GargishLeatherLegsType1), typeof(GargishLeatherLegsType2),
        typeof(GargishStuddedLegsType1), typeof(GargishStuddedLegsType2)
    ];

    private static readonly Dictionary<CraftSystem, List<CraftGroup>> Catalogues = new();
    private static readonly Dictionary<CraftItem, EquipmentRecipe> EquipmentRows = new();
    private static readonly Dictionary<EquipmentRecipe, CraftItem> EquipmentItems = new();

    internal static void Configure()
    {
        TradeSkillHooks.CatalogueSections = WorkshopActions.Sections;
        TradeSkillHooks.CatalogueGroups = (owner, system) => ClassProfessions.Affected(owner) ? Groups(system) : null;
        TradeSkillHooks.CatalogueAllows = (owner, item) => !ClassProfessions.Affected(owner)
            || EquipmentRows.ContainsKey(item) || UtilityRows.ContainsKey(item) || AllowsStock(item);
        TradeSkillHooks.CatalogueCraft = Craft;
        TradeSkillHooks.CatalogueDetails = Details;
        TradeSkillHooks.CatalogueMaterials = HasMaterials;
        TradeSkillHooks.CatalogueHistory = (owner, item) => !ClassProfessions.Affected(owner) ? null
            : EquipmentCrafting.SelectedRow(item) is { } row ? EquipmentItems.GetValueOrDefault(row)
            : UtilityItems.GetValueOrDefault((item.ItemType, item.NameString ?? ""));
        TradeSkillHooks.CraftBulk = CraftBulk;
    }

    internal static EquipmentRecipe EquipmentRow(CraftItem item) => EquipmentRows.GetValueOrDefault(item);

    private static List<CraftGroup> Groups(CraftSystem system)
    {
        if (Catalogues.TryGetValue(system, out var groups))
        {
            return groups;
        }

        groups = [];
        if (system.MainSkill is SkillName.Blacksmith or SkillName.Fletching or SkillName.Tailoring)
        {
            foreach (var tier in Enum.GetValues<GearTier>())
            {
                AddEquipmentGroup(groups, tier.ToString(), EquipmentCrafting.Recipes.Where(row => row.Skill == system.MainSkill && row.Tier == tier));
            }
        }
        else if (system.MainSkill == SkillName.Tinkering)
        {
            AddEquipmentGroup(groups, "Jewellery", JewelleryCrafting.Recipes);
        }

        AddUtilities(groups, system.MainSkill);
        groups.AddRange(system.CraftGroups.Where(group => group.CraftItems.Any(AllowsStock)));
        Catalogues.Add(system, groups);
        return groups;
    }

    private static void AddEquipmentGroup(List<CraftGroup> groups, string name, IEnumerable<EquipmentRecipe> rows)
    {
        var group = new CraftGroup(name);
        foreach (var row in rows)
        {
            string label = row.Tier == GearTier.Normal ? row.Name : $"{row.Tier} {row.Name}";
            var item = new CraftItem(EquipmentCrafting.Resolve(row.Type), name, label) { ForceNonExceptional = true };
            item.AddSkill(row.Skill, row.RequiredSkill, row.MaxSkill);
            foreach (var ingredient in row.Ingredients)
            {
                item.AddRes(EquipmentCrafting.Resolve(ingredient.Type), EquipmentCrafting.AppearanceName(ingredient.Type),
                    ingredient.Amount, "Missing materials");
            }
            group.AddCraftItem(item);
            EquipmentRows.Add(item, row);
            EquipmentItems.Add(row, item);
        }
        groups.Add(group);
    }

    private static Type PrimaryMaterial(CraftItem item, EquipmentRecipe row, Type selected)
    {
        var required = item.Resources[0].ItemType;
        if (selected == null || JewelleryCrafting.Contains(row))
        {
            return required;
        }
        if (required == typeof(Board) && typeof(Log).IsAssignableFrom(selected))
        {
            return CraftResources.GetInfo(CraftResources.GetFromType(selected))?.ResourceTypes
                .FirstOrDefault(type => typeof(Board).IsAssignableFrom(type)) ?? required;
        }
        return required == typeof(Leather) && typeof(BaseLeather).IsAssignableFrom(selected)
            || required == typeof(IronIngot) && typeof(BaseIngot).IsAssignableFrom(selected) ? selected : required;
    }

    private static CraftMenuDetails Details(Mobile owner, CraftSystem system, CraftItem item, Type selected)
    {
        if (!ClassProfessions.Affected(owner))
        {
            return null;
        }
        if (UtilityRows.TryGetValue(item, out var utility) && item.Skills[0].SkillToMake == system.MainSkill)
        {
            return RecipeDetails(owner, system, item, utility.Minimum, utility.Blueprint, note: utility.Note);
        }
        if (EquipmentRow(item) is not { } row || row.Skill != system.MainSkill)
        {
            return null;
        }
        var material = PrimaryMaterial(item, row, selected);
        double minimum = Math.Max(row.RequiredSkill, EquipmentCrafting.MaterialSkill(system, CraftResources.GetFromType(material)));
        return RecipeDetails(owner, system, item, minimum, RareRecipes.Equipment(row), EquipmentCrafting.AppearanceName(material.Name));
    }

    private static CraftMenuDetails RecipeDetails(Mobile owner, CraftSystem system, CraftItem item, double minimum,
        string blueprint, string material = null, string note = null)
    {
        bool locked = !RareRecipes.Allowed(owner, blueprint, false);
        double chance = locked || owner.Skills[system.MainSkill].Base < minimum
            ? 0 : item.GetSuccessChance(owner, null, system, false, out _);
        return new(minimum, chance, locked, material, note);
    }

    private static bool? HasMaterials(Mobile owner, CraftItem item, Type selected)
    {
        if (owner is not PlayerMobile player || player.Backpack == null) { return false; }
        if (UtilityRows.TryGetValue(item, out var utility)) { return utility.HasInputs(player); }
        if (EquipmentRow(item) is not { } row) { return null; }

        var material = PrimaryMaterial(item, row, selected);
        var source = FindMaterial(owner, material, row.Ingredients[0].Amount);
        return source != null && EquipmentCrafting.CollectInputs(owner, row, material, source.Hue) != null;
    }

    private static bool Craft(Mobile owner, CraftSystem system, CraftItem item, BaseTool tool, Type selected)
    {
        if (!ClassProfessions.Affected(owner) || owner is not PlayerMobile player)
        {
            return false;
        }
        if (UtilityRows.TryGetValue(item, out var utility))
        {
            if (item.Skills[0].SkillToMake != system.MainSkill || !MaterialProcessing.ToolValid(owner, tool)
                || tool.CraftSystem != system || !ClassProfessions.Request(owner, system.MainSkill, tool, true))
            {
                return true;
            }
            if (RareRecipes.Allowed(owner, utility.Blueprint))
            {
                bool started = utility.Start(player, tool);
                CraftItem.ShowCraftMenu(owner, system, tool, started ? null : "Check the ingredients, required skill, and your public workshop.");
            }
            return true;
        }
        if (EquipmentRow(item) is not { } row)
        {
            return false;
        }
        if (row.Skill != system.MainSkill || !MaterialProcessing.ToolValid(owner, tool)
            || tool.CraftSystem != system || !(EquipmentCrafting.Supports(tool) || tool is TinkerTools && JewelleryCrafting.Contains(row))
            || !ClassProfessions.Request(owner, row.Skill, tool, true))
        {
            return true;
        }
        if (!RareRecipes.Allowed(owner, RareRecipes.Equipment(row)))
        {
            CraftItem.ShowCraftMenu(owner, system, tool);
            return true;
        }
        var details = Details(owner, system, item, selected);
        if (details.SuccessChance <= 0)
        {
            CraftItem.ShowCraftMenu(owner, system, tool, $"You need more {ClassProfessions.Name(row.Skill)} skill to craft this with the selected material.");
            return true;
        }
        var material = PrimaryMaterial(item, row, selected);
        var source = FindMaterial(owner, material, row.Ingredients[0].Amount);
        if (EquipmentCrafting.Prepare(row, source) is not { } recipe)
        {
            CraftItem.ShowCraftMenu(owner, system, tool, $"You need {row.Ingredients[0].Amount} {details.PrimaryMaterial} of the same colour.");
            return true;
        }

        recipe.Craft(owner, system, null, tool, source.Hue);
        CraftItem.ShowCraftMenu(owner, system, tool);
        return true;
    }

    private static Item FindMaterial(Mobile owner, Type material, int required)
    {
        var resource = CraftResources.GetFromType(material);
        var byHue = new Dictionary<int, int>();
        foreach (var item in owner.Backpack.FindItemsByType<Item>(true))
        {
            if (item.GetType() != material || !MaterialProcessing.Accessible(owner, item) || EquipmentCrafting.Resource(item) != resource)
            {
                continue;
            }
            int total = byHue.GetValueOrDefault(item.Hue) + item.Amount;
            if (total >= required)
            {
                return item;
            }
            byHue[item.Hue] = total;
        }
        return null;
    }

    internal static bool AllowsStock(CraftItem recipe)
    {
        var output = recipe.ItemType;
        if (!EquipmentCrafting.IsOutput(output) && TailoredLegwear.Contains(output))
            return recipe.Recipe == null && (int)recipe.RequiredExpansion <= (int)Core.Expansion;
        return recipe.Recipe == null && (int)recipe.RequiredExpansion <= (int)Core.Expansion
            && !EquipmentCrafting.IsOutput(output) && !JewelleryCrafting.IsOutput(output) && !CarpentryCrafting.IsOutput(output)
            && (StockOutputs.Contains(output) || CraftTransactions.ToolType(output) || CraftFacilities.Processing(output)
                || output != typeof(RestorationPotion) && typeof(BasePotion).IsAssignableFrom(output));
    }
}
