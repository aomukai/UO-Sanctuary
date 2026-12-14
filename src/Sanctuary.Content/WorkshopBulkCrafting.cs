// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Engines.Craft;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

internal static partial class WorkshopRecipes
{
    private static void CraftBulk(Mobile owner, CraftSystem system, CraftItem item, BaseTool tool, int count)
    {
        if (owner is not PlayerMobile player || !ClassProfessions.Affected(owner) || tool is null || tool.Deleted)
        {
            CraftSingle(owner, system, item, tool);
            CraftItem.ShowCraftMenu(owner, system, tool);
            return;
        }

        Type selected = SelectedResource(owner, system, item);

        if (UtilityRows.TryGetValue(item, out var utility) && item.Skills[0].SkillToMake == system.MainSkill)
        {
            if (!ClassProfessions.Request(player, system.MainSkill, tool, true))
            {
                CraftItem.ShowCraftMenu(owner, system, tool);
                return;
            }
            for (int n = 0; n < count; n++)
            {
                if (!AttemptUtility(player, system, item, tool, utility))
                {
                    break;
                }
            }
        }
        else if (EquipmentRow(item) is { } row && row.Skill == system.MainSkill
            && MaterialProcessing.ToolValid(player, tool) && tool.CraftSystem == system
            && (EquipmentCrafting.Supports(tool) || tool is TinkerTools && JewelleryCrafting.Contains(row)))
        {
            if (!RareRecipes.Allowed(player, RareRecipes.Equipment(row)))
            {
                CraftItem.ShowCraftMenu(owner, system, tool);
                return;
            }
            var details = Details(player, system, item, selected);
            if (details.SuccessChance <= 0)
            {
                CraftItem.ShowCraftMenu(owner, system, tool, $"You need more {ClassProfessions.Name(row.Skill)} skill to craft this with the selected material.");
                return;
            }
            if (!ClassProfessions.Request(player, row.Skill, tool, true))
            {
                CraftItem.ShowCraftMenu(owner, system, tool);
                return;
            }
            for (int n = 0; n < count; n++)
            {
                if (!AttemptEquipment(player, system, item, tool, selected, row))
                {
                    break;
                }
            }
        }
        else
        {
            for (int n = 0; n < count; n++)
            {
                if (!AttemptStock(player, system, item, tool, selected))
                {
                    break;
                }
            }
        }

        CraftItem.ShowCraftMenu(owner, system, tool);
    }

    private static bool AttemptUtility(PlayerMobile player, CraftSystem system, CraftItem item, BaseTool tool, UtilityRow utility)
    {
        var quote = utility.Quote?.Invoke(player, tool);
        if (quote is null)
        {
            return false;
        }
        var request = new CraftTransactions.Request(player, system, item, null, tool, 0);
        switch (quote)
        {
            case CarpentryRequest carpentry:
                request.Carpentry = carpentry;
                break;
            case SurveyRequest survey:
                request.Survey = survey;
                break;
            case InscriptionRequest scribing:
                request.Scribing = scribing;
                break;
            case MealRequest meal:
                request.Meal = meal;
                break;
            case AlchemyRequest alchemy:
                request.Alchemy = alchemy;
                break;
            case FortificationCraftRequest fortification:
                request.Fortification = fortification;
                break;
            case TreasureKeyRequest treasureKey:
                request.TreasureKey = treasureKey;
                break;
        }
        return CraftTransactions.Complete(request);
    }

    private static bool AttemptEquipment(PlayerMobile player, CraftSystem system, CraftItem item, BaseTool tool, Type selected, EquipmentRecipe row)
    {
        var material = PrimaryMaterial(item, row, selected);
        var source = FindMaterial(player, material, row.Ingredients[0].Amount);
        if (source is null)
        {
            return false;
        }
        var prepared = EquipmentCrafting.Prepare(row, source);
        if (prepared is null)
        {
            return false;
        }
        var request = new CraftTransactions.Request(player, system, prepared, null, tool, source.Hue);
        request.Equipment = EquipmentCrafting.Begin(request);
        if (request.Equipment is null)
        {
            return false;
        }
        return CraftTransactions.Complete(request);
    }

    private static bool AttemptStock(PlayerMobile player, CraftSystem system, CraftItem item, BaseTool tool, Type selected)
    {
        if (system.CanCraft(player, tool, item.ItemType) > 0)
        {
            return false;
        }
        if (item.GetSuccessChance(player, selected, system, false, out _) <= 0)
        {
            return false;
        }

        int resources = StockResources(player, item);
        int uses = tool?.UsesRemaining ?? 0;

        int hue = 0, amount = 0;
        TextDefinition message = null;
        if (!item.ConsumeSelectedResources(player, selected, system, -1, ref hue, ref amount, ConsumeType.None, ref message)
            || !item.ConsumeAttributes(player, ref message, false))
        {
            return false;
        }

        var quality = 1;
        item.CheckSkills(player, selected, system, ref quality, out _, false);

        if (typeof(CustomCraft).IsAssignableFrom(item.ItemType))
        {
            try
            {
                item.ItemType.CreateInstance<CustomCraft>(player, item, system, selected, tool, quality)?.EndCraftAction();
            }
            catch (Exception)
            {
            }
            return StockConsumed(player, item, tool, resources, uses);
        }

        var context = system.GetContext(player);
        if (context is null)
        {
            return false;
        }
        bool makersMark = quality == 2 && player.Skills[system.MainSkill].Base >= 100.0 && item.IsMarkable(item.ItemType);
        if (context.MarkOption == CraftMarkOption.DoNotMark)
        {
            makersMark = false;
        }

        item.CompleteCraft(quality, makersMark, player, system, selected, tool, null);
        return StockConsumed(player, item, tool, resources, uses);
    }

    private static int StockResources(Mobile owner, CraftItem item)
    {
        int total = 0;
        foreach (var resource in item.Resources)
        {
            total += owner.Backpack.GetAmount(resource.ItemType);
        }
        return total;
    }

    private static bool StockConsumed(Mobile owner, CraftItem item, BaseTool tool, int resources, int uses) =>
        StockResources(owner, item) != resources || (tool?.UsesRemaining ?? 0) != uses;

    // Mirrors CraftGump.MakeItem for players the craft system does not manage.
    private static void CraftSingle(Mobile owner, CraftSystem system, CraftItem item, BaseTool tool)
    {
        if (!TradeSkillHooks.OffersRecipe(owner, item))
        {
            return;
        }
        Type resource = SelectedResource(owner, system, item);
        if (TradeSkillHooks.CatalogueCraft?.Invoke(owner, system, item, tool, resource) == true)
        {
            return;
        }
        int num = system.CanCraft(owner, tool, item.ItemType);
        if (num > 0)
        {
            owner.SendGump(new CraftGump(owner, system, tool, num));
        }
        else
        {
            system.CreateItem(owner, item.ItemType, resource, tool, item);
        }
    }

    // Mirrors the internal CraftGump.SelectedResource with public members.
    private static Type SelectedResource(Mobile owner, CraftSystem system, CraftItem item)
    {
        var context = system.GetContext(owner);
        var resources = item.UseSubRes2 ? system.CraftSubRes2 : system.CraftSubRes;
        int index = item.UseSubRes2 ? context?.LastResourceIndex2 ?? -1 : context?.LastResourceIndex ?? -1;
        return index >= 0 && index < resources.Count ? resources.GetAt(index).ItemType : null;
    }
}