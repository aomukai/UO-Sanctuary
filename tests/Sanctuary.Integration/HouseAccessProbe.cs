// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Server;
using Server.Accounting;
using Server.Items;
using Server.Mobiles;
using Server.Multis;

namespace Sanctuary.Integration;

/// <summary>
/// One-shot GM console probe: dump a character's identity and account roster, plus every placed
/// house with its ownership graph and door access evaluation for that character. Usage: house-probe [name]
/// </summary>
public static class HouseAccessProbe
{
    private static readonly Server.Logging.ILogger Log = Server.Logging.LogFactory.GetLogger(typeof(HouseAccessProbe));

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("house-probe",
            "Dump ownership graph for a character and all placed houses: house-probe [name]", Run);
        ConsoleInputHandler.RegisterCommand("house-enter",
            "Functional entry test through every placed house door: house-enter [name]", RunEnter);
        Log.Information("{Tag}: commands registered", "house-access");
    }

    private static void Run(string arg)
    {
        Core.LoopContext.Post(() =>
        {
            try { Dump((arg ?? "").Trim()); Log.Information("{Tag}: passed", "house-probe"); }
            catch (Exception e) { Log.Error(e, "{Tag}: failed", "house-probe"); }
        });
    }

    private static string Describe(Mobile m) =>
        m == null ? "<null>"
        : $"{m.Name} serial={m.Serial.Value} map={m.Map} loc=({m.X},{m.Y},{m.Z}) deleted={m.Deleted} account={(m.Account is Account a ? a.Username : "<none>")}";

    private static void Dump(string name)
    {
        var targets = World.Mobiles.Values.OfType<PlayerMobile>()
            .Where(p => !p.Deleted && (name.Length == 0 || string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (targets.Count == 0)
        {
            Log.Information("house-probe: no character matches \"{Name}\"", name);
        }

        foreach (var target in targets)
        {
            Log.Information("house-probe: target {Describe}", Describe(target));
        }

        foreach (var account in Accounts.GetAccounts().OfType<Account>())
        {
            var characters = new List<string>();
            for (int i = 0; i < account.Length; i++)
            {
                if (account[i] is Mobile c) { characters.Add($"{c.Name}#{c.Serial.Value}{(c.Deleted ? "(deleted)" : "")}"); }
            }

            Log.Information("house-probe: account {User} slots={Length} recognized={Tagged} chars=[{Chars}]",
                account.Username, account.Length, account.GetTag("Sanctuary.HousingRecognized"), string.Join(", ", characters));
        }

        var houses = World.Items.Values.OfType<BaseHouse>().ToList();
        Log.Information("house-probe: placed houses={Count}", houses.Count);

        foreach (var house in houses)
        {
            Log.Information("house-probe: house serial={Serial} map={Map} loc=({X},{Y},{Z}) public={Public} owner={Owner}",
                house.Serial.Value, house.Map, house.X, house.Y, house.Z, house.Public, Describe(house.Owner));

            Log.Information("house-probe:   coOwnersNull={CoNull} coOwners=[{Co}] friends=[{Fr}] access=[{Ac}]",
                house.CoOwners == null, string.Join(", ", (house.CoOwners ?? new List<Mobile>()).Select(Describe)),
                string.Join(", ", (house.Friends ?? new List<Mobile>()).Select(Describe)),
                string.Join(", ", (house.Access ?? new List<Mobile>()).Select(Describe)));

            foreach (var target in targets)
            {
                Log.Information("house-probe:   vs {Name}: IsOwner={Owner} IsCoOwner={CoOwner} IsFriend={Friend} HasAccess={Access} SecureAnyone={Secure}",
                    target.Name, house.IsOwner(target), house.IsCoOwner(target), house.IsFriend(target), house.HasAccess(target),
                    house.HasSecureAccess(target, SecureLevel.Anyone));
            }

            foreach (var door in (house.Doors ?? new List<BaseDoor>()).OfType<BaseHouseDoor>())
            {
                var evaluations = targets.Count == 0 ? "" : string.Join(",", targets.Select(t => $"{t.Name}={door.CheckAccess(t)}"));
                Log.Information("house-probe:   door serial={Serial} locked={Locked} key={Key} open={Open} level={Level}{Evaluations}",
                    door.Serial.Value, door.Locked, door.KeyValue != 0, door.Open, door.Level, evaluations.Length == 0 ? "" : $" checkAccess[{evaluations}]");
            }
        }

        foreach (var key in World.Items.Values.OfType<Key>().ToList())
        {
            Log.Information("house-probe: key serial={Serial} value={Value} holder={Holder}",
                key.Serial.Value, key.KeyValue, key.RootParent is Mobile holder ? holder.Name : "<unheld>");
        }
    }

    private static void RunEnter(string arg)
    {
        Core.LoopContext.Post(() =>
        {
            try { Enter((arg ?? "").Trim()); Log.Information("{Tag}: passed", "house-enter"); }
            catch (Exception e) { Log.Error(e, "{Tag}: failed", "house-enter"); }
        });
    }

    private static void Enter(string name)
    {
        var target = World.Mobiles.Values.OfType<PlayerMobile>()
            .FirstOrDefault(p => !p.Deleted && (name.Length == 0 || string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)));

        if (target is null)
        {
            Log.Information("house-enter: no character matches \"{Name}\"", name);
            return;
        }

        var traversal = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a =>
            {
                try { return a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); }
            })
            .First(t => t.Name == "DoorwayTraversal");
        var tryDoubleClick = traversal.GetMethod("TryDoubleClick", BindingFlags.NonPublic | BindingFlags.Static);

        Log.Information("house-enter: target={Describe} frozen={Frozen}", Describe(target), target.Frozen);

        foreach (var house in World.Items.Values.OfType<BaseHouse>().ToList())
        {
            foreach (var door in (house.Doors ?? new List<BaseDoor>()).OfType<BaseHouseDoor>())
            {
                var entered = false;
                foreach (var (ox, oy) in new (int, int)[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
                {
                    if (entered)
                        break;

                    var origin = target.Location;
                    var originMap = target.Map;
                    var outside = new Point3D(door.X + ox, door.Y + oy, door.Z);
                    Log.Information("house-enter: {Name} approaching door {Serial} from ({AX},{AY},{AZ})", target.Name, door.Serial.Value, outside.X, outside.Y, outside.Z);
                    target.MoveToWorld(outside, door.Map);
                    Log.Information("house-enter: {Name} in place at ({NX},{NY},{NZ}); double-clicking door {Serial}", target.Name, target.X, target.Y, target.Z, door.Serial.Value);
                    entered = (bool)tryDoubleClick.Invoke(null, new object[] { target, door });
                    Log.Information("house-enter: {Name} house={House} door={Serial} locked={Locked} result={Result} openAfter={Open} now=({NX2},{NY2},{NZ2})",
                        target.Name, house.Serial.Value, door.Serial.Value, door.Locked, entered, door.Open, target.X, target.Y, target.Z);
                    target.MoveToWorld(origin, originMap);
                }

                if (!entered)
                {
                    var restore = target.Location;
                    var restoreMap = target.Map;
                    var outside = new Point3D(door.X, door.Y - 1, door.Z);
                    target.MoveToWorld(outside, door.Map);

                    var link = door.Link;

                    Log.Information(
                        "house-enter: gates for door {Serial}: open={Open} access={Access} chained={Chained} see={See} accessibleTo={AccessibleTo} los={Los} closedId={Closed} direction={Direction} offset={Offset} link={Link}",
                        door.Serial.Value, door.Open, door.CheckAccess(target), door.UseChainedFunctionality,
                        target.CanSee(door), door.IsAccessibleTo(target), target.InLOS(door), door.ClosedId, door.Direction, door.Offset,
                        link is BaseHouseDoor linked ? $"{linked.Serial.Value} locked={linked.Locked} access={linked.CheckAccess(target)}" : "none");

                    target.MoveToWorld(restore, restoreMap);
                }
            }
        }
    }
}