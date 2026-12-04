// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;
using Entry = Sanctuary.StoryJournal.CompanionEntry;
using Node = Sanctuary.ScriptedDialogue.Node;
using Voice = Sanctuary.ScriptedDialogue.Voice;

namespace Sanctuary;

public static class WolfgangQuest
{
    internal static readonly Point3D Workshop = new(1425, 1653, 10), Guild = new(6040, 1436, 5),
        House = new(1903, 2687, 10), Escape = new(1842, 2779, 0), Bench = new(1424, 1652, 10);
    private static JuliaTheTinker _julia;
    private static BessWren _guildBess;
    private static readonly Voice Julia = new("Julia", (ushort)NpcPortrait.Julia), Bess = new("Bess Wren", (ushort)NpcPortrait.BessWren);
    private static readonly Voice Wolf = Wolfgang.Voice;
    internal static bool Left(PlayerMobile p) => StoryCombatCompanion.Knows(p, Entry.WolfgangLeft);
    internal static Entry Stage(PlayerMobile p)
    {
        var entries = ClassCreation.Profiles.DiscoveryOrder(p.Serial);
        for (int i = entries.Count - 1; i >= 0; --i)
            if (entries[i] is >= (byte)Entry.MissingValve and <= (byte)Entry.WolfgangLeft)
                return (Entry)entries[i];
        return default;
    }

    public static void Configure() => EventSink.ServerStarted += () =>
    {
        // Containers and their equipment must have finished loading before we unpack a saved disguise.
        foreach (var guard in World.Mobiles.Values.OfType<Wolfgang>())
            if (guard.GuardKit != null || guard.WorkSmock != null) guard.PutUniformOn();
        _julia = Post(Workshop, () => new JuliaTheTinker());
        _guildBess = Post(Guild, () => new BessWren());
        Post(new(1424, 1653, 10), () => new BessWren());
    };

    private static T Post<T>(Point3D at, Func<T> create) where T : ConversationNpc
    {
        var existing = World.Mobiles.Values.OfType<T>().FirstOrDefault(m => m.Map == Map.Trammel && m.Location == at);
        if (existing != null) return existing;
        var actor = create();
        actor.Home = at;
        actor.MoveToWorld(at, Map.Trammel);
        return actor;
    }

    internal static bool Travelling(PlayerMobile p, Wolfgang w) => p.Alive && w is { Alive: true, IsDeadPet: false, Recruited: true }
        && w.ControlMaster == p && p.Map == w.Map && Math.Abs(p.Z - w.Z) < 16 && p.InRange(w, 16) && MercenaryCare.IsCompanion(p, w);
    private static Wolfgang Partner(PlayerMobile p) => MercenaryCare.ActiveStoryCompanion(p) is Wolfgang w && Travelling(p, w) ? w : null;
    private static bool Within(PlayerMobile p, Point3D at, int range) => p.Map == Map.Trammel && Math.Abs(p.Z - at.Z) < 16 && p.InRange(at, range);
    private static bool Trusted(PlayerMobile p, Wolfgang w) => w.LevelsTogether >= 3 || ClassCreation.Profiles.WolfgangOpenedUp(p.Serial)
        || w.LevelCapSinceUtc != default && DateTime.UtcNow - w.LevelCapSinceUtc >= TimeSpan.FromDays(7);
    private static bool Talk(PlayerMobile p, Mobile speaker) => Partner(p) is { } w && w.InRange(speaker, 7) && w.InLOS(speaker)
        && ScriptedDialogue.CanTalk(p, speaker);

    internal static void Observe(Wolfgang w)
    {
        if (Core.TickCount < w.NextStoryCheck) return;
        w.NextStoryCheck = Core.TickCount + 1000;
        if (w.ControlMaster is not PlayerMobile { NetState.Running: true } p || !Travelling(p, w) || w.Combatant is { Alive: true }
            || !StatNetwork.SupportsCurrentProtocol(p) || ScriptedDialogue.HasConversation(p)) return;
        var stage = Stage(p);
        if (stage == Entry.MissingValve && Trusted(p, w) && w.LastPrompt != stage)
        {
            w.LastPrompt = stage;
            w.PrivateOverheadMessage(MessageType.Regular, 0x21, false, "Avatar. I think I know who could lift Julia’s plate. A word?", p.NetState);
            return;
        }
        if (w.LastPrompt == stage || !ScriptedDialogue.CanTalk(p, w)) return;
        if (stage == Entry.GuildPromise && (Within(p, new(6031, 1494, 5), 12) || Within(p, Guild, 8)))
        {
            CompanionJournal.Record(p, Entry.SewerDirections);
            ScriptedDialogue.Show(p, w, [new("Mind the step. I used to take it two at a time. The guild has the big room in the northwestern corner. Bess always liked the seat where she could see who came in.", [])]);
        }
        else if (stage is Entry.GuildPromise or Entry.SewerDirections && Talk(p, _guildBess))
        {
            w.LastPrompt = stage;
            SpeakWithBess(p, _guildBess);
        }
        else if (stage is Entry.ValveBuyer or Entry.ValveTaken && Within(p, House, 8))
        {
            w.LastPrompt = stage;
            SpeakWithWolfgang(p, w);
        }
    }

