// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class YomotsuChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(YomotsuChecks));
    private const string Command = "yomotsu-check";

    public static void Configure() => ConsoleInputHandler.RegisterCommand(Command, "Check the Yomotsu Mines pool", _ =>
        Core.LoopContext.Post(Check));

    private static void Require(bool value, string message)
    {
        if (!value)
            throw new InvalidOperationException(message);
    }

    private sealed class LastLevel : Random
    {
        public override int Next(int minValue, int maxValue) => maxValue - 1;
    }

    private static void Check()
    {
        var player = RecyclerVineChecks.Fresh();
        var pool = new Yomotsu();
        var warrior = new YomotsuEncounter(YomotsuEncounter.Warrior, new LastLevel());
        var priest = new YomotsuEncounter(YomotsuEncounter.Priest, new LastLevel());
        var veiler = new YomotsuEncounter(YomotsuEncounter.Priest, new LastLevel());
        var elder = new YomotsuEncounter(YomotsuEncounter.Elder, new LastLevel());
        var miner = new YomotsuEncounter(YomotsuEncounter.Miner, new LastLevel());
        var beetle = new YomotsuEncounter(YomotsuEncounter.FireBeetle, new LastLevel());
        var distant = new YomotsuEncounter(YomotsuEncounter.FireBeetle);
        var creatures = new[] { warrior, priest, veiler, elder, miner, beetle, distant };

        void Cleanup()
        {
            foreach (var creature in creatures)
                creature.Delete();
            pool.Delete();
            player.Delete();
        }

        void Step(Action action)
        {
            try { action(); }
            catch (Exception error) { Cleanup(); Log.Error(error, "{Command}: failed", Command); }
        }

        Step(() =>
        {
            FixtureSpace.Corridor(player, 6790, 25, 2480);
            pool.MoveToWorld(new(player.X + 10, player.Y, player.Z), player.Map);
            Require(pool.Entries.Select(entry => entry.SpawnedProbability).SequenceEqual(new[] { 20, 15, 15, 40, 10 })
                && WorldChestSpawnLevels.Level(pool) == 68, "Pool weights or chest level");
            pool.Respawn();
            Require(pool.Spawned.Keys.Single() is YomotsuEncounter, "Spawner did not construct its resident");
            pool.Delete();

            Require(creatures.All(c => c.Difficulty == MonsterDifficulty.Hell && c.EncounterPlayers == 5 && c.EnergyResistance >= 100),
                "Difficulty, player scaling or lightning immunity");
            Require(creatures.All(c => EncounterTreasure.Root(c).StartsWith("Act 5 (H) ", StringComparison.Ordinal)),
                "Yomotsu role is missing its Hell treasure class");
            Require(warrior.Basis.Level == 70 && warrior.HitsMax == 20055 && warrior.EncounterProfile.Attack2.AttackRating == 3263
                && warrior.Weapon is ExecutionersAxe && priest.Basis.Level == 73 && priest.HitsMax == 18726
                && elder.Basis.Level == 75 && elder.HitsMax == 28680 && elder.EncounterProfile.Attack2.AttackRating == 10113
                && miner.Body == TokunoAppearance.YomotsuMiner && miner.Body.IsMonster && miner.Weapon is Pickaxe,
                "Baked statistics, equipment or miner animation body");

            Place(warrior, 4);
            Place(priest, 2);
            Place(beetle, 5);
            Place(distant, 11);
            Require(NamedElements.Damage(player, beetle, 100, "fire") == 0 && NamedElements.Damage(player, beetle, 100, "ltng") == 0
                && NamedElements.Damage(player, beetle, 100, "cold") > 0 && !beetle.IsEnemy(player) && ClassCombat.IsHostile(player, beetle),
                "Fire beetle immunities or neutral attackable behavior");
            player.DoHarmful(warrior);
            beetle.OnThink();
            distant.OnThink();
            Require(beetle.Combatant == player && distant.Combatant == null, "Fire beetle did not respect the five-tile assist range");
            player.DoHarmful(distant);
            Require(distant.IsEnemy(player), "Attacking a neutral fire beetle did not give it an enemy");

            warrior.Hits = 1000;
            Require(priest.Combatant == null && NpcUoCombat.Think(priest), "Idle priest did not start healing an ally");
            Timer.DelayCall(TimeSpan.FromSeconds(3.4), () => Step(() =>
            {
                Require(warrior.Hits > 1000 && !priest.Hidden, "Greater Heal did not reach the wounded warrior");
                Place(veiler, 8);
                Require(ClassCombat.Begin(player, veiler) && veiler.IsTargeted(10), "Priest did not recognize the player's attack target");
                Require(NpcUoCombat.Think(veiler) && veiler.Spell != null, "Targeted priest did not start casting Invisibility");
                long deadline = Core.TickCount + 6500;
                CheckVeil();

                void CheckVeil()
                {
                    if (!veiler.Hidden)
                    {
                        Require(Core.TickCount < deadline,
                            $"Targeted priest did not become invisible (spell recovery {veiler.NextSpellTime - Core.TickCount} ms)");
                        Timer.DelayCall(TimeSpan.FromMilliseconds(100), () => Step(CheckVeil));
                        return;
                    }

                    Require(veiler.NextCombatTime - Core.TickCount is >= 9500 and <= 10000, "Priest did not get the ten-second veil");
                    ClassCombat.Stop(player);
                    Timer.DelayCall(TimeSpan.FromSeconds(10.1), () => Step(() =>
                    {
                        Require(!veiler.Hidden, "Priest remained hidden after the veil expired");
                        Cleanup();
                        Log.Information("{Command}: passed", Command);
                    }));
                }
            }));
        });

        void Place(YomotsuEncounter creature, int offset)
        {
            creature.MoveToWorld(new(player.X + offset, player.Y, player.Z), player.Map);
            creature.AIObject?.AITimer.Stop();
        }
    }
}
