// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Regions;
using Entry = Sanctuary.StoryJournal.CompanionEntry;
using Node = Sanctuary.ScriptedDialogue.Node;
using Voice = Sanctuary.ScriptedDialogue.Voice;

namespace Sanctuary;

internal static class NightwindStory
{
    internal static readonly Point3D[] Coffins = [new(1002, 768, -60), new(1002, 773, -60), new(1010, 765, -60)];
    internal static readonly Point3D Shop = new(1203, 1102, -25), TreeHouse = new(1252, 940, -15);
    private static readonly Voice Vael = new("Vael", (ushort)NpcPortrait.YewVampire);
    private static readonly Voice Ranger = new("Nightwind", (ushort)NpcPortrait.Nightwind);

    internal static void Install()
    {
        Place<Thaelion>(Shop);
        Place<Eranil>(TreeHouse);
        foreach (var at in Coffins)
            if (!World.Items.Values.OfType<NightwindCoffinHandle>().Any(h => h.Map == Map.Trammel && h.X == at.X && h.Y == at.Y))
                new NightwindCoffinHandle().MoveToWorld(new(at.X, at.Y, at.Z + 5), Map.Trammel);
        ClassMapHooks.LocationChanged += Moved;
    }

    private static void Place<T>(Point3D at) where T : ConversationNpc, new()
    {
        var resident = World.Mobiles.Values.OfType<T>().FirstOrDefault() ?? new T();
        resident.Home = at;
        if (resident.Map != Map.Ilshenar || resident.Location != at) resident.MoveToWorld(at, Map.Ilshenar);
    }

    internal static PlayerMobile Avatar(Mobile m) => m as PlayerMobile ?? (m as BaseCreature)?.GetMaster() as PlayerMobile;
    internal static bool Visible(Mobile viewer, Mobile target) => target switch
    {
        YewVampire => Avatar(viewer) is not { } owner || !YewStory.Has(owner, YewProgress.DefeatedVael),
        NightwindVampire foe => Avatar(viewer)?.Serial == foe.AvatarId,
        VaelFarewell father => Avatar(viewer)?.Serial == father.AvatarId,
        _ => true
    };

    internal static Entry Stage(PlayerMobile p)
    {
        var order = ClassCreation.Profiles.DiscoveryOrder(p.Serial);
        for (int i = order.Count - 1; i >= 0; i--)
            if (order[i] is >= (byte)Entry.VaelChamber and <= (byte)Entry.VaelAtRest) return (Entry)order[i];
        return default;
    }

    internal static Nightwind Present(PlayerMobile p) => p.Alive && MercenaryCare.ActiveStoryCompanion(p) is Nightwind
    { Alive: true, IsDeadPet: false, Recruited: true } w && w.ControlMaster == p && p.Map == w.Map
        && Math.Abs(p.Z - w.Z) < 16 && p.InRange(w, 16) ? w : null;

    private static bool Talk(PlayerMobile p, Mobile actor) => Present(p) is { } w && w.InRange(actor, 7)
        && w.InLOS(actor) && ScriptedDialogue.CanTalk(p, actor);
    private static bool Trusted(Nightwind w) => w.LevelsTogether >= 3 ||
        w.LevelCapSinceUtc != default && DateTime.UtcNow - w.LevelCapSinceUtc >= TimeSpan.FromDays(7);
    private static bool Chamber(PlayerMobile p) => p.Map == Map.Trammel && Math.Abs(p.Z + 60) <= 5
        && p.InRange(YewStory.VampirePost, 12);

    internal static void Observe(Nightwind w)
    {
        if (Core.TickCount < w.NextStoryCheck) return;
        w.NextStoryCheck = Core.TickCount + 1000;
        if (w.ControlMaster is not PlayerMobile { NetState.Running: true } p || Present(p) != w
            || !StatNetwork.SupportsCurrentProtocol(p) || w.Combatant is { Alive: true }
            || ScriptedDialogue.HasConversation(p) || !Talk(p, w)) return;
        var stage = Stage(p);
        if ((stage == default && Trusted(w)) || (stage == Entry.GreenEyes && InLakeshire(p)))
            TalkToRanger(p, w);
        else if (stage == Entry.VaelReturned && w.Prompted != stage && TownName(p.Map, p.Location) != null)
        {
            w.Prompted = stage;
            TalkToRanger(p, w);
        }
    }

