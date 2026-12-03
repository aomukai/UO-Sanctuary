// SPDX-License-Identifier: GPL-3.0-or-later
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;
using Server.Network;
using Server.Targeting;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class SocketArtisan : BaseCreature, IScriptedSpeaker
{
    internal const int Price = 2500;
    [SerializableField(0)] private NpcPortrait _portrait;

    [Constructible]
    public SocketArtisan() : base(AIType.AI_Vendor, FightMode.None, 10, 1)
    {
        Title = "the socket maker";
        Blessed = CantWalk = true;
        AddItem(new Shirt(0x59A));
        AddItem(new LongPants(0x455));
        AddItem(new FullApron(0x973));
        AddItem(new Boots());
    }

    internal void AssignWorkshop(string town)
    {
        var (portrait, name, female, skin, hair) = town switch
        {
            "Britain" => (NpcPortrait.OdeliaFerris, "Odelia Ferris", true, 0x83EA, 0x47E),
            "Jhelom" => (NpcPortrait.TomasVell, "Tomas Vell", false, 0x83F0, 0x455),
            "Magincia" => (NpcPortrait.NellCopperby, "Nell Copperby", true, 0x83EF, 0x46F),
            "Minoc" => (NpcPortrait.BramRusk, "Bram Rusk", false, 0x83EF, 0x47E),
            "New Haven" => (NpcPortrait.MinaSen, "Mina Sen", true, 0x83F0, 0x455),
            "Papua" => (NpcPortrait.EdrinVale, "Edrin Vale", false, 0x83EA, 0x455),
            "Serpent's Hold" => (NpcPortrait.AnwenPike, "Anwen Pike", true, 0x83EF, 0x46F),
            "Trinsic" => (NpcPortrait.OswinReed, "Oswin Reed", false, 0x83EF, 0x46B),
            "Vesper" => (NpcPortrait.IdraWren, "Idra Wren", true, 0x83EA, 0x455),
            "Wind" => (NpcPortrait.PerritGrey, "Perrit Grey", false, 0x83EF, 0x455),
            _ => throw new System.ArgumentException($"Unknown socket workshop {town}.")
        };
        Portrait = portrait;
        Name = name;
        Female = female;
        Body = female ? 0x191 : 0x190;
        Hue = skin;
        HairItemID = female ? 0x203C : 0x203B;
        HairHue = FacialHairHue = hair;
        FacialHairItemID = portrait == NpcPortrait.BramRusk ? 0x203E :
            portrait == NpcPortrait.TomasVell || portrait == NpcPortrait.OswinReed ? 0x2041 : 0;
    }

    ushort IScriptedSpeaker.Portrait => (ushort)Portrait;
    bool IScriptedSpeaker.CanTalkTo(PlayerMobile player) => ClassProfessions.Affected(player);

    public override void OnDoubleClick(Mobile from)
    {
        if (from is PlayerMobile player) ScriptedDialogue.Open(player, this);
    }

    void IScriptedSpeaker.BeginConversation(PlayerMobile player) => ScriptedDialogue.Show(player, this,
    [
        new($"I can cut the first socket for {Price:N0} gold. Any tier, from Normal to Elite. For a second socket, learn the trade or find an adventurer who has.",
            [new("Choose equipment", 0, (owner, _) =>
            {
                owner.SendMessage("Select an identified weapon, shield, helmet, body armour or quiver in your backpack.");
                owner.Target = new SelectGear(this, owner.NetState);
            })])
    ]);

    private sealed class SelectGear(SocketArtisan artisan, NetState connection) : Target(2, false, TargetFlags.None)
    {
        protected override void OnTarget(Mobile from, object selected)
        {
            if (from is not PlayerMobile owner || owner.NetState != connection || !ScriptedDialogue.CanTalk(owner, artisan)) return;
            if (selected is not Item item || artisan.Quote(owner, item) is not { } quote)
            {
                owner.SendMessage(selected is Item held && held.IsChildOf(owner.Backpack) && ClassGear.State(held) is { SocketCount: > 0 }
                    ? "That piece already has a socket. A trained player tinkerer can attempt another if the slot allows it."
                    : "Bring identified, unsocketed gear from a drop or a craft in your backpack.");
                return;
            }
            string name = item.Name ?? ClassGear.Base(item)?.Name ?? "this item";
            string warning = quote.State.Roll.Rarity == GearRarity.Normal ? " Once I cut it, this white item can no longer be imbued." : "";
            ScriptedDialogue.Show(owner, artisan,
            [
                new($"Cut one socket in {name} for {Price:N0} gold?{warning}",
                    [new($"Pay {Price:N0} gold", 0, (buyer, _) => quote.Purchase(buyer)), new("Cancel", 0, (_, _) => { })])
            ]);
        }
    }

    private bool Available(PlayerMobile player) => EquipmentRepairs.Ready(player) && Alive && !Deleted
        && Map != Map.Internal && player.Map == Map && player.InRange(this, PortraitProtocol.NpcInteractionRange)
        && player.CanSee(this) && player.InLOS(this);

    internal Order Quote(PlayerMobile player, Item item)
    {
        if (!Available(player) || !TinkeringSockets.Eligible(player, item)) return null;
        var state = ClassGear.Profiles.Preview(item);
        return state.SocketCount == 0 ? new Order(this, player, item, state) : null;
    }

    internal sealed class Order(SocketArtisan artisan, PlayerMobile owner, Item item, GearState state)
    {
        internal GearState State => state;
        private readonly EquipmentSalvage.Snapshot _snapshot = new(item);
        private readonly NetState _connection = owner.NetState;
        private bool _answered;

        internal bool Purchase(PlayerMobile buyer)
        {
            if (_answered || buyer != owner || buyer.NetState != _connection) return false;
            _answered = true;
            if (!artisan.Available(buyer) || !TinkeringSockets.Eligible(buyer, item) || !_snapshot.Valid)
            {
                buyer.SendMessage("The item or workshop is no longer available.");
                return false;
            }
            if (!SanctuaryBanking.TryPay(buyer, Price))
            {
                buyer.SendMessage($"You need {Price:N0} gold for the first socket.");
                return false;
            }
            ClassGear.Profiles.Store(item, state with { TinkerSockets = 1 });
            buyer.SendMessage("The socket maker adds one empty socket to your equipment.");
            return true;
        }
    }
}
