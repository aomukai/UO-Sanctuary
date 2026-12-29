using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Server;
using Server.Commands;
using Server.Gumps;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary.Integration;

public static class HealerCampChecks
{
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(HealerCampChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "healer-camp-check.json");

    public static void Configure()
    {
        Register("healer-camp-check", Check);
        Register("healer-camp-reload-check", Reload);
    }

    private static void Register(string command, Action action) => ConsoleInputHandler.RegisterCommand(command,
        "Healer camp placement, dressing and resurrection", _ => Core.LoopContext.Post(() =>
        {
            try
            {
                action();
                _logger.Information("{Command}: passed", command);
            }
            catch (Exception error)
            {
                _logger.Error(error, "{Command}: failed", command);
            }
        }));

    private static void Require(bool value, string reason)
    {
        if (!value)
        {
            throw new InvalidOperationException(reason);
        }
    }

    private static int CountMobiles<T>() where T : class
    {
        int count = 0;
        foreach (var mobile in World.Mobiles.Values)
            if (mobile is T)
                count++;
        return count;
    }

    private static int CountItems<T>() where T : class
    {
        int count = 0;
        foreach (var item in World.Items.Values)
            if (item is T)
                count++;
        return count;
    }

    private static T FindSole<T>(Point3D center, int range) where T : Mobile
    {
        T found = null;
        foreach (var mobile in Map.Trammel.GetMobilesInRange<T>(center, range))
        {
            Require(found == null, $"The healer camp holds more than one {typeof(T).Name}");
            found = mobile;
        }

        Require(found != null, $"The healer camp holds no {typeof(T).Name} near {center}");
        return found;
    }

    private static List<Item> At(Map map, Point3D center, int dx, int dy)
    {
        var items = new List<Item>();
        foreach (var item in map.GetItemsAt(new Point2D(center.X + dx, center.Y + dy)))
            items.Add(item);
        return items;
    }

    private static int CountStatic(Map map, Point3D center, int dx, int dy, int graphic)
    {
        int count = 0;
        foreach (var item in At(map, center, dx, dy))
            if (item is Static && item.ItemID == graphic)
                count++;
        return count;
    }

    private static Point3D FindSite(Map map)
    {
        // Deterministic coarse grid, then every offset in the camp's own bounds: the first site that
        // passes the placement rules is used, so the probe is reproducible run to run.
        for (int y = 19; y < map.Height; y += 23)
        for (int x = 19; x < map.Width; x += 23)
        {
            var candidate = new Point3D(x, y, map.GetAverageZ(x, y));
            if (!map.CanFit(candidate, 16, checkMobiles: false))
                continue;
            if (HealerCampSite.Fits(map, candidate, out _))
                return candidate;
        }

        throw new InvalidOperationException("Trammel has no dry, clear site for a healer camp");
    }

    /// <summary>The pool is really drawn from: a run of camps must not share one name or body.</summary>
    private static void RequireDrawnNames()
    {
        var drawn = new HashSet<string>();
        for (int i = 0; i < HealerCampHealer.Names.Length; i++)
        {
            var healer = new HealerCampHealer();
            try
            {
                Require(HealerCampHealer.Names.Contains(healer.Name)
                        && healer is { Title: "the healer", Female: true } && (int)healer.Body == 0x191,
                    $"A drawn camp healer is {healer.Name}/{healer.Title}/{healer.Female}/0x{(int)healer.Body:X}");
                drawn.Add(healer.Name);
            }
            finally
            {
                healer.Delete();
            }
        }

        Require(drawn.Count > 1, "Every camp healer drew the same name from the pool");
    }