    internal static bool TalkToRanger(PlayerMobile p, Nightwind w)
    {
        if (Present(p) != w || !Talk(p, w)) return false;
        switch (Stage(p))
        {
            case default(Entry) when Trusted(w):
                CompanionJournal.Record(p, Entry.VaelChamber);
                ScriptedDialogue.Show(p, w, [new("I keep turning Father’s ring round my finger. I should like to see where thou found him, if thou canst bear to go back. There were three coffins, thou saidst? Let me open them myself. We’ll start on the west side.", [])]);
                return true;
            case Entry.VaelChamber or Entry.CoffinAsh or Entry.CoffinThread or Entry.CoffinAwake when Chamber(p):
                return Search(p, w, Stage(p) switch { Entry.VaelChamber => 0, Entry.CoffinAsh => 1, _ => 2 });
            case Entry.VampireFallen when Chamber(p):
                ScriptedDialogue.Show(p, w, Examine, canReply: (q, s) => Chamber(q) && Talk(q, s));
                return true;
            case Entry.GreenEyes when InLakeshire(p):
                CompanionJournal.Record(p, Entry.LakeshireLead);
                ScriptedDialogue.Show(p, w, [new("Listen. They speak our tongue here. That woman looked young, for all the years she may have seen. Long black hair, green eyes. Most of us have blue eyes, or brown. Someone in Lakeshire might remember hers.", [])]);
                return true;
            case Entry.VaelReturned or Entry.VaelTruth or Entry.LastRequest when TownName(p.Map, p.Location) != null:
                FatherScene(p, w);
                return true;
            case Entry.LastLight:
                if (w.Father is { Deleted: false } f && (p.Map != f.Map || !p.InRange(f, 8))) return false;
                FatherScene(p, w);
                return true;
            default: return false;
        }
    }

    private static readonly Node[] AfterEranil =
    [
        new("Could she have meant my father? He took Mother’s letter with him. He kept her ring on his hand. I keep thinking about that little nick in it. Why would he keep them both?", [new("What if he did choose to leave?", 1), new("What do you make of the letter?", 2)]),
        new("Then he could have written. Mother would have read it and wept, and I would have sat with her. Instead she kept sending me down the path to see who was coming. I am angry enough to tell him that to his face. I only wish I knew if it was his to answer for.", [new("And the letter?", 2)]),
        new("Some days I think he must have read it so often he knew every word. Today I wonder if he ever unfolded it at all. I can make that scrap of paper say whatever I most fear. Eranil never said whose name belonged in the note.", [new("What if he did choose to leave?", 1)])
    ];

    private static readonly Node[] RememberingVael =
    [
        new("She grants his request and takes his head so he cannot rise. For a long time she sits beside him. At last her thumb finds the nick in the ring. “I thought it would hurt less to know he wanted it. It doesn’t. But he can rest now.”", [new("Do you want to talk about him?", 1)]),
        new("Not about how he died.", [new("What was he like at home?", 2), new("I can sit with you a while.", 3)]),
        new("“He peeled apples for me. He could take the skin off in one long curl. I used to hang them over my ears, and he would bow and call me Lady Longlocks. Mother had to sweep up after the pair of us.” Nightwind rubs her cheek with her sleeve. “I had forgotten that silly name.”", []),
        new("Nightwind makes room for you beside her. After a while she leans her shoulder against yours.", [], ScriptedDialogue.Voice.Narration((ushort)NpcPortrait.Nightwind))
    ];

    internal static ScriptedDialogue.Reply FamilyTopic(PlayerMobile p) => Stage(p) switch
    {
        Entry.LethielNote => new("About Lethiel’s note…", 0, (q, w) => ScriptedDialogue.Show(q, w, AfterEranil)),
        Entry.VaelAtRest => new("Do you want to talk about him?", 0, (q, w) => ScriptedDialogue.Show(q, w, RememberingVael, 1)),
        _ => null
    };

    private static bool InLakeshire(PlayerMobile p) => p.Map == Map.Ilshenar && p.Region.IsPartOf("Lake Shire");

