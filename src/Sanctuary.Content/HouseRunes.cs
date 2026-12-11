// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Multis;
using Server.Network;
using CalcMoves = Server.Movement.Movement;

namespace Sanctuary;

/// <summary>
/// A recall rune bound to a house. It waits outside the front door from the moment the house is
/// acquired, and an owner who opens a door of a house that has none receives one there as well.
/// Recalling from it lands on the doorstep tile, mirroring RecallRune.Mark's convention.
/// </summary>
[SerializationGenerator(0)]
public partial class HouseRune : RecallRune
{
    public HouseRune()
    {
    }

    internal void Bind(BaseHouse house, Point3D doorstep)
    {
        var name = house.Sign?.Name?.Trim();
        Description = string.IsNullOrEmpty(name) ? "an unnamed house" : name;
        House = house;
        Target = doorstep;
        TargetMap = house.Map;
        Marked = true;
    }

    // The rune lies outside for the house to see, but only its access list may carry it away.
    public override bool CheckLift(Mobile from, Item item, ref LRReason reject) =>
        Parent != null
            ? base.CheckLift(from, item, ref reject)
            : House is null || House.HasAccess(from);
}

internal static class HouseRunes
{
    private const int ScanRadius = 14;

    private static readonly Direction[] DoorDirections = { Direction.North, Direction.South, Direction.East, Direction.West };

    /// <summary>
    /// Raises when a house passes from no one to someone: a town-house purchase, a transfer into
    /// ownership or a grant. Houses whose owner is assigned inside the constructor raise nothing and
    /// wait for GrantOnDoorOpen instead.
    /// </summary>
    internal static void GrantOnAcquisition(BaseHouse house)
    {
        if (house?.Deleted != false || house.Owner == null || HasBoundRune(house))
        {
            return;
        }

        Create(house);
    }

    /// <summary>
    /// Opening a closed door of one's own house is when a missing rune is noticed, and the moment a
    /// house placed before runes existed first receives one. A world-bound rune not sitting at the
    /// doorstep walks back out there on that same opening instead of suppressing grants forever.
    /// </summary>
    internal static void GrantOnDoorOpen(PlayerMobile player, BaseHouseDoor door)
    {
        if (door.FindHouse() is not { Deleted: false } house || !house.IsOwner(player))
        {
            return;
        }

        if (!HasBoundRune(house))
        {
            Create(house);
            return;
        }

        RelocateMisplacedRune(house, player);
    }

    // A world-bound rune off the doorstep -- a grant from before the anchor, or a spot an owner lifted
    // it back up onto -- stays bound while nobody can see it; a door opening walks it to the front step.
    private static void RelocateMisplacedRune(BaseHouse house, PlayerMobile player)
    {
        HouseRune rune = null;

        if (house.Map is { } map && map != Map.Internal)
        {
            var bounds = new Rectangle2D(house.X - ScanRadius, house.Y - ScanRadius, ScanRadius * 2 + 1, ScanRadius * 2 + 1);

            foreach (var candidate in map.GetItemsInBounds<HouseRune>(bounds))
            {
                if (!candidate.Deleted && candidate.Parent == null && candidate.House?.Serial == house.Serial)
                {
                    rune = candidate;
                    break;
                }
            }
        }

        if (rune is null || !TryFindDoorstep(house, out var doorstep) || doorstep == rune.Location)
        {
            return;
        }

        rune.MoveToWorld(doorstep, house.Map);
        player.SendMessage("The house rune for thy home waits at its doorstep.");
    }

    private static void Create(BaseHouse house)
    {
        var rune = new HouseRune();

        if (TryFindDoorstep(house, out var doorstep))
        {
            rune.Bind(house, doorstep);
            rune.MoveToWorld(doorstep, house.Map);
            return;
        }

        // Nothing clear outside: keep the rune with its owner rather than dropping it blind. A later
        // door opening finds no bound rune and tries the doorstep again.
        if (house.Owner is { Alive: true } owner && owner.Backpack is { } pack &&
            pack.TotalWeight + rune.TotalWeight <= pack.MaxWeight)
        {
            rune.Bind(house, house.BanLocation);
            pack.AddItem(rune);
            owner.SendMessage("A house rune for thy home rests in thy pack.");
            return;
        }

        // No pack to hold it either: leave it at the ban tile so the rune is never simply lost.
        rune.Bind(house, house.BanLocation);
        rune.MoveToWorld(house.BanLocation, house.Map);
    }

    private static bool TryFindDoorstep(BaseHouse house, out Point3D doorstep)
    {
        // RecallRune.Mark convention: the tile just outside a door of the house, one step past the threshold.
        if (house.Map is { } map && map != Map.Internal)
        {
            foreach (var door in house.Doors?.OfType<BaseHouseDoor>() ?? Enumerable.Empty<BaseHouseDoor>())
            {
                var threshold = DoorwayTraversal.DoorThreshold(door);

                foreach (var direction in DoorDirections)
                {
                    if (!DoorwayTraversal.LeadsOutdoors(map, threshold, direction))
                    {
                        continue;
                    }

                    var step = threshold;
                    CalcMoves.Offset(direction, ref step);

                    if (TrySpot(step, house, out doorstep, radius: 2))
                    {
                        return true;
                    }
                }
            }
        }

        // Houses whose doors face away from open ground keep the ring around their ban tile.
        var ban = house.BanLocation;
        if (TrySpot(new Point3D(ban.X, ban.Y + 2, ban.Z), house, out doorstep))
        {
            return true;
        }

        // Houses whose signs stand apart from the ban tile get theirs beside the sign instead.
        if (house.Sign is { } sign && TrySpot(sign.Location, house, out doorstep, radius: 2))
        {
            return true;
        }

        doorstep = Point3D.Zero;
        return false;
    }

    private static bool TrySpot(Point3D center, BaseHouse house, out Point3D spot, int radius = 3)
    {
        var map = house.Map;
        if (map == null || map == Map.Internal)
        {
            spot = Point3D.Zero;
            return false;
        }

        for (var ring = 0; ring <= radius; ring++)
        {
            for (var dx = -ring; dx <= ring; dx++)
            {
                for (var dy = -ring; dy <= ring; dy++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                    {
                        continue;
                    }

                    var candidate = new Point3D(center.X + dx, center.Y + dy, center.Z);

                    if (map.CanFit(candidate, 16))
                    {
                        spot = candidate;
                        return true;
                    }
                }
            }
        }

        spot = Point3D.Zero;
        return false;
    }

    private static bool HasBoundRune(BaseHouse house)
    {
        if (house.Map is { } map && map != Map.Internal)
        {
            var bounds = new Rectangle2D(house.X - ScanRadius, house.Y - ScanRadius, ScanRadius * 2 + 1, ScanRadius * 2 + 1);
            foreach (var rune in map.GetItemsInBounds<RecallRune>(bounds))
            {
                if (!rune.Deleted && rune.House?.Serial == house.Serial)
                {
                    return true;
                }
            }
        }

        var owner = house.Owner;
        if (owner is { Deleted: false })
        {
            if (owner.Backpack is { } pack && HasBoundRuneIn(pack, house))
            {
                return true;
            }

            if (owner.FindBankNoCreate() is { } bank && HasBoundRuneIn(bank, house))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasBoundRuneIn(Container container, BaseHouse house)
    {
        foreach (var rune in container.FindItemsByType<RecallRune>())
        {
            if (!rune.Deleted && rune.House?.Serial == house.Serial)
            {
                return true;
            }
        }

        return false;
    }
}