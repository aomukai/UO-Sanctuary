// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Engines.Spawners;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class SolenHiveChecks
{
    public static void Configure() => ConsoleInputHandler.RegisterCommand("solen-hive-check",
        "Check Solen Hive population and uniques on a disposable world", _ => Core.LoopContext.Post(() =>
        {
            var logger = LogFactory.GetLogger(typeof(SolenHiveChecks));
            try { Check(); logger.Information("solen-hive-check: passed"); }
            catch (Exception error) { logger.Error(error, "solen-hive-check: failed"); }
        }));

    private static void Check()
    {
        var map = Map.Trammel;
        var low = new SolenLow();
        var high = new SolenHigh();
        var spiderlings = new SolenSpiderling();
        try
        {
            CheckPool(low, [20, 20, 20, 20, 10, 10]);
            CheckPool(high, [45, 45, 10]);
            CheckPool(spiderlings, [100]);
            Require(spiderlings.Entries.Single().Parameters == nameof(SolenRole.Spiderling), "Wrong spiderling spawn entry");
        }
        finally
        {
            low.Delete();
            high.Delete();
            spiderlings.Delete();
        }

        foreach (var point in SolenHivePopulation.SandPools)
        {
            var pool = World.Items.Values.OfType<Spawner>()
                .SingleOrDefault(spawner => spawner.Map == map && spawner.Location == point && spawner.Name == "Solen ant lion pool");
            Require(pool != null, $"There is no ant lion pool at {point}");
            CheckPool(pool, [100]);
            var ant = pool.Entries.Single().Spawned.OfType<SolenEncounter>().Single();
            Require(ant.Role == SolenRole.AntLion && ant.Aura == EliteAura.Might && ant.Home == point
                && ant.InRange(point, pool.WalkingRange) && CreatureProfiles.Level(ant) is >= 46 and <= 48
                && ant.Dungeon.Name == "an ant lion", $"Bad ant lion at {point}: {ant.Location}");
        }

        var queen = World.Mobiles.Values.OfType<SolenEncounter>().SingleOrDefault(creature => creature.IsSolenQueen);
        Require(queen != null, $"There is no queen at {SolenQueenSite.Chamber} (spawnable: {map.CanSpawnMobile(SolenQueenSite.Chamber)})");
        Require(queen.Home == SolenQueenSite.Chamber && queen.InRange(queen.Home, 4) && queen.Map == map && queen.Name.StartsWith("Queen ")
            && CreatureProfiles.Level(queen) == 50 && !ParagonBalance.TrySpawn(queen, map, 0), "Bad central queen");
        var foil = new PlayerMobile { Player = true, Body = 0x190 };
        try
        {
            BritainStoryChecks.Walkable(foil, new(5769, 1866, 0), new(5690, 1790, 160, 200), queen.Home);
            CheckSpiders(foil, map);
            var beetle = new SolenEncounter("Beetle");
            try
            {
                Require(beetle.FightMode == FightMode.Aggressor && !beetle.IsEnemy(foil), "The beetle starts hostile");
                Require(!ParagonBalance.TrySpawn(beetle, map, Paragon.SpawnChance)
                    && ParagonBalance.TrySpawn(beetle, map, Paragon.SpawnChance - 1),
                    "The Solen Paragon threshold is wrong");
            }
            finally { beetle.Delete(); }

            var now = Core.Now;
            queen.SummonWorker(foil, now);
            Require(queen.WorkersSummoned == 0, "The queen summoned without waiting");
            for (int i = 1; i <= 7; i++)
            {
                queen.SummonWorker(foil, now.AddSeconds(10 * i));
                Require(queen.WorkersSummoned == Math.Min(i, 5), "Worker cap or cadence is wrong");
                foreach (var worker in World.Mobiles.Values.OfType<SolenEncounter>().Where(creature => creature.BroodMother == queen).ToArray())
                {
                    Require(worker.NoKillAwards && worker.DeleteCorpseOnDeath && !worker.DropsChitin
                        && !ParagonBalance.TrySpawn(worker, map, 0), "A summoned worker was eligible for rewards");
                    worker.Delete();
                }
            }
            // Force the same home leash reset used when players leave the chamber.
            queen.Location = new Point3D(queen.Home.X + 30, queen.Home.Y, queen.Home.Z);
            queen.OnThink();
            Require(queen.WorkersSummoned == 0, "Returning home did not reset the brood budget");
            queen.Location = queen.Home;

            foreach (var role in new[] { SolenRole.RedQueen, SolenRole.BlackQueen, SolenRole.RedInfiltratorQueen,
                         SolenRole.BlackInfiltratorQueen })
            {
                var fixture = new SolenEncounter(role);
                var corpse = GearDropChecks.Body(fixture, foil);
                try
                {
                    Fortification.Award(new RewardLife(fixture, corpse, foil, 50, 0, 0, MonsterDifficulty.Normal), new Random(45));
                    Require(corpse.Items.OfType<Chitin>().Sum(chitin => chitin.Amount) == 5, $"Wrong chitin reward for {role}");
                }
                finally
                {
                    corpse.Delete();
                    fixture.Delete();
                }
            }
        }
        finally { foil.Delete(); }

        foreach (var slot in new[] { GearSlot.Ring, GearSlot.Amulet, GearSlot.Belt, GearSlot.Hands, GearSlot.Head,
                     GearSlot.Body, GearSlot.Shield, GearSlot.Weapon, GearSlot.Quiver })
        {
            var item = SolenQueenLoot.Roll(slot, 50, 0, new Random(124));
            Require(item != null && ClassGear.Slot(item) == slot, $"The queen loot pool cannot produce {slot}");
            item.Delete();
        }
    }

    private static void CheckSpiders(PlayerMobile target, Map map)
    {
        var widow = World.Mobiles.Values.OfType<SolenEncounter>().SingleOrDefault(creature => creature.Role == SolenRole.Widow);
        Require(widow != null, $"There is no widow at {SolenQueenSite.WidowChamber}");
        Require(widow.Home == new Point3D(5770, 1958, 4) && widow.Map == map && widow.InRange(widow.Home, 4)
            && map.CanFit(widow.Home, 16, checkMobiles: false)
            && widow.Name.StartsWith("Lady ") && widow.Body == 0x9D && CreatureProfiles.Level(widow) == 50
            && widow.Grade == EncounterGrade.Unique && !widow.IsSolenQueen && !ParagonBalance.TrySpawn(widow, map, 0),
            "Wrong widow spawn");

        var spiderling = new SolenEncounter("Spiderling");
        try
        {
            Require(spiderling.Name == "a spiderling" && spiderling.Body == 11 && CreatureProfiles.Level(spiderling) == 20,
                "Wrong spiderling appearance or level");
            target.MoveToWorld(new Point3D(5916, 1793, 0), map);
            spiderling.ApplyMeleeEffects(target, new Rolls(10));
            Require(target.Poisoned && !target.Paralyzed, "A spiderling hit should always poison and only sometimes paralyze");
            target.Poison = null;
            spiderling.ApplyMeleeEffects(target, new Rolls(9));
            Require(target.Poisoned && target.Paralyzed, "The spiderling missed its 10% paralysis proc");
            target.Poison = null;
            target.Paralyzed = false;

            widow.ApplyMeleeEffects(target, new Rolls(5, 25));
            Require(!TimedEffects.Snapshot().Any(state => state.Owner == target.Serial.Value && state.BleedMs > 0),
                "Open Wounds procced at or above the threshold");
            widow.ApplyMeleeEffects(target, new Rolls(5, 24));
            Require(TimedEffects.Snapshot().Any(state => state.Owner == target.Serial.Value && state.BleedMs > 0),
                "Open Wounds did not proc below the threshold");
        }
        finally { spiderling.Delete(); }
    }

    private sealed class Rolls(params int[] values) : Random
    {
        private int _index;
        public override int Next(int maxValue) => values[_index++];
    }

    private static void CheckPool(Spawner pool, int[] weights) =>
        Require(pool.Count == 1 && pool.Entries.Select(entry => entry.SpawnedProbability).SequenceEqual(weights)
            && pool.Entries.All(entry => entry.SpawnedMaxCount == 1), $"Wrong weights for {pool.Name}");

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
