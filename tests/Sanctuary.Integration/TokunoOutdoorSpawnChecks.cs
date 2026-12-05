// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Engines.Spawners;
using Server.Gumps;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class TokunoOutdoorSpawnChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(TokunoOutdoorSpawnChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("tokuno-outdoor-check", "tokuno-outdoor-check", _ =>
        Core.LoopContext.Post(() =>
        {
            try { Check(); Log.Information("tokuno-outdoor-check: passed"); }
            catch (Exception e) { Log.Error(e, "tokuno-outdoor-check: failed"); }
        }));

    private sealed class FixedRoll(int value) : Random
    {
        public override int Next(int maxValue) => Math.Clamp(value, 0, maxValue - 1);
        public override int Next(int minValue, int maxValue) => Math.Clamp(value, minValue, maxValue - 1);
    }

    private static void Check()
    {
        var player = RecyclerVineChecks.Fresh();
        var spider = new TokunoSpider();
        var undead = new TokunoUndead();
        var swamp = new TokunoSwamp();
        var rollParagon = ClassMapHooks.ParagonSpawning;
        try
        {
            ClassMapHooks.ParagonSpawning = (_, _) => { };
            CheckPool(spider, player, TokunoOutdoorRoster.Spider, [50, 30, 20], 74);
            CheckPool(undead, player, TokunoOutdoorRoster.Undead, [20, 20, 20, 20, 20], 64);
            CheckPool(swamp, player, TokunoOutdoorRoster.Swamp, [20, 20, 20, 20, 20], 70);
            CheckPoison(player);
            CheckBoglings(player);
        }
        finally
        {
            ClassMapHooks.ParagonSpawning = rollParagon;
            spider.Delete(); undead.Delete(); swamp.Delete(); player.Delete();
        }
    }

    private static void CheckPool(Spawner spawner, PlayerMobile player, TokunoOutdoorRole[] roles, int[] weights, int chestLevel)
    {
        Require(AddGump.ExactMatch(spawner.Name) == spawner.GetType(), $"[add could not resolve {spawner.Name}");
        spawner.MoveToWorld(new(player.X + 5, player.Y, player.Z), player.Map);
        Require(spawner.Entries.Select(entry => entry.SpawnedProbability).SequenceEqual(weights)
            && WorldChestSpawnLevels.Level(spawner) == chestLevel, $"{spawner.Name} weights or chest level");
        for (int slot = 0; slot < roles.Length; slot++)
        {
            var role = roles[slot];
            Require(spawner.Spawn(slot, out _), $"{spawner.Name} could not spawn {role.Profile.Id}");
            var resident = (TokunoOutdoorEncounter)spawner.Spawned.Keys.Single();
            CheckProfile(resident, role, resident.Basis.Level);
            spawner.RemoveSpawns();

            for (int level = role.Profile.MinimumLevel; level <= role.Profile.MaximumLevel; level++)
            {
                var creature = new TokunoOutdoorEncounter(role.Profile.Id, new FixedRoll(level));
                try { CheckProfile(creature, role, level); }
                finally { creature.Delete(); }
            }
        }
    }

    private static void CheckProfile(TokunoOutdoorEncounter creature, TokunoOutdoorRole role, int level)
    {
        var stats = role.AtLevel(level);
        var secondary = stats.Secondary.Rating == 0 ? stats.Primary : stats.Secondary;
        var profile = CreatureProfiles.For(creature);
        Require(creature.Dungeon == role.Profile && creature.Body.BodyID == role.Profile.Body
            && profile.Level == level && creature.Difficulty == MonsterDifficulty.Nightmare && creature.EncounterPlayers == 3
            && creature.HitsMax == stats.Life * 2 && profile.Rewards.Experience == stats.Experience * 2
            && profile.Defense == stats.Defense && profile.Traits == role.Traits
            && profile.Attack1.AttackRating == stats.Primary.Rating && profile.Attack1.MinDamage == stats.Primary.Min
            && profile.Attack1.MaxDamage == stats.Primary.Max && profile.Attack2.AttackRating == secondary.Rating
            && profile.Attack2.MinDamage == secondary.Min && profile.Attack2.MaxDamage == secondary.Max
            && profile.Resistances == role.Profile.Resistances with { Lightning = TokunoSpawnLightning.Outdoor(level) }
            && NpcUoCombat.Loadout(creature).SequenceEqual(role.Profile.UoAbilities),
            $"{role.Profile.Id} level {level} did not retain its profile ({creature.Grade}, {creature.HitsMax} HP, {profile.Rewards.Experience} XP)");
        var root = EncounterTreasure.Root(creature);
        Require(role.Profile.Id == TokunoOutdoorRoster.SwampTentacle
            ? root == "" && EncounterTreasure.Roll(creature, new FixedRoll(0)).Count == 0
            : !string.IsNullOrEmpty(root), $"{role.Profile.Id} has the wrong treasure policy");
    }

    private static void CheckPoison(PlayerMobile player)
    {
        var corpse = new TokunoOutdoorEncounter(TokunoOutdoorRoster.PoisonousCorpse);
        var hitRoll = PlayerBasicContact.HitRoll;
        try
        {
            corpse.MoveToWorld(new(player.X + 1, player.Y, player.Z), player.Map);
            AOS.Damage(corpse, player, 10, false, 0, 100, 0, 0, 0, spellDamage: true);
            AOS.Damage(corpse, player, 10, false, 100, 0, 0, 0, 0, archer: true, weaponDamage: true);
            Require(!player.Poisoned, "A spell or ranged hit triggered poison retaliation");
            AOS.Damage(corpse, player, 10, false, 100, 0, 0, 0, 0, weaponDamage: true);
            Require(player.Poison == Poison.Greater && !corpse.Poisoned, "A native melee hit did not poison the attacker");
            player.CurePoison(player);

            PlayerBasicContact.HitRoll = () => 0;
            for (int attempt = 0; attempt < 64 && !player.Poisoned; attempt++)
                PlayerBasicContact.Release(player, corpse, () => true, TimedEffects.Now);
            Require(player.Poison == Poison.Greater && !corpse.Poisoned, "A player melee hit did not poison the attacker");
        }
        finally
        {
            PlayerBasicContact.HitRoll = hitRoll;
            player.CurePoison(player);
            corpse.Delete();
        }
    }

    private static void CheckBoglings(PlayerMobile player)
    {
        var bog = new TokunoOutdoorEncounter(TokunoOutdoorRoster.BogThing);
        var hit = new FixedRoll(0);
        try
        {
            bog.MoveToWorld(new(player.X + 3, player.Y, player.Z), player.Map);
            Require(!bog.TrySpawnBogling(player, new FixedRoll(1)), "A roll outside the 10% window spawned a Bogling");
            for (int i = 0; i < 5; i++)
                Require(bog.TrySpawnBogling(player, hit), $"Could not spawn Bogling {i + 1}");
            var first = Boglings();
            Require(first.Length == 5 && !bog.TrySpawnBogling(player, hit), "The concurrent Bogling cap failed");
            foreach (var bogling in first)
            {
                CheckProfile(bogling, TokunoOutdoorRoster.Find(TokunoOutdoorRoster.Bogling), 60);
                Require(bogling.Combatant == player, "A reinforcement did not target the attacker");
                bogling.Delete();
            }
            for (int i = 0; i < 5; i++)
                Require(bog.TrySpawnBogling(player, hit), $"Could not replace Bogling {i + 1}");
            foreach (var bogling in Boglings())
                bogling.Delete();
            Require(bog.BoglingsSpawned == 10 && !bog.TrySpawnBogling(player, hit), "The lifetime Bogling cap failed");

            TokunoOutdoorEncounter[] Boglings() => World.Mobiles.Values.OfType<TokunoOutdoorEncounter>()
                .Where(creature => creature.Dungeon.Id == TokunoOutdoorRoster.Bogling && creature.Map == bog.Map
                    && !creature.Deleted && creature.InRange(bog, 4)).ToArray();
        }
        finally { bog.Delete(); }
    }

    private static void Require(bool value, string message) => RuneChecks.Require(value, message);
}