    internal static bool SpeakWithWolfgang(PlayerMobile p, Wolfgang w)
    {
        if (!Travelling(p, w) || !ScriptedDialogue.CanTalk(p, w)) return false;
        switch (Stage(p))
        {
            case Entry.MissingValve when Trusted(p, w):
                ScriptedDialogue.Show(p, w, Promise, canReply: Talk);
                return true;
            case Entry.ValveBuyer when Within(p, House, 8):
                ScriptedDialogue.Show(p, w, BreakIn, canReply: AtHouse);
                return true;
            case Entry.ValveTaken when Within(p, House, 8):
                FleePage(p, w);
                return true;
            case Entry.ValveTaken when Within(p, Escape, 6):
                Escaped(p, w);
                return true;
            case Entry.BessReturns when Within(p, Guild, 8):
                ToJulia(p, w);
                return true;
        }
        return false;
    }

    private static readonly Node[] Promise =
    [
        new("I know somebody who could take a plate off a bench without shifting the filings. We used to run together. I was the lad who stood at the alley mouth and hit people when they asked for their money back.", [new("What became of the others?",1)]),
        new("Some went to Nujel’m. A few catch slaves up by Wrong. Geoffrey found me bleeding on a doorstep. He sat there till morning, then took me to his yard. I never told him about Bess.",[new("Who was Bess?",2)]),
        new("My best friend. I used to mend the same hole in her glove just for an excuse to hold her hand. Never did tell her. She joined the thieves’ guild here in Britain. I'll take thee to her, but give me thy word she won't be prosecuted.",[new("You have my word. No charges.",0,GiveWord),new("What if I refuse?",3),new("Let me think.",4)]),
        new("Then we part here. I wore that shield because Geoffrey gave me a chance. I won’t use it to bring her in. If thou refusest, I leave thy company for good. Thou wilt never recruit me again.",[new("Refuse. Wolfgang leaves permanently.",0,Refuse),new("I promise to spare her.",0,GiveWord),new("Leave this undecided.",4)]),
        new("Aye. Come find me when thou knowest.",[])
    ];

    private static void GiveWord(PlayerMobile p, Mobile w)
    {
        if (Stage(p) != Entry.MissingValve || !Talk(p, w)) return;
        ClassCreation.Profiles.RecordWolfgangTrust(p.Serial);
        CompanionJournal.Record(p, Entry.GuildPromise);
        ScriptedDialogue.Show(p, w, [new("Thank thee. There’s a ladder by the canal in Britain. Come down into the sewers with me.", [])]);
    }
    private static void Refuse(PlayerMobile p, Mobile speaker)
    {
        if (speaker is not Wolfgang w || Stage(p) != Entry.MissingValve || !Talk(p, w) || !MercenaryCare.Retire(p, w, keepPotions: true)) return;
        CompanionJournal.Record(p, Entry.WolfgangLeft);
        ScriptedDialogue.SendStoryState(p);
        p.SendMessage("Wolfgang folds his orders and walks away. He has left your company permanently.");
    }

    internal static void SpeakWithJulia(PlayerMobile p, JuliaTheTinker j)
    {
        var stage = Stage(p);
        if (stage == Entry.BessReturns && Talk(p, j)) { Reunion(p, j); return; }
        if (stage == Entry.ValveEscape && Talk(p, j))
        {
            ScriptedDialogue.Show(p, j, Direct, canReply: Talk);
            return;
        }
        if (stage is Entry.ValveRestored or Entry.BessApprentice)
        {
            ScriptedDialogue.Show(p, j, [new("Hear that squeak? Neither do I. Three courts have put their own pumps together from my drawings. One of them’s sent me a better handle.", [])]);
            return;
        }
        ScriptedDialogue.Show(p, j, JuliaBench);
    }