    internal static bool Search(PlayerMobile p, Nightwind w, int index)
    {
        if (index < 0 || index >= Coffins.Length || !Chamber(p) || !p.InRange(Coffins[index], 3)
            || !Talk(p, w) || !w.InRange(Coffins[index], 5)) return false;
        var stage = Stage(p);
        if (index == 2 && stage is Entry.CoffinThread or Entry.CoffinAwake)
        {
            if (w.CoffinFoe is { Deleted: false, Alive: true }) return true;
            var center = Coffins[2];
            if (!PersistentMinions.FindPosition(Map.Trammel, center, at => w.InLOS(at) && Math.Abs(at.Z - center.Z) < 5, out var ground))
                return false;
            var foe = new NightwindVampire { AvatarId = p.Serial, Home = ground, RangeHome = 8 };
            w.CoffinFoe = foe;
            foe.MoveToWorld(ground, Map.Trammel);
            CompanionJournal.Record(p, Entry.CoffinAwake);
            p.SendMessage("The stone shifts. A black-haired woman rises from the shroud and springs at Nightwind.");
            foe.Combatant = w;
            return true;
        }
        if (index == 0 && stage == Entry.VaelChamber || index == 1 && stage == Entry.CoffinAsh)
        {
            w.Direction = w.GetDirectionTo(Coffins[index]);
            CompanionJournal.Record(p, index == 0 ? Entry.CoffinAsh : Entry.CoffinThread);
            ScriptedDialogue.Show(p, w, [new(index == 0 ? "Nothing here but ash. See how even the dust lies? No hand has touched this lid in years. Help me with the southern one."
                : "A shroud. Empty. This black thread’s caught in the hinge, though. Look across the room. The one in the northeast has a corner of the same cloth sticking out.",[])]);
            return true;
        }
        return false;
    }

    internal static void Defeated(PlayerMobile p, NightwindVampire v, Corpse corpse)
    {
        if (Present(p) is not { } w || w.CoffinFoe != v || v.AvatarId != p.Serial ||
            Stage(p) != Entry.CoffinAwake || w.Map != corpse.Map || !w.InRange(corpse, 16)) return;
        w.Direction = w.GetDirectionTo(corpse);
        CompanionJournal.Record(p, Entry.VampireFallen);
        p.SendMessage("Nightwind kneels by the fallen woman. Speak to her in the coffin chamber.");
    }

    private static readonly Node[] Examine =
    [
        new("Nightwind brushes the hair from the woman’s face and looks closely at her eyes. “I never saw her in Heartwood. Pass me the blade, please. If we leave her head on her shoulders she’ll get up again. Thou didst take Father’s head?”",
            [new("No. I had no idea.",0,(p,w) =>
            {
                if (Stage(p) != Entry.VampireFallen) return;
                CompanionJournal.Record(p,Entry.GreenEyes);
                ScriptedDialogue.Show(p,w,[new("“I was afraid of that.” Nightwind finishes what has to be done, cleans the blade and folds the shroud over the stranger. “Then he may still be walking somewhere. I wish I knew whose daughter this was.”",[])]);
            })])
    ];

    internal static void AskWitness(PlayerMobile p, ConversationNpc npc)
    {
        var stage = Stage(p);
        if (!Talk(p, npc) || !(npc is Thaelion && stage == Entry.LakeshireLead || npc is Eranil && stage == Entry.SisterNamed))
        {
            ScriptedDialogue.Show(p, npc, npc.Script);
            return;
        }
        if (npc is Thaelion)
            ScriptedDialogue.Show(p, npc, [
                new("Long black hair, eyes as green as new leaves. She looked young. Wouldst thou have known her?",[new("Let him think.",0,(q,s) =>
                {
                    if (Stage(q) != Entry.LakeshireLead) return;
                    CompanionJournal.Record(q,Entry.SisterNamed);
                    ScriptedDialogue.Show(q,s,[new("Lethiel! Used to lean on that very counter. Haven’t seen her in more than fifty years. One of those feral ones, she was. Her brother Eranil still lives up north, among the tree houses. Only family she has left, so far as I know.",[])]);
                })],Ranger)], canReply: Talk);
        else
            ScriptedDialogue.Show(p, npc, [
                new("We found thy sister in a stone coffin in the ruins near Yew. She had become a vampire. We had to kill her. I am sorry to bring thee news like this.",[new("Stay with Nightwind.",0,(q,s) =>
                {
                    if (Stage(q) != Entry.SisterNamed || Present(q) is not { } w) return;
                    w.LastTown = TownName(q.Map,q.Location);
                    CompanionJournal.Record(q,Entry.LethielNote);
                    ScriptedDialogue.Show(q,s,[
                        new("The morning she went, I found a note beneath her cup. ‘I’ve found the love of my life. I’m going with him.’ No name. For years I used to put a second cup out when I made the tea. Thank thee for coming all this way.",[new("Walk a little with Nightwind.",0,(owner,_) => ScriptedDialogue.Show(owner,w,AfterEranil))])], canReply: Talk);
                })],Ranger)], canReply: Talk);
    }

