// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;
using Server.Engines.Spawners;
using ModernUO.Serialization;
using Entry = Sanctuary.StoryJournal.CompanionEntry;

namespace Sanctuary;

internal static class ZentoSuccession
{
    internal static readonly Point3D Lookout = new(110, 540, -1);
    internal static readonly Point3D BesideChair = new(668, 1267, 47);
    internal static Fujimoto Present(PlayerMobile p) =>
        MercenaryCare.ActiveStoryCompanion(p) is Fujimoto ally && ally.TravellingWith(p) ? ally : null;

    internal static bool HiddenLookout(PlayerMobile p) => Fujimoto.Knows(p, Entry.SisterUndercover)
        || Fujimoto.Knows(p, Entry.ShigemoriWitness) && Present(p) != null;
    internal static bool Returned(PlayerMobile p) => Fujimoto.Knows(p, Entry.SisterReturned);

    internal static bool Visible(PlayerMobile viewer, Mobile actor) => actor switch
    {
        FoldedFanLookout => !HiddenLookout(viewer),
        Sayaka lady when lady.AtCourt => Returned(viewer),
        Sayaka => Fujimoto.Knows(viewer, Entry.ShigemoriWitness) && !Fujimoto.Knows(viewer, Entry.SisterUndercover) && Present(viewer) != null,
        HarunobuAtCourt => Returned(viewer),
        DaimyoHarunobu => !Returned(viewer),
        _ => true
    };

    internal static void Install()
    {
        Post<HarunobuAtCourt>(Map.Tokuno, BesideChair, () => new HarunobuAtCourt());
        Post<Sayaka>(Map.Tokuno, ZentoCourt.Court, () => new Sayaka(true));
        Post<Sayaka>(Map.Malas, Lookout, () => new Sayaka(false));
    }

    private static void Post<T>(Map map, Point3D at, Func<T> create) where T : ConversationNpc
    {
        if (World.Mobiles.Values.OfType<T>().Any(m => m.Map == map)) return;
        var npc = create();
        npc.Home = at;
        npc.CantWalk = true;
        npc.MoveToWorld(at, map);
    }

    internal static void DefeatedLantern(PlayerMobile p, FoxPactEncounter boss)
    {
        if (p == null || boss.Map != Map.Malas || Present(p) is not { } ally || ally.Map != boss.Map || !ally.InRange(boss, 16)
            || !ally.InLOS(boss) || !Fujimoto.Knows(p, Entry.SisterUndercover) || Returned(p)) return;
        CompanionJournal.Record(p, Entry.SisterReturned);
        ScriptedDialogue.Show(p, ally, [new("Fujimoto looks up to the gallery. The screen above us swings shut. “She stayed to see it through. Come, Avatar. I think we’ll find the two of them in Zento.”", [])]);
    }

    internal static void Audience(PlayerMobile p, ConversationNpc speaker)
    {
        if (!Returned(p) || !ScriptedDialogue.CanTalk(p, speaker)) return;
        ScriptedDialogue.Show(p, speaker, AudienceScript);
        CompanionJournal.Record(p, Entry.ZentoAudience);
    }

    internal static readonly ScriptedDialogue.Node[] AudienceScript =
    [
        new("Harunobu has set a second cushion beside the chair. When the clerk brings the day’s warrants, he passes them straight to his sister. “She can read the last one aloud. I never could make out that man’s handwriting.”", [new("You’re happy with this?", 1)], new("Harunobu", (ushort)NpcPortrait.Harunobu)),
        new("“Happy? Yesterday she signed the ferry order and I took a boat across the bay. First time since Father died that I’ve seen our city from the water. Yes, Avatar, I’m happy.”", [new("And you, Sayaka?", 2)], new("Harunobu", (ushort)NpcPortrait.Harunobu)),
        new("“I wanted to come home to a brother, and there he is. The warrants can wait another minute.” She motions for the clerk to bring two more cushions. “Tell me how you found him, from the beginning.”", [], new("Sayaka", (ushort)NpcPortrait.Sayaka))
    ];
}

[SerializationGenerator(0)]
public sealed partial class DojoLookoutPost : Spawner
{
    [Constructible]
    public DojoLookoutPost() : base(1, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(6))
    {
        Name = nameof(DojoLookoutPost);
        HomeRange = 0;
        WalkingRange = 1;
        AddEntry(nameof(FoldedFanLookout));
    }
}