    private static readonly Node[] JuliaBench =
    [
        new("Avatar! Hold this end a moment. Still got a steady hand, I see. I run the shop now. The others mind the counter, which leaves me time for this contraption.",[new("What are you making?",1),new("It’s good to see you again.",3)]),
        new("A pump for the courts down by the river. Their shallow wells go sour whenever the river rises. This draws from the clean gravel below. One handle, two bolts. Anyone with a spanner can mend it. I wish we'd had one at the shelter in Minoc.",[new("What goes in that gap?",0,(p,j) =>
        {
            if (Stage(p) == default) CompanionJournal.Record(p, Entry.MissingValve);
            ScriptedDialogue.Show(p,j,JuliaBench,2);
        })]),
        new("A brass valve plate. I filed it true against that seat, then put it down to answer the door. When I turned back it was gone. Pennies for the brass. A fortnight to fit another. I haven't the first idea where it's gone.",[]),
        new("Last time I put a tool in thy hand we ended up walking halfway across Britannia. Come and see what I'm making when thou hast a moment.",[])
    ];

    internal static void SpeakWithBess(PlayerMobile p, BessWren b)
    {
        var stage = Stage(p);
        if (b.InShop && stage == Entry.BessReturns && Talk(p, b)) { Reunion(p, b); return; }
        if (!b.InShop && Talk(p, b))
        {
            if (stage is Entry.GuildPromise or Entry.SewerDirections) { ScriptedDialogue.Show(p, b, GuildTalk, canReply: Talk); return; }
            if (stage == Entry.ValveEscape) { ScriptedDialogue.Show(p, b, ReturnToBess, canReply: Talk); return; }
            if (stage == Entry.BessReturns) { ToJulia(p, b); return; }
        }
        ScriptedDialogue.Show(p, b, [new(b.InShop ? "She’s let me take the lock on the tool drawer apart. I’ve got to put it back by dinner." : "If you came down here looking for something, take care nobody finds you first.", [])]);
    }
    private static readonly Node[] GuildTalk =
    [
        new("“Still sit facing the door, Bess?” She looks at his shield. “Still stand in it, Wolf?” He takes the shield off his arm. “You took a brass plate from Julia’s bench. That pump was for the courts. Your mother still draws her water there.”",[new("Let her answer.",1)],Wolf),
        new("“I thought it was a bit of scrap. Man in Trinsic paid me to lift it. Paid on delivery, so you can stop looking at my pockets.” Her hand goes to the patch on her glove.",[new("Who paid you?",2)],Bess),
        new("“You walk up to his door in that coat and demand it back, the guild has sold a customer’s name to a guard. Nobody will ever trust us again. You want it, you steal it. Promise me, Wolf.”",[new("Wait for Wolfgang.",3)],Bess),
        new("“I’ll do it myself. No warrant. No one will hear your name.” Bess looks past him. “And you, Avatar?”",[new("Agreed. We’ll take it back quietly.",0,(p,s) =>
        {
            if (Stage(p) is not (Entry.GuildPromise or Entry.SewerDirections) || !Talk(p,s)) return;
            CompanionJournal.Record(p,Entry.ValveBuyer);
            ScriptedDialogue.Show(p,s,GuildTalk,4);
        }),new("We’ll come back.",5)],Wolf),
        new("“Merrick Vale. Big house at the northern end of Trinsic. You can see his upstairs windows from the road. And Wolf? Keep that shield. It suits you.”",[ ],Bess),
        new("“Then his name stays here.”",[],Bess)
    ];
    private static bool AtHouse(PlayerMobile p, Mobile w) => Within(p, House, 8) && Talk(p, w);
    private static readonly Node[] BreakIn =
    [
        new("That must be Vale’s house. Stay where thou canst see the windows. If anyone asks, thou art waiting for a friend. It’ll even be true.",[new("I’ll wait here.",0,(p,s) =>
        {
            if (Stage(p) != Entry.ValveBuyer || s is not Wolfgang w || !AtHouse(p,w)) return;
            w.ChangeForWindow();
            ScriptedDialogue.Show(p,w,Window,onLeave: (_,_)=>w.PutUniformOn(),canReply: AtHouse);
        })])
    ];
    private static readonly Node[] Window =
    [
        new("Wolfgang rolls his guard coat around his shield. In a plain carter’s smock he scarcely draws a glance. You keep your distance. He walks once round the house. At the dark window his head dips out of sight, then one boot disappears over the sill.",[new("Keep watch.",1)], ScriptedDialogue.Voice.Narration(PortraitProtocol.WolfgangPortrait)),
        new("Light spills across the cobbles. A man shouts upstairs. Another voice answers much nearer the window. You hear the long scrape of swords leaving their scabbards.",[new("Look for Wolfgang.",0,(p,s)=>
        {
            if (s is not Wolfgang w || Stage(p)!=Entry.ValveBuyer || !AtHouse(p,w)) return;
            w.MoveToWorld(PersistentMinions.FindPosition(p,out var near) ? near : p.Location,p.Map);
            w.Backpack.DropItem(new JuliaValvePlate());
            CompanionJournal.Record(p,Entry.ValveTaken);
            FleePage(p,w);
        })], ScriptedDialogue.Voice.Narration(PortraitProtocol.WolfgangPortrait))
    ];
    private static void FleePage(PlayerMobile p, Wolfgang w)
    {
        void Flee(PlayerMobile owner, Mobile actor)
        {
            w.PutUniformOn();
            if (Stage(owner) == Entry.ValveTaken && AtHouse(owner, actor) && BritanniaCampaign.Sail(owner, Escape))
                Escaped(owner, w);
        }
        ScriptedDialogue.Show(p, w, [new("Wolfgang lands beside you, panting. Something brass is digging a circle into his palm. “Got it. They’ve gone for the front door. Come on!”", [new("Run with him.", 0, Flee)])], onLeave: Flee, canReply: AtHouse);
    }
    private static void Escaped(PlayerMobile p, Wolfgang w)
    {
        CompanionJournal.Record(p, Entry.ValveEscape);
        ScriptedDialogue.Show(p, w, OnTheRoad);
    }

