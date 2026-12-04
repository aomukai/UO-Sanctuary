// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Network;
using Server.Regions;

namespace Sanctuary.Integration;

public static class LunaDarknessChecks
{
    private const string Result = "luna-darkness-result";
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(LunaDarknessChecks));
    private static readonly Point3D _center = new(989, 520, -50);
    private static readonly Point3D _outerYard = new(940, 520, -65);
    private static readonly Point3D _outside = new(903, 480, -70);

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("luna-darkness-check", "Check Luna's darkness", _ => FixtureNetwork.Connected(Result, Check));
        Preview("luna-render-enter", player => player.MoveToWorld(_center, Map.Malas));
        Preview("luna-render-compare", player => player.NetState.Send(new byte[]
        {
            0xBF, 0, LunaDarknessProtocol.Length, (byte)(LunaDarknessProtocol.SubCommand >> 8),
            (byte)(LunaDarknessProtocol.SubCommand & 0xFF), LunaDarknessProtocol.Version, 0,
        }));
        Preview("luna-render-exit", player => player.MoveToWorld(_outside, Map.Malas));
    }

    private static void Preview(string command, Action<PlayerMobile> action) =>
        ConsoleInputHandler.RegisterCommand(command, "Position the isolated Luna visual client", _ => Core.LoopContext.Post(() =>
        {
            try
            {
                var client = NetState.Instances.Single(state => state.Running && state.Mobile is PlayerMobile { Name: "ClassUI" });
                action((PlayerMobile)client.Mobile);
                Log.Information("{Command}: passed", command);
            }
            catch (Exception error) { Log.Error(error, "{Command}: failed", command); }
        }));

    private static void Require(bool valid, string message)
    {
        if (!valid)
            throw new InvalidOperationException(message);
    }

    private static void Check(NetState network)
    {
        var player = new RecyclerFixturePlayer { Player = true, Race = Race.Elf, Body = Race.Elf.MaleBody, Name = "Luna fixture" };
        player.AddItem(new Backpack());
        player.InitStats(50, 25, 25);
        player.MoveToWorld(_outside, Map.Malas);
        var account = FixtureNetwork.Authenticate(network, player, "luna-fixture-");
        TimerExecutionToken timer = default;

        void Finish(Exception error = null)
        {
            timer.Cancel();
            if (error == null)
                Log.Information("{Result}: passed", Result);
            else
                Log.Error(error, "{Result}: failed", Result);
            player.Delete();
            account.Delete();
        }

        try
        {
            CheckVendorPost();
            CheckOuterWall();
            player.ComputeLightLevels(out int outdoorGlobal, out int outdoorPersonal);
            Require(!LunaDarkness.Contains(player) && outdoorGlobal == LightCycle.MalasTwilightLevel && outdoorPersonal >= 21,
                "Malas twilight or outdoor elf Night Sight was absent");
            Require(LunaDarkness.DarknessLight > outdoorGlobal, "Luna is no darker than Malas twilight");
            player.MoveToWorld(_outerYard, Map.Malas);
            Require(LunaDarkness.Contains(player) && player.Region.GetRegion<GuardedRegion>() == null,
                "Luna's outer yard was guarded or fell outside the darkness");
            player.ComputeLightLevels(out int insideGlobal, out int insidePersonal);
            Require(insideGlobal == LunaDarkness.DarknessLight && insidePersonal == 0, "Luna did not suppress Night Sight");

            int lastLife = player.Hits, ticks = 0;
            long previousTick = Core.TickCount;
            long deadline = previousTick + 8000;
            Timer.StartTimer(TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(50), () =>
            {
                try
                {
                    long now = Core.TickCount;
                    Require(now < deadline, "Luna stopped applying damage before the test could record three ticks");
                    if (player.Hits == lastLife)
                        return;

                    Require(lastLife - player.Hits is >= 1 and <= 3, "A darkness tick dealt outside 1–3 damage");
                    Require(now - previousTick is >= 900 and <= 2150, "Darkness ticks fell outside the 1–2 second interval");
                    lastLife = player.Hits;
                    previousTick = now;
                    if (++ticks < 3)
                        return;

                    timer.Cancel();
                    player.MoveToWorld(_outside, Map.Malas);
                    player.ComputeLightLevels(out int afterGlobal, out int afterPersonal);
                    Require(!LunaDarkness.Contains(player) && afterGlobal == outdoorGlobal && afterPersonal == outdoorPersonal,
                        "Leaving Luna did not restore Malas twilight and Night Sight");
                    Timer.DelayCall(TimeSpan.FromSeconds(2.2), () =>
                    {
                        try
                        {
                            Require(player.Hits == lastLife, "A darkness tick leaked past Luna's boundary");
                            player.MoveToWorld(_center, Map.Trammel);
                            player.ComputeLightLevels(out int trammelGlobal, out _);
                            Require(!LunaDarkness.Contains(player) && trammelGlobal != outdoorGlobal,
                                "Malas lighting applied on another facet");
                            Finish();
                        }
                        catch (Exception e) { Finish(e); }
                    });
                }
                catch (Exception e) { Finish(e); }
            }, out timer);
        }
        catch (Exception e) { Finish(e); }
    }

    private static void CheckOuterWall()
    {
        (Point3D Wall, Point3D Outside)[] samples =
        [
            (new(904, 480, -65), new(903, 480, -65)),   // West curtain wall
            (new(940, 447, -65), new(940, 446, -65)),   // North curtain wall
            (new(1080, 480, -65), new(1081, 480, -65)), // East curtain wall
            (new(940, 592, -65), new(940, 593, -65)),   // South curtain wall
            (new(900, 520, -65), new(899, 520, -65)),   // West gatehouse
            (new(989, 442, -65), new(989, 441, -65)),   // North gatehouse
            (new(1085, 520, -65), new(1086, 520, -65)), // East gatehouse
            (new(989, 597, -65), new(989, 598, -65)),   // South gatehouse
            (new(901, 445, -65), new(900, 445, -65)),   // Northwest tower
            (new(1083, 444, -65), new(1084, 444, -65)), // Northeast tower
            (new(901, 595, -65), new(900, 595, -65)),   // Southwest tower
            (new(1083, 595, -65), new(1084, 595, -65)), // Southeast tower
        ];
        foreach (var (wall, outside) in samples)
        {
            Require(Region.Find(wall, Map.Malas).IsPartOf("Luna") && !Region.Find(outside, Map.Malas).IsPartOf("Luna"),
                $"Luna's outer boundary is incorrect at {wall}");
        }
    }

    private static void CheckVendorPost()
    {
        var stock = new Spawner { Guid = new Guid("99cde945-5b9c-4cff-924f-a59142bcbdb9") };
        var handPlaced = new Spawner();
        try
        {
            stock.MoveToWorld(_center, Map.Malas);
            handPlaced.MoveToWorld(_center, Map.Malas);
            Require(LunaDarkness.IsStockVendorPost(stock) && !LunaDarkness.IsStockVendorPost(handPlaced),
                "Luna's retirement included a hand-placed spawner");
            stock.AddEntry(nameof(Banker), dotimer: false);
            stock.Respawn();
            Require(!stock.Running && stock.Spawned.Keys.Single() is Banker { Map: var map } && map == Map.Internal,
                "A stock Luna banker remained in the ruin");
        }
        finally
        {
            stock.Delete();
            handPlaced.Delete();
        }
    }
}
