// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Mobiles;
using Entry = Sanctuary.StoryJournal.CompanionEntry;

namespace Sanctuary;

public partial class RedMoon
{
    private static readonly ScriptedDialogue.Node[] Confession =
    [
        new("“I’m a fox, Avatar. A kitsune. Before you ask, yes, I’ve always had the ears. These little round ones take practice.” She watches your face for a moment.", [new("Why tell me now?", 2), new("Was any of what you told me true?", 4), new("What took the most practice?", 5)]),
        new("“Remember when you saw me change? You kept your mouth shut. I appreciated that. I’m a kitsune. There’s something you ought to know about my people.”", [new("I’m listening.", 2), new("Was any of what you told me true?", 4), new("What took the most practice?", 5)]),
        new("“When the river flooded, Iron Reed riders carried our kits up the bank in their helmets. The Folded Fan hung bells by their snares. Then one spring the riders started digging out dens. The ninja baited their traps with those same bells. Both clans, in the space of a week.”", [new("What happened that spring?", 3)]),
        new("“That’s what I went among them to learn. Imagine it. A fox spying on spies, and you caught me going through a dead man’s pockets.” She gives you a thin smile. “Come with me to the Fan Dancer Dojo. Their master keeps the old bells.”", [new("How did the kits get clear?", 6)]),
        new("“I told you to keep out of my way. I meant that.” She nudges your boot with hers. “You’ve done a tolerable job since.”", [new("What took the most practice?", 5), new("Tell me about your people.", 2)]),
        new("“Shoes. Someone says there’s a mouse under the floor and I have to stand there in shoes and pretend I can’t tell them precisely which board to lift.”", [new("Could I see your fox ears?", 7), new("Tell me about your people.", 2)]),
        new("“We carried the little ones. The older ones had learned to freeze when they heard a bell. Try calling a kit out of cover when staying put is the one thing you taught her would keep her alive.”", []),
        new("“When I choose. And if they turn up halfway through supper, you can pass the salt and carry on eating.”", [new("Tell me about your people.", 2)])
    ];
    private static readonly ScriptedDialogue.Node[] Pact =
    [
        new("Red Moon prises the clapper out of the Last Lantern’s bell. A strip of paper comes away with it, rolled tight around the pin. “A counterseal. I wondered where she kept her half.”", [new("Whose seal is that?", 1)]),
        new("“The Folded Fan signed here. Underneath, in a different hand … Vareth. An incubus. It gives his court as Blood, in Ilshenar.” She takes a rubbing of the seal against her sleeve. “I’d like to hear what he promised them.”", [])
    ];
    private static readonly ScriptedDialogue.Node[] Challenge =
    [
        new("“Little fox. I remember a bell that rang like your laugh. We hung it at the mouth of a den and waited. Shall I tell your friend what came out first?”", [new("Let Red Moon answer.", 1)], new("Vareth", (ushort)NpcPortrait.Vareth)),
        new("Red Moon’s ears show for an instant. “You’d like me close enough to touch. Come and fetch me.”", [])
    ];
    private static readonly ScriptedDialogue.Node[] Ending =
    [
        new("Red Moon kneels beside Vareth, takes his heart with her small knife and wraps it in the cloth that held the bell. “This goes home with me.”", [new("Will the clans come to their senses?", 1)]),
        new("“The snares are still out there. Tomorrow there’ll be kits on that hillside who’ve never heard a warning bell.” She folds away her rubbing. “But I know his mark now. I can teach them to smell out a trap. That’s a start.”", [new("Will you go back to the kits?", 2)]),
        new("“Of course. My sister can show the little ones his mark as well as I can, once I’ve shown her. Then I’ll catch up with you. One of us ought to be out here finding where else the bells turn up.” She tucks the bundle into her pack. “You’ll be easy enough to track in those shoes.”", [])
    ];

    private bool _invitedToTalk;
    private bool ReadyToConfide => LevelsTogether >= 3 || LevelCapSinceUtc != default && DateTime.UtcNow - LevelCapSinceUtc >= TimeSpan.FromDays(7);