    private static void Check()
    {
        var map = Map.Trammel;
        var center = FindSite(map);
        _logger.Information("healer camp site: {Center}", center);

        var gm = new PlayerMobile { Name = "HealerCamp fixture", AccessLevel = AccessLevel.GameMaster };
        HealerCampSite camp = null;
        try
        {
            gm.MoveToWorld(center, map);
            CommandSystem.Handle(gm, $"[HealerCamp {center.X} {center.Y}");

            foreach (var placed in map.GetItemsAt<HealerCampSite>(center))
                if (placed.Location == center)
                {
                    Require(camp == null, "The [HealerCamp command placed two camps at one centre");
                    camp = placed;
                }

            Require(camp != null, $"The [HealerCamp command placed no camp at the chosen site {center}");
            Require(camp.ItemID == HealerCampSite.CampMulti,
                $"The camp is not multi 0x{HealerCampSite.CampMulti:X}: 0x{camp.ItemID:X}");
            Require(camp.Map == map && camp.Location == center, $"The camp landed at {camp.Location} on {camp.Map}");
            Require(camp.Name == "a healer camp", $"The camp is named {camp.Name}");

            var healer = FindSole<HealerCampHealer>(center, 8);
            Require(healer is { IsInvulnerable: true, CantWalk: true, HealsYoungPlayers: false, Price: 0 },
                $"The camp healer is not a fixed, invulnerable, free healer: {healer.IsInvulnerable}/{healer.CantWalk}/{healer.Price}");
            Require(HealerCampHealer.Names.Contains(healer.Name),
                $"The camp healer {healer.Name} is not drawn from the healer name pool");
            Require(healer is { Title: "the healer", Female: true } && (int)healer.Body == 0x191,
                $"The camp healer is {healer.Title}/{healer.Female}/0x{(int)healer.Body:X}");

            RequireDrawnNames();

            var horse = FindSole<HealerCampHorse>(center, 8);
            Require(horse is { IsInvulnerable: true, CantWalk: true, Blessed: true, Tamable: false, FightMode: FightMode.None },
                $"The camp horse is not a fixed, invulnerable pack animal: {horse.Blessed}/{horse.Tamable}/{horse.FightMode}");

            foreach (var prop in HealerCampSite.SketchProps)
            {
                int found = CountStatic(map, center, prop.X, prop.Y, prop.Graphic);
                Require(found == 1, $"Expected one 0x{prop.Graphic:X} prop at {prop.X},{prop.Y}, found {found}");
                if (prop.Light is { } light)
                    foreach (var item in At(map, center, prop.X, prop.Y))
                        if (item is Static && item.ItemID == prop.Graphic)
                            Require(item.Light == light, $"Prop 0x{prop.Graphic:X} has light {item.Light}, not {light}");
            }

            var gates = new List<BaseDoor>();
            foreach (var (dx, dy, _) in HealerCampSite.DoorSpots)
                foreach (var item in At(map, center, dx, dy))
                    if (item is BaseDoor door)
                        gates.Add(door);
            Require(gates.Count == 2, $"Expected two wagon gates, found {gates.Count}");
            Require(gates[0].Link == gates[1] && gates[1].Link == gates[0], "The two wagon gates are not linked");

            int signs = 0;
            foreach (var item in At(map, center, HealerCampSite.SignSpot.X, HealerCampSite.SignSpot.Y))
                if (item is Sign)
                    signs++;
            Require(signs == 1, $"Expected one healer sign, found {signs}");

            // Build again: a rebuilt camp must not duplicate a single prop or resident.
            camp.Build();
            foreach (var prop in HealerCampSite.SketchProps)
                Require(CountStatic(map, center, prop.X, prop.Y, prop.Graphic) == 1,
                    $"Rebuilding the camp duplicated 0x{prop.Graphic:X}");
            Require(CountMobiles<HealerCampHealer>() == 1, "Rebuilding the camp duplicated the healer");
            Require(CountMobiles<HealerCampHorse>() == 1, "Rebuilding the camp duplicated the horse");

            Require(!HealerCampSite.TryPlace(map, center, out var duplicate, out var duplicateReason)
                    && duplicate == null && duplicateReason != null,
                "A second healer camp on the same centre was not refused");
            Require(!HealerCampSite.TryPlace(map, new Point3D(map.Width + 4, 10, 0), out var offMap, out var offMapReason)
                    && offMap == null && offMapReason != null,
                "A healer camp outside the facet bounds was not refused");

            Require(map.CanFit(healer.Location, 16, false, false),
                $"A ghost cannot be resurrected on the healer's tile {healer.Location}");

            var ghost = new PlayerMobile { Player = true, Body = 0x190, Name = "HealerCampCheck" };
            try
            {
                ClassCreation.Profiles.Assign(ghost, DiabloClass.Paladin);
                ghost.AddItem(new Backpack());
                var approach = new Point3D(healer.X, healer.Y + 2, map.GetAverageZ(healer.X, healer.Y + 2));
                ghost.MoveToWorld(approach, map);
                ghost.Kill();
                Require(!ghost.Alive && ghost.Location == approach, "Death did not leave a ghost at the approach tile");
                Require(map.CanFit(approach, 16, false, false), $"The approach tile {approach} fails the resurrection fit test");

                healer.Direction = Direction.North;
                healer.OnDoubleClick(ghost);
                Require(healer.Direction == Direction.South && !ghost.Alive,
                    "A ghost standing beside the healer and double-clicking it was not offered resurrection");

                var state = (NetState)RuntimeHelpers.GetUninitializedObject(typeof(NetState));
                state.Mobile = ghost;
                new ResurrectGump(ghost, ResurrectMessage.Healer).OnResponse(state, new RelayInfo(1, [], [], [], []));
                Require(ghost.Alive && ghost.Hits == ghost.HitsMax,
                    $"The healer's free resurrection did not restore full life: alive={ghost.Alive} hits={ghost.Hits}/{ghost.HitsMax}");
            }
            finally
            {
                ghost.Corpse?.Delete();
                ghost.Delete();
                ClassCreation.Profiles.PruneDeleted();
            }

            File.WriteAllText(Manifest, $"{camp.Serial.Value} {healer.Name}");
        }
        finally
        {
            gm.Delete();
        }
    }

    private static void Reload()
    {
        var fields = File.ReadAllText(Manifest).Split(' ');
        var serial = (Serial)uint.Parse(fields[0]);
        var camp = World.FindItem(serial) as HealerCampSite;
        Require(camp != null, "The healer camp did not survive the restart");
        Require(camp.Map == Map.Trammel, $"The reloaded camp is on {camp.Map}");

        var healer = FindSole<HealerCampHealer>(camp.Location, 8);
        Require(healer.Name == fields[1],
            $"The restart renamed the camp healer: {fields[1]} became {healer.Name}");

        Require(CountItems<HealerCampSite>() == 1, "The restart duplicated or lost the healer camp");
        Require(CountMobiles<HealerCampHealer>() == 1, "The restart duplicated or lost the healer");
        Require(CountMobiles<HealerCampHorse>() == 1, "The restart duplicated or lost the horse");

        var center = camp.Location;
        foreach (var prop in HealerCampSite.SketchProps)
            Require(CountStatic(camp.Map, center, prop.X, prop.Y, prop.Graphic) == 1,
                $"The restart lost or duplicated prop 0x{prop.Graphic:X}");
    }
}
