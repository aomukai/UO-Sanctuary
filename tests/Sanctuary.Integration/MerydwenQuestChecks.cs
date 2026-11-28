// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Server;
using Server.Gumps;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Movement;
using Server.Network;

namespace Sanctuary.Integration;

public static class MerydwenQuestChecks
{
    private const string Result = "merydwen-quest-check";
    private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(MerydwenQuestChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand(Result, "Exercise Merydwen's personal quest",
        _ => Core.LoopContext.Post(() => FixtureNetwork.Connected(Result, Check)));

    private static void Check(NetState network)
    {
        CheckDiscoveryOrder();
        CheckCoveOrder(network, letterFirst: true);
        CheckCoveOrder(network, letterFirst: false);
        var player = new PlayerMobile { Body = 0x190, Player = true, Name = "Merydwen quest fixture" };
        player.AddItem(new Backpack());
        player.Backpack.DropItem(new Gold(15000));
        ClassCreation.Profiles.Assign(player, DiabloClass.Barbarian);
        FixtureNetwork.Authenticate(network, player, "merydwen-quest-");
        player.MoveToWorld(Merydwen.InnLocation, Map.Trammel);
        var companion = Merydwen.Hire(player, out _);
        Require(companion != null && GoldHeld() == 10000, "Recruiting Merydwen did not collect the proper price.");
        int start = ClassStats.Level(player);
        ClassCreation.Profiles.AdvanceLevel(player, start + 2);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.None, "Merydwen opened up after only two levels.");
        ClassCreation.Profiles.AdvanceLevel(player, start + 3);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Invitation, "Three levels did not open Merydwen’s story.");

