// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Collections;
using Server.ContextMenus;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class Merydwen : ConversationNpc, IClassCompanion
{
    internal static readonly Point3D InnLocation = new(2685, 2235, 2);
    internal const int HiringFee = 5000;
    private const DiabloClass CombatClass = DiabloClass.Amazon;
    [SerializableField(0, setter: "private")] private bool _recruited;

    DiabloClass IClassCompanion.CombatClass => CombatClass;
    CompanionEquipmentStyle IClassCompanion.EquipmentStyle => CompanionEquipmentStyle.Bow;
    public override bool IsInvulnerable => !Recruited;
    public override bool CanRegenMana => false;
    public override int ManaMax => 0;
    public override bool WandersWhileGuarding => false;
    internal override ushort Portrait => PortraitProtocol.MerydwenPortrait;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => Recruited ? _company : _inn;

    private static readonly ScriptedDialogue.Reply[] _innTopics =
    [
        new("Work", 1), new("Join me", 0, (player, speaker) => ((Merydwen)speaker).Offer(player)),
        new("The Den", 6), new("Stories", 7)
    ];

    private static readonly ScriptedDialogue.Node[] _inn =
    [
        new("You look like someone with a job. Please tell me it pays better than sitting here.", _innTopics),
        new("I'm looking for work. I can put an arrow through a sail rope in a stiff wind. Mind you, I'd rather the next job kept my boots dry.", _innTopics),
        new("Five thousand gold up front and I'll come with you. We can argue over who buys the drinks later.",
            [new("Pay 5,000 gold", 0, (player, speaker) => ((Merydwen)speaker).Accept(player)), ScriptedDialogue.Later]),
        new("I don't like big crews anymore. Why? You don't know me well enough to ask that. Come back when you're on your own.", []),
        new("Five thousand, darling. Come see me when you've got the coin.", _innTopics),
        new("Let's try that again when we've got a little room to move.", _innTopics),
        new("The Den suits me. No harbour master, no crown tax, and a dartboard I've beaten three crews straight. What it hasn't got is honest work. That's why you're still standing here.", _innTopics),
        new("I've stories. Half of them end with somebody owing me a drink, and the other half end with somebody not owing me one, which is worse. You'll have to buy the first one yourself.", _innTopics)
    ];

    private static readonly ScriptedDialogue.Reply[] _companyTopics =
    [
        new("Work", 1), new("Bow", 2), new("The road", 3), new("Equipment", 0, (player, speaker) =>
        {
            if (speaker.CanPaperdollBeOpenedBy(player))
                speaker.DisplayPaperdollTo(player);
        })
    ];

    private static readonly ScriptedDialogue.Node[] _company =
    [
        new("Right, captain. You've bought yourself a bow. Where are we taking it?", _companyTopics),
        new("You pay, I shoot. If we both keep our end of that bargain, I expect we'll get on splendidly.", _companyTopics),
        new("Give me room to draw and I'll find them. Give me a whole crowd and I'll find something to do with the rest of my arrows.", _companyTopics),
        new("You walk like a person who's never been paid to walk. Give it a week. You'll match my pace, complain about my pace, then defend my pace to strangers. It's a lovely little cycle.", _companyTopics)
    ];

    public new static void Configure() => EventSink.ServerStarted += Install;

    private static void Install()
    {
        if (!World.Mobiles.Values.OfType<Merydwen>().Any(pirate => pirate.GetType() == typeof(Merydwen) && !pirate.Deleted && !pirate.Recruited))
            new Merydwen().MoveToWorld(InnLocation, Map.Trammel);
    }

    [Constructible]
    public Merydwen()
    {
        Name = "Merydwen";
        Title = "the freebooter";
        Female = true;
        Body = 0x191;
        Hue = 0x83EF;
        HairItemID = 0x203C;
        HairHue = 0x002B;
        CantWalk = true;
        Direction = Direction.South;
        AddItem(new Bandana(0x0021));
        AddItem(new FancyShirt(0x0491));
        AddItem(new LeatherChest { Hue = 0x07AE });
        AddItem(new LongPants(0x0455));
        AddItem(new ThighBoots(0x047A));
        AddItem(new Bow());
    }

    private void Offer(PlayerMobile player) => ScriptedDialogue.Show(player, this, _inn,
        MercenaryCare.HasActiveCompanion(player) ? (byte)3 : (byte)2);

    private void Accept(PlayerMobile player)
    {
        if (Recruited || !ScriptedDialogue.CanTalk(player, this))
            return;

        var companion = Hire(player, out byte response);
        if (companion == null)
        {
            ScriptedDialogue.Show(player, this, _inn, response);
            return;
        }

        player.NetState?.SendRemoveEntity(Serial);
        ScriptedDialogue.SendStoryState(player);
        ScriptedDialogue.Show(player, companion, _company);
    }

    internal static Merydwen Hire(PlayerMobile owner, out byte response)
    {
        response = 3;
        if (MerydwenQuest.Stage(owner) == MerydwenStage.Abandoned
            || MercenaryCare.HasActiveCompanion(owner) || MercenaryCare.HasContract<Merydwen>(owner))
            return null;

        response = 5;
        if (owner is not { Alive: true, Deleted: false, Map: { } map, Backpack: not null } || map == Map.Internal
            || !PersistentMinions.FindPosition(map, owner.Location, point => owner.InLOS(point), out var nearby))
            return null;
        response = 4;
        if (!SanctuaryBanking.CanPay(owner, HiringFee))
            return null;

        var companion = new Merydwen();
        companion.PrepareRangedCompanion();
        bool hired = false;
        try
        {
            response = 5;
            if (!companion.SetControlMaster(owner))
                return null;

            companion.MoveToWorld(nearby, map);
            companion.ControlTarget = owner;
            companion.ControlOrder = OrderType.Guard;
            response = 4;
            hired = MercenaryCare.Register(owner, companion, ClassStats.Level(owner),
                () => SanctuaryBanking.TryPay(owner, HiringFee));
            return hired ? companion : null;
        }
        finally
        {
            if (!hired)
                companion.Delete();
        }
    }

    protected void PrepareRangedCompanion()
    {
        Recruited = true;
        CantWalk = false;
        AI = AIType.AI_Melee;
        ControlSlots = 0;
        AddItem(new Backpack { Movable = false });
        if (this is not Nightwind)
            PrepareAmazonLoadout();
    }

    // Plain Merydwen trades her inherited bow for an Amazon crossbow and buckler; Nightwind keeps the bow.
    private void PrepareAmazonLoadout()
    {
        foreach (var ranged in Items.OfType<BaseRanged>().ToArray())
            ranged.Delete();
        // EquipItem places the one-handed crossbow on Layer.OneHanded and the buckler on Layer.TwoHanded.
        EquipItem(new Crossbow());
        EquipItem(new Buckler());
    }

    private bool OwnedBy(Mobile from) => from is PlayerMobile owner && Recruited && MercenaryCare.IsCompanion(owner, this);
    internal override bool CanTalkTo(PlayerMobile player) =>
        Recruited ? OwnedBy(player) && !IsDeadPet : BritainStory.MobileVisible(player, this);

    internal override void BeginConversation(PlayerMobile player)
    {
        if (!OwnedBy(player) || this is Nightwind || MerydwenQuest.Stage(player) == MerydwenStage.None)
        {
            base.BeginConversation(player);
            return;
        }
        if (MerydwenQuest.Stage(player) is MerydwenStage.Invitation or MerydwenStage.Complete)
        {
            MerydwenQuest.OpenCompanion(player, this);
            return;
        }
        OpenCompany(player);
    }

    internal void OpenCompany(PlayerMobile player)
    {
        // Mid-quest the reminder takes the work slot; a page may carry no more than four replies.
        ScriptedDialogue.Show(player, this, MerydwenQuest.Stage(player) is MerydwenStage.None or MerydwenStage.Invitation or MerydwenStage.Complete
            ? _company
            : _company.Select(node => node with
            {
                Replies = [new("Our business", 0, (owner, _) => MerydwenQuest.OpenCompanion(owner, this)), ..node.Replies[1..]]
            }).ToArray());
    }

    private bool CanHandleGear(Mobile from) => OwnedBy(from) && from.Alive && Alive && !IsDeadPet
        && from.Map == Map && from.InRange(this, PortraitProtocol.NpcInteractionRange)
        && Math.Abs(from.Z - Z) < 16 && from.CanSee(this);

    public override bool CanPaperdollBeOpenedBy(Mobile from) => CanHandleGear(from);
    public override bool AllowEquipFrom(Mobile from) => CanHandleGear(from);
    public override bool IsSnoop(Mobile from) => !CanHandleGear(from) && base.IsSnoop(from);
    public override bool CheckItemUse(Mobile from, Item item) => CanHandleGear(from);
    public override bool CheckNonlocalLift(Mobile from, Item item) => item != Backpack && CanHandleGear(from);
    public override bool CheckNonlocalDrop(Mobile from, Item item, Item target) => CanHandleGear(from);
    public override bool CanBeRenamedBy(Mobile from) => false;
    public override bool OnDragDrop(Mobile from, Item dropped) =>
        CanHandleGear(from) && (dropped is BasePotion ? Backpack?.TryDropItem(from, dropped, true) == true : base.OnDragDrop(from, dropped));
    public override int GetResistance(ResistanceType type) => CompanionBuild.Resistance(this, type, base.GetResistance(type));

    public override void GetContextMenuEntries(Mobile from, ref PooledRefList<ContextMenuEntry> list)
    {
        if (!Recruited || !IsDeadPet)
            base.GetContextMenuEntries(from, ref list);
    }

    public override bool EquipItem(Item item)
    {
        if (Recruited && !AllowedGear(item))
        {
            ControlMaster?.SendMessage($"{Name}: {CompanionBuild.ArcherGearRefusal(item, this is Nightwind ? "bows" : "bows or crossbows")}");
            return false;
        }
        if (!Recruited || item is not (BaseWeapon or BaseShield))
            return base.EquipItem(item);

        // Companions get no player DualEquip hook, so place the weapon pair here: a one-handed-basis crossbow
        // shares the weapon layers with a shield, exactly as DualEquip.Canonical does for players.
        var original = item.Layer;
        var shifted = NormalizeHands(item);
        if (base.EquipItem(item))
            return true;
        if (shifted != null)
            shifted.Layer = Layer.TwoHanded;
        item.Layer = original;
        return false;
    }

    // A shield takes Layer.TwoHanded; a one-handed-basis weapon takes Layer.OneHanded when it is free. A
    // one-handed weapon left on Layer.TwoHanded by an older save steps aside for the shield. Returns the moved item.
    private Item NormalizeHands(Item item)
    {
        if (item is BaseShield)
        {
            item.Layer = Layer.TwoHanded;
            if (FindItemOnLayer(Layer.OneHanded) == null && FindItemOnLayer(Layer.TwoHanded) is BaseWeapon held && OneHandedBasis(held))
            {
                held.Layer = Layer.OneHanded;
                return held;
            }
            return null;
        }
        if (OneHandedBasis(item) && FindItemOnLayer(Layer.OneHanded) == null)
            item.Layer = Layer.OneHanded;
        return null;
    }

    private static bool OneHandedBasis(Item item) => ClassGear.Base(item) is { TwoHanded: false };

    private bool AllowedGear(Item item) => this is Nightwind
        ? CompanionBuild.AllowedArcherGear(item, AttackFamily.Bow)
        : item switch
        {
            BaseWeapon weapon => CombatTiming.Weapon(weapon).Family is AttackFamily.Bow or AttackFamily.Crossbow,
            _ => CompanionBuild.AllowedArcherGear(item, AttackFamily.Bow)
                || ClassGear.Definition(item) is { Slot: GearSlot.Shield }
        };

    public override void OnAfterResurrect()
    {
        base.OnAfterResurrect();
        ResetFight();
        if (ControlMaster is PlayerMobile owner && OwnedBy(owner))
        {
            ControlTarget = owner;
            ControlOrder = OrderType.Guard;
            if (this is not Nightwind)
                SayBark(owner, _afterResurrection, Core.TickCount, immediate: true);
        }
    }
}
