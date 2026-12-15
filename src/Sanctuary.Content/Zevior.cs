// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public partial class Zevior
{
    internal static Point3D Ledge => new(5766, 156, Map.Trammel.GetAverageZ(5766, 156));
    public new static void Configure() => EventSink.ServerStarted += PlaceExplorer;
    private static void PlaceExplorer()
    {
        var resident = World.Mobiles.Values.OfType<Zevior>().FirstOrDefault(z => !z.Controlled && !z.Recruited
            && z.Map == Map.Trammel && z.Home == Ledge) ?? new Zevior();
        resident.Home = Ledge;
        resident.HomeMap = Map.Trammel;
        resident.CantWalk = true;
        resident.RangeHome = 0;
        resident.Direction = Direction.East;
        if (resident.Map != Map.Trammel || resident.Location != Ledge) resident.MoveToWorld(Ledge, Map.Trammel);
    }

    private void Deserialize(IGenericReader reader, int version) { }
    public override int HitsMax => WoundedWing ? Math.Max(1, base.HitsMax / 2) : base.HitsMax;

    public override int GetResistance(ResistanceType type) => CompanionBuild.Resistance(this, type, base.GetResistance(type));

    internal override void BeginConversation(PlayerMobile player)
    {
        if (!Recruited) CompanionJournal.Record(player, StoryJournal.CompanionEntry.MetZevior);
        base.BeginConversation(player);
    }

    internal bool VisibleTo(Mobile viewer) => Recruited || viewer is not PlayerMobile player ||
        (ClassCreation.Profiles.Discoveries(player.Serial) & (StoryDiscoveries.ZeviorDeparted | StoryDiscoveries.ZeviorRescued)) == 0
        && !MercenaryCare.HasContract<Zevior>(player);
    internal override bool CanTalkTo(PlayerMobile player) => Recruited ? MercenaryCare.IsCompanion(player, this) : VisibleTo(player);
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => Recruited ? WoundedWing ? Injured : Recovered : Rescue;
    private static readonly ScriptedDialogue.Node[] Rescue =
    [
        new("The gargoyle has one wing folded tight against his side. He angles a loose copper leaf toward you. “Come closer. You can see the writing in the copper when it catches the light.”",
            [new("What book is that?", 1), new("You're bleeding.", 2)]),
        new("“Field notes. The expedition engraved each page because ink freezes in the nib down here. This leaf was caught under a shed scale. I saw the binding farther in. Then the scale’s owner came home.”", [new("Can you walk?", 2)]),
        new("“Walk, yes. Climb, if somebody takes my good arm. I can close the cut, but I need Merryn to set the wing. She lived in Ter Mur for years. She's the only healer I know on this side who can set a gargoyle’s wing. Will you take me out? If you won't, say so now. I'll make my own way.”",
            [new("Take my arm. We'll go to Merryn.", 0, (p, s) => ((Zevior)s).Choose(p, true)),
             new("Go alone. I won't recruit you.", 0, (p, s) => ((Zevior)s).Choose(p, false))])
    ];
    private static readonly ScriptedDialogue.Node[] Injured =
    [new("“The dressings will hold. The bone is another matter. Merryn went home to Britannia. I never asked which town. Once, in Ter Mur, I saw her set a wing by touch in a room with all the lamps blown out. Find the healers. I can’t imagine her doing anything else.”", [])];
    private static readonly ScriptedDialogue.Reply[] _recoveredTopics =
        [new("You could have mentioned the wing before the book.", 1), new("Why this particular book?", 2), new("Ter Mur", 4)];
    private static readonly ScriptedDialogue.Node[] Recovered =
    [
        new("“Merryn took one look at that leaf and put it on her highest shelf. She’s been doing that with my things since Ter Mur. I suppose it can stay there until we find the binding.”", _recoveredTopics),
        new("“The wing was rather obvious. You hadn’t seen the book.”", _recoveredTopics),
        new("“There’s a little place where the engraver’s tool slipped. Beside it someone else has scratched a tiny hand pointing back to the right line. I spent years in Ter Mur copying fair versions of other people’s journeys. Things like that disappear in a fair copy. I should like to spend an evening with the people who made the mistakes.”", _recoveredTopics),
        new("Zevior opens his wing a little. “It doesn't catch any more.” He looks up. “Thank you, Merryn.” For once he leaves the page on the shelf.", _recoveredTopics),
        new("“Ter Mur kept me copying for years: other people’s journeys in a hand so fair that the mistakes vanished into it. The roof that let me go was less ruinous than that. What came after — Merryn setting my wing by touch with every lamp blown out — handed me back to the unfinished parts of my life.”", _recoveredTopics)
    ];

    private void Choose(PlayerMobile player, bool rescue)
    {
        if (Recruited || Map != Map.Trammel || Location != Ledge || !VisibleTo(player) || !ScriptedDialogue.CanTalk(player, this)
            || !ClassCreation.Profiles.TryGet(player.Serial, out _)) return;
        if (!rescue)
        {
            player.SendMessage("Zevior pockets the copper leaf and sets off alone.");
            ScriptedDialogue.RecordDiscovery(player, StoryDiscoveries.ZeviorDeparted);
            player.NetState?.SendRemoveEntity(Serial);
            return;
        }
        var companion = new Zevior { WoundedWing = true };
        if (!JoinOwner(player, companion))
        {
            player.SendMessage("Zevior waits while you make room for him.");
            return;
        }
        ScriptedDialogue.RecordDiscovery(player, StoryDiscoveries.ZeviorRescued);
        ScriptedDialogue.Show(player, companion, Injured);
    }

    private static readonly ScriptedDialogue.Voice Healer = new("Merryn", (ushort)NpcPortrait.Merryn);
    private static readonly ScriptedDialogue.Node[] Reunion =
    [
        new("“Zevior. On the bench. I know which wing it is. You're holding it the way you did after that roof in Ter Mur.”", [new("Help him sit down.", 1)], Healer),
        new("“That roof gave way under me. This time I can say with some confidence it was the wyrm.”", [new("Let Merryn examine the wing.", 2)]),
        new("She runs her thumb along the joint and reaches for a splint. “A wyrm. Are you still after that book?”", [new("Wait for his answer.", 3)], Healer),
        new("“I am. I brought you a page.” He fishes the copper leaf out with his good hand. Merryn sets it on the shelf, just beyond his reach.", [new("Hold the splint steady.", 4)]),
        new("Merryn shakes her head and winds the last strip of linen. “Avatar, look after this one for me. He'll tell you he's only going to read the inscription. That's the moment to get a hand on his belt.”",
            [new("I'll keep an eye on him.", 0, (p, s) => ((Zevior)s).FinishTreatment(p))], Healer)
    ];
    private bool _atMerryn;
    private long _nextHealerCheck;

    private bool InSurgery(PlayerMobile owner, NewHavenHealer healer) => WoundedWing && ActiveOwner == owner
        && owner.NetState is { Running: true } && healer is { Alive: true, Deleted: false }
        && healer.Map == Map && Map == Map.Trammel && healer.InRange(NewHavenHealer.House, 3)
        && healer.InRange(this, 4) && healer.InRange(owner, 4) && Math.Abs(healer.Z - Z) < 16 && Math.Abs(healer.Z - owner.Z) < 16
        && healer.CanSee(owner) && healer.InLOS(owner) && healer.InLOS(this);

    internal bool StartTreatment(PlayerMobile owner, NewHavenHealer healer)
    {
        if (!InSurgery(owner, healer)) return false;
        _atMerryn = true;
        ScriptedDialogue.Show(owner, this, Reunion, canReply: (p, _) => InSurgery(p, healer));
        return true;
    }

    internal void VisitHealer()
    {
        if (!WoundedWing || ActiveOwner is not { } owner || Core.TickCount < _nextHealerCheck) return;
        _nextHealerCheck = Core.TickCount + 750;
        if (Map == Map.Trammel && InRange(NewHavenHealer.House, 7))
            foreach (var healer in Map.GetMobilesInRange<NewHavenHealer>(Location, 4))
                if (InSurgery(owner, healer))
                {
                    if (!_atMerryn) StartTreatment(owner, healer);
                    return;
                }
        _atMerryn = false;
    }

    private void FinishTreatment(PlayerMobile owner)
    {
        if (!SkillCombat.NearbySnapshot<NewHavenHealer>(Map, Location, 4).Any(healer => InSurgery(owner, healer))) return;
        WoundedWing = false;
        SkillHealth.Heal(this, SkillHealth.Maximum256(this));
        Delta(MobileDelta.Hits);
        FixedEffect(0x376A, 9, 32);
        PlaySound(0x1F2);
        ScriptedDialogue.RecordDiscovery(owner, StoryDiscoveries.ZeviorTreated);
        ScriptedDialogue.Show(owner, this, Recovered, 3);
    }
}
