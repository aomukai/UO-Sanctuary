// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary.Integration;

/// <summary>
/// Disposable-world fixture for the Warlock paired-hand world rendering probe. Equips the
/// connected player with a two-hander + ledger, a one-hander + ledger, a lone ledger or nothing,
/// then sets the facing. The client-side renderer supplies the animation frame under test.
/// </summary>
public static class PairedVisualProbe
{
    public static void Configure() => ConsoleInputHandler.RegisterCommand(
        "paired-visual",
        "paired-visual <north|east|south|west> <none|book|wand|staff>",
        args => Core.LoopContext.Post(() => Run(args))
    );

    private static void Run(string args)
    {
        var parts = args.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            Console.WriteLine("paired-visual: usage <north|east|south|west> <none|book|wand|staff>");
            return;
        }

        var player = World.Mobiles.Values.OfType<PlayerMobile>().FirstOrDefault(p => p.NetState != null);
        if (player == null)
        {
            Console.WriteLine("paired-visual: no connected player");
            return;
        }

        player.LightLevel = 0;
        LightCycle.LevelOverride = 0;
        player.CheckLightLevels(true);
        player.Direction = parts[0].ToLowerInvariant() switch
        {
            "north" => Direction.North,
            "east" => Direction.East,
            "south" => Direction.South,
            "west" => Direction.West,
            _ => player.Direction,
        };

        foreach (var item in player.Items.Where(i => i.Layer is Layer.OneHanded or Layer.TwoHanded).ToArray())
        {
            player.AddToBackpack(item);
        }

        switch (parts[1].ToLowerInvariant())
        {
            case "book":
                Equip(player, new InfernalLedger());
                break;
            case "wand":
                Equip(player, new InfernalWand());
                Equip(player, new InfernalLedger());
                break;
            case "staff":
                Equip(player, new GnarledStaff());
                Equip(player, new InfernalLedger());
                break;
        }

        if (parts.Length > 2 && parts[2].Equals("walk", StringComparison.OrdinalIgnoreCase))
        {
            player.Animate(1, 0, 0, true, true, 0);
        }
        else
        {
            player.Animate(4, 1, 1, true, false, 0);
        }

        Console.WriteLine($"paired-visual: {parts[0]} {parts[1]} primary={player.Items.FirstOrDefault(i => i.Layer == Layer.OneHanded)?.GetType().Name} off={player.Items.FirstOrDefault(i => i.Layer == Layer.TwoHanded)?.GetType().Name}");
    }

    private static void Equip(PlayerMobile player, Item item)
    {
        player.AddToBackpack(item);
        if (!player.EquipItem(item))
        {
            Console.WriteLine($"paired-visual: could not equip {item.GetType().Name}");
        }
    }
}
