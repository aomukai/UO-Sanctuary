// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;
using Server.Network;
using Server.Targeting;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class MountMerchant : ConversationNpc
{
    internal static readonly Point3D Britain = new(1516, 1547, 25);
    internal static readonly Point3D Yew = new(562, 1113, 0);
    [SerializableField(0, setter: "private")] private bool _trader;

    public new static void Configure() => EventSink.ServerStarted += Install;

    private static void Install()
    {
        foreach (bool trader in new[] { false, true })
        {
            var merchant = World.Mobiles.Values.OfType<MountMerchant>().FirstOrDefault(npc => npc.Trader == trader)
                ?? new MountMerchant(trader);
            if (trader && merchant.FindItemOnLayer(Layer.Shirt) is FancyShirt oldShirt)
            {
                oldShirt.Delete();
                merchant.AddItem(new Shirt(0x0432));
            }
            merchant.MoveToWorld(trader ? Yew : Britain, Map.Trammel);
        }
    }

    [Constructible]
    public MountMerchant(bool trader)
    {
        Trader = trader;
        Dress(this, trader);
    }

    internal static void Dress(ConversationNpc actor, bool trader)
    {
        actor.Name = trader ? "Brennan" : "Rowena";
        actor.Title = trader ? "the mount trader" : "the horse groom";
        actor.Female = !trader;
        actor.Body = actor.Female ? 0x191 : 0x190;
        actor.Hue = 0x83EA;
        actor.HairItemID = actor.Female ? 0x203C : 0x2048;
        actor.HairHue = 0x0462;
        actor.CantWalk = true;
        actor.Direction = Direction.South;
        actor.AddItem(trader ? new Shirt(0x0432) : new FancyShirt(0x0432));
        actor.AddItem(new HalfApron(trader ? 0x0482 : 0x0591));
        actor.AddItem(new LongPants(0x0455));
        actor.AddItem(new Boots(0x03E5));
    }

    internal override ushort Portrait => (ushort)(Trader ? NpcPortrait.YewMountTrader : NpcPortrait.BritainHorseMerchant);
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => Trader ? _exchange : _stable;

    private static readonly ScriptedDialogue.Reply _buy = new("Buy horse · 5,000 gold", 0, (owner, merchant) =>
        owner.SendGump(new MountConfirmation(owner, "Buy a horse for 5,000 gold?", "Buy Horse", () =>
        {
            if (MountTravel.Nearby(owner, merchant))
                MountTravel.BuyHorse(owner, merchant);
        })));
    private static readonly ScriptedDialogue.Node[] _stable =
    [
        new("Good day. A steady horse will make short work of the roads. I ask five thousand gold for one.", [_buy, new("What do you look for in a horse?", 1)]),
        new("See the damp patch under that saddle? My old bay walks sound till the girth goes on. He taught me to run a hand under every buckle before I put a stranger on a horse.", [new("Did you find the trouble?", 2)]),
        new("A grain of barley under the pad. I’d checked his feet twice. He stood there with his ears flat while I apologised to the wrong end.", [new("Back", 0)])
    ];
    private static readonly ScriptedDialogue.Node[] _exchange =
    [
        new("Good day. I sell horses here. I can find a buyer for a mount or a household pet. Thinking of listing one? I’ll tell thee what I look for.",
        [
            _buy,
            new("Animals for sale", 0, (owner, actor) => MountMarketGump.Display(owner, (MountMerchant)actor)),
            new("List an animal", 1),
            new("Collect proceeds", 0, (owner, actor) => MountMarketGump.Collect(owner, (MountMerchant)actor))
        ]),
        new("What animal hast thou brought me?",
        [
            new("My mount", 0, (owner, actor) => MountMarketGump.OfferListing(owner, (MountMerchant)actor)),
            new("Choose a household pet", 0, (owner, actor) => MountMarketGump.OfferPet(owner, (MountMerchant)actor)),
            new("Back", 0), new("How do you judge an animal?", 2)
        ]),
        new("Give her a moment before you name a price. Someone once brought in a mare who wouldn’t turn left. I had him step round to her right and call. She went straight to him. A horse can miss quite a lot out of one eye and still know her man.", [new("Back to the animals", 0)])
    ];
}

