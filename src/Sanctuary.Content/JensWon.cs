// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class JensWon : ConversationNpc
{
    internal static readonly Point3D Shop = new(3555, 2456, 15);
    internal const int Price = 100;
    private static readonly TimeSpan _restock = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan _premiumWindow = TimeSpan.FromMinutes(2);

    [SerializableField(0, setter: "private")]
    private DateTime _restockAt;

    [Constructible]
    public JensWon()
    {
        Name = "Jens Won";
        Title = "the shovel merchant";
        Body = 0x190;
        Hue = 0x83EA;
        HairItemID = 0x203B;
        HairHue = 0x0481;
        Direction = Direction.East;
        CantWalk = true;
        AddItem(new Doublet(0x0455));
        AddItem(new LongPants(0x0455));
        AddItem(new Boots(0x03E5));
    }

    public new static void Configure() => EventSink.ServerStarted += () =>
    {
        var merchant = World.Mobiles.Values.OfType<JensWon>().FirstOrDefault() ?? new JensWon();
        if (merchant.Map != Map.Trammel || merchant.Location != Shop)
            merchant.MoveToWorld(Shop, Map.Trammel);
    };

    internal override ushort Portrait => (ushort)NpcPortrait.JensWon;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script
    {
        get
        {
            DateTime now = Core.Now;
            if (now < _restockAt)
                return [new(Shortage(now), [])];

            int price = PriceAt(now);
            string line = price == Price
                ? "One hundred gold for a shovel. There are treasures in the crypts below Haven. Take it to the graveyard and see for thyself."
                : $"Friend, I can do three hundred if you must. My usual price will be back in {Countdown(_restockAt + _premiumWindow - now)}.";
            return [new(line, [new($"Buy shovel · {price} gold", 0, (player, speaker) => ((JensWon)speaker).Buy(player, price))])];
        }
    }

    private int PriceAt(DateTime now) => now < _restockAt + _premiumWindow ? Price * 3 : Price;

    private string Shortage(DateTime now) =>
        $"Supply chain shortages. I'll have another shovel in {Countdown(_restockAt - now)}.";

    private static string Countdown(TimeSpan remaining) =>
        TimeSpan.FromSeconds(Math.Ceiling(remaining.TotalSeconds)).ToString(@"m\:ss");

    private void Buy(PlayerMobile player, int quotedPrice)
    {
        if (!player.Alive || player.Map != Map || !player.InRange(this, PortraitProtocol.NpcInteractionRange)
            || !player.CanSee(this) || !player.InLOS(this) || player.Backpack is not { } pack)
            return;

        DateTime now = Core.Now;
        if (now < _restockAt)
        {
            player.SendMessage(Shortage(now));
            return;
        }

        int price = PriceAt(now);
        if (price > quotedPrice)
        {
            player.SendMessage($"The shovel now costs {price} gold. Speak to me again if thou still wantest it.");
            return;
        }

        var shovel = new HavenCryptShovel();
        if (!pack.CheckHold(player, shovel, true) || !SanctuaryBanking.TryPay(player, price))
        {
            shovel.Delete();
            player.SendMessage($"Thou needest room in thy pack and {price} gold for the shovel.");
            return;
        }

        pack.DropItem(shovel);
        RestockAt = now + _restock;
        player.SendMessage("Use the shovel in the graveyard east of here. It will take thee to a crypt.");
    }
}