    internal static string TownName(Map map, Point3D pos)
    {
        if (map == null || map == Map.Internal) return null;
        string name = null;
        for (var r = Region.Find(pos, map); r != null; r = r.Parent)
            if (!string.IsNullOrEmpty(r.Name) && (r is TownRegion || r.Name is "Holy City" or "New Haven" or "Jhelom"))
                name = r.Name;
        if (map == Map.Trammel && pos.X is >= 3976 and <= 4044 && pos.Y is >= 548 and <= 601) name = "Fjellheim";
        return name == null ? null : map.MapID + "/" + name;
    }

    private static void Moved(Mobile m)
    {
        if (m is not PlayerMobile { NetState.Running: true } p || p.Map == null || p.Map == Map.Internal
            || MercenaryCare.ActiveStoryCompanion(p) is not Nightwind w
            || Stage(p) != Entry.LethielNote) return;
        Entered(p, w, TownName(p.Map, p.Location), Random.Shared);
    }

    internal static void Entered(PlayerMobile p, Nightwind w, string town, Random roll)
    {
        if (town == null)
        {
            w.LastOutdoorStep = p.Location;
            w.LastOutdoorMap = p.Map;
        }
        if (town == w.LastTown) return;
        w.LastTown = town;
        if (town == null || w.IsDeadPet || !w.Alive || w.ControlMaster != p || !p.Alive
            || (Present(p) == null && w.ControlOrder is not (OrderType.Guard or OrderType.Follow or OrderType.Come))
            || roll.Next(100) != 0) return;
        if (w.LastOutdoorMap == p.Map && p.InRange(w.LastOutdoorStep, 6))
        {
            w.GateApproach = w.LastOutdoorStep;
            w.GateMap = p.Map;
        }
        CompanionJournal.Record(p, Entry.VaelReturned);
        p.SendMessage("A familiar voice calls your name, and then Nightwind’s.");
        EnsureFather(p, w);
    }

    private static VaelFarewell EnsureFather(PlayerMobile p, Nightwind w)
    {
        var f = w.Father;
        if (f == null || f.Deleted) w.Father = f = new VaelFarewell { AvatarId = p.Serial };
        if (f.Map != p.Map || !p.InRange(f, 3) || !p.InLOS(f))
            f.MoveToWorld(PersistentMinions.FindPosition(p, out var near) ? near : p.Location, p.Map);
        return f;
    }

