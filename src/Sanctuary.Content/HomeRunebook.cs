// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Multis;
using Server.Network;
using Server.Spells;

namespace Sanctuary;

// Keep the old item type loadable on shards that ran the doorstep-rune preview.
[SerializationGenerator(0)]
public partial class HouseRune : RecallRune
{
    public HouseRune() { }

    public override bool CheckLift(Mobile from, Item item, ref LRReason reject) =>
        Parent != null ? base.CheckLift(from, item, ref reject) : House is null || House.HasAccess(from);
}

internal static class HomeRunebook
{
    internal static void OnSignUse(PlayerMobile player, HouseSign sign)
    {
        if (sign.Owner is not { Deleted: false, Owner: not null } house || !player.Alive || !house.IsOwner(player)
            || player.Map != sign.Map || !player.InRange(sign.GetWorldLocation(), 2))
            return;

        var books = new List<Runebook>();
        if (player.Backpack is { } pack)
        {
            foreach (var book in pack.FindItemsByType<Runebook>())
                if (!book.IsLockedDown)
                    books.Add(book);
        }
        if (books.Count == 0)
        {
            player.SendMessage("Carry a runebook in thy backpack to record thy home.");
            return;
        }

        var center = house.BanLocation;
        // A passerby blocking the usual tile must not cause a second Home mark.
        if (books.Any(book => book.Entries.Any(entry => entry.Description == "Home" && entry.Map == house.Map
                && entry.Location.Z == center.Z && Math.Abs(entry.Location.X - center.X) <= 4
                && Math.Abs(entry.Location.Y - center.Y) <= 4 && !SpellHelper.CheckMulti(entry.Location, house.Map))))
        {
            player.SendMessage("A rune to this destination is already in thy runebook.");
            return;
        }

        if (!TryLanding(player, house, out var landing))
        {
            player.SendMessage("There is no clear recall destination outside this house.");
            return;
        }

        bool IsDestination(RunebookEntry entry) => entry.Map == house.Map && entry.Location == landing;
        if (books.Any(book => book.Entries.Any(IsDestination)))
        {
            player.SendMessage("A rune to this destination is already in thy runebook.");
            return;
        }

        var target = books.FirstOrDefault(book => book.Entries.Any(entry => entry.House == house))
            ?? books.FirstOrDefault(book => book.Description == "Iolo's Runebook") ?? books[0];
        // A normal map/location entry survives save/reload. House-linked entries instead
        // serialize only the house reference, which Sanctuary's free recall does not use.
        var home = new RunebookEntry(target, landing, house.Map, "Home", mountedTravel: RuneMountTravel.DismountRequired);
        foreach (var book in books)
        {
            var previousDefault = book.Default;
            var removed = book.Entries.RemoveAll(entry => entry.House == house);
            if (book == target)
                book.Entries.Add(home);
            if (removed == 0 && book != target)
                continue;
            book.Default = previousDefault?.House == house ? (book == target ? home : null) : previousDefault;
            book.MarkDirty();
            book.InvalidateProperties();
        }
        player.SendMessage("Home has been recorded in thy runebook.");
    }

    private static bool TryLanding(PlayerMobile player, BaseHouse house, out Point3D landing)
    {
        var map = house.Map;
        var center = house.BanLocation;
        if (map != null && map != Map.Internal)
        {
            for (var ring = 0; ring <= 4; ring++)
            for (var dy = -ring; dy <= ring; dy++)
            for (var dx = -ring; dx <= ring; dx++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                    continue;
                var spot = new Point3D(center.X + dx, center.Y + dy, center.Z);
                if (spot.X >= 0 && spot.X < map.Width && spot.Y >= 0 && spot.Y < map.Height
                    && map.CanSpawnMobile(spot) && !SpellHelper.CheckMulti(spot, map)
                    && SpellHelper.CheckTravel(player, map, spot, TravelCheckType.RecallTo, out _))
                {
                    landing = spot;
                    return true;
                }
            }
        }
        landing = default;
        return false;
    }
}
