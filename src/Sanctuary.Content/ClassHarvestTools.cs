// SPDX-License-Identifier: GPL-3.0-or-later
using Server;
using Server.Engines.Harvest;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

// Quick-slot utilities for every class: picks and axes start their harvest system on use, like CorpseSkinning.UseBlade.
internal static class ClassHarvestTools
{
    internal static bool Use(PlayerMobile player, SkillName skill)
    {
        // Mining takes a pick (Mining.System); lumbering takes an axe (Lumberjacking.System). Shovels are not axes.
        bool Usable(BaseWeapon weapon) => !weapon.Deleted && weapon.IsAccessibleTo(player) && weapon.CheckItemUse(player)
            && weapon is BaseAxe axe && axe.UsesRemaining > 0
            && (skill == SkillName.Mining ? axe.HarvestSystem is Mining : axe.HarvestSystem is Lumberjacking);

        BaseWeapon Equipped(Layer layer) =>
            player.FindItemOnLayer(layer) is BaseWeapon weapon && Usable(weapon) ? weapon : null;
        var tool = Equipped(Layer.OneHanded) ?? Equipped(Layer.TwoHanded)
            ?? player.Backpack?.FindItemByType<BaseWeapon>(true, Usable);
        if (tool == null)
        {
            player.SendMessage(skill == SkillName.Mining
                ? "Mining requires a mining pick in your hands or backpack."
                : "Lumberjacking requires a hatchet in your hands or backpack.");
            return false;
        }

        if (player.AccessLevel < AccessLevel.Counselor && Core.TickCount < player.NextActionTime)
        {
            player.SendActionMessage();
            return false;
        }
        player.Use(tool);
        player.NextActionTime = Core.TickCount + Mobile.ActionDelay;
        return player.Target != null;
    }
}