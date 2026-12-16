// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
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
        "paired-visual <north|northeast|east|southeast|south|southwest|west|northwest> <none|book|wandonly|wand|swordonly|sword|staffonly|staff>",
        args => Core.LoopContext.Post(() => Run(args))
    );

    private static void Run(string args)
    {
        var parts = args.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            Console.WriteLine("paired-visual: usage <north|east|south|west> <none|book|wandonly|wand|swordonly|sword|staffonly|staff>");
            return;
        }

        var player = World.Mobiles.Values.OfType<PlayerMobile>().FirstOrDefault(p => p.NetState != null);
        if (player == null)
        {
            Console.WriteLine("paired-visual: no connected player");
            return;
        }

        player.Frozen = true;
        player.Str = 100;
        player.Dex = 100;
        player.Int = 100;
        var nearby = new List<Mobile>();
        foreach (var mobile in player.Map.GetMobilesInRange(player.Location, 64))
        {
            nearby.Add(mobile);
        }

        Console.WriteLine($"paired-visual: conversation={ScriptedDialogue.HasConversation(player)}");
        foreach (var mobile in nearby)
        {
            if (mobile != player)
            {
                ScriptedDialogue.CloseForSpeaker(player, mobile.Serial);
                mobile.Delete();
            }
        }
        Console.WriteLine($"paired-visual: conversation-after={ScriptedDialogue.HasConversation(player)}");

        player.LightLevel = 0;
        LightCycle.LevelOverride = 0;
        player.CheckLightLevels(true);
        player.Direction = parts[0].ToLowerInvariant() switch
        {
            "north" => Direction.North,
            "northeast" => Direction.Right,
            "east" => Direction.East,
            "southeast" => Direction.Down,
            "south" => Direction.South,
            "southwest" => Direction.Left,
            "west" => Direction.West,
            "northwest" => Direction.Up,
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
            case "wandonly":
                Equip(player, new InfernalWand());
                break;
            case "wand":
                Equip(player, new InfernalWand());
                Equip(player, new InfernalLedger());
                break;
            case "swordonly":
                Equip(player, new Broadsword());
                break;
            case "sword":
                Equip(player, new Broadsword());
                Equip(player, new InfernalLedger());
                break;
            case "staffonly":
                Equip(player, new GnarledStaff());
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

        var primary = player.Items.FirstOrDefault(i => i.Layer == Layer.OneHanded);
        var off = player.Items.FirstOrDefault(i => i.Layer == Layer.TwoHanded);
        Console.WriteLine($"paired-visual: {parts[0]} {parts[1]} primary={primary?.GetType().Name} primaryAnim=0x{primary?.ItemData.Animation ?? 0:X} off={off?.GetType().Name} offLayer={off?.Layer}");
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
