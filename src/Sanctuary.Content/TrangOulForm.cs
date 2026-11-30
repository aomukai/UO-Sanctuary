// SPDX-License-Identifier: GPL-3.0-or-later
using System.Runtime.CompilerServices;
using Server;
using Server.Mobiles;
using Server.Spells;
using Server.Spells.Necromancy;

namespace Sanctuary;

internal static class TrangOulForm
{
    private sealed record Appearance(Body PreviousBody, int PreviousHue, int LichBody, int LichHue);
    private static readonly ConditionalWeakTable<PlayerMobile, Appearance> _appearances = new();

    internal static bool IsLichState(NamedProperty property) =>
        property.Code == "state" && property.Parameter?.ToString() == "monsterset";

    internal static void Refresh(PlayerMobile player)
    {
        if (World.Loading)
            return;
        if (player is not { Alive: true, Deleted: false } || !ClassCombat.Enabled(player) || !NamedGear.LichFormActive(player))
        {
            Remove(player);
            return;
        }
        if (_appearances.TryGetValue(player, out var appearance) && player.BodyMod == appearance.LichBody)
            return;

        _appearances.Remove(player);
        TransformationSpellHelper.RemoveContext(player, true);
        var lich = new LichFormSpell(player);
        _appearances.Add(player, new(player.BodyMod, player.HueMod, lich.Body, lich.Hue));
        if (player.Mount is { } mount)
            mount.Rider = null;
        player.BodyMod = lich.Body;
        player.HueMod = lich.Hue;
        lich.DoEffect(player);
    }

    internal static void Remove(PlayerMobile player)
    {
        if (!_appearances.TryGetValue(player, out var appearance))
            return;
        _appearances.Remove(player);
        if (player.BodyMod == appearance.LichBody)
        {
            player.BodyMod = player.Alive ? appearance.PreviousBody : 0;
            if (player.HueMod == appearance.LichHue)
                player.HueMod = player.Alive ? appearance.PreviousHue : -1;
        }
    }
}