        Open(player, companion, companion);
        Continue(player, 4);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Broker, "Her story did not point to the shipbroker.");
        OpenRole(MerydwenRole.Broker);
        Continue(player, 4);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Passage, "The shipbroker did not point to Nujel’m.");

        OpenRole(MerydwenRole.OutboundCaptain);
        Reply(player, 0);
        Require(MerydwenQuest.PassagePaid(player) && GoldHeld() == 5000
            && player.InRange(new Point3D(3789, 1279, 0), 4), "First passage did not charge once and reach Nujel’m.");
        Require(MerydwenQuest.Present(player) == companion, "Merydwen did not travel with the Avatar.");
        CheckWalkableRoutes(player);
        OpenRole(MerydwenRole.ReturnCaptain);
        Reply(player, 0);
        Require(player.InRange(new Point3D(2736, 2166, 0), 4), "The return passage did not reach Buccaneer’s Den.");
        OpenRole(MerydwenRole.OutboundCaptain);
        Reply(player, 0);
        Require(GoldHeld() == 5000 && player.InRange(new Point3D(3789, 1279, 0), 4),
            "A repeat passage charged the Avatar or failed to sail.");

        var silas = OpenRole(MerydwenRole.Silas);
        Reply(player, 0);
        Reply(player, 0);
        Require(GoldHeld() == 4750 && MerydwenQuest.Stage(player) == MerydwenStage.Waiting,
            "The information deposit did not charge 250 and start the search.");
        var due = MerydwenQuest.SilasReturns(player);
        Require(due - DateTime.UtcNow > TimeSpan.FromMinutes(59) && !MerydwenQuest.SilasReady(player, due.AddTicks(-1))
            && MerydwenQuest.SilasReady(player, due), "Silas did not use an hour of wall-clock time.");
        var duringWait = ReadJournal(player);
        Require(duringWait.Entries.Select(entry => entry.Id).SequenceEqual(["invitation", "betrayal", "broker", "passage", "silas"])
            && duringWait.NextStep.Contains("Silas will return"), "The journal lost past entries or exposed undiscovered clues while waiting.");
        Reply(player, PortraitProtocol.Leave);
        var visitor = new PlayerMobile();
        Require(!MerydwenQuest.VisibleTo(player, silas) && MerydwenQuest.VisibleTo(visitor, silas),
            "Silas’s absence did not apply only to the quest player.");
        visitor.Delete();

        SetProgress(player, "SilasReturns", DateTime.UtcNow.AddSeconds(-1));
        Require(MerydwenQuest.VisibleTo(player, silas), "Silas was still hidden after the deadline.");
        player.Backpack.ConsumeTotal(typeof(Gold), 3000);
        OpenRole(MerydwenRole.Silas);
        Continue(player, 5);
        Require(Page(player).Replies[0].Text.Contains("earn it"), "An Avatar without the balance had no way to earn it.");
        Reply(player, 0);
        Require(GoldHeld() == 1750 && MerydwenQuest.Stage(player) == MerydwenStage.Waiting
            && MerydwenQuest.Present(player) == companion, "Insufficient funds changed the quest or dismissed Merydwen.");

        player.Backpack.DropItem(new Gold(3000));
        OpenRole(MerydwenRole.Silas);
        Continue(player, 6);
        Require(GoldHeld() == 2500 && MerydwenQuest.Stage(player) == MerydwenStage.Witness,
            "Silas did not charge the remaining 2,250 gold.");
        OpenRole(MerydwenRole.Ovummutt);
        Continue(player, 3);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Decision, "Ovummutt did not reveal Derane’s house.");
        if (Session(player) == null || Page(player).Line != "I want to confront Derane. Will you come with me?")
        {
            Open(player, companion, companion);
            Reply(player, 3);
        }
        Reply(player, 1);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Deferred && MerydwenQuest.Present(player) == companion,
            "Deferring the confrontation did not preserve Merydwen and her quest.");

        Open(player, companion, companion);
        Reply(player, 3);
        Reply(player, 0);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Confront, "The confrontation could not be resumed.");
        OpenRole(MerydwenRole.Derane);
        Continue(player, 4);
        Require(Page(player).Line.Contains("his own daughter"), "The confrontation did not reveal their relationship.");
        Continue(player, 7);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Complete && MerydwenQuest.Present(player) == companion,
            "The confrontation did not complete the quest and keep Merydwen.");
        var completed = ReadJournal(player);
        Require(completed.Status == StoryJournal.Status.Completed
            && completed.Entries.Take(duringWait.Entries.Count).SequenceEqual(duringWait.Entries)
            && completed.Entries[^1].Id == "settled"
            && CompanionChatContext.Build(player, companion).Facts.Contains("[merydwen/settled]")
            && !CompanionChatContext.Build(player, companion).Facts.Contains("[merydwen/medallion]"),
            "Completing her story lost earlier entries or exposed the medallion before the reveal.");
        Open(player, companion, companion);
        Reply(player, 0);
        Require(Page(player).Line.Contains("a settled account"), "The post-quest Derane line was missing.");
        Reply(player, 0);
        Reply(player, 1);
        Reply(player, 0);
        Require(Page(player).Speaker?.Portrait == (ushort)NpcPortrait.MerydwenMedallion,
            "Opening the medallion did not present its painting.");
        Require(ReadJournal(player).Entries.Skip(completed.Entries.Count).Single().Id == "medallion"
            && CompanionChatContext.Build(player, companion).Facts.Contains("[merydwen/medallion]"),
            "Seeing the medallion did not add a shared journal event.");

        SetProgress(player, "Stage", MerydwenStage.Deferred);
        Open(player, companion, companion);
        Reply(player, 3);
        Reply(player, 3);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Deferred, "Refusal dismissed her before confirmation.");
        Reply(player, 2);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Abandoned && MerydwenQuest.Present(player) == null
            && Merydwen.Hire(player, out _) == null && MerydwenQuest.PassagePaid(player),
            "Confirmed departure did not permanently end recruitment or preserve the paid ferry.");
        Log.Information("{Result}: passed", Result);

        int GoldHeld() => player.Backpack.GetAmount(typeof(Gold));
        MerydwenStoryNpc OpenRole(MerydwenRole role)
        {
            var actor = World.Mobiles.Values.OfType<MerydwenStoryNpc>().Single(npc => npc.Role == role);
            Open(player, companion, actor);
            return actor;
        }
    }

    private static StoryJournal.Chapter ReadJournal(PlayerMobile player) => StoryJournal.Read(
        StoryJournal.Contents.Single(topic => topic.Id == StoryJournal.Merydwen), StoryDiscoveries.None, [],
        MerydwenQuest.Journal(player), GrindStage.None, DateTimeOffset.UtcNow);

    private static void CheckDiscoveryOrder()
    {
        var topic = StoryJournal.Contents.Single(topic => topic.Id == StoryJournal.Cove);
        const StoryDiscoveries flags = StoryDiscoveries.CoveSiege | StoryDiscoveries.CoveJaana | StoryDiscoveries.DespiseLetter;
        var oldSave = StoryJournal.Read(topic, flags, [], default, default, DateTimeOffset.UtcNow);
        Require(oldSave.Entries.Select(entry => entry.Title).SequenceEqual(["The Watch at Cove", "An Old Friend in Cove"]),
            "Old discoveries did not retain their entries in their own story.");
        var newerSave = StoryJournal.Read(topic with { Title = "Cove (renamed)" }, flags, [9, 8, 12], default, default,
            DateTimeOffset.UtcNow);
        Require(newerSave.Entries.Select(entry => entry.Id).SequenceEqual(oldSave.Entries.Select(entry => entry.Id).Reverse()),
            "Story titles changed journal identity or journal chronology differed from acquisition order.");
    }

    private static void CheckCoveOrder(NetState network, bool letterFirst)
    {
        var player = new PlayerMobile { Body = 0x190, Player = true, Name = "Cove journal fixture" };
        player.AddItem(new Backpack());
        var profiles = ClassCreation.Profiles;
        profiles.Assign(player, DiabloClass.Barbarian);
        var account = FixtureNetwork.Authenticate(network, player, "cove-journal-");
        try
        {
            var jaana = World.Mobiles.Values.OfType<MayorJaana>().Single();
            var messenger = World.Items.Values.OfType<CoveMessenger>().Single();
            if (letterFirst)
            {
                TakeLetter();
                TalkToJaana();
            }
            else
            {
                TalkToJaana();
                TakeLetter();
            }

            var topic = StoryJournal.Contents.Single(entry => entry.Id == StoryJournal.Cove);
            var chapter = StoryJournal.Read(topic, profiles.Discoveries(player.Serial), profiles.DiscoveryOrder(player.Serial),
                default, default, DateTimeOffset.UtcNow);
            string[] discoveries = ["A Letter That Never Arrived", "An Old Friend in Cove"];
            if (!letterFirst)
                Array.Reverse(discoveries);
            Require(chapter.Entries.Select(entry => entry.Title).SequenceEqual(discoveries)
                && chapter.NextStep.Contains("back to Jaana"), "Cove journal chronology ignored the order of actual quest actions.");

            void TakeLetter()
            {
                player.MoveToWorld(messenger.Location, messenger.Map);
                var reply = new RelayInfo(1, [], [], [], []);
                new CoveMessenger.LetterGump(player, messenger).OnResponse(network, reply);
                Require(player.Backpack.FindItemByType<CoveDispatch>() != null, "The Cove letter could not be taken.");
            }

            void TalkToJaana()
            {
                player.MoveToWorld(jaana.Location, jaana.Map);
                Require(ScriptedDialogue.CanTalk(player, jaana), "The Cove fixture could not talk to Jaana.");
                jaana.BeginConversation(player);
            }
        }
        finally
        {
            network.Mobile = null;
            player.NetState = null;
            account[0] = null;
            network.Account = null;
            account.Delete();
            player.Delete();
        }
    }

    private static void CheckWalkableRoutes(PlayerMobile player)
    {
        var destinations = World.Mobiles.Values.OfType<MerydwenStoryNpc>()
            .Where(npc => npc.Role >= MerydwenRole.ReturnCaptain).ToList();
        var map = player.Map;
        var queue = new Queue<Point3D>();
        var visited = new HashSet<Point3D> { player.Location };
        queue.Enqueue(player.Location);
        bool previous = MovementImpl.AlwaysIgnoreDoors;
        MovementImpl.AlwaysIgnoreDoors = true;
        try
        {
            while (destinations.Count > 0 && queue.TryDequeue(out var at))
            {
                destinations.RemoveAll(npc => Utility.InRange(at, npc.Location, 3) && Math.Abs(at.Z - npc.Z) <= 4
                    && map.LineOfSight(new Point3D(at.X, at.Y, at.Z + 14), new Point3D(npc.X, npc.Y, npc.Z + 14)));
                for (var direction = Direction.North; direction <= Direction.Up; direction++)
                {
                    var next = at;
                    Movement.Offset(direction, ref next);
                    if (next.X is < 3630 or > 3840 || next.Y is < 1040 or > 1320
                        || !Movement.CheckMovement(player, map, at, direction, out int z))
                        continue;
                    next = new(next.X, next.Y, z);
                    if (visited.Add(next))
                        queue.Enqueue(next);
                }
            }
        }
        finally
        {
            MovementImpl.AlwaysIgnoreDoors = previous;
        }
        Require(destinations.Count == 0, $"No walking route from Nujel’m dock to {string.Join(", ", destinations.Select(npc => npc.Role))}.");
    }

    private static void Open(PlayerMobile player, Merydwen companion, ConversationNpc speaker)
    {
        for (int radius = 1; radius <= 3; radius++)
        for (int dx = -radius; dx <= radius; dx++)
        for (int dy = -radius; dy <= radius; dy++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                continue;
            var at = new Point3D(speaker.X + dx, speaker.Y + dy, speaker.Z);
            if (!speaker.Map.CanFit(at, 16, checkMobiles: false))
                continue;
            player.MoveToWorld(at, speaker.Map);
            if (speaker != companion)
                companion.MoveToWorld(at, speaker.Map);
            if (ScriptedDialogue.CanTalk(player, speaker))
            {
                speaker.BeginConversation(player);
                return;
            }
        }
        throw new InvalidOperationException($"No conversation position for {speaker.Name} at {speaker.Location}.");
    }

    private static object Session(PlayerMobile player)
    {
        var sessions = (IDictionary)typeof(ScriptedDialogue).GetField("_sessions", PrivateStatic).GetValue(null);
        return sessions[player.Serial];
    }

    private static ScriptedDialogue.Node Page(PlayerMobile player)
    {
        var session = Session(player);
        var type = session.GetType();
        var script = (IReadOnlyList<ScriptedDialogue.Node>)type.GetProperty("Script").GetValue(session);
        return script[(byte)type.GetProperty("Node").GetValue(session)];
    }

    private static void Continue(PlayerMobile player, int count)
    {
        for (int i = 0; i < count; i++)
            Reply(player, 0);
    }

    private static void Reply(PlayerMobile player, byte choice)
    {
        var session = Session(player);
        ScriptedDialogue.ReplyTo(player, (uint)session.GetType().GetProperty("Token").GetValue(session), choice);
    }

    private static void SetProgress(PlayerMobile player, string property, object value)
    {
        var profiles = typeof(MerydwenQuest).GetField("_profiles", PrivateStatic).GetValue(null);
        var journeys = (IDictionary)profiles.GetType().GetField("Journeys", BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(profiles);
        var journey = journeys[player.Serial];
        journey.GetType().GetProperty(property).SetValue(journey, value);
        journeys[player.Serial] = journey;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