    private void InviteToTalk()
    {
        if (_invitedToTalk || !ReadyToConfide || Combatant is { Alive: true } || Hidden
            || ControlMaster is not PlayerMobile { NetState.Running: true } owner || !TravellingWith(owner) || !owner.InLOS(this)) return;
        _invitedToTalk = true;
        if (!Knows(owner, Entry.FoxConfided)) SayToOwner(owner, "Avatar. When you have a moment, there’s something I want to tell you.");
    }

    private bool TryConfide(PlayerMobile owner)
    {
        if (!TravellingWith(owner) || !ScriptedDialogue.CanTalk(owner, this)) return false;
        if (!Knows(owner, Entry.FoxConfided))
        {
            if (!ReadyToConfide) return false;
            CompanionJournal.Record(owner, Entry.FoxConfided);
            ScriptedDialogue.Show(owner, this, Confession, (byte)(RevealedToOwner ? 1 : 0));
            return true;
        }
        return false;
    }

    internal void RecountInvestigation(PlayerMobile owner)
    {
        if (!TravellingWith(owner) || !ScriptedDialogue.CanTalk(owner, this)) return;
        if (Knows(owner, Entry.IncubusHeart)) ScriptedDialogue.Show(owner, this, Ending);
        else if (Knows(owner, Entry.FoldedFanPact)) ScriptedDialogue.Show(owner, this, Pact);
        else if (Knows(owner, Entry.FoxConfided)) ScriptedDialogue.Show(owner, this, Confession, (byte)(RevealedToOwner ? 1 : 0));
        else ScriptedDialogue.Show(owner, this, Company, 1);
    }

    internal static void EncounterScene(PlayerMobile owner, FoxPactEncounter boss, bool victory)
    {
        if (owner == null || MercenaryCare.ActiveStoryCompanion(owner) is not RedMoon fox || !fox.TravellingWith(owner)
            || boss.Map != owner.Map || !owner.InRange(boss, 16) || !fox.InRange(boss, 16) || !fox.InLOS(boss)
            || !Knows(owner, Entry.FoxConfided)) return;
        if (boss.Dungeon.Id == FoxPactEncounter.Lantern && boss.Map == Map.Malas && victory && !Knows(owner, Entry.FoldedFanPact))
        {
            CompanionJournal.Record(owner, Entry.FoldedFanPact);
            ScriptedDialogue.Show(owner, fox, Pact, canReply: (_, _) => fox.TravellingWith(owner));
        }
        if (boss.Dungeon.Id != FoxPactEncounter.Incubus || boss.Map != Map.Ilshenar || !Knows(owner, Entry.FoldedFanPact)
            || Knows(owner, Entry.IncubusHeart)) return;
        bool firstMeeting = !Knows(owner, Entry.BloodChallenge);
        if (firstMeeting)
        {
            CompanionJournal.Record(owner, Entry.BloodChallenge);
            if (!victory) ScriptedDialogue.Show(owner, fox, Challenge, canReply: (_, _) => fox.TravellingWith(owner));
        }
        if (!victory) return;
        fox.Backpack.DropItem(new VarethHeart());
        CompanionJournal.Record(owner, Entry.IncubusHeart);
        if (firstMeeting)
            ScriptedDialogue.Show(owner, fox, [Challenge[0], Challenge[1] with { Replies = [new("After the fight", 0,
                (p, s) => ScriptedDialogue.Show(p, s, Ending, canReply: (_, _) => fox.TravellingWith(owner)))] }], canReply: (_, _) => fox.TravellingWith(owner));
        else
            ScriptedDialogue.Show(owner, fox, Ending, canReply: (_, _) => fox.TravellingWith(owner));
    }
}

[SerializationGenerator(0)]
public sealed partial class VarethHeart : Item
{
    [Constructible]
    public VarethHeart() : base(0xF91)
    {
        Name = "Vareth’s heart";
        Movable = false;
        LootType = LootType.Blessed;
    }
}
