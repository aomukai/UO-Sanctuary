// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Engines.Craft;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

internal static class WorkshopActions
{
    internal static void OpenBook(PlayerMobile player, BaseTool tool)
    {
        if (player?.NetState is not { Running: true } || !ClassProfessions.Ready(player)
            || !ProfessionPractice.HasTool(player, tool))
            return;

        player.CloseGump<ProfessionPracticeGump>();
        if (EquipmentRepairs.DedicatedTool(tool))
            RepairGump.Target(player, tool, null);
        else
            CraftItem.ShowCraftMenu(player, tool.CraftSystem, tool);
    }

    internal static CraftMenuSection[] Sections(Mobile from, BaseTool tool)
    {
        if (from is not PlayerMobile player || !ClassProfessions.Affected(player) || tool?.CraftSystem == null)
            return [];

        var skill = tool.CraftSystem.MainSkill;
        Action Use(Action select, bool requiresProfession = false) => () =>
        {
            if (ClassProfessions.Ready(player) && ProfessionPractice.HasTool(player, tool) && tool.IsAccessibleTo(player)
                && (!requiresProfession || ClassProfessions.Request(player, skill, tool, true)))
                select();
        };

        var sections = new List<CraftMenuSection>();
        var actions = new List<CraftMenuEntry>();
        if (tool is ImbuingLadle ladle)
        {
            sections.Add(new("Imbuing recipes", ImbuingRecipes.All.Select(recipe =>
                new CraftMenuEntry($"{recipe.Name} ({recipe.Gem})", Use(() => EssenceGump.SelectBase(player, ladle, recipe), true),
                    $"{recipe.Bases}. {recipe.Stats[0].Label.TrimStart('%', ' ')}.")).ToArray()));
            actions.Add(new("Imbue white base", Use(() => EssenceGump.SelectBase(player, ladle), true)));
            actions.Add(new("Salvage with matching tool", Use(() => EssenceGump.SelectSalvage(player))));
        }
        if (tool is ScribesPen pen)
            actions.Add(new("Craft rune from mould", Use(() => RuneCraftGump.Target(player, pen))));
        if (tool is TinkerTools tinker)
        {
            actions.Add(new("Add one socket", Use(() => SocketGump.Target(player, tinker)), "Failure destroys the selected gear. Review the quote before confirming."));
            actions.Add(new("Upgrade matching gems", Use(() => GemUpgradeGump.Target(player, tinker))));
        }
        if (MaterialProcessing.Supports(tool))
            actions.Add(new("Process materials into scraps", Use(() => ProcessingGump.Target(player, tool))));
        if (EquipmentSalvage.Supports(tool))
            actions.Add(new("Salvage equipment", Use(() => EssenceGump.TargetSalvage(player, tool))));
        if (EquipmentRepairs.RepairTool(tool))
            actions.Add(new("Repair / recharge equipment", Use(() => RepairGump.Target(player, tool, null))));

        if (ProfessionPractice.Band(player.Skills[skill].BaseFixedPoint) >= 0)
            sections.Add(new("Practice", [], Use(() => ProfessionPracticeGump.DisplayTo(player, tool), true)));
        if (actions.Count > 0)
            sections.Add(new("Workshop actions", actions.ToArray()));
        return sections.ToArray();
    }
}
