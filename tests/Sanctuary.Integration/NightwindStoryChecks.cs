// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Text;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Entry = Sanctuary.StoryJournal.CompanionEntry;

namespace Sanctuary.Integration;

public static class NightwindStoryChecks
{
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(NightwindStoryChecks));
    public static void Configure()
    {
        Register("nightwind-story-check", Check);
        Register("nightwind-story-reload-check", Reload);
    }
    private static void Register(string command, Action check) => ConsoleInputHandler.RegisterCommand(command, command,
        _ => Core.LoopContext.Post(() =>
        {
            try { check(); Log.Information("{Command}: passed", command); }
            catch (Exception e) { Log.Error(e, "{Command}: failed", command); }
        }));
    private sealed class TownRoll(int value) : Random
    {
        internal int Calls;
        public override int Next(int max) { Calls++; return value; }
    }
    private static void Require(bool value, string detail) { if (!value) throw new InvalidOperationException(detail); }

    private static void Check()
    {
        var p = new PlayerMobile { Name = "Coffin traveller", Player = true, Body = 400 };
        var other = new PlayerMobile { Name = "Unknowing traveller", Player = true, Body = 400 };
        ClassCreation.Profiles.Assign(p, DiabloClass.Druid);
        ClassCreation.Profiles.Assign(other, DiabloClass.Assassin);
        var vael = World.Mobiles.Values.OfType<YewVampire>().Single();
        Require(vael.Location == YewStory.VampirePost && NightwindStory.Visible(p, vael), "Original Vael placement");
        var corpse = new Corpse(vael, []);
        YewVampire.LeaveKeepsakes(p, corpse);
        Require(!NightwindStory.Visible(p, vael) && NightwindStory.Visible(other, vael), "Per-avatar first death");
        corpse.Delete();
        if (p.Backpack == null) p.AddItem(new Backpack());
        YewVampire.RecoverKeepsakes(p);
        YewVampire.RecoverKeepsakes(p);
        Require(p.Backpack.Items.OfType<YewKeepsake>().Count() == 2, "Recover missing original loot once");

        var guide = World.Mobiles.Values.OfType<Nightwind>().Single(n => !n.Recruited);
        YewStory.Add(p, YewProgress.Heartwood);
        p.MoveToWorld(guide.Location, guide.Map);
        void Click(byte choice = 0) => RegionalGamblingChecks.Answer(p, choice);
        void Choose(string label)
        {
            var choices = RegionalGamblingChecks.Page(p).Replies;
            int index = Array.FindIndex(choices, r => r.Text == label);
            Require(index >= 0, "Missing dialogue option " + label);
            Click((byte)index);
        }
        RegionalGamblingChecks.WithDialogueConnection(p, () =>
        {
            guide.BeginConversation(p); Choose("Wedding Ring"); Choose("Travel Together"); Choose("Accept");
            var w = NightwindStory.Present(p);
            Require(w != null, "Nightwind recruitment");
            w.AIObject.AITimer.Stop();
            void At(Point3D pos, Map map) { p.MoveToWorld(pos, map); w.MoveToWorld(pos, map); }
            void Expect(Entry stage) => Require(NightwindStory.Stage(p) == stage, $"Expected {stage}, got {NightwindStory.Stage(p)}");
            string Facts()
            {
                var chat = CompanionChatContext.Build(p, w);
                Require(chat.Character == CompanionChatCharacter.Nightwind && Encoding.UTF8.GetByteCount(chat.Facts) <= 4096, "Ranger chat protocol");
                return chat.Facts;
            }
            w.BeginConversation(p); Expect(default);
            ClassCreation.Profiles.AdvanceLevel(p, 4);
            w.BeginConversation(p); Expect(Entry.VaelChamber);
            Require(!Facts().Contains("Lethiel"), "Early vampire name");
            var indices = new[] { Entry.CoffinAsh, Entry.CoffinThread, Entry.CoffinAwake };
            var positions = new Point3D[] { new(1002, 770, -60), new(1002, 771, -60), new(1010, 766, -60) };
            for (int i = 0; i < 3; i++)
            {
                At(positions[i], Map.Trammel);
                Require(p.Map.CanFit(p.X, p.Y, p.Z, 16, false, false, true), "Coffin approach " + i);
                var handle = World.Items.Values.OfType<NightwindCoffinHandle>().Single(h => h.X == NightwindStory.Coffins[i].X && h.Y == NightwindStory.Coffins[i].Y);
                handle.OnDoubleClick(p); Expect(indices[i]);
            }
            var foe = w.CoffinFoe;
            Require(foe != null && !NightwindStory.Visible(other, foe) && NightwindStory.Search(p, w, 2) && w.CoffinFoe == foe, "Personal single encounter");
            foe.Damage(100000, other);
            Require(foe.Alive, "Bystander killed quest encounter");
            foe.Damage(100000, p); Expect(Entry.VampireFallen);
            w.BeginConversation(p); Click(); Expect(Entry.GreenEyes);
            var assistant = World.Mobiles.Values.OfType<Thaelion>().Single();
            var brother = World.Mobiles.Values.OfType<Eranil>().Single();
            At(assistant.Location, Map.Trammel); w.BeginConversation(p); Expect(Entry.GreenEyes);
            At(assistant.Location, Map.Ilshenar); w.BeginConversation(p); Expect(Entry.LakeshireLead);
            assistant.BeginConversation(p); Click(); Expect(Entry.SisterNamed);
            At(brother.Location, Map.Ilshenar); brother.BeginConversation(p); Click(); Expect(Entry.LethielNote);
            Click(); Choose("What if he did choose to leave?"); Choose("And the letter?");
            Require(RegionalGamblingChecks.Page(p).Line.Contains("ever unfolded it"), "Missing uncertainty after Eranil");
            w.BeginConversation(p); Choose("About Lethiel’s note…"); Expect(Entry.LethielNote);
            Require(Facts().Contains("wondered if that was Vael") && !Facts().Contains("enthralled"), "Confused suspicion with testimony");
            var miss = new TownRoll(99);
            NightwindStory.Entered(p, w, w.LastTown, miss);
            Require(miss.Calls == 0, "Rolled inside same town");
            NightwindStory.Entered(p, w, null, miss);
            NightwindStory.Entered(p, w, "entry", miss);
            Require(miss.Calls == 1 && NightwindStory.Stage(p) == Entry.LethielNote, "Miss still summoned Vael");
            var hit = new TownRoll(0);
            NightwindStory.Entered(p, w, NightwindStory.TownName(p.Map, p.Location), hit);
            Expect(Entry.VaelReturned);
            Require(!NightwindStory.Visible(other, w.Father) && !Facts().Contains("enthralled"), "Return revealed too much");
            w.BeginConversation(p); Click(); Expect(Entry.VaelTruth);
            Require(Facts().Contains("enthralled"), "Missing testimony");
            Click(); Click(); Expect(Entry.LastRequest);
            // Save here. The final walk begins when the restored page closes after restart.
            var identities = new (ConversationNpc Actor, CompanionChatCharacter Id)[] {
                (new Wolfgang(),CompanionChatCharacter.Wolfgang),(new Merydwen(),CompanionChatCharacter.Merydwen),
                (new Celeste(),CompanionChatCharacter.Celeste),(new GrindHrodisson(),CompanionChatCharacter.Grind),
                (new Iolo(),CompanionChatCharacter.Iolo),(new Fujimoto(),CompanionChatCharacter.Fujimoto),
                (new RedMoon(),CompanionChatCharacter.RedMoon),(new Zevior(),CompanionChatCharacter.Zevior)};
            foreach (var (actor, id) in identities)
            {
                var chat = CompanionChatContext.Build(other, actor);
                Require(chat?.Character == id && !chat.Facts.Contains("Lethiel"), "Chat identity " + id);
                if (actor is RedMoon)
                {
                    Require(!chat.Facts.Contains("kitsune"), "Early identity reveal");
                    CompanionJournal.Record(other, Entry.FoxRevealed);
                    Require(CompanionChatContext.Build(other, actor).Facts.Contains("kitsune"), "Missing witnessed change");
                }
                actor.Delete();
            }
        });
    }

    private static void Reload()
    {
        var p = World.Mobiles.Values.OfType<PlayerMobile>().Single(m => m.Name == "Coffin traveller");
        if (p.Map == Map.Internal) p.MoveToWorld(p.LogoutLocation, p.LogoutMap);
        p.ClaimAutoStabledPets();
        var w = (Nightwind)MercenaryCare.ActiveStoryCompanion(p);
        Require(w.LevelsTogether == 3 && w.Father is { Deleted: false } && w.Father.AvatarId == p.Serial, "Lost reunion after save");
        RegionalGamblingChecks.WithDialogueConnection(p, () =>
        {
            w.MoveToWorld(p.Location, p.Map);
            w.BeginConversation(p); RegionalGamblingChecks.Answer(p, PortraitProtocol.Leave);
            Require(NightwindStory.Stage(p) == Entry.LastLight && p.Map == Map.Ilshenar && NightwindStory.TownName(p.Map, p.Location) == null
                && p.InRange(w, 3) && p.InRange(w.Father, 3), "Failed to move family outside");
            RegionalGamblingChecks.Answer(p, 0);
            Require(NightwindStory.Stage(p) == Entry.VaelAtRest && (w.Father == null || w.Father.Deleted), "Unfinished farewell");
            Require(CompanionChatContext.Build(p, w).Facts.Contains("He can rest now"), "Missing final checkpoint");
            RegionalGamblingChecks.Answer(p, 0);
            Require(RegionalGamblingChecks.Page(p).Line == "Not about how he died.", "Missing grief conversation");
            RegionalGamblingChecks.Answer(p, 0);
            Require(RegionalGamblingChecks.Page(p).Line.Contains("Lady Longlocks"), "Missing memory of Vael at home");
        });
    }
}