    internal static readonly Node[] OnTheRoad =
    [
        new("Give me a breath. There. Back to Britain. We can put this straight into Julia’s hand, or we can take it to Bess. Here, feel how little the thing weighs. All that fuss getting it back.", [new("You promised her rather quickly.", 1), new("Did you enjoy getting back in that window?", 3)]),
        new("She asked whether my word still meant anything. I wanted to say yes.", [new("And what makes you trust her word?", 2), new("Did you enjoy the climb?", 3)]),
        new("She knew where I slept when there was money on my head. I woke up one morning with her coat over me. She’d sat up in her shirtsleeves all night. I reckon I know what her word costs her.", [new("And the climb?", 3)]),
        new("Getting the sash up with one finger? Aye. I was grinning like a fool. Then somebody inside called out to his little girl to get back in bed. I used to hear a voice like that and think only of how long I had to get clear.", [new("You promised Bess rather quickly.", 1)])
    ];

    private static readonly Node[] Direct =
    [
        new("That’s my plate. See the crescent where my file slipped? Whoever wanted this went to a great deal of trouble for three pennies’ worth of brass.",[new("Merrick Vale of Trinsic paid to have it taken.",1)],Julia),
        new("Merrick Vale! He sells little blue bottles of ‘well cordial’ down by the river. A widow from Bell Court gave me a taste. Cloves and burnt sugar. Her water still turned brown. A working pump would cost him a whole street of customers.",[new("Hand Julia the valve.",0,(p,s)=>Finish(p,s,false))],Julia)
    ];
    private static readonly Node[] ReturnToBess =
    [
        new("“You got it. So why bring it back down here?” Bess keeps both hands flat on the table.",[new("Hear Wolfgang out.",1)],Bess),
        new("“When Geoffrey picked me up I thought the most I could hope for was that he’d forget my face. He did better than that. Take it back yourself, Bess. I'll go in with you.”",[new("We’ll both stand beside you.",0,(p,b)=>
        {
            if (Stage(p)!=Entry.ValveEscape || !Talk(p,b)) return;
            Partner(p).Backpack.FindItemByType<JuliaValvePlate>()?.Delete();
            CompanionJournal.Record(p,Entry.BessReturns);
            ToJulia(p,b);
        })],Wolf)
    ];
    private static void ToJulia(PlayerMobile p, Mobile s)
    {
        void Go(PlayerMobile owner, Mobile actor)
        {
            if (Stage(owner) != Entry.BessReturns || !Within(owner, Guild, 8) || !Talk(owner, actor)) return;
            if (!BritanniaCampaign.Sail(owner, Bench))
            {
                owner.SendMessage("There is no room at Julia’s bench. Speak to Bess to try again.");
                return;
            }
            Reunion(owner, _julia);
        }
        ScriptedDialogue.Show(p, s, [new("Bess takes the plate by its edges. “I’d sooner face those swords of yours. Oh, give it here. Before I find a reason to sit down again.”", [new("Go to Julia together.", 0, Go)], Bess)], onLeave: Go, canReply: Talk);
    }
    private static void Reunion(PlayerMobile p, Mobile speaker) => ScriptedDialogue.Show(p, speaker, AtBench, canReply: Talk);
    private static readonly Node[] AtBench =
    [
        new("Bess lays the plate on the bench. “I took this. Merrick Vale hired me. I thought if I did it myself I could give you a clever reason. I haven’t got one. I’m sorry.”",[new("Let Julia answer.",1)],Bess),
        new("“Vale? The man with the well cordial? He's down in Bell Court every time the river floods. Those little blue bottles cost a day’s bread. I wondered why he took such an interest in my pump.” Julia turns the brass over.",[new("What will you do?",2)],Julia),
        new("“There was a wet thumbprint on that bench. No scratch on the seat, though. Steady fingers. I need a second pair here. I’ll keep this between us if you promise me one thing. Think about an apprenticeship. Honestly think about it.”",[new("Look at Bess.",3)],Julia),
        new("“I could come tomorrow. Just to see.” She glances at Wolfgang. “Do you think the coat would suit me?” He lays his shield down to work the handle. “I think I'd like to find out.”",[new("Help them draw the first pail.",0,(p,s)=>Finish(p,s,true))],Bess)
    ];
    private static void Finish(PlayerMobile p, Mobile s, bool apprentice)
    {
        if (!Talk(p, s) || Stage(p) != (apprentice ? Entry.BessReturns : Entry.ValveEscape) || Partner(p) is not { } w) return;
        w.Backpack.FindItemByType<JuliaValvePlate>()?.Delete();
        CompanionJournal.Record(p, apprentice ? Entry.BessApprentice : Entry.ValveRestored);
        w.AtPeace = true;
        ScriptedDialogue.Show(p, s, [new("Wolfgang waits until the little girl at the head of the queue has both hands on her pail. Then he picks up his shield. “When Geoffrey took me in, I thought wearing this meant nobody would ever ask who I’d been. Now I hope somebody does. Come on, Avatar. Let’s walk her home.”", [], new("Wolfgang", w.CurrentPortrait))]);
    }
}