internal sealed class MountMarketGump(PlayerMobile owner, MountMerchant trader, int page,
    (BaseCreature Mount, MountRecord Record)[] offers) : DynamicGump(75, 50)
{
    private const int PageLength = 7;
    public override bool Singleton => true;

    internal static void Display(PlayerMobile owner, MountMerchant trader, int page = 0)
    {
        var listings = MountTravel.Profiles.Mounts
            .Where(pair => pair.Value.Price > 0)
            .OrderBy(pair => pair.Value.Price).ThenBy(pair => pair.Key.Value)
            .Select(pair => (Mount: World.FindMobile(pair.Key) as BaseCreature, Record: pair.Value))
            .Where(pair => pair.Mount is { Deleted: false, IsBonded: false, IsDeadPet: false }).ToArray();
        page = Math.Clamp(page, 0, Math.Max(0, (listings.Length - 1) / PageLength));
        owner.SendGump(new MountMarketGump(owner, trader, page, listings));
    }

    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        b.AddPage();
        b.AddBackground(0, 0, 535, 337, 5054);
        b.AddLabel(24, 20, 0x481, "Yew Animal Exchange");
        if (offers.Length == 0)
            b.AddLabel(24, 62, 0x481, "There are no animals for sale.");
        int count = Math.Min(PageLength, offers.Length - page * PageLength);
        for (int index = 0; index < count; index++)
        {
            var (mount, listing) = offers[page * PageLength + index];
            int y = 63 + index * 31;
            string verb = listing.Owner == owner.Serial ? "Withdraw" : "Buy";
            b.AddButton(25, y, 4005, 4007, 100 + index);
            b.AddLabel(60, y, 0x481, $"{verb} {mount.Name} · {listing.Price:N0} gold");
            b.AddLabel(374, y, 0x47E, KeptAnimals.Eligible(mount) ? mount.DefaultName : $"{mount.HitsMax} life");
        }
        if (page > 0)
        {
            b.AddButton(25, 293, 4005, 4007, 1);
            b.AddLabel(60, 293, 0x481, "Previous");
        }
        if ((page + 1) * PageLength < offers.Length)
        {
            b.AddButton(401, 293, 4005, 4007, 2);
            b.AddLabel(436, 293, 0x481, "Next");
        }
    }

    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (sender.Mobile != owner || !MountTravel.Nearby(owner, trader))
            return;
        if (info.ButtonID is 1 or 2)
            Display(owner, trader, page + (info.ButtonID == 1 ? -1 : 1));
        else if (info.ButtonID is >= 100 and < 100 + PageLength
            && page * PageLength + info.ButtonID - 100 is var index && index < offers.Length)
        {
            var (mount, quote) = offers[index];
            bool withdraw = quote.Owner == owner.Serial;
            owner.SendGump(new MountConfirmation(owner, withdraw ? $"Withdraw {mount.Name} from sale?"
                : $"Buy {mount.Name} for {quote.Price:N0} gold?", withdraw ? "Withdraw" : "Buy Animal",
                () => TakeListing(owner, trader, mount, quote)));
        }
    }

    internal static void TakeListing(PlayerMobile owner, MountMerchant trader, BaseCreature mount, MountRecord quote)
    {
        if (!MountTravel.Nearby(owner, trader) || mount is not { Deleted: false, IsBonded: false, IsDeadPet: false }
            || MountTravel.Find(mount) != quote)
            return;
        if (mount is BaseMount && MountTravel.Active(owner) != null)
        {
            owner.SendMessage("Stable or list your active mount first.");
            return;
        }
        if (!MountTravel.FindLanding(owner, out var spot))
            return;
        if (quote.Owner != owner.Serial)
        {
            long proceeds = MountTravel.Profiles.Proceeds.GetValueOrDefault(quote.Owner);
            if (proceeds > long.MaxValue - quote.Price || !SanctuaryBanking.TryPay(owner, quote.Price))
            {
                owner.SendMessage("You cannot pay for this animal.");
                return;
            }
            if (!mount.SetControlMaster(owner))
            {
                Banker.Deposit(owner, quote.Price);
                return;
            }
            mount.Owners.Clear();
            mount.Owners.Add(owner);
            MountTravel.Profiles.Proceeds[quote.Owner] = proceeds + quote.Price;
        }
        MountTravel.Retrieve(owner, mount, quote with { Owner = owner.Serial, Price = 0, BondAt = DateTime.MinValue }, spot);
    }

    internal static void OfferListing(PlayerMobile owner, MountMerchant trader)
    {
        var mount = MountTravel.Active(owner);
        if (mount == null || (mount.Rider != owner && !MountTravel.Nearby(owner, mount)))
            owner.SendMessage("Bring your mount to the trader.");
        else if (mount.IsBonded || mount.IsDeadPet)
            owner.SendMessage("Bonded mounts cannot be sold.");
        else
            owner.SendGump(new ListingPrice(owner, trader, mount));
    }

    internal static void OfferPet(PlayerMobile owner, MountMerchant trader)
    {
        owner.SendMessage("Choose the pet you wish to list for sale.");
        owner.Target = new PetForSale(trader);
    }

    private sealed class PetForSale(MountMerchant trader) : Target(3, false, TargetFlags.None)
    {
        protected override void OnTarget(Mobile from, object target)
        {
            if (from is not PlayerMobile owner || !MountTravel.Nearby(owner, trader))
                return;
            if (target is BaseCreature pet && KeptAnimals.Eligible(pet) && KeptAnimals.CanManage(owner, pet)
                && MountTravel.IsActive(MountTravel.Find(pet)))
                owner.SendGump(new ListingPrice(owner, trader, pet));
            else
                owner.SendMessage("Bring one of your following household pets to the trader.");
        }
    }

    internal static void Collect(PlayerMobile owner, MountMerchant trader)
    {
        var proceeds = MountTravel.Profiles.Proceeds;
        int gold = (int)Math.Min(int.MaxValue, proceeds.GetValueOrDefault(owner.Serial));
        if (!MountTravel.Nearby(owner, trader) || gold <= 0)
        {
            owner.SendMessage("You have no sale proceeds waiting.");
            return;
        }
        if (!Banker.Deposit(owner, gold))
        {
            owner.SendMessage("Your bank could not accept the payment.");
            return;
        }
        if (proceeds[owner.Serial] == gold)
            proceeds.Remove(owner.Serial);
        else
            proceeds[owner.Serial] -= gold;
        owner.SendMessage($"{gold:N0} gold from animal sales was deposited in your bank.");
    }

    private sealed class ListingPrice(PlayerMobile owner, MountMerchant trader, BaseCreature mount) : DynamicGump(100, 75)
    {
        public override bool Singleton => true;

        protected override void BuildLayout(ref DynamicGumpBuilder b)
        {
            b.AddPage();
            b.AddBackground(0, 0, 425, 155, 5054);
            b.AddLabel(22, 17, 0x481, $"List {mount.Name} for sale");
            b.AddLabel(22, 59, 0x481, "Price in gold");
            b.AddBackground(126, 54, 178, 29, 3000);
            b.AddTextEntry(132, 59, 166, 23, 0, 0, "5000");
            b.AddButton(22, 106, 4005, 4007, 1);
            b.AddLabel(57, 106, 0x481, "List Animal");
            b.AddButton(287, 106, 4017, 4019, 0);
            b.AddLabel(322, 106, 0x481, "Cancel");
        }

        public override void OnResponse(NetState sender, in RelayInfo info)
        {
            if (sender.Mobile != owner || info.ButtonID != 1 || !MountTravel.Nearby(owner, trader)
                || mount.IsBonded || mount.IsDeadPet || ((mount as BaseMount)?.Rider != owner && !MountTravel.Nearby(owner, mount))
                || MountTravel.Find(mount) is not { } record || record.Owner != owner.Serial || !MountTravel.IsActive(record))
                return;
            if (!int.TryParse(info.GetTextEntry(0), out int price) || price <= 0)
            {
                owner.SendMessage("Enter a sale price greater than zero.");
                return;
            }
            MountTravel.Store(mount, record with { Price = price, BondAt = DateTime.MinValue });
            owner.SendMessage($"Your animal is listed for {price:N0} gold.");
        }
    }
}