[SerializationGenerator(0)]
public sealed partial class FoldedFanLookout : EliteNinja
{
    [Constructible]
    public FoldedFanLookout()
    {
        Name = "a Folded Fan lookout";
        Female = true;
        Body = 401;
        Hue = Sayaka.Skin;
        CantWalk = true;
    }
    private static bool StandsDown(Mobile m) => (m as PlayerMobile ?? (m as BaseCreature)?.GetMaster() as PlayerMobile) is { } p
        && ZentoSuccession.HiddenLookout(p);
    public override bool IsEnemy(Mobile m) => !StandsDown(m) && base.IsEnemy(m);
    public override bool CanBeHarmful(Mobile target, bool message, bool ignoreOurBlessedness) =>
        !StandsDown(target) && base.CanBeHarmful(target, message, ignoreOurBlessedness);
}

[SerializationGenerator(0)]
public sealed partial class Sayaka : ConversationNpc
{
    internal const int Skin = 0x83EF;
    internal bool AtCourt => Map == Map.Tokuno;
    internal override ushort Portrait => (ushort)NpcPortrait.Sayaka;
    internal override bool CanTalkTo(PlayerMobile p) => ZentoSuccession.Visible(p, this);
    internal override System.Collections.Generic.IReadOnlyList<ScriptedDialogue.Node> Script => AtCourt ? ZentoSuccession.AudienceScript : Undercover;

    [Constructible]
    public Sayaka(bool atCourt)
    {
        Name = "Sayaka";
        Title = atCourt ? "the daimyo of Zento" : null;
        Body = 401;
        Female = true;
        Hue = Skin;
        HairItemID = 0x203B;
        HairHue = 0x455;
        if (atCourt)
        {
            AddItem(new FemaleKimono { Hue = 0x530 });
            AddItem(new Obi { Hue = 0x497 });
        }
        else
        {
            AddItem(new LeatherNinjaJacket { Hue = 0x455 });
            AddItem(new LeatherNinjaPants { Hue = 0x455 });
            AddItem(new LeatherNinjaHood { Hue = 0x455 });
        }
        AddItem(new NinjaTabi());
    }

    private static readonly ScriptedDialogue.Node[] Undercover =
    [
        new("The lookout lowers her blade the moment she sees Fujimoto. He catches her wrist and stares. “Lady Sayaka? What are you doing in a Folded Fan hood? Your brother thinks you’re dead.”", [new("Give them a moment.", 1)], new("Fujimoto", (ushort)NpcPortrait.Fujimoto)),
        new("“He was meant to. I took this hood off the woman who let them through our gate. I’ve been passing messages for the Last Lantern ever since. I wanted to get close enough to hear her give an order in her own voice.”", [new("Did she order your father’s death?", 2)]),
        new("“I heard her tell a captain where they’d buried the sword that killed him. I dug it up myself. She gave the order, Fujimoto. Her chamber is deeper in the dojo. I can slip past her guard alone. Meet me back at court when it’s done.”",
            [new("Go. We’ll see you in Zento.", 0, (p,s) => ((Sayaka)s).LeaveDojo(p))])
    ];

    internal override void BeginConversation(PlayerMobile p)
    {
        if (!ScriptedDialogue.CanTalk(p, this)) return;
        if (AtCourt) ZentoSuccession.Audience(p, this);
        else ScriptedDialogue.Show(p, this, Undercover, canReply: (reader, _) => ScriptedDialogue.CanTalk(reader, this));
    }

    public override void OnMovement(Mobile m, Point3D old)
    {
        base.OnMovement(m, old);
        if (AtCourt || m is not (PlayerMobile or Fujimoto)) return;
        var p = m as PlayerMobile ?? ((Fujimoto)m).ControlMaster as PlayerMobile;
        if (p == null) return;
        if (InRange(old, PortraitProtocol.NpcInteractionRange) || p.NetState?.Running != true
            || ZentoSuccession.Present(p) is not { } ally || !InRange(ally, 7) || !InLOS(ally)
            || !ScriptedDialogue.CanTalk(p, this) || ScriptedDialogue.HasScopedConversation(p, this)) return;
        BeginConversation(p);
    }

    private void LeaveDojo(PlayerMobile p)
    {
        if (AtCourt || !ScriptedDialogue.CanTalk(p, this)) return;
        CompanionJournal.Record(p, Entry.SisterUndercover);
        p.NetState?.SendRemoveEntity(Serial);
    }
}

[SerializationGenerator(0)]
public sealed partial class HarunobuAtCourt : ConversationNpc
{
    [Constructible]
    public HarunobuAtCourt() => DaimyoHarunobu.Dress(this, "Sayaka’s brother");
    internal override ushort Portrait => (ushort)NpcPortrait.Harunobu;
    internal override System.Collections.Generic.IReadOnlyList<ScriptedDialogue.Node> Script => ZentoSuccession.AudienceScript;
    internal override bool CanTalkTo(PlayerMobile p) => ZentoSuccession.Returned(p);
    internal override void BeginConversation(PlayerMobile p) => ZentoSuccession.Audience(p, this);
}
