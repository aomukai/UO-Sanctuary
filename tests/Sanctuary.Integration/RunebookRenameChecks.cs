// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using Server;
using Server.Gumps;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary.Integration;

public static class RunebookRenameChecks
{
    private const string Label = "大向城 – Home";
    private const string Marker = "runebook-rename-fixture.txt";
    private static readonly Point3D Destination = new(1440, 1553, 32);
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(RunebookRenameChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("runebook-rename-check",
        "Verify rename in the Rune Details gump (disposable shard only)", _ => Core.LoopContext.Post(() =>
        {
            if (File.Exists(Marker)) { Run(ReadBack); return; }
            FixtureNetwork.Connected("runebook-rename-check", state => Run(() => Seed(state)));
        }));

    private static void Run(Action check)
    {
        try { check(); Log.Information("{Check}: passed", "runebook-rename-check"); }
        catch (Exception e) { Log.Error(e, "{Check}: failed", "runebook-rename-check"); }
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }

    private static void Click(PlayerMobile player, int button) => player.FindGump<RunebookGump>()
        .OnResponse(player.NetState, new RelayInfo(button, [], [], [], []));

    private static void Seed(NetState state)
    {
        var player = new PlayerMobile { Player = true, Body = 0x190, Name = "RenameFixture" };
        FixtureNetwork.Authenticate(state, player, "renamerune");
        player.AddItem(new Backpack());
        player.MoveToWorld(Destination, Map.Trammel);
        var book = new Runebook();
        player.Backpack.DropItem(book);
        var entry = new RunebookEntry(book, Destination, Map.Trammel, "Original", mountedTravel: RuneMountTravel.Allowed);
        var second = new RunebookEntry(book, Destination, Map.Trammel, "Second");
        book.Entries.AddRange([entry, second]);
        book.Default = entry;
        book.SendGumpTo(player);
        Click(player, 4); // first rune's Details
        Click(player, 3); // same slot's Rename Rune action
        Require(player.Prompt != null, "Details action did not open a prompt");
        player.Prompt.OnResponse(player, " \t ");
        Require(entry.Description == "Original", "Blank name was accepted");
        Click(player, 3);
        player.Prompt.OnCancel(player);
        Require(entry.Description == "Original", "Cancel changed the rune");
        Click(player, 3);
        var stale = player.Prompt;
        book.Entries.Reverse();
        stale.OnResponse(player, "wrong rune");
        Require(entry.Description == "Original" && second.Description == "Second", "Stale prompt changed a rune");
        book.Entries.Reverse();
        book.SendGumpTo(player);
        Click(player, 4); Click(player, 3);
        player.Prompt.OnResponse(player, "  " + Label + "  ");
        Check(book);
        Require(!player.Backpack.FindItemsByType<RecallRune>().GetEnumerator().MoveNext(), "Rename created a loose rune");
        File.WriteAllText(Marker, book.Serial.Value.ToString());
    }

    private static void ReadBack() => Check((Runebook)World.FindItem((Serial)uint.Parse(File.ReadAllText(Marker))));

    private static void Check(Runebook book)
    {
        Require(book.Entries.Count == 2 && book.Entries[1].Description == "Second", "Rename changed other entries");
        var rune = book.Entries[0];
        Require(rune.Description == Label && rune.Location == Destination && rune.Map == Map.Trammel
            && rune.MountedTravel == RuneMountTravel.Allowed && book.Default == rune,
            "Name, destination or default was not preserved");
    }
}
