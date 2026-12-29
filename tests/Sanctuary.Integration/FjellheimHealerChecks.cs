using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Server;
using Server.Gumps;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary.Integration;

public static class FjellheimHealerChecks
{
    private static readonly ILogger _logger = LogFactory.GetLogger(typeof(FjellheimHealerChecks));
    private static string Manifest => Path.Join(Core.BaseDirectory, "fjellheim-healer-check.json");

    public static void Configure()
    {
        Register("fjellheim-healer-check", Check);
        Register("fjellheim-healer-reload-check", Reload);
    }

    private static void Register(string command, Action action) => ConsoleInputHandler.RegisterCommand(command,
        "Fjellheim healer installation, aid and resurrection", _ => Core.LoopContext.Post(() =>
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

    private static void Diagnose(Map map, Point3D point)
    {
        var land = map.Tiles.GetLandTile(point.X, point.Y);
        _logger.Information("fjellheim diag land {X},{Y}: id=0x{ID:X4} z={Z} avgZ={Avg} canfit16={Fit} statics=[{Statics}]",
            point.X, point.Y, land.ID, land.Z, map.GetAverageZ(point.X, point.Y), map.CanFit(point, 16, false, false),
            Statics(map, point.X, point.Y));
        for (int y = point.Y - 2; y <= point.Y + 2; y++)
            for (int x = point.X - 3; x <= point.X + 3; x++)
                if (!map.CanFit(new Point3D(x, y, point.Z), 16, false, false))
                    _logger.Information("fjellheim diag blocked {X},{Y}: statics=[{Statics}] items=[{Items}]",
                        x, y, Statics(map, x, y), Items(map, x, y));
    }

    private static string Statics(Map map, int x, int y)
    {
        var list = new List<string>();
        foreach (var tile in map.Tiles.GetStaticTiles(x, y))
            list.Add($"0x{tile.ID:X4}@{tile.Z}");
        return string.Join(",", list);
    }

    private static string Items(Map map, int x, int y)
    {
        var list = new List<string>();
        foreach (var item in map.GetItemsAt(x, y))
            list.Add($"{item.GetType().Name}(0x{item.ItemID:X4})@{item.Z}");
        return string.Join(",", list);
    }

    private static FjellheimHealer FindHealer()
    {
        FjellheimHealer found = null;
        foreach (var healer in Map.Trammel.GetMobilesInRange<FjellheimHealer>(FjellheimHealer.Post, 4))
        {
            Require(found == null, "Healer installation duplicated the NPC");
            found = healer;
        }
        Require(found is { IsInvulnerable: true, CantWalk: true, Price: 0 },
            $"No fixed, invulnerable, free Fjellheim healer at {FjellheimHealer.Post}");
        return found;
    }

    private static void Check()
    {
        var map = Map.Trammel;
        DaggerIsleSettlement.Install();
        Diagnose(map, FjellheimHealer.Post);
        var healer = FindHealer();
        DaggerIsleSettlement.Install();
        Require(FindHealer() == healer, "Repeated installation replaced the healer");
        File.WriteAllText(Manifest, healer.Serial.Value.ToString());

        Require(map.CanFit(healer.Location, 16, false, false),
            $"A ghost cannot be resurrected on the healer's tile {healer.Location}");

        var ghost = new PlayerMobile { Player = true, Body = 0x190, Name = "FjellheimHealerCheck" };
        try
        {
            ClassCreation.Profiles.Assign(ghost, DiabloClass.Paladin);
            ghost.AddItem(new Backpack());
            var approach = new Point3D(healer.X, healer.Y + 2, healer.Z);
            ghost.MoveToWorld(approach, map);
            ghost.Kill();
            Require(!ghost.Alive && ghost.Location == approach, "Death did not leave a ghost at the approach tile");
            Require(map.CanFit(approach, 16, false, false), $"The approach tile {approach} fails the resurrection fit test");

            healer.Direction = Direction.North;
            healer.OnDoubleClick(ghost);
            Require(healer.Direction == Direction.South && !ghost.Alive,
                "A ghost standing beside the healer and double-clicking it was not offered resurrection");

            healer.Direction = Direction.North;
            healer.OnMovement(ghost, new Point3D(healer.X, healer.Y + 8, healer.Z));
            Require(healer.Direction == Direction.South,
                "A ghost walking into range did not make the healer offer resurrection (the tile was refused)");

            var state = (NetState)RuntimeHelpers.GetUninitializedObject(typeof(NetState));
            state.Mobile = ghost;
            new ResurrectGump(ghost, ResurrectMessage.Healer).OnResponse(state, new RelayInfo(1, [], [], [], []));
            Require(ghost.Alive && ghost.Hits == ghost.HitsMax,
                $"The Fjellheim healer's free resurrection did not restore full life: alive={ghost.Alive} hits={ghost.Hits}/{ghost.HitsMax}");
        }
        finally
        {
            ghost.Corpse?.Delete();
            ghost.Delete();
            ClassCreation.Profiles.PruneDeleted();
        }

        var woundedPlayer = new PlayerMobile { Player = true, Body = 0x190, Name = "FjellheimAidCheck" };
        try
        {
            ClassCreation.Profiles.Assign(woundedPlayer, DiabloClass.Barbarian);
            woundedPlayer.AddItem(new Backpack());
            woundedPlayer.MoveToWorld(new Point3D(healer.X - 12, healer.Y, healer.Z), map);
            woundedPlayer.Hits = woundedPlayer.HitsMax - Math.Max(1, woundedPlayer.HitsMax / 3);
            int wounded = woundedPlayer.Hits;
            woundedPlayer.MoveToWorld(new Point3D(healer.X, healer.Y, healer.Z), map);
            Require(woundedPlayer.Hits > wounded,
                $"Standing beside the Fjellheim healer did not heal a wounded player: {wounded} -> {woundedPlayer.Hits}");
            _logger.Information("fjellheim healer aid healed {Before} -> {After}", wounded, woundedPlayer.Hits);
        }
        finally
        {
            woundedPlayer.Delete();
            ClassCreation.Profiles.PruneDeleted();
        }

        var shrine = new AnkhWest(false);
        var beside = new Point3D(FjellheimHealer.Post.X, FjellheimHealer.Post.Y - 1, FjellheimHealer.Post.Z);
        var shrineGhost = new PlayerMobile { Player = true, Body = 0x190, Name = "FjellheimShrineCheck" };
        try
        {
            ClassCreation.Profiles.Assign(shrineGhost, DiabloClass.Paladin);
            shrineGhost.AddItem(new Backpack());
            shrine.MoveToWorld(FjellheimHealer.Post, map);
            shrineGhost.MoveToWorld(beside, map);
            shrineGhost.Kill();
            Require(!shrineGhost.Alive, "The shrine check ghost did not die");

            // Every resurrection path here is gated on Map.CanFit(ghost.Location, 16, false, false), and
            // CanFit counts any surface or impassable item on that tile, so a shrine occupying the ghost's
            // own tile refuses it even though the bare tile fits.
            _logger.Information("fjellheim shrine diag: tile={Tile} tileFit={TileFit} beside={Beside} besideFit={BesideFit} near={Near}",
                FjellheimHealer.Post, map.CanFit(FjellheimHealer.Post, 16, false, false), beside,
                map.CanFit(beside, 16, false, false), ShrineResurrection.Near(shrineGhost, shrine, Ankhs.ResurrectRange));

            Require(!map.CanFit(FjellheimHealer.Post, 16, false, false),
                $"A shrine at {FjellheimHealer.Post} does not block resurrection on the tile it occupies");
            Require(map.CanFit(beside, 16, false, false), $"The tile beside the shrine {beside} fails the resurrection fit test");
            Require(ShrineResurrection.Near(shrineGhost, shrine, Ankhs.ResurrectRange),
                $"A ghost at {beside} cannot reach a shrine at {FjellheimHealer.Post}");

            var state = (NetState)RuntimeHelpers.GetUninitializedObject(typeof(NetState));
            state.Mobile = shrineGhost;
            new ResurrectGump(shrineGhost, ResurrectMessage.VirtueShrine)
                .OnResponse(state, new RelayInfo(1, [], [], [], []));
            Require(shrineGhost.Alive && shrineGhost.Hits == shrineGhost.HitsMax,
                $"A shrine at {FjellheimHealer.Post} did not restore the ghost: alive={shrineGhost.Alive} at={shrineGhost.Location} fit={map.CanFit(shrineGhost.Location, 16, false, false)}");
        }
        finally
        {
            shrineGhost.Corpse?.Delete();
            shrineGhost.Delete();
            shrine.Delete();
            ClassCreation.Profiles.PruneDeleted();
        }
    }

    private static void Reload()
    {
        var serial = (Serial)uint.Parse(File.ReadAllText(Manifest));
        DaggerIsleSettlement.Install();
        Require(FindHealer().Serial == serial, "Healer identity changed after restart");
    }
}
