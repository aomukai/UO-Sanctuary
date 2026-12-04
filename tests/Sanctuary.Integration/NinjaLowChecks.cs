// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;

namespace Sanctuary.Integration;

public static class NinjaLowChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(NinjaLowChecks));

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("ninja-low-check", "Check NinjaLow roles and healing", _ => Core.LoopContext.Post(() =>
        {
            try { CheckPool(); CheckMedic(); Log.Information("ninja-low-check: passed"); }
            catch (Exception e) { Log.Error(e, "ninja-low-check: failed"); }
        }));
        ConsoleInputHandler.RegisterCommand("ninja-low-retreat-check", "Watch the ninja ambusher retreat and switch weapons", _ =>
            Core.LoopContext.Post(CheckRetreat));
    }

    private static void Require(bool value, string message)
    {
        if (!value)
            throw new InvalidOperationException(message);
    }

    private sealed class LevelRoll(int offset) : Random
    {
        public override int Next(int minValue, int maxValue) => minValue + Math.Min(offset, maxValue - minValue - 1);
    }

    private static void CheckPool()
    {
        var player = RecyclerVineChecks.Fresh();
        var spawner = new NinjaLow();
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2500);
            spawner.MoveToWorld(new(player.X + 2, player.Y, player.Z), player.Map);
            Require(spawner.Entries.Count == 5 && spawner.Entries.All(entry => entry.SpawnedProbability == 20), "NinjaLow pool weights");
            Require(WorldChestSpawnLevels.Level(spawner) == 69, "NinjaLow chest level estimate");
            spawner.Respawn();
            Require(spawner.Spawned.Keys.Single() is NinjaLowEncounter, "The weighted pool failed to construct its resident");
            spawner.Delete();

            var weapons = new[] { typeof(Nunchaku), typeof(Sai), typeof(Kama), typeof(Tekagi), typeof(Dagger) };
            var minimums = new[] { 65, 67, 69, 71, 70 };
            var life = new[] { 1742, 1781, 1820, 1859, 1898, 1937, 1978, 2015, 2056 };
            for (int role = 0; role < weapons.Length; role++)
            {
                var profile = NinjaLowEncounter.Species[role];
                for (int offset = 0; offset <= 2; offset++)
                {
                    var ninja = new NinjaLowEncounter(profile.Id, new LevelRoll(offset));
                    try
                    {
                        int level = minimums[role] + offset;
                        Require(ninja.Difficulty == MonsterDifficulty.Nightmare && ninja.Basis.Level == level
                            && ninja.HitsMax == life[level - 65] * 2 && ninja.PhysicalResistance == 20
                            && ninja.Weapon.GetType() == weapons[role], $"NinjaLow role statistics or gear for {profile.Id}");
                        if (role == 2)
                            Require(ninja.Weapon is Kama { Poison: not null, PoisonCharges: > 0 }, "Assaulter cannot use Infectious Strike");
                    }
                    finally { ninja.Delete(); }
                }
            }
        }
        finally
        {
            spawner.Delete();
            player.Delete();
        }
    }

    private static void CheckMedic()
    {
        var player = RecyclerVineChecks.Fresh();
        var medic = new NinjaLowEncounter(NinjaLowEncounter.Medic);
        var first = new NinjaLowEncounter(NinjaLowEncounter.Species[0].Id);
        var second = new NinjaLowEncounter(NinjaLowEncounter.Species[1].Id);
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2540);
            var start = new Point3D(player.X + 2, player.Y, player.Z);
            EnterSmoke();
            int dx = medic.X < player.X + 12 ? 1 : -1;
            first.MoveToWorld(new(medic.X + dx, medic.Y, medic.Z), player.Map);
            second.MoveToWorld(new(medic.X + dx * 2, medic.Y, medic.Z), player.Map);
            first.AIObject?.AITimer.Stop();
            second.AIObject?.AITimer.Stop();
            first.Hits = 100;
            second.Hits = 200;
            medic.OnThink();
            Require(SkillHealth.Full(first) && second.Hits == 200, "Hidden cast failed to heal exactly one ally to full");
            Require(!medic.Hidden && !medic.SmokeActive, "Healing failed to reveal the eiseihei early");
            medic.StopCombatActions();
            var ready = medic.NextHealUtc;
            Require(!medic.TryHealAlly(ready.AddTicks(-1)) && second.Hits == 200, "Heal cooldown was shorter than ten seconds");
            Require(medic.TryHealAlly(ready) && SkillHealth.Full(second), "Eiseihei could not heal again after ten seconds");
            medic.StopCombatActions();

            EnterSmoke();
            medic.RevealingAction();
            EnterSmoke();
            medic.RevealingAction();
            medic.MoveToWorld(start, player.Map);
            medic.Combatant = player;
            medic.OnThink();
            Require(medic.SmokeBombsUsed == 3 && !medic.SmokeActive && !medic.Hidden, "Eiseihei used a fourth smoke bomb");

            void EnterSmoke()
            {
                medic.MoveToWorld(start, player.Map);
                medic.AIObject?.AITimer.Stop();
                medic.Combatant = player;
                medic.OnThink();
                Require(medic.SmokeActive && medic.Hidden && medic.Location != start && medic.InRange(start, 8),
                    "Eiseihei smoke did not hide it at a nearby destination");
            }
        }
        finally
        {
            medic.Delete();
            first.Delete();
            second.Delete();
            player.Delete();
        }
    }

    private static void CheckRetreat()
    {
        var player = RecyclerVineChecks.Fresh();
        var ambusher = new NinjaLowEncounter(NinjaLowEncounter.Ambusher);
        TimerExecutionToken timer = default;
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2580);
            var start = new Point3D(player.X + 2, player.Y, player.Z);
            ambusher.MoveToWorld(start, player.Map);
            ambusher.AIObject?.AITimer.Stop();
            ambusher.Combatant = player;
            ambusher.Hits = ambusher.HitsMax / 2;
            ambusher.OnThink();
            Require(ambusher.SmokeActive && ambusher.Hidden && !ambusher.ShurikenMode && ambusher.InRange(start, 1),
                "The half-health ambusher did not start a hidden retreat on foot");
            long deadline = Core.TickCount + 8_000;
            Timer.StartTimer(TimeSpan.FromMilliseconds(40), TimeSpan.FromMilliseconds(40), () =>
            {
                try
                {
                    Require(Core.TickCount < deadline, "The ambusher never completed the retreat");
                    ambusher.OnThink();
                    if (ambusher.SmokeActive)
                    {
                        Require(ambusher.Hidden && ambusher.InRange(start, 10), "The ambusher revealed itself while sneaking");
                        return;
                    }
                    Require(ambusher.Location == new Point3D(start.X + 10, start.Y, start.Z)
                        && ambusher.ShurikenMode && !ambusher.Hidden, $"Wrong retreat endpoint or combat mode at {ambusher.Location}");
                    player.MoveToWorld(new(start.X + 2, start.Y, start.Z), player.Map);
                    Require(ambusher.BeginFirebolt(player), "The ambusher failed to throw shuriken after switching to ranged combat");
                    Log.Information("ninja-low-retreat-check: passed");
                    Cleanup();
                }
                catch (Exception e) { Log.Error(e, "ninja-low-retreat-check: failed"); Cleanup(); }
            }, out timer);
        }
        catch (Exception e) { Log.Error(e, "ninja-low-retreat-check: failed"); Cleanup(); }

        void Cleanup()
        {
            timer.Cancel();
            ambusher.Delete();
            player.Delete();
        }
    }
}
