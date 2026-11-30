// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class Shigemori : ConversationNpc
{
    private static readonly ScriptedDialogue.Reply[] _exchange =
    [
        new("Exchange for Gold", 0, (player, speaker) => ((Shigemori)speaker).Pay(player),
            TextId: "tokuno.bounty.exchange_gold"),
        RegionalGambling.ExchangeItems
    ];
    private static readonly ScriptedDialogue.Node[] _script =
    [
        new($"The ronin and ninja have made the roads unsafe. Bring me their fingers and I will pay {RegionalGambling.Tokuno.GoldPerTrophy:N0} gold apiece. Bring me {RegionalGambling.UnlockCount} and I will let you wager for equipment from my own stock.", _exchange)
    ];

    [Constructible]
    public Shigemori()
    {
        Name = "Shigemori";
        Title = "the samurai";
        Body = 0x190;
        Hue = 0x83EF;
        HairItemID = 0x204A;
        FacialHairItemID = 0x2041;
        HairHue = FacialHairHue = 0x455;
        CantWalk = true;
        AddItem(new Hakama { Hue = 0x497 });
        AddItem(new HakamaShita { Hue = 0x66D });
        AddItem(new PlateDo { Hue = 0x497 });
        AddItem(new PlateHiroSode { Hue = 0x497 });
        AddItem(new SamuraiTabi(0x455));
        AddItem(new Wakizashi());
    }

    internal override ushort Portrait => (ushort)NpcPortrait.Shigemori;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => _script;

    private void Pay(PlayerMobile player)
    {
        if (!ScriptedDialogue.CanTalk(player, this) || player.Backpack is not { } pack)
            return;

        int count = pack.GetAmount(typeof(TokunoFinger));
        if (count <= 0 || !pack.ConsumeTotal(typeof(TokunoFinger), count))
        {
            ScriptedDialogue.Show(player, this, [new("I buy fingers from the ronin and ninja. Come back when you have some.", _exchange)]);
            return;
        }

        var shop = RegionalGambling.Tokuno;
        long reward = (long)count * shop.GoldPerTrophy;
        for (long remaining = reward; remaining > 0; remaining -= 60000)
            pack.DropItem(new Gold((int)Math.Min(remaining, 60000)));

        bool wasUnlocked = shop.Unlocked(player);
        long total = Gambling.Profiles.RecordTokunoTurnIn(player, count);
        string tally = total == 1 ? "one finger" : $"{total:N0} fingers";
        string invitation = !wasUnlocked && shop.Unlocked(player)
            ? " You have earned a wager at my table. I will take gold or fingers."
            : "";
        ScriptedDialogue.Show(player, this,
            [new($"Here is your {reward:N0} gold. You have brought me {tally} in all.{invitation}", _exchange)]);
    }
}

[SerializationGenerator(0)]
public partial class TokunoFinger : Item
{
    [Constructible]
    public TokunoFinger() : base(0x1CE3)
    {
        Stackable = true;
        Amount = 1;
        Weight = 0.1;
    }

    public override string DefaultName => "severed finger";
}
