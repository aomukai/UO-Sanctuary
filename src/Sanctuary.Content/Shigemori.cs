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
        new($"The ronin, ninja, and fan dancers have made the roads unsafe. Bring me their fingers and I will pay {RegionalGambling.Tokuno.GoldPerTrophy:N0} gold apiece. Bring me {RegionalGambling.UnlockCount} and I will let you wager for equipment from my own stock.", _exchange)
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

    internal const int TrustCount = 100;
    private const string Introduction = "You've earned my trust. My friend Fujimoto served the old daimyo. Since his master's murder he has lived alone on Isamu-Jima. I'd like to introduce you.";
    private static readonly ScriptedDialogue.Reply[] _trusted =
    [
        .. _exchange, new("A letter for Fujimoto", 0, (player, speaker) => ((Shigemori)speaker).GiveLetter(player))
    ];

    private static bool CanIntroduce(PlayerMobile player) => RegionalGambling.Tokuno.TurnIns(player) >= TrustCount
        && !MercenaryCare.HasContract<Fujimoto>(player);

    internal override void BeginConversation(PlayerMobile player)
    {
        if (KnowsOfImpostor(player))
            ScriptedDialogue.Show(player, this, [new("Shigemori turns the cup in his hands. “I hear you’ve been to the Citadel, old friend. Sit down.”",
                [new("Ask about the night of the murders", 0, (p,s) => ((Shigemori)s).DiscussMurders(p)), .. _exchange])]);
        else if (CanIntroduce(player))
            ScriptedDialogue.Show(player, this, [new(Introduction, _trusted)]);
        else
            base.BeginConversation(player);
    }

    private bool KnowsOfImpostor(PlayerMobile p) => Fujimoto.Knows(p, StoryJournal.CompanionEntry.FalseDaimyo)
        && ZentoSuccession.Present(p) is { } ally && InRange(ally, 8) && InLOS(ally);

    private void DiscussMurders(PlayerMobile p)
    {
        if (!KnowsOfImpostor(p) || !ScriptedDialogue.CanTalk(p, this)) return;
        ScriptedDialogue.Show(p, this,
        [
            new("“We buried your lord that morning. You remember the bell. Do you remember hearing it again before the smoke had cleared? And again? The master of the bushido dojo died the same night. The ronin moved into his school before his pupils had collected his ashes.”", [new("Let Fujimoto speak.", 1)]),
            new("“I heard it ringing. I thought they were still tolling for my lord. All these years I never asked who else had died.”", [new("Who would know what happened?", 2, (reader, speaker) => ((Shigemori)speaker).TellOfRunner(reader))], new("Fujimoto", ZentoSuccession.Present(p).CurrentPortrait))
        ], canReply: (reader, _) => KnowsOfImpostor(reader) && ScriptedDialogue.CanTalk(reader, this));
    }

    private void TellOfRunner(PlayerMobile p)
    {
        if (!KnowsOfImpostor(p) || !ScriptedDialogue.CanTalk(p, this)) return;
        ScriptedDialogue.Show(p, this, [new("“Ask the people who had to carry the orders. A Folded Fan runner came through here before dawn with mud to her knees. If anybody knows which deaths belong together, look among the ninja at the Fan Dancer Dojo.”", [])]);
        CompanionJournal.Record(p, StoryJournal.CompanionEntry.ShigemoriWitness);
    }

    private void GiveLetter(PlayerMobile player)
    {
        if (!ScriptedDialogue.CanTalk(player, this) || !CanIntroduce(player) || player.Backpack == null)
            return;
        if (ShigemoriLetter.CarriedBy(player) == null)
        {
            var letter = new ShigemoriLetter(player);
            if (!player.Backpack.TryDropItem(player, letter, true))
            {
                letter.Delete();
                player.SendMessage("Make room in your backpack for Shigemori's letter.");
                return;
            }
        }
        CompanionJournal.Record(player, StoryJournal.CompanionEntry.Letter);
        ScriptedDialogue.Show(player, this,
            [new("Look for his little house south of the Fan Dancer Dojo on Isamu-Jima. Give him my letter. He'll know the seal.", _exchange)]);
    }

    private void Pay(PlayerMobile player)
    {
        if (!ScriptedDialogue.CanTalk(player, this) || player.Backpack == null)
            return;

        if (RegionalGambling.Tokuno.Redeem(player) is not { } redemption)
        {
            ScriptedDialogue.Show(player, this, [new("I buy fingers from ronin, ninja, and fan dancers. Come back when you have some.", _exchange)]);
            return;
        }

        string tally = redemption.Total == 1 ? "one finger" : $"{redemption.Total:N0} fingers";
        string invitation = redemption.NewlyUnlocked
            ? " You have earned a wager at my table. I will take gold or fingers."
            : "";
        if (CanIntroduce(player)) invitation += " " + Introduction;
        ScriptedDialogue.Show(player, this,
            [new($"Here is your {redemption.Gold:N0} gold. You have brought me {tally} in all.{invitation}", CanIntroduce(player) ? _trusted : _exchange)]);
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
