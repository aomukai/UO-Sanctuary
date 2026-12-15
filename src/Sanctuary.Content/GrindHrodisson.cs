// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class GrindHrodisson : ConversationNpc, IClassCompanion
{
    [SerializableField(0)] private bool _recruited;
    [SerializableField(1)] private int _levelsTogether;
    [SerializableField(2)] private DateTime _levelCapSinceUtc;
    private GrindStage _prompted;

    internal static readonly ScriptedDialogue.Voice Voice = new("Grind Hrodisson", (ushort)NpcPortrait.GrindHrodisson);
    private bool TrustEarned => LevelsTogether >= 3 || LevelCapSinceUtc != default
        && DateTime.UtcNow - LevelCapSinceUtc >= TimeSpan.FromDays(7);

    private static readonly ScriptedDialogue.Reply _leaveJail = new("Go back to the guards", 0, (player, _) => GrindQuest.LeaveJail(player));
    private static readonly ScriptedDialogue.Node[] _cell =
    [
        new("What do you want? If the watch sent you to preach, save your breath. I started a brawl at the Keg and Anchor. Now I'm here.",
            [new("What happened at the inn?", 1), new("Trinsic", 3), _leaveJail]),
        new("I struck him. I struck his hired men. And when the watch laid hands on me, I struck one of them too. You needn’t dress it up.",
            [new("Would you do it again?", 2), new("Trinsic", 3), _leaveJail]),
        new("I’d ask the serving woman to stand farther back.", [_leaveJail]),
        new("Trinsic keeps its laws clean and its ledgers cleaner. The watch writes down every fine, the council fathers protect their sons, and the city’s only complaint box is a tavern keeper’s barred door. I brawled at the Keg and Anchor, so believe it when I say the city earned none of my respect.",
            [new("What happened at the inn?", 1), new("Trinsic", 3), _leaveJail])
    ];
    private static readonly ScriptedDialogue.Reply[] _topics =
    [
        new("The incident at the inn", 1), new("Fjellheim", 3), new("The Ostmen", 4),
        new("Equipment", 0, (player, speaker) =>
        {
            if (speaker.CanPaperdollBeOpenedBy(player))
                speaker.DisplayPaperdollTo(player);
        })
    ];
    private static readonly ScriptedDialogue.Node[] _company =
    [
        new("My swords are ready. What is on your mind?", _topics),
        new("I struck him. I struck his hired men. And when the watch laid hands on me, I struck one of them too. You needn’t dress it up.",
            [new("Would you do it again?", 2), new("Back", 0)]),
        new("I’d ask the serving woman to stand farther back.", [new("Back", 0)]),
        new("Fjellheim is a trading outpost of the Ostmen. Our ships put in there with furs and timber, and we trade with Britannia under the Jarl's laws.", _topics),
        new("Ostmen is what we call the northern tribes together. We live along the shores of the continent north of here. The coast gives us harbours and land we can work. The interior is frozen waste, and large inland settlements never took hold.", _topics)
    ];
    private static readonly ScriptedDialogue.Node[] _trust =
    [
        new("We've travelled long enough that I trust you with this. I'm one of Jarl Asbjorn's men. His son, Bragi Asbjornsson, ran off after his parents chose a bride for him. They would not hear his protests. I lost his trail in Trinsic, but I mean to find him.",
            [new("What does he look like?", 1), new("Help Grind look for Bragi", 3)]),
        new("The spitting image of his mother, the seer Herkja. Tall as an oak, like her. He towers even over his father. I'll know him when I see him.",
            [new("Tell me about Herkja", 2), new("Help Grind look for Bragi", 3)]),
        new("Herkja once stopped a shouting match at the Thing by setting down her cup. We all heard it land. Bragi could always make her laugh, though. I wish he’d tried that before he ran.",
            [new("Help Grind look for Bragi", 3)]),
        new("Keep an eye out for any trace of Bragi. Trinsic was the last place I knew where to look.", [])
    ];

    DiabloClass IClassCompanion.CombatClass => DiabloClass.Barbarian;
    CompanionEquipmentStyle IClassCompanion.EquipmentStyle => CompanionEquipmentStyle.DualTwoHandedSwords;
    public override bool IsInvulnerable => !Recruited;
    public override bool WandersWhileGuarding => false;
    public override bool CanBeRenamedBy(Mobile from) => false;
    public override bool CanRegenMana => false;
    public override int ManaMax => 0;
    internal override ushort Portrait => Voice.Portrait;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => Recruited ? _company : _cell;

    [Constructible]
    public GrindHrodisson()
    {
        Name = Voice.Name;
        Title = "the Ostman";
        Body = 0x190;
        Hue = 0x83EF;
        HairItemID = Hair.Long;
        FacialHairItemID = 0x2040;
        HairHue = FacialHairHue = 0x0466;
        Direction = Direction.South;
        CantWalk = true;
        AddItem(new FancyShirt(0x0492));
        AddItem(new LongPants(0x0455));
        AddItem(new Boots());
    }

    internal static GrindHrodisson Join(PlayerMobile player)
    {
        if (!ClassCreation.Profiles.TryGet(player.Serial, out var profile) || MercenaryCare.HasContract<GrindHrodisson>(player))
            return null;
        var previous = MercenaryCare.ActiveStoryCompanion(player);
        var grind = new GrindHrodisson { Recruited = true, CantWalk = false, AI = AIType.AI_Melee, ControlSlots = 0 };
        grind.AddItem(new Backpack { Movable = false });
        grind.AddItem(new RingmailChest());
        grind.AddItem(new RingmailArms());
        grind.AddItem(new RingmailGloves());
        grind.AddItem(new FurCape());
        grind.AddItem(new CrescentBlade { Layer = Layer.OneHanded });
        grind.AddItem(new CrescentBlade { Layer = Layer.TwoHanded });
        grind.SetSpeed(0.12, grind.PassiveSpeed, isPassive: true);
        if (!grind.SetControlMaster(player) || !MercenaryCare.Register(player, grind, profile.Level, replacing: previous))
        {
            grind.Delete();
            return null;
        }

        grind.MoveToWorld(PersistentMinions.FindPosition(player, out var point) ? point : player.Location, player.Map);
        grind.IssueOrder(OrderType.Guard, null, player);
        return grind;
    }

    internal bool VisibleTo(Mobile viewer) => Recruited || viewer.AccessLevel > AccessLevel.Player
        || viewer is PlayerMobile player && GrindQuest.Stage(player) < GrindStage.Recruited;

    private bool OwnedBy(Mobile viewer) => Recruited && viewer is PlayerMobile player && MercenaryCare.IsCompanion(player, this);

    internal override bool CanTalkTo(PlayerMobile player) => Recruited ? OwnedBy(player)
        : GrindQuest.Stage(player) is >= GrindStage.JailAccess and < GrindStage.Recruited;

    internal void RecordLevelCap(int level)
    {
        if (level == 99 && LevelCapSinceUtc == default)
            LevelCapSinceUtc = DateTime.UtcNow;
    }

    internal void RecordLevelsTogether(PlayerMobile player, int gained)
    {
        LevelsTogether = Math.Min(3, LevelsTogether + gained);
        TryStartConversation(player);
    }

    internal void TryStartConversation(PlayerMobile player)
    {
        var stage = GrindQuest.Stage(player);
        if (_prompted == stage || player.NetState?.Running != true || GrindQuest.Present(player) != this
            || !StatNetwork.SupportsCurrentProtocol(player)
            || !(stage == GrindStage.Recruited && TrustEarned || GrindQuest.CanDiscussTotem(player)))
            return;
        _prompted = stage;
        BeginConversation(player);
    }

    internal override void BeginConversation(PlayerMobile player)
    {
        if (!Recruited)
        {
            if (GrindQuest.Stage(player) == GrindStage.CellOpen)
            {
                ScriptedDialogue.Show(player, this,
                [
                    new("The watch opened the cell. You paid my fine? I'll walk out with you. I've had enough of Trinsic.",
                        [new("Come with me, Grind", 0, (owner, _) => GrindQuest.Release(owner))])
                ]);
                return;
            }
            GrindQuest.Advance(player, GrindStage.JailAccess, GrindStage.Met);
            base.BeginConversation(player);
            return;
        }

        bool Present(PlayerMobile owner, Mobile _) => owner.Alive && GrindQuest.Present(owner) == this;
        switch (GrindQuest.Stage(player))
        {
            case GrindStage.Recruited when TrustEarned:
                GrindQuest.Advance(player, GrindStage.Recruited, GrindStage.Searching);
                ScriptedDialogue.Show(player, this, _trust, canReply: Present);
                return;
            case GrindStage.Searching:
                ScriptedDialogue.Show(player, this,
                [
                    new("I'm still looking for Bragi. Have you seen anything that might tell us where he went?",
                        [new("Tell me about Bragi again", 1), new("Other matters", 0, (owner, _) => base.BeginConversation(owner))]),
                    _trust[0] with { Replies = [new("What does he look like?", 2)] },
                    _trust[1] with { Replies = [new("Tell me about Herkja", 3)] },
                    _trust[2] with { Replies = [] }
                ], canReply: Present);
                return;
            case GrindStage.TotemFound when GrindQuest.CanDiscussTotem(player):
                ScriptedDialogue.Show(player, this,
                [
                    new("Let me see the totem. Aye, this was Bragi's. He would never have let it go. They must have pried it out of his dead hands. I need to know for sure. We must go back in.",
                        [new("We'll go back into Destard", 0, (owner, _) =>
                        {
                            if (GrindQuest.CanDiscussTotem(owner) && GrindQuest.Advance(owner, GrindStage.TotemFound, GrindStage.ReturnToDestard))
                                ScriptedDialogue.Show(owner, this, [new("Speak to the queen's consort. If anyone saw Bragi, he will know.", [])]);
                        }), new("Not yet. We need time to prepare", 1), new("I refuse to go back", 0, (owner, _) =>
                            owner.SendGump(new GrindAbandonmentConfirmation(owner, this)))]),
                    new("Then get what you need. I'll stand by you until we can go in together.", [])
                ], canReply: (owner, speaker) => Present(owner, speaker) && GrindQuest.CanDiscussTotem(owner));
                return;
            case GrindStage.TotemFound:
                ScriptedDialogue.Show(player, this,
                    [new("Keep that totem safe. Let me see it when we're out of Destard.", [new("Other matters", 0, (owner, _) => base.BeginConversation(owner))])]);
                return;
            case GrindStage.ReturnToDestard:
                ScriptedDialogue.Show(player, this, [new("Ask the queen's consort in Destard what became of Bragi.", [new("Other matters", 0, (owner, _) => base.BeginConversation(owner))])]);
                return;
            case GrindStage.Witness or GrindStage.ThingAccess:
                ScriptedDialogue.Show(player, this, [new("Take me to the Thing in Fjellheim. I must speak to Herkja and the Jarl.", [new("Other matters", 0, (owner, _) => base.BeginConversation(owner))])]);
                return;
        }
        base.BeginConversation(player);
    }

    internal void Abandon(PlayerMobile player)
    {
        if (GrindQuest.Present(player) != this || !GrindQuest.CanDiscussTotem(player)
            || !MercenaryCare.Retire(player, this, keepPotions: true))
            return;
        GrindQuest.Advance(player, GrindStage.TotemFound, GrindStage.Abandoned);
        player.SendMessage("Grind leaves to learn what happened to Bragi on his own.");
        ScriptedDialogue.SendStoryState(player);
    }

    private bool CanHandleGear(Mobile from) => OwnedBy(from) && from.Alive && Alive && !IsDeadPet
        && from.Map == Map && Math.Abs(from.Z - Z) < 16 && from.InRange(this, PortraitProtocol.NpcInteractionRange)
        && from.CanSee(this);

    public override bool CanPaperdollBeOpenedBy(Mobile from) => CanHandleGear(from);
    public override bool AllowEquipFrom(Mobile from) => CanHandleGear(from);
    public override bool IsSnoop(Mobile from) => !CanHandleGear(from) && base.IsSnoop(from);
    public override bool CheckItemUse(Mobile from, Item item) => CanHandleGear(from);
    public override bool CheckNonlocalLift(Mobile from, Item item) => item != Backpack && CanHandleGear(from);
    public override bool CheckNonlocalDrop(Mobile from, Item item, Item target) => CanHandleGear(from);
    public override bool OnDragDrop(Mobile from, Item dropped) =>
        CanHandleGear(from) && (dropped is BasePotion ? Backpack?.TryDropItem(from, dropped, true) == true : base.OnDragDrop(from, dropped));

    internal static bool CanPair(BaseWeapon weapon) =>
        ClassGear.Base(weapon) is { TwoHanded: true, OneOrTwoHanded: true } basis && ClassItemTypes.Is(basis.Type, "swor");

    public override void OnItemRemoved(Item item)
    {
        base.OnItemRemoved(item);
        if (!Recruited || Deleted)
            return;
        if (FindItemOnLayer(Layer.TwoHanded) == null && FindItemOnLayer(Layer.OneHanded) is BaseWeapon solo && CanPair(solo))
            solo.Layer = Layer.TwoHanded;
    }

    public override bool EquipItem(Item item)
    {
        if (!Recruited)
            return base.EquipItem(item);
        if (item is BaseShield || item is BaseWeapon weapon && !CanPair(weapon)
            || EquipmentBalance.EffectiveWeight(item) == GearWeight.Heavy)
        {
            ControlMaster?.SendMessage("Grind uses two-handed swords in both hands and wears armour up to medium weight.");
            return false;
        }
        if (item is not BaseWeapon sword)
            return base.EquipItem(item);

        var original = sword.Layer;
        var main = FindItemOnLayer(Layer.OneHanded) as BaseWeapon;
        var off = FindItemOnLayer(Layer.TwoHanded) as BaseWeapon;
        if (main != null && !CanPair(main) || off != null && !CanPair(off))
        {
            ControlMaster?.SendMessage("Grind can only pair two-handed swords.");
            return false;
        }

        var offLayer = off?.Layer ?? Layer.Invalid;
        if (main == null && off == null)
            sword.Layer = Layer.TwoHanded;
        else if (main == null)
        {
            // A solo sword rests in the two-handed layer. Move it to the main hand and pair the new sword.
            off.Layer = Layer.OneHanded;
            sword.Layer = Layer.TwoHanded;
        }
        else if (off == null)
            sword.Layer = Layer.TwoHanded;
        else
        {
            ControlMaster?.SendMessage("Grind has no free hand for that.");
            return false;
        }

        if (base.EquipItem(sword))
            return true;
        sword.Layer = original;
        if (main == null && off != null)
            off.Layer = offLayer;
        return false;
    }
}

internal sealed class GrindAbandonmentConfirmation(PlayerMobile owner, GrindHrodisson grind) : DynamicGump(100, 75)
{
    public override bool Singleton => true;

    protected override void BuildLayout(ref DynamicGumpBuilder builder)
    {
        builder.AddPage();
        builder.AddBackground(0, 0, 475, 166, 5054);
        builder.AddHtml(22, 17, 430, 27, "<BASEFONT COLOR=#FFFFFF><B>Refuse to help Grind?</B></BASEFONT>");
        builder.AddHtml(22, 46, 430, 57,
            "<BASEFONT COLOR=#FFFFFF>Grind will leave permanently. This character will never be able to recruit him again. Choose Cancel if you only need more time.</BASEFONT>");
        builder.AddButton(22, 118, 4005, 4007, 1);
        builder.AddLabel(58, 118, 0x481, "Refuse Permanently");
        builder.AddButton(339, 118, 4017, 4019, 0);
        builder.AddLabel(375, 118, 0x481, "Cancel");
    }

    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (sender.Mobile == owner && info.ButtonID == 1)
            grind.Abandon(owner);
    }
}
