// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Buffers;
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
    private delegate void StatRequest(NetState network, SpanReader reader);

    public static void Configure()
    {
        ConsoleInputHandler.RegisterCommand(Result, "Exercise Merydwen's personal quest",
            _ => Core.LoopContext.Post(() => FixtureNetwork.Connected(Result, Check)));
        ConsoleInputHandler.RegisterCommand("rainsong-check", "Follow Rainsong’s letter to Nightwind",
            _ => Core.LoopContext.Post(() => FixtureNetwork.Connected("rainsong-check", CheckRainsong)));
    }

    private static void CheckRainsong(NetState network)
    {
        var player = GearDropChecks.Player();
        var observer = new PlayerMobile { Race = Race.Elf, Player = true };
        var account = FixtureNetwork.Authenticate(network, player, "rainsong-");
        var profiles = ClassCreation.Profiles;
        var topic = StoryJournal.Contents.Single(t => t.Id == StoryJournal.Rainsong);
        StoryJournal.Chapter Chapter() => StoryJournal.Read(topic, profiles.Discoveries(player.Serial),
            profiles.DiscoveryOrder(player.Serial), default, default, DateTimeOffset.UtcNow);
        try
        {
            var mayor = World.Mobiles.Values.OfType<MayorOfYew>().Single();
            var cleric = World.Mobiles.Values.OfType<EmpathAbbeyCleric>().Single();
            var ranger = World.Mobiles.Values.OfType<Nightwind>().Single(n => !n.Recruited);
            Require(Chapter().Entries.Count == 0 && Race.Elf.ValidateHair(true, ranger.HairItemID)
                && ranger.HairItemID == Hair.Long && ranger.HairHue == 0x45A, "Unexpected initial journal or Nightwind appearance");
            player.Backpack.DropItem(new YewKeepsake(player, YewKeepsakeKind.Letter));
            player.Backpack.DropItem(new YewKeepsake(player, YewKeepsakeKind.Ring));
            Require(Chapter().Entries.Count == 1, "Taking the letter did not start the journal");
            Open(player, null, mayor); Reply(player, 0);
            Require(Chapter().NextStep.Contains("Empath Abbey"), "Missing abbey lead");
            Open(player, null, cleric); Reply(player, 0);
            Require(Chapter().NextStep.Contains("recommendation"), "Missing recommendation");
            Open(player, null, mayor); Reply(player, 0);
            Require(Chapter().NextStep.Contains("Nightwind"), "Missing lead to Heartwood");
            Open(player, null, ranger); Reply(player, 0);
            Require(Chapter() is { Status: StoryJournal.Status.Completed, Entries.Count: 5 }, "Returning the ring did not finish the story");
            Reply(player, 1); Reply(player, 0); // Travel Together, Accept
            Require(MercenaryCare.ActiveStoryCompanion(player) is Nightwind companion
                && companion.HairItemID == Hair.Long && companion.HairHue == 0x45A,
                "Recruitment did not give the player a long-haired Nightwind");
            Require(!player.CanSee(ranger) && !ranger.CanTalkTo(player), "The owner can still see or talk to the Heartwood ranger");
            Require(BritainStory.MobileVisible(observer, ranger), "Recruitment hid the Heartwood ranger from another visitor");
            var flags = StoryDiscoveries.RainsongLetter | StoryDiscoveries.RainsongAbbey | StoryDiscoveries.RainsongFamily
                | StoryDiscoveries.RainsongPassage | StoryDiscoveries.RainsongRing;
            profiles.ForgetDiscovery(player.Serial, flags);
            YewStory.RestoreJournal(player);
            Require((profiles.Discoveries(player.Serial) & flags) == flags, "Saved Yew progress did not restore the journal");
        }
        finally
        {
            MercenaryCare.ActiveStoryCompanion(player)?.Delete();
            observer.Delete();
            network.Mobile = null;
            player.NetState = null;
            account[0] = null;
            network.Account = null;
            account.Delete();
            player.Delete();
        }
        Log.Information("rainsong-check: passed");
    }

    private static void Check(NetState network)
    {
        CheckDiscoveryOrder();
        CheckMeetingEntries();
        CheckCoveOrder(network, letterFirst: true);
        CheckCoveOrder(network, letterFirst: false);
        var player = new PlayerMobile { Body = 0x190, Player = true, Name = "Merydwen quest fixture" };
        player.AddItem(new Backpack());
        player.Backpack.DropItem(new Gold(15000));
        ClassCreation.Profiles.Assign(player, DiabloClass.Barbarian);
        FixtureNetwork.Authenticate(network, player, "merydwen-quest-");
        var negotiate = typeof(StatNetwork).GetMethod("Receive", PrivateStatic).CreateDelegate<StatRequest>();
        negotiate(network, new SpanReader([StatProtocol.Version, 0, 0, 0, 0, 1]));
        player.MoveToWorld(Merydwen.InnLocation, Map.Trammel);
        var freebooter = World.Mobiles.Values.OfType<Merydwen>().Single(npc => npc.GetType() == typeof(Merydwen) && !npc.Recruited);
        Require(ReadJournal(player).Entries.Count == 0, "Merydwen appeared before the first conversation.");
        Open(player, null, freebooter);
        Require(ReadJournal(player).Entries.Single().Title == "Met Merydwen"
            && MerydwenQuest.Stage(player) == MerydwenStage.None, "The first conversation did not introduce Merydwen before recruitment.");
        Open(player, null, freebooter);
        var profiles = ClassCreation.Profiles;
        Require(profiles.DiscoveryOrder(player.Serial).Count(bit => (1UL << bit) == (ulong)StoryDiscoveries.MetMerydwen) == 1,
            "Reopening the first conversation added another meeting.");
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
        var broker = OpenRole(MerydwenRole.Broker);
        Require(broker.Location == new Point3D(2778, 2132, 0), "The shipbroker did not move to the house above the dry dock.");
        Continue(player, 4);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Passage, "The shipbroker did not point to Nujel’m.");

        var captain = OpenRole(MerydwenRole.OutboundCaptain);
        Require(captain.Location == new Point3D(2745, 2164, -2), "Mara did not move onto the main pier.");
        Reply(player, 2);
        Require(Page(player).Line.Contains("marble steps"), "Mara described the wrong shore.");
        Reply(player, 0);
        Reply(player, 1);
        Require(Session(player) == null && GoldHeld() == 10000, "Deferring passage should close the conversation and keep the fare.");
        OpenRole(MerydwenRole.OutboundCaptain);
        Reply(player, 0);
        Require(MerydwenQuest.PassagePaid(player) && GoldHeld() == 5000
            && player.InRange(new Point3D(3789, 1279, 0), 4), "First passage did not charge once and reach Nujel’m.");
        Require(MerydwenQuest.Present(player) == companion, "Merydwen did not travel with the Avatar.");
        CheckWalkableRoutes(player, new Rectangle2D(3630, 1040, 211, 281), MerydwenRole.ReturnCaptain,
            MerydwenRole.Silas, MerydwenRole.Ovummutt, MerydwenRole.Derane);
        OpenRole(MerydwenRole.ReturnCaptain);
        Reply(player, 0);
        Require(player.InRange(MerydwenQuest.BucsLanding, 2), "The return passage did not reach Mara’s pier in Buccaneer’s Den.");
        CheckWalkableRoutes(player, new Rectangle2D(2715, 2115, 100, 75), MerydwenRole.Broker, MerydwenRole.OutboundCaptain);
        CheckDryDock(player);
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
        Require(duringWait.Entries.Select(entry => entry.Id).SequenceEqual(["met", "invitation", "betrayal", "broker", "passage", "silas"])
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
        Require(Page(player).Replies[0].Text == "Silas sent us.", "The Avatar did not lead with Silas’s name.");
        Reply(player, 0);
        Require(Page(player).Line.Contains("Why do you want to know about Edgar"), "Ovummutt skipped his question.");
        Reply(player, 0);
        Require(Page(player).Speaker?.Name == "Merydwen" && Page(player).Line.Contains("didn’t know the details"),
            "Merydwen did not answer Ovummutt herself.");
        Reply(player, 0);
        Require(Page(player).Line.StartsWith("I understand.") && Page(player).Line.Contains("north-eastern edge"),
            "Ovummutt did not acknowledge her answer before giving the address.");
        Continue(player, 3);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Decision, "Ovummutt did not reveal Derane’s house.");
        var derane = World.Mobiles.Values.OfType<MerydwenStoryNpc>().Single(npc => npc.Role == MerydwenRole.Derane);
        Require(!player.CanSee(derane), "Learning where Derane lives revealed him before agreeing to meet him.");
        if (Session(player) == null || Page(player).Line != "I want to confront Derane. Will you come with me?")
        {
            Open(player, companion, companion);
            Reply(player, 3);
        }
        Reply(player, 1);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Deferred && MerydwenQuest.Present(player) == companion,
            "Deferring the confrontation did not preserve Merydwen and her quest.");

        var corridor = new Point3D(3778, 1129, 20);
        var doorway = new Point3D(3777, 1129, 20);
        var room = new Point3D(3776, 1129, 20);
        Require(derane.Location == new Point3D(3772, 1127, 20) && derane.Direction == Direction.South,
            "Edgar was not sitting at the head of the table.");
        var guards = World.Mobiles.Values.OfType<NujelmResident>().Where(npc => npc.Role == NujelmRole.Guard)
            .OrderBy(npc => npc.Y).ToArray();
        Require(guards.Select(npc => npc.Location).SequenceEqual([new(3775, 1127, 20), new(3775, 1133, 20)])
            && guards.All(npc => npc.Home == npc.Location && npc.Map == derane.Map
                && npc.Map.CanFit(npc.Location, 16, checkMobiles: false)),
            "The two thugs were not posted inside Edgar’s room.");
        companion.MoveToWorld(corridor, derane.Map);
        Open(player, companion, companion);
        Require(!player.CanSee(derane), "Derane was visible at his house before the meeting was unlocked.");
        Reply(player, 3);
        Reply(player, 0);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Confront && player.CanSee(derane),
            "Accepting the confrontation did not reveal Derane.");
        var passerby = new PlayerMobile();
        Require(!MerydwenQuest.VisibleTo(passerby, derane), "Unlocking the meeting exposed Derane to another player.");
        passerby.Delete();
        Reply(player, PortraitProtocol.Leave);
        player.MoveToWorld(corridor, derane.Map);
        Require(Session(player) == null, "Edgar’s dialogue opened in the corridor.");
        player.Location = doorway;
        Require(Session(player) == null, "Edgar’s dialogue opened in the archway.");
        player.Location = room;
        Require(Session(player) != null && Page(player).Line == "“Stand down. I know her.”",
            "Entering the room did not automatically open Edgar’s dialogue.");
        var confrontation = Session(player);
        player.Location = new Point3D(3776, 1130, 20);
        Require(ReferenceEquals(confrontation, Session(player)), "Walking inside the room restarted the dialogue.");
        player.Location = doorway;
        Reply(player, 0);
        Require(Session(player) == null, "Edgar’s dialogue continued outside the room.");
        player.Location = room;
        Require(Session(player) != null && Page(player).Line == "“Stand down. I know her.”",
            "Returning to the room did not reopen the interrupted scene.");
        Continue(player, 4);
        Require(Page(player).Line.Contains("his own daughter"), "The confrontation did not reveal their relationship.");
        Continue(player, 7);
        Require(MerydwenQuest.Stage(player) == MerydwenStage.Complete && MerydwenQuest.Present(player) == companion,
            "The confrontation did not complete the quest and keep Merydwen.");
        Require(player.CanSee(derane), "Derane disappeared after the meeting.");
        var completed = ReadJournal(player);
        Require(completed.Status == StoryJournal.Status.Completed
            && completed.Entries.Take(duringWait.Entries.Count).SequenceEqual(duringWait.Entries)
            && completed.Entries[^1].Id == "settled"
            && CompanionChatContext.Build(player, companion).Facts.Contains("[merydwen/settled]")
            && !CompanionChatContext.Build(player, companion).Facts.Contains("[merydwen/medallion]"),
            "Completing her story lost earlier entries or exposed the medallion before the reveal.");
        Reply(player, PortraitProtocol.Leave);
        player.Location = doorway;
        player.Location = room;
        Require(Session(player) == null, "Re-entering the room replayed the completed confrontation.");
        companion.MoveToWorld(captain.Location, captain.Map);
        player.Location = new Point3D(3774, 1127, 20);
        derane.OnDoubleClick(player);
        Require(Session(player) != null && Page(player) is
            { Line: "Leave me alone, Avatar. Don’t come back.", Speaker: null, Replies.Length: 0 },
            "Edgar did not dismiss the Avatar directly after the confrontation.");
        companion.MoveToWorld(player.Location, player.Map);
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
        StoryJournal.Contents.Single(topic => topic.Id == StoryJournal.Merydwen), ClassCreation.Profiles.Discoveries(player.Serial),
        ClassCreation.Profiles.DiscoveryOrder(player.Serial),
        MerydwenQuest.Journal(player), GrindStage.None, DateTimeOffset.UtcNow);

    private static void CheckMeetingEntries()
    {
        var legacyJourney = new MerydwenJournalState(MerydwenStage.Invitation, false, 0);
        Require(Read(StoryJournal.Merydwen, journey: legacyJourney).Entries.Select(entry => entry.Id).SequenceEqual(["met", "invitation"]),
            "An existing Merydwen journey did not open with her meeting.");
        Require(Read(StoryJournal.Grind, grind: GrindStage.JailAccess).Entries.Count == 0
            && Read(StoryJournal.Grind, grind: GrindStage.Met).Entries.Single() is { Id: "jail", Title: "Met Grind Hrodisson" },
            "Grind’s meeting did not use the existing jail entry after the first conversation.");
        Require(Read(StoryJournal.Celeste, StoryDiscoveries.MetCeleste) is { NextStep: "", Entries.Count: 1 }
            && Read(StoryJournal.Celeste, StoryDiscoveries.CelesteDrake).Entries.Select(entry => entry.Title)
                .SequenceEqual(["Met Celeste", "The Drake in Covetous"]),
            "Celeste’s meeting did not precede her equipment lead, including on old saves.");
        Require(Read(StoryJournal.Wolfgang, StoryDiscoveries.UnexpectedSummons).Entries.Count == 0
            && Read(StoryJournal.Wolfgang, StoryDiscoveries.MetWolfgang).Entries.Single().Title == "Met Wolfgang"
            && Read(StoryJournal.Nightwind, StoryDiscoveries.MetNightwind).Entries.Single().Title == "Met Nightwind",
            "Meeting flags did not reveal only their own companion’s story.");

        static StoryJournal.Chapter Read(string id, StoryDiscoveries known = default, MerydwenJournalState journey = default,
            GrindStage grind = default) => StoryJournal.Read(StoryJournal.Contents.Single(topic => topic.Id == id), known, [],
                journey, grind, DateTimeOffset.UtcNow);
    }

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

    private static void CheckDryDock(PlayerMobile player)
    {
        var map = player.Map;
        foreach (var (x, y, graphic, kind) in BucsShipyardLayout.Tiles())
        {
            int matches = 0;
            foreach (var tile in map.Tiles.GetStaticTiles(x, y))
            {
                if (tile.ID == graphic && tile.Z == 0)
                    matches++;
                Require(!BucsShipyardLayout.CoversBrush(x, y, tile.Z, tile.ID), "Brush protruded through the new deck.");
            }
            Require(matches == 1, "A shipyard map tile was missing or duplicated.");
            var data = TileData.ItemTable[graphic];
            Require(kind != 'W' || (data.Flags & TileFlag.Surface) != 0, "A deck tile had no surface.");
            Require(kind != 'B' || (data.Flags & TileFlag.Impassable) != 0, "A shipyard structure lacked collision.");
        }
        var path = new Point3D(2774, 2136, 0);
        Require(Movement.CheckMovement(player, map, path, Direction.South, out int deckZ) && deckZ == 1,
            "The dirt road did not lead onto the timber landing.");
        Require(Movement.CheckMovement(player, map, new Point3D(2774, 2137, deckZ), Direction.North, out int roadZ)
            && roadZ == 0, "The player could not walk back to the broker from the landing.");
        Require(!Movement.CheckMovement(player, map, new Point3D(2778, 2143, 1), Direction.South, out _),
            "The player could enter the ship under repair.");
        foreach (var item in map.GetItemsInBounds<Static>(new Rectangle2D(2772, 2135, 15, 23)))
            Require(item.Name is not ("a dry dock" or "a shipyard landing" or "dry dock gangway"),
                "An old dock, landing or gangway blocker remained in the yard.");
        for (int y = 2141; y <= 2148; y++)
            foreach (var item in map.GetItemsAt<Static>(new Point3D(2779, y, 0)))
                Require(item.Movable || item.Name != null || item.ItemID is not (0x07CD or 0x03A5),
                    "A board or piling from the old approach remained in the world.");
    }

    private static void CheckWalkableRoutes(PlayerMobile player, Rectangle2D area, params MerydwenRole[] roles)
    {
        var destinations = World.Mobiles.Values.OfType<MerydwenStoryNpc>()
            .Where(npc => roles.Contains(npc.Role)).ToList();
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
                    if (!area.Contains(next)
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
        Require(destinations.Count == 0, $"No walking route from {player.Location} to {string.Join(", ", destinations.Select(npc => npc.Role))}.");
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
            if (companion != null && speaker != companion)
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
