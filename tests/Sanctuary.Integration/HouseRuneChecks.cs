// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Multis;

namespace Sanctuary.Integration;

/// <summary>
/// Disposable effect probe for house runes: grants through both entry points on every owned house,
/// verifies binding, placement and uniqueness, exercises the lift gate, then removes what it created.
/// Usage: house-rune-check
/// </summary>
public static class HouseRuneChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(HouseRuneChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("house-rune-check",
        "Verify house rune granting on every owned house: house-rune-check", _ => Core.LoopContext.Post(() =>
        {
            try
            {
                Check();
                Log.Information("house-rune-check: passed");
            }
            catch (Exception error)
            {
                Log.Error(error, "house-rune-check: failed");
            }
        }));

    private static void Require(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    private static MethodInfo Find(string name)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException loaded)
            {
                types = loaded.Types.Where(t => t != null).ToArray();
            }

            var method = types.FirstOrDefault(t => t.Name == "HouseRunes")
                ?.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static);
            if (method != null) { return method; }
        }

        throw new InvalidOperationException($"HouseRunes.{name} not found");
    }

    private static void Check()
    {
        var acquire = Find("GrantOnAcquisition");
        var openDoor = Find("GrantOnDoorOpen");

        var houses = World.Items.Values.OfType<BaseHouse>()
            .Where(h => !h.Deleted && h.Owner is { Deleted: false })
            .ToList();

        Require(houses.Count > 0, "no owned houses to probe");

        foreach (var house in houses)
        {
            var owner = house.Owner;
            var label = $"{house.Sign?.Name ?? "unnamed"} @ {house.Map},{house.X},{house.Y}";
            var before = BoundRunes(house).Select(r => r.Serial.Value).ToHashSet();

            acquire.Invoke(null, new object[] { house });
            var created = BoundRunes(house).Where(r => !before.Contains(r.Serial.Value)).ToList();
            Require(created.Count <= 1, $"acquisition granted more than one rune for {label}");

            if (before.Count > 0)
            {
                Require(created.Count == 0, $"acquisition duplicated the bound rune of {label}");
            }
            else
            {
                Require(created.Count == 1, $"acquisition granted no rune for {label}");
                Verify(created[0], house);
            }

            acquire.Invoke(null, new object[] { house });
            Require(BoundRunes(house).Count(r => !before.Contains(r.Serial.Value)) == created.Count,
                $"acquisition was not idempotent for {label}");

            // A world-bound rune off the doorstep suppresses grants where nobody can see it; a door
            // opening must walk it to the anchor instead of leaving the house stuck.
            if (before.Count > 0 && owner is PlayerMobile opener)
            {
                var buried = BoundRunes(house).FirstOrDefault(r => r.Parent is null);
                var door = house.Doors?.OfType<BaseHouseDoor>().FirstOrDefault();

                if (buried is not null && door != null)
                {
                    var locate = Find("TryFindDoorstep");
                    var args = new object[] { house, default(Point3D) };
                    Require((bool)locate.Invoke(null, args), $"no doorstep anchor for {label}");
                    var target = (Point3D)args[1];

                    openDoor.Invoke(null, new object[] { opener, door });
                    Require(BoundRunes(house).Count == before.Count, $"relocated rune duplicated for {label}");
                    var moved = BoundRunes(house).Single(r => r.Serial.Value == buried.Serial.Value);

                    if (target == buried.Location)
                    {
                        Require(moved.Location == target, $"door opening moved the placed rune of {label} off its anchor");
                    }
                    else
                    {
                        Require(moved.Location == target, $"misplaced rune of {label} was not walked to the doorstep");
                        Verify(moved, house);
                    }
                }
            }

            // The door entry point only has something to grant while no rune is bound, so clear what
            // acquisition made first.
            foreach (var rune in created) { rune.Delete(); }

            if (before.Count == 0)
            {
                if (owner is not PlayerMobile mobile)
                {
                    Log.Information("house-rune-check: {Label} door phase skipped (owner is not a player mobile)", label);
                }
                else
                {
                    var door = house.Doors?.OfType<BaseHouseDoor>().FirstOrDefault();
                    if (door == null)
                    {
                        Log.Information("house-rune-check: {Label} door phase skipped (house has no doors)", label);
                    }
                    else
                    {
                        openDoor.Invoke(null, new object[] { mobile, door });
                        var granted = BoundRunes(house).Where(r => !before.Contains(r.Serial.Value)).ToList();
                        Require(granted.Count == 1, $"opening the door granted no rune for {label}");
                        Verify(granted[0], house);
                        granted[0].Delete();
                    }
                }
            }

            foreach (var rune in BoundRunes(house).Where(r => !before.Contains(r.Serial.Value))) { rune.Delete(); }
            Require(BoundRunes(house).All(r => before.Contains(r.Serial.Value)), $"probe left a rune behind for {label}");

            Log.Information("house-rune-check: {Label} verified", label);
        }
    }

    private static List<RecallRune> BoundRunes(BaseHouse house)
    {
        var runes = new List<RecallRune>();

        if (house.Map is { } map && map != Map.Internal)
        {
            foreach (var rune in map.GetItemsInBounds<RecallRune>(new Rectangle2D(house.X - 14, house.Y - 14, 29, 29)))
            {
                if (!rune.Deleted && rune.House?.Serial == house.Serial) { runes.Add(rune); }
            }
        }

        var owner = house.Owner;
        if (owner is { Deleted: false })
        {
            Collect(owner.Backpack, runes, house);
            Collect(owner.FindBankNoCreate(), runes, house);
        }

        return runes;
    }

    private static void Collect(Container container, List<RecallRune> into, BaseHouse house)
    {
        if (container == null) { return; }

        foreach (var rune in container.FindItemsByType<RecallRune>())
        {
            if (!rune.Deleted && rune.House?.Serial == house.Serial) { into.Add(rune); }
        }
    }

    private static void Verify(RecallRune rune, BaseHouse house)
    {
        Require(rune.House?.Serial == house.Serial, "granted rune is not bound to its house");
        Require(rune.Marked, "granted rune is not marked");
        Require(rune.TargetMap == house.Map, "granted rune targets the wrong map");

        if (rune.Parent is null)
        {
            Require(rune.Map == house.Map, "granted rune landed off the house's map");

            var nearBan = Math.Abs(rune.Z - house.BanLocation.Z) <= 4 &&
                Math.Abs(rune.X - house.BanLocation.X) + Math.Abs(rune.Y - house.BanLocation.Y) <= 12;
            var nearSign = house.Sign is { } sign && !sign.Deleted &&
                Math.Abs(rune.Z - sign.Z) <= 4 &&
                Math.Abs(rune.X - sign.X) + Math.Abs(rune.Y - sign.Y) <= 8;
            var nearDoor = false;
            foreach (var door in house.Doors?.OfType<BaseHouseDoor>() ?? Enumerable.Empty<BaseHouseDoor>())
            {
                if (Math.Abs(rune.Z - door.Z) <= 4 && Math.Abs(rune.X - door.X) + Math.Abs(rune.Y - door.Y) <= 6)
                {
                    nearDoor = true;
                    break;
                }
            }
            Require(nearBan || nearSign || nearDoor, "granted rune landed away from the front of the house");

            var stranger = new PlayerMobile { Name = "HouseRuneCheck", Body = 0x190 };
            try
            {
                Require(!rune.CheckLift(stranger), "a stranger could lift the house rune");
            }
            finally
            {
                stranger.Delete();
            }

            Require(rune.CheckLift(house.Owner), "the owner could not lift the house rune");
        }
    }
}