[SerializationGenerator(0)]
public sealed partial class JuliaTheTinker : ConversationNpc
{
    [Constructible]
    public JuliaTheTinker()
    {
        Name = "Julia"; Title = "the master tinker"; Female = true; Body = 0x191; Hue = 0x83EA;
        HairItemID = 0x203C; HairHue = 0x470; CantWalk = true;
        AddItem(new FancyShirt(0x485)); AddItem(new LongPants(0x455)); AddItem(new HalfApron(0x590)); AddItem(new Boots());
    }
    internal override ushort Portrait => (ushort)NpcPortrait.Julia;
    internal override IReadOnlyList<Node> Script => [];
    internal override void BeginConversation(PlayerMobile p) => WolfgangQuest.SpeakWithJulia(p, this);
}

[SerializationGenerator(0)]
public sealed partial class BessWren : ConversationNpc
{
    [Constructible]
    public BessWren()
    {
        Name = "Bess Wren"; Female = true; Body = 0x191; Hue = 0x8403; HairItemID = 0x203B; HairHue = 0x455; CantWalk = true;
        AddItem(new Shirt(0x53B)); AddItem(new ShortPants(0x455)); AddItem(new Boots(0x590));
    }
    internal bool InShop => InRange(WolfgangQuest.Workshop, 4);
    internal bool VisibleTo(PlayerMobile p)
    {
        var stage = WolfgangQuest.Stage(p);
        return InShop ? stage == Entry.BessApprentice || stage == Entry.BessReturns && p.InRange(WolfgangQuest.Workshop, 16)
            : stage != Entry.BessApprentice;
    }
    internal override ushort Portrait => (ushort)NpcPortrait.BessWren;
    internal override IReadOnlyList<Node> Script => [];
    internal override bool CanTalkTo(PlayerMobile p) => VisibleTo(p);
    internal override void BeginConversation(PlayerMobile p) => WolfgangQuest.SpeakWithBess(p, this);
}

[SerializationGenerator(0)]
public sealed partial class JuliaValvePlate : Item
{
    public JuliaValvePlate() : base(0x1053)
    {
        Name = "Julia’s fitted brass valve plate";
        Hue = 0x8A5;
        Movable = false;
        LootType = LootType.Blessed;
        QuestItem = true;
    }
}
