// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server;
using Server.Gumps;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public sealed class GamblingGump : DynamicGump
{
    private static readonly Dictionary<Serial, long> _sessions = new();
    private static long _sequence;
    private readonly PlayerMobile _player;
    private readonly TavernGambler _npc;
    private readonly NetState _connection;
    private readonly GambleOffer[] _stock;
    private readonly int _level, _page;
    private readonly long _session;
    private readonly Random _random = Random.Shared;
    private bool _used;
    public override bool Singleton => true;
    public static void Forget(Serial owner) => _sessions.Remove(owner);
    internal static long Start(Serial owner) => _sessions[owner] = ++_sequence;
    internal static bool Take(Serial owner, long session) =>
        _sessions.TryGetValue(owner, out var active) && active == session && _sessions.Remove(owner);
    public static void Configure()
    {
        EventSink.Disconnected += from => _sessions.Remove(from.Serial);
    }
    private GamblingGump(PlayerMobile player, TavernGambler npc, GambleOffer[] stock, int level, int page = 0) : base(30, 30)
    {
        _player = player; _npc = npc; _stock = stock; _level = level; _page = page; _connection = player.NetState;
        _session = Start(player.Serial);
    }
    public static void DisplayTo(PlayerMobile player, TavernGambler npc)
    {
        if (player.NetState == null || !Gambling.CanUse(player, npc))
        { player.SendMessage("Approach the gambler while alive and permitted to trade."); return; }
        player.CloseGump<RegionalGamblingGump>();
        int level = Gambling.Level(player);
        player.SendGump(new GamblingGump(player, npc, Gambling.Stock(level, Random.Shared), level));
    }
    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        b.AddPage();
        b.AddBackground(0, 0, 555, 450, 5054);
        b.AddLabel(22, 16, 0x481, "Tavern gambling");
        b.AddLabel(418, 16, 0x481, $"Page {_page + 1} of 2");
        b.AddButton(510, 14, 4017, 4019, 0);
        b.AddLabel(22, 54, 0x481, "Tier and properties are revealed after purchase.");
        b.AddLabel(73, 82, 0x35, "Item");
        b.AddLabel(334, 82, 0x35, "Stake");
        b.AddImageTiled(22, 101, 511, 1, 2624);
        for (int i = _page * 7, row = 0; i < _stock.Length && row < 7; i++, row++)
        {
            int y = 106 + row * 40;
            b.AddImageTiled(22, y + 34, 511, 1, 2624);
            var offer = _stock[i];
            if (offer == null) { continue; }
            b.AddImageTiled(22, y + 1, 40, 32, 2624);
            b.AddItem(24, y + 1, offer.Variant.Graphic);
            b.AddLabelCropped(73, y + 7, 240, 20, 0x481, offer.Variant.Name);
            b.AddLabel(334, y + 7, 0x481, $"{offer.Price:N0} gold");
            b.AddButton(448, y + 5, 4005, 4007, 100 + i);
            b.AddLabel(483, y + 5, 0x34, "Gamble");
        }
        b.AddLabel(22, 389, 0x481, "Backpack first. Bank fallback on purchases of 2,000+ gold.");
        b.AddButton(22, 410, 4005, 4007, 1); b.AddLabel(57, 410, 0x481, "Refresh stock");
        if (_page > 0) { b.AddButton(170, 410, 4005, 4007, 2); b.AddLabel(205, 410, 0x481, "Previous"); }
        if (_page < 1) { b.AddButton(305, 410, 4005, 4007, 3); b.AddLabel(340, 410, 0x481, "Next"); }
    }
    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (_used || !ReferenceEquals(sender, _connection) || sender.Mobile != _player || _player.NetState != _connection
            || !Take(_player.Serial, _session)) { return; }
        _used = true;
        if (info.ButtonID == 0) { return; }
        if (!Gambling.CanUse(_player, _npc) || Gambling.Level(_player) != _level)
        { _player.SendMessage("Your gambling quote has changed. Reopen the shop. Nothing was charged."); return; }
        if (info.ButtonID == 1) { DisplayTo(_player, _npc); return; }
        if (info.ButtonID is 2 or 3)
        {
            int page = _page + (info.ButtonID == 2 ? -1 : 1);
            if (page is >= 0 and <= 1) { _player.SendGump(new GamblingGump(_player, _npc, _stock, _level, page)); }
            return;
        }
        int index = info.ButtonID - 100;
        if (index < 0 || index >= _stock.Length || index / 7 != _page || _stock[index] == null) { return; }
        var result = Gambling.Buy(_player, _npc, _stock[index], _level, _random);
        _player.SendMessage(result switch
        {
            GambleResult.Purchased => "Purchase complete. The revealed item is in your backpack.",
            GambleResult.Refunded => "That named item is awaiting its remaining effects. Your stake is refunded; no replacement was rolled.",
            GambleResult.NoFunds => "You cannot afford that gamble. Nothing was charged.",
            GambleResult.NoCapacity => "Your backpack cannot hold that purchase. Nothing was charged.",
            _ => "That quote is no longer valid. Nothing was charged."
        });
        if (result is GambleResult.Purchased or GambleResult.Refunded) { _stock[index] = null; }
        if (Gambling.CanUse(_player, _npc)) { _player.SendGump(new GamblingGump(_player, _npc, _stock, _level, _page)); }
    }
}
