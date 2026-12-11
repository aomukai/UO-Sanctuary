// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class RoninLowChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(RoninLowChecks));

    public static void Configure()
    {
        Register("ronin-low-check", Check);
        Register("tsuki-check", CheckTsuki);
        Register("ronin-high-check", () => CheckHigh(citadel: false));
        Register("citadel-ronin-check", CheckCitadel);
        Register("ronin-death-check", CheckDeath);
    }

    private static void Register(string name, Action check) => ConsoleInputHandler.RegisterCommand(name, "Tokuno spawn pool and levels",
        _ => Core.LoopContext.Post(() =>
        {
            try { check(); Log.Information("{Name}: passed", name); }
            catch (Exception error) { Log.Error(error, "{Name}: failed", name); }
        }));

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class LevelRoll(int offset) : Random
    {
        public override int Next(int minValue, int maxValue) => minValue + Math.Min(offset, maxValue - minValue - 1);
    }

    private static void Check()
    {
        var player = RecyclerVineChecks.Fresh();
        var spawner = new RoninLow();
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2400);
            var tile = new Point3D(player.X + 2, player.Y, player.Z);
            spawner.MoveToWorld(tile, player.Map);
            Require(spawner.Entries.Count == 5 && spawner.Entries.All(row => row.SpawnedProbability == 20), "RoninLow weights");
            spawner.Respawn();
            Require(spawner.Spawned.Keys.Single() is RoninLowEncounter, "RoninLow could not construct a resident");
            spawner.Delete();

            var weapons = new[] { typeof(NoDachi), typeof(BladedStaff), typeof(Yumi), typeof(Lajatang), typeof(Nunchaku) };
            var lowerLevels = new[] { 64, 65, 65, 65, 68 };
            var baseLife = new[] { 1702, 1742, 1781, 1820, 1859, 1898, 1937 };
            for (int i = 0; i < weapons.Length; i++)
            {
                var role = RoninLowEncounter.Species[i];
                for (int offset = 0; offset <= 2; offset++)
                {
                    var enemy = new RoninLowEncounter(role.Id, new LevelRoll(offset));
                    try
                    {
                        int level = lowerLevels[i] + offset;
                        Require(enemy.Basis.Level == level && enemy.Basis.Reference == "cr_lancer5"
                            && enemy.HitsMax == baseLife[level - 64] * 2, $"Rolled stats for {role.Id} at level {level}");
                        Require(enemy.Weapon.GetType() == weapons[i] && enemy.PhysicalResistance == 20 && enemy.FireResistance == 0,
                            $"{role.Id} expected {weapons[i].Name}, 20 physical and 0 fire resistance, got {enemy.Weapon.GetType().Name}, {enemy.PhysicalResistance} and {enemy.FireResistance}");
                        if (i == 4 && offset == 2)
                        {
                            enemy.MoveToWorld(tile, player.Map);
                            enemy.Combatant = player;
                            enemy.Hits = enemy.HitsMax / 2;
                            enemy.OnThink();
                            Require(enemy.SmokeActive && enemy.Hidden && enemy.NextSmokeUtc > Core.Now, "Scout smoke did not trigger");
                            enemy.MoveToWorld(tile, Map.Internal);
                            Require(!enemy.SmokeActive && !enemy.Hidden, "Scout remained hidden after leaving the fight");
                        }
                    }
                    finally { enemy.Delete(); }
                }
            }
        }
        finally
        {
            spawner.Delete();
            player.Delete();
        }
    }

    // Every role's native death must complete and retain its original: the
    // monk/scout hakama carry no quality base code; projecting them used to fault
    // the kill inside FrozenEquipmentCombat.Capture before the mob could die.
    private static void CheckDeath()
    {
        var player = RecyclerVineChecks.Fresh();
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2400);
            var tile = new Point3D(player.X + 2, player.Y, player.Z);
            foreach (var role in RoninLowEncounter.Species)
            {
                var enemy = new RoninLowEncounter(role.Id, new LevelRoll(0));
                try
                {
                    enemy.MoveToWorld(tile, player.Map);
                    enemy.Kill();
                    Require(enemy.Deleted || !enemy.Alive, $"{role.Id} survived its own death");
                    var row=ReviveOriginals.Snapshot().FirstOrDefault(r=>r.Actor==enemy.Serial.Value);
                    Require(row!=null&&row.BeforeDeathJson!=null&&row.BeforeDeathIssue==null,$"{role.Id} did not retain its before-death original");
                }
                finally
                {
                    if (!enemy.Deleted)
                    {
                        enemy.Delete();
                    }
                }
            }
        }
        finally
        {
            player.Delete();
        }
    }

    private static void CheckTsuki()
    {
        var player = RecyclerVineChecks.Fresh();
        var spawner = new Tsuki();
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2400);
            var tile = new Point3D(player.X + 1, player.Y, player.Z);
            spawner.MoveToWorld(tile, player.Map);
            Require(spawner.Entries.Select(entry => entry.SpawnedProbability).SequenceEqual(new[] { 80, 20 }), "Tsuki weights");
            Require(WorldChestSpawnLevels.Level(spawner) == 71, "Tsuki chest level estimate");
            spawner.Respawn();
            Require(spawner.Spawned.Keys.Single() is TsukiEncounter, "Tsuki could not construct a resident");
            spawner.Delete();

            foreach (var (id, body, life) in new[]
            {
                (TsukiEncounter.Wolf, 250, new[] { 10110, 10320, 10518 }),
                (TsukiEncounter.Kappa, 240, new[] { 4718, 4816, 4908 }),
            })
            {
                for (int offset = 0; offset < 3; offset++)
                {
                    var enemy = new TsukiEncounter(id, new LevelRoll(offset));
                    try
                    {
                        Require(enemy.Body.BodyID == body && enemy.Basis.Level == 70 + offset && enemy.HitsMax == life[offset],
                            $"Tsuki appearance and stats for {id} at level {70 + offset}");
                        if (id == TsukiEncounter.Kappa && offset == 2)
                        {
                            enemy.MoveToWorld(tile, player.Map);
                            Require(enemy.Weapon is not BaseWeapon { PoisonCharges: > 0 }, "Venom check expected an unarmed kappa");
                            for (int hit = 0; hit < 100 && !player.Poisoned; hit++)
                                NpcUoCombat.WeaponContact(enemy, player, 256, ranged: false);
                            Require(player.Poisoned, "The kappa's Infectious Strike could not deliver venom");
                        }
                    }
                    finally { enemy.Delete(); }
                }
            }
        }
        finally
        {
            spawner.Delete();
            player.Delete();
        }
    }

    private static void CheckHigh(bool citadel)
    {
        var player = RecyclerVineChecks.Fresh();
        var spawner = citadel ? (Server.Engines.Spawners.Spawner)new CitadelHigh() : new RoninHigh();
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2400);
            var tile = new Point3D(player.X + 6, player.Y, player.Z);
            spawner.MoveToWorld(tile, player.Map);
            Require(spawner.Entries.Select(row => row.SpawnedProbability).SequenceEqual(new[] { 20, 20, 20, 5, 5, 30 }),
                "RoninHigh weights");
            Require(WorldChestSpawnLevels.Level(spawner) == (citadel ? 90 : 80), "RoninHigh chest level estimate");
            spawner.Respawn();
            Require(spawner.Spawned.Keys.Single() is RoninHighEncounter, "RoninHigh could not construct a resident");
            spawner.Delete();

            var roles = citadel ? RoninHighEncounter.CitadelSpecies : RoninHighEncounter.Species;
            var weapons = new[] { typeof(NoDachi), typeof(BladedStaff), typeof(HeavyCrossbow), typeof(Daisho), typeof(Katana), typeof(Tetsubo) };
            var minimum = new[] { 76, 78, 80, 82, 83, 80 };
            int[] life = citadel ? [7241, 7373, 7506, 7638, 7770, 7902, 8035, 8167, 8299, 8431]
                : [2174, 2212, 2252, 2290, 2331, 2370, 2409, 2448, 2487, 2526];
            int[] oniLife = citadel ? [14865, 15118, 15371] : [4459, 4534, 4609];
            for (int role = 0; role < roles.Length; role++)
            {
                var (profile, _) = roles[role];
                Require(profile.UoAbilities.SequenceEqual(RoninHighEncounter.Species[role].Profile.UoAbilities), "Citadel changed an ability");
                for (int offset = 0; offset <= 2; offset++)
                {
                    var mob = new RoninHighEncounter(profile.Id, new LevelRoll(offset));
                    try
                    {
                        int originalLevel = minimum[role] + offset;
                        int expectedLife = role == 5 ? oniLife[offset] : life[originalLevel - 76];
                        Require(mob.Basis.Level == originalLevel + (citadel ? 10 : 0)
                            && mob.HitsMax == expectedLife * (citadel ? 3 : 2) && mob.Weapon.GetType() == weapons[role],
                            $"{profile.Id} level, scaled life or weapon at roll {offset}");
                        if (role == 5)
                        {
                            var attack = mob.NormalStats.Attack2;
                            int min = citadel ? offset == 0 ? 122 : 124 : offset == 0 ? 78 : 80;
                            int rating = (citadel ? 3598 : 1530) + offset * (citadel ? 38 : 18);
                            Require(mob.Body.BodyID == TokunoAppearance.TetsuboOni && mob.Body.IsMonster
                                && attack.MinDamage == min && attack.AttackRating == rating && mob.EncounterProfile.Traits.Demon == true,
                                "Oni body, demon trait or secondary attack");
                        }
                        if (role == 2 && offset == 0)
                        {
                            mob.MoveToWorld(tile, player.Map);
                            Require(mob.BeginFirebolt(player), "Dōkyū ashigaru could not fire his crossbow at range");
                        }
                        int physical = role == 5 ? citadel ? 55 : 0 : citadel ? 45 : 20;
                        Require(mob.EncounterProfile.Resistances.Physical == physical
                            && mob.EncounterProfile.Traits.ChillEffectiveness == (citadel ? -33 : -40),
                            "Wrong difficulty traits");
                    }
                    finally { mob.Delete(); }
                }
            }
        }
        finally
        {
            spawner.Delete();
            player.Delete();
        }
    }

    private static void CheckCitadel()
    {
        var player = RecyclerVineChecks.Fresh();
        var low = new CitadelLow();
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2400);
            var tile = new Point3D(player.X + 2, player.Y, player.Z);
            low.MoveToWorld(tile, player.Map);
            Require(low.Entries.Count == 5 && low.Entries.All(row => row.SpawnedProbability == 20), "CitadelLow weights");
            Require(WorldChestSpawnLevels.Level(low) == 76, "CitadelLow chest level estimate");
            low.Respawn();
            Require(low.Spawned.Keys.Single() is RoninLowEncounter, "CitadelLow could not construct a resident");
            low.Delete();

            int[] life = [5654, 5786, 5919, 6051, 6183, 6315, 6448];
            var lower = new[] { 74, 75, 75, 75, 78 };
            for (int role = 0; role < lower.Length; role++)
            {
                var profile = RoninLowEncounter.CitadelSpecies[role];
                Require(profile.UoAbilities.SequenceEqual(RoninLowEncounter.Species[role].UoAbilities), "CitadelLow changed an ability");
                for (int offset = 0; offset <= 2; offset++)
                {
                    var mob = new RoninLowEncounter(profile.Id, new LevelRoll(offset));
                    try
                    {
                        int level = lower[role] + offset;
                        Require(mob.Basis.Level == level && mob.HitsMax == life[level - 74] * 3
                            && mob.EncounterProfile.Resistances.Cold == 130 && mob.EncounterProfile.Traits.ChillEffectiveness == -33,
                            $"{profile.Id} did not use the Players 5 Hell bake");
                        if (role == 4 && offset == 2)
                        {
                            mob.MoveToWorld(tile, player.Map);
                            mob.Combatant = player;
                            mob.Hits = mob.HitsMax / 2;
                            mob.OnThink();
                            Require(mob.Weapon is Nunchaku && mob.SmokeActive, "Citadel ninja lost the RoninLow equipment or smoke");
                        }
                    }
                    finally { mob.Delete(); }
                }
            }
        }
        finally
        {
            low.Delete();
            player.Delete();
        }
        CheckHigh(citadel: true);
    }
}
