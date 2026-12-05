// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Logging;
using Server.Mobiles;

namespace Sanctuary.Integration;

public static class HiryuSpawnChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(HiryuSpawnChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand("hiryu-spawn-check", "hiryu-spawn-check", _ =>
        Core.LoopContext.Post(() =>
        {
            try { Check(); Log.Information("hiryu-spawn-check: passed"); }
            catch (Exception e) { Log.Error(e, "hiryu-spawn-check: failed"); }
        }));

    private static void Check()
    {
        var spawner = new HiryuSpawner();
        var player = RecyclerVineChecks.Fresh();
        var redMoon = new RedMoon();
        var stranger = RecyclerVineChecks.Fresh();
        var rollParagon = ClassMapHooks.ParagonSpawning;
        try
        {
            ClassMapHooks.ParagonSpawning = (_, _) => { };
            FixtureSpace.Corridor(player, 6760, 16, 2600);
            spawner.MoveToWorld(new(player.X + 2, player.Y, player.Z), player.Map);
            Require(spawner.Entries.Select(e => e.SpawnedProbability).SequenceEqual(new[] { 45, 35, 10, 10 })
                && WorldChestSpawnLevels.Level(spawner) == 77, "Hiryu pool weights or chest level");

            CheckResident(0, 80, [10134, 10304, 10474], [76960, 79314, 81670]);
            CheckResident(1, 75, [9280, 9454, 9620], [65182, 67536, 69892]);
            var fledgeling = (HiryuFledgeling)CheckResident(2, 70, [8424, 8600, 8764], [53404, 55758, 58114]);
            Require(fledgeling.Tamable && fledgeling.FightMode == FightMode.None && !fledgeling.CanBeHarmful(player, false)
                && !BeastFeeding.NeedsMeat(fledgeling), "The fledgeling must be a peaceful mount");
            YewStory.Add(player, YewProgress.Taming);
            player.Skills.AnimalTaming.Cap = 120;
            player.Skills.AnimalTaming.Base = 109.9;
            Require(!MountTaming.CanTame(player, fledgeling), "The fledgeling accepted less than 110 taming");
            player.Skills.AnimalTaming.Base = 110;
            Require(MountTaming.CanTame(player, fledgeling) && MountTaming.Completed(player, fledgeling)
                && MountTravel.Active(player) == fledgeling && fledgeling.Spawner == null, "The fledgeling was not adopted as a mount");
            fledgeling.Delete();

            var kitsune = (HiryuKitsune)CheckResident(3, 75, [3340, 3402, 3462], [72702, 75330, 77956]);
            Require(kitsune.Name == "an unassuming traveler" && kitsune.Body.BodyID == 0x191 && kitsune.Female
                && kitsune.IsInvulnerable && !kitsune.IsEnemy(player),
                "The kitsune did not start in her friendly disguise");
            var disguise = (IScriptedSpeaker)kitsune;
            Require(disguise.Portrait == (ushort)NpcPortrait.BakeKitsune, "The kitsune dialogue portrait was missing");

            RegionalGamblingChecks.WithDialogueConnection(player, () =>
            {
                AskUntilWarned(player);
                RegionalGamblingChecks.Answer(player, PortraitProtocol.Leave);
                disguise.BeginConversation(player);
                Require(!Warned(player) && !kitsune.Revealed, "Leaving the conversation did not clear the warning");
            });

            redMoon.MoveToWorld(new(player.X + 1, player.Y + 1, player.Z), player.Map);
            Require(redMoon.SetControlMaster(player) && MercenaryCare.Register(player, redMoon, 1), "Could not recruit Red Moon");
            RegionalGamblingChecks.WithDialogueConnection(player, () =>
            {
                disguise.BeginConversation(player);
                var page = RegionalGamblingChecks.Page(player);
                Require(page.Speaker?.IsNarration == true && page.Line.Contains("exchange a brief glance"), "The silent glance was missing");
                RegionalGamblingChecks.Answer(player, 0);
                var name = RegionalGamblingChecks.Page(player).Speaker?.Name;
                Require(!string.IsNullOrEmpty(name) && page.Line.StartsWith($"{name} and Red Moon", StringComparison.Ordinal),
                    "The glance did not use the selected dialogue name");
                for (byte topic = 0; topic < 4; topic++)
                {
                    RegionalGamblingChecks.Answer(player, topic);
                    Require(RegionalGamblingChecks.Page(player).Speaker?.Name == name, "The traveler changed names during a conversation");
                }
                Require(!Warned(player) && !kitsune.Revealed, "The kitsune escalated while Red Moon was present");
            });

            stranger.MoveToWorld(player.Location, player.Map);
            RegionalGamblingChecks.WithDialogueConnection(stranger, () =>
            {
                AskUntilWarned(stranger);
                RegionalGamblingChecks.Answer(stranger, 1);
            });
            Require(kitsune.Revealed && kitsune.Body.BodyID == 246 && kitsune.Combatant == stranger
                && !kitsune.IsInvulnerable && !disguise.CanTalkTo(player), "The kitsune did not reveal and attack after a warning");
            Require(!kitsune.IsEnemyIgnoringLeash(player) && !kitsune.CanBeHarmful(player, false)
                && !kitsune.CanBeHarmful(redMoon, false), "A revealed kitsune could harm Red Moon or her companion");

            BaseCreature CheckResident(int slot, int minimumLevel, int[] life, int[] experience)
            {
                spawner.RemoveSpawns();
                Require(spawner.Spawn(slot, out _), $"Hiryu spawner entry {slot} did not spawn");
                var creature = (BaseCreature)spawner.Spawned.Keys.Single();
                var profile = CreatureProfiles.For(creature);
                int level = CreatureProfiles.Level(creature);
                var difficulty = MonsterVariants.Difficulty(creature);
                int index = level - minimumLevel;
                Require(index is >= 0 and <= 2 && creature.HitsMax == life[index] && profile.Rewards.Experience == experience[index]
                    && difficulty == MonsterDifficulty.Nightmare,
                    $"Wrong stats for Hiryu spawner entry {slot}: level {level}, {creature.HitsMax} life, {profile.Rewards.Experience} XP, {difficulty}");
                if (creature is EncounterCreature encounter)
                    Require(EncounterTreasure.Root(encounter) != null, $"No loot tree for Hiryu spawner entry {slot}");
                return creature;
            }

            void AskUntilWarned(PlayerMobile visitor)
            {
                disguise.BeginConversation(visitor);
                var name = RegionalGamblingChecks.Page(visitor).Speaker?.Name;
                Require(!string.IsNullOrEmpty(name) && name != kitsune.Name, "A personal name was missing from the conversation");
                for (int attempts = 0; attempts < 64 && !Warned(visitor); attempts++)
                {
                    RegionalGamblingChecks.Answer(visitor, 0);
                    Require(RegionalGamblingChecks.Page(visitor).Speaker?.Name == name, "The traveler changed names while answering or warning");
                }
                Require(Warned(visitor) && !kitsune.Revealed, "The warning did not precede the reveal");
            }
        }
        finally
        {
            ClassMapHooks.ParagonSpawning = rollParagon;
            ScriptedDialogue.CloseForSpeaker(player, spawner.Spawned.Keys.OfType<HiryuKitsune>().FirstOrDefault()?.Serial ?? Serial.Zero);
            spawner.Delete(); stranger.Delete(); redMoon.Delete(); player.Delete();
        }
    }

    private static bool Warned(PlayerMobile player) => RegionalGamblingChecks.Page(player).Line.StartsWith("Back off.", StringComparison.Ordinal);

    private static void Require(bool value, string message) => RuneChecks.Require(value, message);
}
