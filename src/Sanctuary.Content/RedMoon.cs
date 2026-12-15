// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public partial class RedMoon
{
    private void Deserialize(IGenericReader reader, int version)
    {
        if (version == 1) _revealedToOwner = reader.ReadBool();
    }

    internal override void BeginConversation(PlayerMobile player)
    {
        if (!Recruited) CompanionJournal.Record(player, StoryJournal.CompanionEntry.MetRedMoon);
        if (Recruited && TryConfide(player)) return;
        base.BeginConversation(player);
    }

    internal bool VisibleTo(Mobile viewer) => Recruited || viewer is not PlayerMobile player || !MercenaryCare.HasContract<RedMoon>(player);
    internal override bool CanTalkTo(PlayerMobile player) => Recruited ? MercenaryCare.IsCompanion(player, this) : VisibleTo(player);
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => Recruited ? Company : Roadside;
    private static readonly ScriptedDialogue.Node[] Roadside =
    [
        new("Her hand comes out of the dead man's purse with a little brass bell in it. She closes her fist before it can ring. “How long have you been standing there?”",
            [new("What are you looking for?", 1), new("I'll leave you to it.", 5)]),
        new("“My own business. You might try taking up the same trade.” She slips the bell up her sleeve.",
            [new("If you killed him, that's between you and the Iron Reed. I came looking for them.", 2), new("Fair enough.", 5)]),
        new("“Did you, now?” She takes her knee off the ronin's wrist. “You know the iron reed on his cuff. Where does your trail lead?”",
            [new("The ronin here and at Sanctuary. I want to know how the ninja at the Fan Dancer Dojo fit in.", 3)]),
        new("She opens her hand. A folded fan is stamped inside the bell. “The Folded Fan used to hang these by their snares so the foxes could lead their young around them. Last spring I found one stitched inside a bait animal. Now an Iron Reed courier has one in his purse. I'd like to know who gave it to him.”",
            [new("You're going to the dojo.", 4)]),
        new("“You're quick when somebody draws you a picture. I'm Red Moon. You can come as far as the dojo. One condition. When I stop, you stop. No reaching over my shoulder to see what I've found.”",
            [new("Agreed. Let's go.", 0, (p, s) => ((RedMoon)s).Recruit(p)), new("Some other time.", 5)]),
        new("She wraps the bell in a scrap of cloth and goes back to the lining of his coat.", [], ScriptedDialogue.Voice.Narration((ushort)NpcPortrait.RedMoon))
    ];
    private static readonly ScriptedDialogue.Reply[] _companyTopics =
        [new("The investigation", 0, (p, s) => ((RedMoon)s).RecountInvestigation(p)), new("Equipment", 0,
            (p, s) => { if (s.CanPaperdollBeOpenedBy(p)) s.DisplayPaperdollTo(p); }), new("The island", 2)];
    private static readonly ScriptedDialogue.Node[] Company =
    [
        new("“Something on your mind? Walk while you tell me.”", _companyTopics),
        new("“When I was small you could hear the whole hillside ringing on a windy day. These days you can walk right up to the dojo in silence. I want to ask the woman who used to hang those bells what happened.”", _companyTopics),
        new("“The foxes on Isamu-Jima mind their own business better than any clan does. We hung bells on the snares so the kits would learn the round of them and steer around trouble. Now the hillside is quiet and the snares still catch, which tells you everything about what changed.”", _companyTopics)
    ];

    public override void OnMovement(Mobile mobile, Point3D oldLocation)
    {
        base.OnMovement(mobile, oldLocation);
        if (!Recruited && Map == Map.Tokuno && Location == ZentoCourt.Roadside && mobile is PlayerMobile player
            && !InRange(oldLocation, PortraitProtocol.NpcInteractionRange) && ScriptedDialogue.CanTalk(player, this))
            BeginConversation(player);
    }

    private void Recruit(PlayerMobile player)
    {
        if (Recruited || !ScriptedDialogue.CanTalk(player, this) || MercenaryCare.HasContract<RedMoon>(player)
            || !ClassCreation.Profiles.TryGet(player.Serial, out _)) return;
        var ally = new RedMoon();
        if (!JoinOwner(player, ally))
        {
            player.SendMessage("Red Moon waits by the ronin while you make room.");
            return;
        }
        ScriptedDialogue.Show(player, ally, [new("“Good. You can start by taking your foot off my scarf.”", [])]);
    }

    protected override string[] BattleLines { get; } = ["Mind the one on your left.", "He's watching my hands. Keep it that way.", "Let him come another step."];
    protected override string[] HealingLines { get; } = ["My hand won't close. Get me a potion.", "I'd bind it myself if I had a third hand. A little help?"];
    protected override string[] ResurrectionLines { get; } = ["I heard you calling. Next time, a little quieter.", "Give me a moment. Even my shadow feels a step behind."];

    public override bool EquipItem(Item item)
    {
        if (!Recruited || item is not BaseWeapon && item is not BaseShield) return base.EquipItem(item);
        if (item is not BaseWeapon claw || !NinjaWeapon(claw)) return false;
        var original = claw.Layer;
        if (FindItemOnLayer(Layer.OneHanded) == null) claw.Layer = Layer.OneHanded;
        else if (FindItemOnLayer(Layer.TwoHanded) == null) claw.Layer = Layer.TwoHanded;
        else return false;
        if (base.EquipItem(claw)) return true;
        claw.Layer = original;
        return false;
    }

    public override int GetResistance(ResistanceType type) => CompanionBuild.Resistance(this, type, base.GetResistance(type));
}
