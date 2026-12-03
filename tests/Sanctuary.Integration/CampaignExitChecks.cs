// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class CampaignExitChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(CampaignExitChecks));

    public static void Configure() =>
        ConsoleInputHandler.RegisterCommand("campaign-exit-check", "Check the three campaign victory gates", _ =>
            Core.LoopContext.Post(Check));

    private static void Check()
    {
        var avatar = new PlayerMobile { Body = 0x190, Player = true };
        var pet = new Dog();
        var map = Map.Trammel;
        var arenas = CampaignArenas.All;
        Point3D Landing(CampaignArenas.Arena arena) => arena.Victory switch
        {
            CampaignProgress.SkeletonKing => new(4721, 3816, 0),
            CampaignProgress.Lazarus => new(4111, 432, 5),
            CampaignProgress.Diablo => new(1176, 2637, 0),
            _ => throw new InvalidOperationException($"Unknown arena {arena.Name}")
        };
        try
        {
            Require(pet.SetControlMaster(avatar), "Could not bind test follower");
            foreach (var arena in arenas)
            {
                var landing = Landing(arena);
                Require(arena.ExitGate == null && !arena.Cleared, $"Early exit gate in {arena.Name}");
                CampaignArenas.EnsureBoss(arena);
                var boss = arena.Boss;
                var point = arena.ExitPoint;
                Require(boss.Alive && map.CanFit(point, 16, checkMobiles: false), $"Unusable gate spot in {arena.Name}");
                avatar.MoveToWorld(point, map);
                if (boss is ArchbishopLazarus)
                {
                    boss.Blessed = false; // His ritual removes invulnerability before the fight.
                    boss.MoveToWorld(LazarusMausoleum.Circle(arena, 0), map);
                }
                boss.Kill();
                var gate = arena.ExitGate;
                Require(arena.Cleared && gate is { Visible: true, Movable: false, ItemID: 0xDDA }
                    && gate.Location == point && gate.PointDest == landing && gate.MapDest == map
                    && gate.Name.Contains(arena.Dungeon, StringComparison.Ordinal),
                    $"Victory did not open the red exit in {arena.Name}");
                CampaignArenas.Defeated(boss);
                Require(arena.ExitGate == gate, $"Duplicate exit in {arena.Name}");

                pet.MoveToWorld(point, map);
                pet.IssueOrder(OrderType.Follow, null, avatar);
                if (arena.IsDiablo)
                {
                    var approach = arena.Offset(DiabloCave.Midpoint - 5, DiabloCave.Midpoint + 3);
                    avatar.MoveToWorld(approach, map);
                    pet.MoveToWorld(approach, map);
                    avatar.Direction = Direction.East;
                    avatar.Move(Direction.East);
                }
                else
                    gate.OnDoubleClick(avatar);
                Require(avatar.Map == map && avatar.Location == landing, $"Wrong destination from {arena.Name}");
                Require(pet.Map == map && pet.InRange(landing, 2), $"Follower remained in {arena.Name}");
                arena.EmptySince = Core.Now.AddMinutes(-1);
            }

            var exits = arenas.Select(arena => arena.ExitGate).ToArray();
            Timer.DelayCall(TimeSpan.FromSeconds(5), () =>
            {
                try
                {
                    Require(exits.All(gate => gate.Deleted) && arenas.All(arena => !arena.Cleared && arena.ExitGate == null),
                        "An exit gate remained after its room reset");
                    foreach (var arena in arenas)
                    {
                        avatar.MoveToWorld(arena.ExitPoint, map);
                        pet.MoveToWorld(arena.ExitPoint, map);
                        CampaignArenas.RestoreExit(avatar);
                        Require(arena.ExitGate == null, $"An uncredited character reopened the exit in {arena.Name}");
                        BritanniaCampaign.Record(avatar, arena.Victory);
                        CampaignArenas.RestoreExit(avatar);
                        Require(arena.Cleared && arena.ExitGate is { Deleted: false }, $"Missing restored exit in {arena.Name}");
                        arena.ExitGate.OnDoubleClick(avatar);
                        Require(avatar.Location == Landing(arena), $"Wrong destination from the restored exit in {arena.Name}");
                    }
                    Log.Information("campaign-exit-check: passed");
                }
                catch (Exception error)
                {
                    Log.Error(error, "campaign-exit-check: failed");
                }
                finally
                {
                    pet.Delete();
                    avatar.Delete();
                }
            });
        }
        catch (Exception error)
        {
            pet.Delete();
            avatar.Delete();
            Log.Error(error, "campaign-exit-check: failed");
        }
    }

    private static void Require(bool passed, string detail)
    {
        if (!passed)
            throw new InvalidOperationException(detail);
    }
}