    private static void FatherScene(PlayerMobile p, Nightwind w)
    {
        var father = EnsureFather(p, w);
        switch (Stage(p))
        {
            case Entry.VaelReturned:
                ScriptedDialogue.Show(p, father, [new("I remember thee, Avatar. Thine was the last face I saw in the ruins. And thou … Nightwind. Thou hast thy mother’s way of standing when there’s bad news.",[new("Was Lethiel your lover?",0,(q,s) =>
                {
                    if (Stage(q) != Entry.VaelReturned) return;
                    CompanionJournal.Record(q,Entry.VaelTruth);
                    FatherScene(q,w);
                })],Vael)], canReply: Talk);
                break;
            case Entry.VaelTruth:
                ScriptedDialogue.Show(p, father, [
                    new("Her lover? I never knew who he was. Perhaps he was the one who turned her. I was taking measurements in the ruins when she spoke. By the time I felt her teeth I could no more turn away than I could stop my heart. I tried that door a thousand times. I could never go out.",[new("And Rainsong?",1)],Vael),
                    new("I pictured her getting up each evening to light the window. Then one evening she couldn’t. I should have been there to do it for her. Daughter, I cannot go on like this. Will you see that I stay dead this time?",[new("Let Nightwind answer.",0,(q,s) =>
                    {
                        if (Stage(q) != Entry.VaelTruth) return;
                        CompanionJournal.Record(q,Entry.LastRequest);
                        FatherScene(q,w);
                    })],Vael)], canReply: Talk);
                break;
            case Entry.LastRequest:
                ScriptedDialogue.Show(p, father, [new("“Yes, Father.” She slips her bow over her shoulder and offers him her arm. “Come outside the walls with me.”",
                    [new("Walk out together.",0,Outside)],Ranger)], onLeave: Outside, canReply: Talk);
                break;
            case Entry.LastLight:
                ScriptedDialogue.Show(p, father, [
                    new("Nightwind settles her father beneath the open sky. He puts his hand out, and for a while she just lets him hold hers. “Stay with me, Avatar. I can do it if thou wilt stay.”",
                        [new("I’ll stay.",0,(q,s) =>
                        {
                            if (Stage(q) != Entry.LastLight || !Talk(q,s)) return;
                            CompanionJournal.Record(q,Entry.VaelAtRest);
                            father.Delete();
                            ScriptedDialogue.Show(q, w, RememberingVael);
                        })],Ranger)], canReply: Talk);
                break;
        }
    }

    private static void Outside(PlayerMobile p, Mobile actor)
    {
        if (Stage(p) != Entry.LastRequest || !Talk(p, actor) || Present(p) is not { } w || TownName(p.Map, p.Location) == null) return;
        var dest = w.GateApproach;
        bool useApproach = w.GateMap == p.Map && p.InRange(dest, 512) && w.LastTown == TownName(p.Map, p.Location)
            && TownName(p.Map, dest) == null && p.Map.CanSpawnMobile(dest) && Teleportation.Space(p.Map, dest, p);
        if (!useApproach && !Exterior(p, out dest))
        {
            p.SendMessage("There is no clear place to stand just outside here. Meet Vael at another town gate.");
            return;
        }
        ClassCombat.Stop(p);
        var map = p.Map;
        BaseCreature.TeleportPets(p, dest, map);
        p.MoveToWorld(dest, map);
        w.MoveToWorld(dest, map);
        CompanionJournal.Record(p, Entry.LastLight);
        FatherScene(p, w);
    }

    internal static bool Exterior(PlayerMobile p, out Point3D dest)
    {
        var map = p.Map;
        var center = p.Location;
        // The Heartwood and Wind are interior map pockets. Start the search by their overland entrances.
        if (p.Region.IsPartOf("The Heartwood")) center = YewStory.YewEntrance;
        if (p.Region.IsPartOf("Wind")) center = new(1361, 895, 0);
        for (int radius = 2; radius <= 512; radius += 3)
        {
            for (int offset = -radius; offset <= radius; offset += 4)
                foreach (var (dx, dy) in new[] { (offset, -radius), (radius, offset), (offset, radius), (-radius, offset) })
                {
                    int x = center.X + dx, y = center.Y + dy;
                    if (x < 1 || y < 1 || x >= map.Width - 1 || y >= map.Height - 1) continue;
                    var ground = new Point3D(x, y, map.GetAverageZ(x, y));
                    if (TownName(map, ground) != null || !map.CanSpawnMobile(ground)
                        || Region.Find(ground, map).GetRegion<DungeonRegion>() != null || !Teleportation.Space(map, ground, p)
                        || !Server.Movement.Movement.CheckMovement(p, map, ground, Direction.North, out _)
                        || !Server.Movement.Movement.CheckMovement(p, map, ground, Direction.East, out _)) continue;
                    dest = ground;
                    return true;
                }
        }
        dest = default;
        return false;
    }
}

[SerializationGenerator(0)]
public partial class NightwindCoffinHandle : Item
{
    [Constructible] public NightwindCoffinHandle() : base(0xA28) { Name = "a candle on the coffin lid"; Movable = false; }
    public override void OnDoubleClick(Mobile from)
    {
        if (from is not PlayerMobile p || !p.InRange(this, 3) || p.Map != Map || Math.Abs(p.Z - Z) > 10 || !p.InLOS(this)) return;
        int i = Array.FindIndex(NightwindStory.Coffins, at => at.X == X && at.Y == Y);
        if (NightwindStory.Present(p) is { } w && NightwindStory.Search(p, w, i)) return;
        if (YewStory.Has(p, YewProgress.DefeatedVael)) YewVampire.RecoverKeepsakes(p);
    }
}

