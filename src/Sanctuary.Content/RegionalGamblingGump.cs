// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server.Gumps;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

internal sealed class RegionalGamblingGump : DynamicGump
{
    private const int Refresh = 1, FirstCategory = 10, FirstTrophy = 100, FirstGold = 200;

    private readonly PlayerMobile _player;
    private readonly ConversationNpc _npc;
    private readonly RegionalGambleShop _shop;
    private readonly NetState _connection;
    private readonly BountyGearCategory _category;
    private readonly int _level;
    private readonly GambleOffer[] _stock;
    private readonly long _session;
    private readonly string _comment;

    public override bool Singleton => true;

    private RegionalGamblingGump(PlayerMobile player, ConversationNpc npc, RegionalGambleShop shop,
        BountyGearCategory category, int level, GambleOffer[] stock, string comment = null) : base(30, 30)
    {
        _player = player;
        _npc = npc;
        _shop = shop;
        _connection = player.NetState;
        _category = category;
        _level = level;
        _stock = stock;
        _comment = comment;
        _session = GamblingGump.Start(player.Serial);
    }

    internal static void DisplayTo(PlayerMobile player, ConversationNpc npc, RegionalGambleShop shop,
        BountyGearCategory category = BountyGearCategory.Armour)
    {
        if (player.NetState == null || !RegionalGambling.CanUse(player, npc, shop))
            return;

        player.CloseGump<GamblingGump>();
        int level = Gambling.Level(player);
        var stock = Gambling.RegionalStock(shop, category, level, Random.Shared);
        player.SendGump(new RegionalGamblingGump(player, npc, shop, category, level, stock));
    }

    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        b.AddPage();
        b.AddBackground(0, 0, 555, 450, 5054);
        b.AddLabel(22, 16, 0x481, _shop.Title);
        b.AddLabel(366, 16, 0x481, $"Item levels {_shop.MinimumLevel}–{_shop.MaximumLevel}");
        b.AddButton(510, 14, 4017, 4019, 0);

        foreach (var category in Enum.GetValues<BountyGearCategory>())
        {
            int x = 22 + (int)category * 120;
            bool selected = category == _category;
            b.AddButton(x, 51, 4005, 4007, FirstCategory + (int)category,
                selected ? GumpButtonType.Page : GumpButtonType.Reply);
            b.AddLabel(x + 35, 51, selected ? 0x34 : 0x481, category.ToString());
        }

        if (_comment == null)
            b.AddLabel(22, 85, 0x481, "Tier and properties are revealed after purchase.");
        else
            b.AddHtml(22, 74, 511, 36, $"<BASEFONT COLOR=#FFFFFF>{_comment}</BASEFONT>",
                background: false, scrollbar: false);
        b.AddImageTiled(22, _comment == null ? 105 : 110, 511, 1, 2624);
        for (int i = 0; i < _stock.Length; i++)
        {
            int y = 110 + i * 40;
            b.AddImageTiled(22, y + 34, 511, 1, 2624);
            if (_stock[i] is not { } offer)
                continue;
            b.AddImageTiled(22, y + 1, 40, 32, 2624);
            b.AddItem(24, y + 1, offer.Variant.Graphic);
            b.AddLabelCropped(73, y + 7, 205, 20, 0x481, offer.Variant.Name);
            b.AddButton(294, y + 5, 4005, 4007, FirstTrophy + i);
            b.AddLabel(329, y + 5, 0x35, $"{offer.Price} {_shop.Trophies}");
            b.AddButton(413, y + 5, 4005, 4007, FirstGold + i);
            b.AddLabel(448, y + 5, 0x35, $"{_shop.GoldPrice(offer.Price):N0} gold");
        }
        if (_stock.Length == 0)
            b.AddLabel(22, 120, 0x481, "No items are available in this category at your level.");
        b.AddButton(22, 410, 4005, 4007, Refresh);
        b.AddLabel(57, 410, 0x481, "Refresh stock");
    }

    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (!ReferenceEquals(sender, _connection) || sender.Mobile != _player || _player.NetState != _connection
            || !GamblingGump.Take(_player.Serial, _session) || info.ButtonID == 0)
            return;
        if (!RegionalGambling.CanUse(_player, _npc, _shop) || Gambling.Level(_player) != _level)
        {
            _player.SendMessage("Your gambling quote has changed. Reopen the exchange.");
            return;
        }

        int button = info.ButtonID;
        if (button == Refresh)
        {
            DisplayTo(_player, _npc, _shop, _category);
            return;
        }
        if (button >= FirstCategory && Enum.IsDefined((BountyGearCategory)(button - FirstCategory)))
        {
            DisplayTo(_player, _npc, _shop, (BountyGearCategory)(button - FirstCategory));
            return;
        }

        bool gold = button >= FirstGold;
        int index = button - (gold ? FirstGold : FirstTrophy);
        if (index < 0 || index >= _stock.Length || _stock[index] is not { } offer)
            return;

        var result = Gambling.BuyRegional(_player, _npc, _shop, _category, offer, _level,
            gold ? BountyPayment.Gold : BountyPayment.Trophies, Random.Shared, out var comment);
        _player.SendMessage(result switch
        {
            GambleResult.Purchased => "The revealed item is in your backpack.",
            GambleResult.Refunded => "That roll has no eligible item. Nothing was charged.",
            GambleResult.NoFunds => "You cannot afford that gamble.",
            GambleResult.NoCapacity => "Your backpack cannot hold that purchase.",
            _ => "That quote is no longer valid."
        });
        if (result is GambleResult.Purchased or GambleResult.Refunded)
            _stock[index] = null;
        _player.SendGump(new RegionalGamblingGump(_player, _npc, _shop, _category, _level, _stock, comment));
    }
}
