// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class NinjaHighChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(NinjaHighChecks));

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand("ninja-high-check", "Check the NinjaHigh pool and combat", _ => Core.LoopContext.Post(() =>
        {
            try { CheckPool(); CheckLink(); CheckHits(); Log.Information("ninja-high-check: passed"); }
            catch (Exception e) { Log.Error(e, "ninja-high-check: failed"); }
        }));
        ConsoleInputHandler.RegisterCommand("ninja-high-smoke-check", "Check the Machibuse smoke and linked escape routes", _ =>
            Core.LoopContext.Post(CheckSmokeRoutes));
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

    private static void Place(Mobile mobile, PlayerMobile fixture, int dx)
    {
        mobile.MoveToWorld(new(fixture.X + dx, fixture.Y, fixture.Z), fixture.Map);
        if (mobile is BaseCreature creature)
            creature.AIObject?.AITimer.Stop();
    }

    private static void CheckPool()
    {
        var fixture = RecyclerVineChecks.Fresh();
        var spawner = new NinjaHigh();
        try
        {
            FixtureSpace.Corridor(fixture, 6790, 25, 2640);
            Place(spawner, fixture);
            Require(spawner.Entries.Count == 5 && spawner.Entries.All(entry => entry.SpawnedProbability == 20), "NinjaHigh spawn weights");
            Require(WorldChestSpawnLevels.Level(spawner) == 81, "NinjaHigh chest level estimate");
            spawner.Respawn();
            Require(spawner.Spawned.Keys.Single() is NinjaHighEncounter, "NinjaHigh failed to construct its resident");
            spawner.Delete();

            var weapons = new[] { typeof(Fists), typeof(Tekagi), typeof(Wakizashi), typeof(Nunchaku), typeof(Tekagi) };
            var life = new[] { 2174, 2212, 2252, 2290, 2331, 2370, 2409, 2448, 2487, 2526, 2566 };
            for (int role = 0; role < weapons.Length; role++)
            {
                var profile = NinjaHighEncounter.Species[role];
                for (int offset = 0; offset <= 2; offset++)
                {
                    var mob = new NinjaHighEncounter(profile.Id, new LevelRoll(offset));
                    try
                    {
                        int level = 76 + role * 2 + offset;
                        Require(mob.Difficulty == MonsterDifficulty.Nightmare && mob.Basis.Level == level
                            && mob.HitsMax == life[level - 76] * 2 && mob.PhysicalResistance == 20
                            && mob.Weapon.GetType() == weapons[role], $"NinjaHigh stats or weapon for {profile.Id} at level {level}");
                    }
                    finally { mob.Delete(); }
                }
            }
        }
        finally
        {
            spawner.Delete();
            fixture.Delete();
        }

        static void Place(NinjaHigh spawner, PlayerMobile fixture) =>
            spawner.MoveToWorld(new(fixture.X + 2, fixture.Y, fixture.Z), fixture.Map);
    }

    private static void CheckLink()
    {
        var fixture = RecyclerVineChecks.Fresh();
        var guardian = new NinjaHighEncounter(NinjaHighEncounter.Kanshisha) { NoKillAwards = true };
        var ally = new NinjaLowEncounter(NinjaLowEncounter.Species[0].Id) { NoKillAwards = true };
        try
        {
            FixtureSpace.Corridor(fixture, 6790, 25, 2680);
            Place(guardian, fixture, 3);
            Place(ally, fixture, 5);
            guardian.OnThink();
            Require(NinjaHighCombat.LinkedPartner(guardian) == ally && NinjaHighCombat.LinkedPartner(ally) == guardian,
                "Kanshisha did not link to the lower-tier allied ninja");

            guardian.Hits = ally.Hits = 300;
            SkillHealth.Damage(fixture, ally, 40 * 256);
            Require(guardian.Hits == 280 && ally.Hits == 280, "Hitting the ally did not split damage equally");
            guardian.Damage(20, fixture);
            Require(guardian.Hits == 270 && ally.Hits == 270, "A native hit on the guardian was not shared once");
            SkillHealth.Damage(fixture, guardian, 5);
            Require(SkillHealth.Balance256(guardian) == 270 * 256 - 3 && SkillHealth.Balance256(ally) == 270 * 256 - 2,
                "A fractional hit was rounded away or duplicated by the native damage path");

            Place(ally, fixture, 20);
            SkillHealth.Damage(fixture, guardian, 20 * 256);
            Require(NinjaHighCombat.LinkedPartner(guardian) == null && ally.Hits == 270,
                "The link continued sharing damage outside its range");

            Place(ally, fixture, 5);
            guardian.OnThink();
            SkillHealth.SetBalance256(guardian, 20 * 256);
            SkillHealth.SetBalance256(ally, 30 * 256);
            SkillHealth.Damage(fixture, guardian, 50 * 256);
            Require(!guardian.Alive && !ally.Alive && !NinjaEmergencyEscape.Active(guardian) && !NinjaEmergencyEscape.Active(ally),
                "A lethal hit on the combined pool did not defeat both ninjas");
        }
        finally
        {
            guardian.Corpse?.Delete();
            ally.Corpse?.Delete();
            guardian.Delete();
            ally.Delete();
            fixture.Delete();
        }
    }

    private static void CheckHits()
    {
        var fixture = RecyclerVineChecks.Fresh();
        var thrower = new NinjaHighEncounter(NinjaHighEncounter.Machibuse);
        var aniki = new NinjaHighEncounter(NinjaHighEncounter.Aniki);
        var oyakata = new NinjaHighEncounter(NinjaHighEncounter.Oyakata);
        try
        {
            FixtureSpace.Corridor(fixture, 6790, 25, 2720);
            Place(thrower, fixture, 4);
            Place(aniki, fixture, 1);
            Place(oyakata, fixture, 2);
            EliteCombat.Hit(thrower, fixture, 10, ResistanceType.Physical, ranged: true);
            Require(NinjaHighCombat.Rooted(fixture) && ClassCombatHooks.MovementAllowed(fixture) == false
                && !fixture.Frozen && !fixture.Paralyzed, "A landed shuriken failed to apply a movement-only root");
            NinjaHighCombat.ShurikenRoot(thrower);
            Require(!thrower.Move(Direction.East) && !thrower.Frozen && !thrower.Paralyzed, "Native creature root was not movement-only");

            aniki.OnLandedAttack(fixture, ranged: false, 256, _ => 20);
            Require(!fixture.Frozen, "Aniki stunned on a roll outside the 20% threshold");
            aniki.OnLandedAttack(fixture, ranged: false, 256, _ => 19);
            Require(fixture.Frozen, "Aniki did not stun on a successful roll");

            oyakata.Hits -= 100;
            int before = SkillHealth.Balance256(oyakata);
            int victimBefore = SkillHealth.Balance256(fixture);
            EliteCombat.Hit(oyakata, fixture, 10, ResistanceType.Physical);
            int dealt = victimBefore - SkillHealth.Balance256(fixture);
            Require(dealt > 0 && SkillHealth.Balance256(oyakata) == before + dealt / 5, "Oyakata failed to leech 20% of landed melee damage");
        }
        finally
        {
            thrower.Delete();
            aniki.Delete();
            oyakata.Delete();
            fixture.Delete();
        }
    }

    private static void CheckSmokeRoutes()
    {
        var fixture = RecyclerVineChecks.Fresh();
        var thrower = new NinjaHighEncounter(NinjaHighEncounter.Machibuse);
        var guardian = new NinjaHighEncounter(NinjaHighEncounter.Kanshisha);
        var ally = new NinjaLowEncounter(NinjaLowEncounter.Species[0].Id);
        TimerExecutionToken timer = default;
        try
        {
            FixtureSpace.Corridor(fixture, 6790, 25, 2760);
            Place(thrower, fixture, 1);
            Place(guardian, fixture, 13);
            Place(ally, fixture, 15);
            var throwerStart = thrower.Location;
            var allyStart = ally.Location;
            thrower.Combatant = fixture;
            var nearest = NinjaHighCombat.NearestNinja(thrower, thrower.RangePerception, thrower.CanSee);
            Require(nearest == guardian,
                $"The Machibuse expected the Kanshisha nearest, found {nearest?.Name ?? "nobody"}. Sight {thrower.CanSee(guardian)}, "
                + $"friend {thrower.IsFriend(guardian)}, perception {thrower.RangePerception}");
            thrower.OnThink();
            Require(thrower.SmokeActive && thrower.Hidden && thrower.SmokeBombsUsed == 1,
                "Machibuse did not use a smoke bomb when the foe closed to melee");

            guardian.OnThink();
            guardian.Hits = 300;
            ally.Hits = 51;
            var expectedEscape = new Point3D(allyStart.X + 10, allyStart.Y, allyStart.Z);
            var route = NinjaHighCombat.FindRetreat(ally, fixture);
            Require(route == expectedEscape, $"Fixture did not supply an open ten-tile emergency route: {route}");
            SkillHealth.Damage(fixture, ally, 100 * 256);
            Require(NinjaHighCombat.LinkedPartner(guardian) == null && guardian.Hits == 250 && NinjaEmergencyEscape.Active(ally)
                && ally.Hidden && SkillHealth.Balance256(ally) == SkillHealth.Maximum256(ally) / 4,
                "A linked ally surviving at one hit point did not break the link, smoke and heal to 25%");
            guardian.OnThink();
            Require(NinjaHighCombat.LinkedPartner(guardian) == null, "Kanshisha re-linked to the escaping ally while it was hidden");

            long deadline = Core.TickCount + 8_000;
            Timer.StartTimer(TimeSpan.FromMilliseconds(40), TimeSpan.FromMilliseconds(40), () =>
            {
                try
                {
                    Require(Core.TickCount < deadline, "The ninja smoke routes did not finish");
                    if (thrower.SmokeActive)
                        thrower.OnThink();
                    if (NinjaEmergencyEscape.Active(ally))
                        ally.OnThink();
                    if (thrower.SmokeActive || NinjaEmergencyEscape.Active(ally))
                        return;

                    Require(thrower.Location == new Point3D(throwerStart.X + 8, throwerStart.Y, throwerStart.Z) && !thrower.Hidden,
                        $"Machibuse did not sneak eight steps toward the nearest ally: {thrower.Location}");
                    Require(ally.Location == expectedEscape && !ally.Hidden,
                        $"The emergency escape did not move ten tiles away: {ally.Location}");
                    Place(ally, fixture, 15);
                    ally.Hits = 51;
                    guardian.OnThink();
                    SkillHealth.Damage(fixture, ally, 100 * 256);
                    Require(ally.Hits == 1 && !ally.Hidden && !NinjaEmergencyEscape.Active(ally),
                        "A ninja used the emergency escape twice in one life");
                    Log.Information("ninja-high-smoke-check: passed");
                    Cleanup();
                }
                catch (Exception e) { Log.Error(e, "ninja-high-smoke-check: failed"); Cleanup(); }
            }, out timer);
        }
        catch (Exception e) { Log.Error(e, "ninja-high-smoke-check: failed"); Cleanup(); }

        void Cleanup()
        {
            timer.Cancel();
            thrower.Delete();
            guardian.Delete();
            ally.Delete();
            fixture.Delete();
        }
    }
}
