// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Items;
using Server.Mobiles;
using Entry = Sanctuary.StoryJournal.CompanionEntry;

namespace Sanctuary;

public partial class Fujimoto
{
    private bool _invitedToDiscuss;
    private bool ReadyToDiscuss => IdentifiedBodyguard && (LevelsTogether >= 3
        || LevelCapSinceUtc != default && DateTime.UtcNow - LevelCapSinceUtc >= TimeSpan.FromDays(7));

    internal static void RecogniseBodyguard(PlayerMobile owner, Corpse corpse, Random random)
    {
        if (MercenaryCare.ActiveStoryCompanion(owner) is Fujimoto ronin && !ronin.IdentifiedBodyguard
            && ronin.TravellingWith(owner) && ronin.Map == corpse.Map && ronin.InRange(corpse, 16) && ronin.InLOS(corpse)
            && random.Next(100) < 5)
            ronin.IdentifiedBodyguard = true;
    }

    private void InviteToDiscussCitadel(PlayerMobile owner)
    {
        if (_invitedToDiscuss || !ReadyToDiscuss || !TravellingWith(owner) || owner.NetState?.Running != true
            || Combatant is { Alive: true }) return;
        _invitedToDiscuss = true;
        if (!Knows(owner, Entry.RetainerRecognised)) SayToOwner(owner, "Avatar. A word when you have a moment.");
    }

    private static readonly ScriptedDialogue.Node[] Bodyguard =
    [
        new("“That ronin we left on the road. I knew him. He stood outside the Iron Reed daimyo’s door for twenty years. When my lord visited, the man would take my sword and hang it on the third peg. Always the third, even if the rack was empty.”", [new("What was he doing out there?", 1)]),
        new("“That is what I cannot account for. A guard like him would sleep across his master’s threshold before he would leave it unattended. Come with me to the Citadel. I want to see who’s sitting on the other side of that door.”", [])
    ];
    private static readonly ScriptedDialogue.Node[] Aftermath =
    [
        new("Fujimoto turns the fallen daemon’s hand over with his scabbard. “I shared a table with the Iron Reed daimyo. He lost the tips of these two fingers in a hunting accident. I watched him learn to hold his cup again.”", [new("Then who did we kill?", 1)]),
        new("“Something that could wear his face and wield his sword. This cannot have been the true daimyo. Something happened to him, Avatar. And the one man who might have told us what it was died far from his post.”", [new("You remember his hand that well?", 2), new("Should you have known sooner?", 3), new("Where does that leave your oath?", 4)]),
        new("“He broke three cups the first morning. The steward brought him a wooden one. He sent it back and asked for three more of the good porcelain. I sat with him till the tea was cold. After a while he let me pour us both a fresh cup.”", [new("Should you have known sooner?", 3), new("What about your oath?", 4)]),
        new("“I looked straight at his sword hand when he drew. I was watching for the cut. All that time at his table, and it only came back to me when I turned the hand over.” He rests his scabbard on his knee. “I wish I had looked at him while he could still answer me.”", [new("What about your oath?", 4), new("Tell me about the cups.", 2)]),
        new("“My lord asked me to live. The part about avenging him was mine. I came here ready to kill a man on the strength of the face he wore. I should like to find out what happened to that man, too.”", [new("Tell me about the cups.", 2), new("Do you blame yourself?", 3)])
    ];

    private bool TryDiscussCitadel(PlayerMobile owner)
    {
        if (!ReadyToDiscuss || !TravellingWith(owner) || !ScriptedDialogue.CanTalk(owner, this)
            || Knows(owner, Entry.RetainerRecognised)) return false;
        CompanionJournal.Record(owner, Entry.RetainerRecognised);
        ScriptedDialogue.Show(owner, this, Bodyguard);
        return true;
    }

    internal static void DefeatedImpostor(PlayerMobile owner, CitadelDaimyo lord)
    {
        if (owner == null || MercenaryCare.ActiveStoryCompanion(owner) is not Fujimoto ronin
            || !ronin.TravellingWith(owner) || lord.Map != Map.Malas || ronin.Map != lord.Map
            || !ronin.InRange(lord, 16) || !ronin.InLOS(lord) || !Knows(owner, Entry.RetainerRecognised)
            || Knows(owner, Entry.FalseDaimyo)) return;
        CompanionJournal.Record(owner, Entry.FalseDaimyo);
        ScriptedDialogue.Show(owner, ronin, Aftermath, canReply: (_, _) => ronin.TravellingWith(owner));
    }
}
