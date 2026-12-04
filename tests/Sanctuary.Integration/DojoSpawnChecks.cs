// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class DojoSpawnChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(DojoSpawnChecks));

    public static void Configure()
    {
        Register("dojo-ninja-check", CheckNinjas);
        Register("dojo-fan-check", CheckFanDancers);
        Register("tokuno-lightning-check", CheckLightning);
    }

    private static void Register(string name, Action check) => ConsoleInputHandler.RegisterCommand(name, name, _ =>
        Core.LoopContext.Post(() =>
        {
            try { check(); Log.Information($"{name}: passed"); }
            catch (Exception e) { Log.Error(e, $"{name}: failed"); }
        }));

    private static void Require(bool value, string message)
    {
        if (!value)
            throw new InvalidOperationException(message);
    }

    private sealed class LevelRoll(bool highest) : Random
    {
        public override int Next(int minValue, int maxValue) => highest ? maxValue - 1 : minValue;
    }

    private static void CheckNinjas()
    {
        var player = RecyclerVineChecks.Fresh();
        var low = new DojoLow();
        var high = new DojoHigh();
        var guardian = new NinjaHighEncounter(NinjaHighEncounter.DojoSpecies[2].Id);
        var medic = new NinjaLowEncounter(NinjaLowEncounter.DojoSpecies[4].Id);
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2420);
            CheckPool(low, 79, [20, 20, 20, 20, 20]);
            CheckPool(high, 91, [20, 20, 20, 20, 20]);
            Require(low.Spawned.Keys.Single() is NinjaLowEncounter { Difficulty: MonsterDifficulty.Hell }
                && high.Spawned.Keys.Single() is NinjaHighEncounter { Difficulty: MonsterDifficulty.Hell }, "Dojo spawners did not create Hell ninjas");
            low.Delete();
            high.Delete();

            CheckRoles(NinjaLowEncounter.Species, NinjaLowEncounter.DojoSpecies, (id, random) => new NinjaLowEncounter(id, random));
            CheckRoles(NinjaHighEncounter.Species, NinjaHighEncounter.DojoSpecies, (id, random) => new NinjaHighEncounter(id, random));

            guardian.MoveToWorld(new(player.X + 3, player.Y, player.Z), player.Map);
            medic.MoveToWorld(new(player.X + 4, player.Y, player.Z), player.Map);
            Require(medic.IsMedic && medic.Weapon is Dagger && guardian.Weapon is Wakizashi, "Dojo role or gear was lost");
            guardian.OnThink();
            Require(NinjaHighCombat.LinkedPartner(guardian) == medic, "Dojo kanshisha did not link to the Dojo eiseihei");
            int guardianLife = guardian.Hits, medicLife = medic.Hits;
            SkillHealth.Damage(player, medic, 20 * 256);
            Require(guardian.Hits == guardianLife - 10 && medic.Hits == medicLife - 10, "Dojo health link did not split damage");

            void CheckPool(Spawner spawner, int level, int[] weights)
            {
                spawner.MoveToWorld(new(player.X + 6, player.Y, player.Z), player.Map);
                CheckEntries(spawner, level, weights);
                spawner.Respawn();
            }
        }
        finally
        {
            guardian.Delete(); medic.Delete(); low.Delete(); high.Delete(); player.Delete();
        }
    }

    private static void CheckEntries(Spawner spawner, int level, int[] weights) =>
        Require(spawner.Entries.Select(entry => entry.SpawnedProbability).SequenceEqual(weights)
            && WorldChestSpawnLevels.Level(spawner) == level, $"{spawner.Name} weights or chest level");

    private static void CheckRoles(DungeonProfile[] source, DungeonProfile[] dojo, Func<string, Random, EncounterCreature> create)
    {
        for (int i = 0; i < source.Length; i++)
        {
            Require(dojo[i].UoAbilities.SequenceEqual(source[i].UoAbilities), $"{dojo[i].Id} loadout");
            foreach (bool maximum in new[] { false, true })
            {
                var random = new LevelRoll(maximum);
                var original = create(source[i].Id, random);
                var resident = create(dojo[i].Id, random);
                try
                {
                    Require(resident.Basis.Level == original.Basis.Level + 10 && resident.EncounterPlayers == 5
                        && resident.Basis.SourceBand == "Hell" && resident.HitsMax == resident.Basis.Life.Min * 3
                        && resident.Weapon?.GetType() == original.Weapon?.GetType() && resident.EnergyResistance >= 100,
                        $"{dojo[i].Id} stats, weapon or lightning immunity");
                }
                finally { original.Delete(); resident.Delete(); }
            }
        }
    }

    private static void CheckFanDancers()
    {
        var player = RecyclerVineChecks.Fresh();
        var pool = new DojoFanDancer();
        try
        {
            FixtureSpace.Corridor(player, 6790, 25, 2440);
            var start = new Point3D(player.X + 3, player.Y, player.Z);
            pool.MoveToWorld(start, player.Map);
            CheckEntries(pool, 92, [70, 10, 10, 10]);
            pool.Respawn();
            Require(pool.Spawned.Keys.Single() is FanDancerEncounter, "Fan dancer pool could not make a resident");
            pool.Delete();

            foreach (var (role, _) in FanDancerEncounter.Species)
            {
                var resident = new FanDancerEncounter(role.Id, new LevelRoll(true));
                try
                {
                    Require(resident.Basis.Level == 95 && resident.HitsMax == 19794 && resident.EnergyResistance >= 100
                        && resident.Difficulty == MonsterDifficulty.Hell && resident.EncounterPlayers == 5, $"{role.Id} stats");
                    resident.MoveToWorld(start, player.Map);
                    switch (role.Id)
                    {
                        case FanDancerEncounter.Dancer:
                            Require(resident.Weapon is Tessen, "Dancer had no fan");
                            for (int i = 0; i < 60 && resident.Location == start; i++)
                                resident.Damage(1, player);
                            Require(resident.Location != start && resident.InRange(start, 2) && !resident.InRange(start, 1),
                                "Fan dancer did not teleport exactly two tiles after a hit");
                            break;
                        case FanDancerEncounter.Hinoenma:
                            Require(resident.Body == 149 && resident.BoltGraphic == FlareGraphics.RedFlight
                                && resident.EncounterProfile.Spell.Fire == 100 && resident.BeginFirebolt(player), "Hinoenma fire bolt");
                            break;
                        case FanDancerEncounter.YukiOnna:
                            Require(resident.Body == 149 && resident.BoltGraphic == FlareGraphics.BlueFlight
                                && resident.EncounterProfile.Spell.Cold == 100 && resident.BeginFirebolt(player)
                                && NamedElements.Damage(player, resident, 100, "cold") == 0, "Yuki Onna cold bolt or immunity");
                            break;
                        case FanDancerEncounter.Ubume:
                            Require(resident.Body == 26 && resident.Hue == 0x4000 && !resident.BeginFirebolt(player), "Ubume appearance or projectile");
                            break;
                    }
                }
                finally { resident.Delete(); }
            }
        }
        finally { pool.Delete(); player.Delete(); }
    }

    private static void CheckLightning()
    {
        Require(TokunoSpawnLightning.Outdoor(64) == 75 && TokunoSpawnLightning.Outdoor(65) == 75
            && TokunoSpawnLightning.Outdoor(75) == 85 && TokunoSpawnLightning.Outdoor(85) == 94
            && TokunoSpawnLightning.Outdoor(86) == 95 && TokunoSpawnLightning.Outdoor(96) == 95, "Outdoor curve");
        var outdoor = new NinjaHighEncounter(NinjaHighEncounter.Species[^1].Id, new LevelRoll(true));
        var native = new FanDancer();
        var post = new Spawner();
        try
        {
            Require(outdoor.Basis.Level == 86 && outdoor.EnergyResistance == 95 && outdoor.Difficulty == MonsterDifficulty.Nightmare,
                "Outdoor oyakata did not reach 95% at level 86");
            native.SetResistance(ResistanceType.Energy, 30);
            native.OnBeforeSpawn(new(977, 223, 23), Map.Tokuno);
            Require(native.EnergyResistance == 75, "Native outdoor spawn missed the floor");

            native.Spawner = post;
            foreach (var anchor in new Point3D[] { new(71, 337, 0), new(106, 1884, 0), new(6, 118, 0) })
            {
                post.MoveToWorld(anchor, Map.Malas);
                native.SetResistance(ResistanceType.Energy, 30);
                BaseSpawner.ResidentSpawned?.Invoke(post, native);
                Require(native.EnergyResistance == 100 && AOS.Damage(native, null, 50, 0, 0, 0, 0, 100) == 0,
                    $"Stock Tokuno dungeon post at {anchor} missed lightning immunity");
            }

            post.MoveToWorld(new(117, 1681, 0), Map.Malas);
            native.SetResistance(ResistanceType.Energy, 30);
            BaseSpawner.ResidentSpawned?.Invoke(post, native);
            Require(native.EnergyResistance == 30, "Bedlam picked up the Tokuno rule");
        }
        finally { native.Delete(); post.Delete(); outdoor.Delete(); }
    }
}