[SerializationGenerator(0)]
public partial class NightwindVampire : EncounterCreature
{
    [SerializableField(0)] private Serial _avatarId;
    [Constructible]
    public NightwindVampire()
    {
        Assign(YewVampire.Species, 36, MonsterDifficulty.Normal, EncounterGrade.Ordinary, ChampionKind.Champion, [], default, "an elven vampire", Random.Shared);
        Female = true; Race = Race.Elf; Body = 0x25E; Hue = 0x83EA; HairItemID = Hair.Long; HairHue = 0x455;
        AddItem(new Robe(0x455) { Movable = false });
        AddItem(new Boots(0x455) { Movable = false });
    }
    private bool CanFight(Mobile target) => NightwindStory.Avatar(target)?.Serial == AvatarId;
    internal override bool IsEnemyIgnoringLeash(Mobile target) => CanFight(target) && base.IsEnemyIgnoringLeash(target);
    public override bool CanBeHarmful(Mobile target, bool message, bool ignoreOurBlessedness) =>
        CanFight(target) && base.CanBeHarmful(target, message, ignoreOurBlessedness);
    // Story-gated duel NPC (#37): only the story avatar may fight it. The opt-out keeps the derived base
    // rule from red-naming and marking harmable an NPC outside its scene.
    public override bool AlwaysMurderer => false;
    public override void Damage(int amount, Mobile from = null, bool informMount = true, bool ignoreEvilOmen = false)
    {
        if (CanFight(from)) base.Damage(amount, from, informMount, ignoreEvilOmen);
    }
}

[SerializationGenerator(0)]
public partial class VaelFarewell : ConversationNpc
{
    [SerializableField(0)] private Serial _avatarId;
    [Constructible]
    public VaelFarewell()
    {
        Name = "Vael"; Race = Race.Elf; Body = 0x25D; Hue = 0x83EA; HairItemID = 0x2FC0; HairHue = 0x455; CantWalk = true;
        AddItem(new Robe(0x455)); AddItem(new Boots(0x455));
    }
    internal override ushort Portrait => (ushort)NpcPortrait.YewVampire;
    internal override IReadOnlyList<Node> Script => [];
    internal override bool CanTalkTo(PlayerMobile p) => p.Serial == AvatarId && NightwindStory.Present(p) != null;
    internal override void BeginConversation(PlayerMobile p)
    {
        if (NightwindStory.Present(p) is { } w) NightwindStory.TalkToRanger(p, w);
    }
}

[SerializationGenerator(0)]
public partial class Thaelion : ConversationNpc
{
    [Constructible]
    public Thaelion()
    {
        Name = "Thaelion"; Title = "the shop assistant"; Race = Race.Elf; Body = 0x25D; Hue = 0x83EA;
        HairItemID = 0x2FC0; HairHue = 0x481; CantWalk = true;
        AddItem(new FancyShirt(0x48E)); AddItem(new LongPants(0x455)); AddItem(new Cloak(0x599)); AddItem(new Boots());
    }
    internal override ushort Portrait => (ushort)NpcPortrait.Thaelion;
    internal override IReadOnlyList<Node> Script => [new("Mind the blue jug there. The glaze has been cracked since my grandfather kept this counter.", [])];
    internal override void BeginConversation(PlayerMobile p) => NightwindStory.AskWitness(p, this);
}

[SerializationGenerator(0)]
public partial class Eranil : ConversationNpc
{
    [Constructible]
    public Eranil()
    {
        Name = "Eranil"; Race = Race.Elf; Body = 0x25D; Hue = 0x83EA; HairItemID = 0x2FC0; HairHue = 0x459; CantWalk = true;
        AddItem(new LeatherChest()); AddItem(new LeatherLegs()); AddItem(new Boots());
    }
    internal override ushort Portrait => (ushort)NpcPortrait.Eranil;
    internal override IReadOnlyList<Node> Script => [new("The ladder gives a little on the third rung. I’ll fix it when the wood dries.", [])];
    internal override void BeginConversation(PlayerMobile p) => NightwindStory.AskWitness(p, this);
}
