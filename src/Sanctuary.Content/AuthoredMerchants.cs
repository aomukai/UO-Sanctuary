// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public abstract class AuthoredMerchant : BaseVendor, IScriptedSpeaker
{
    private readonly List<SBInfo> _stock = new();

    protected AuthoredMerchant(string name, string title) : base(title)
    {
        Name = name;
        HairItemID = 0x203B;
        HairHue = 0x455;
        CantWalk = true;
    }

    protected AuthoredMerchant(Serial serial) : base(serial) { }

    protected override List<SBInfo> SBInfos => _stock;
    public override void InitSBInfo() { }
    public override void InitOutfit() { }
    public override bool GetGender() => false;
    public override bool CanTeach => false;
    public override bool IsActiveBuyer => false;
    public override void CheckMorph() { }

    protected abstract NpcPortrait Portrait { get; }
    private protected virtual MerchantVisits Visit => MerchantVisits.None;
    internal abstract IReadOnlyList<ScriptedDialogue.Node> Dialogue { get; }
    ushort IScriptedSpeaker.Portrait => (ushort)Portrait;
    void IScriptedSpeaker.BeginConversation(PlayerMobile player)
    {
        var profiles = ClassCreation.Profiles;
        byte greeting = profiles.HasVisitedMerchant(player.Serial, Visit) ? (byte)1 : (byte)0;
        ScriptedDialogue.Show(player, this, Dialogue, greeting);
        if (Visit != MerchantVisits.None)
            profiles.RecordMerchantVisit(player.Serial, Visit);
    }

    public override void OnDoubleClick(Mobile from)
    {
        if (from is PlayerMobile player)
            ScriptedDialogue.Open(player, this);
    }

    private protected static ScriptedDialogue.Reply BuyStock(string label, string textId) =>
        new(label, 0, (player, speaker) => ((BaseVendor)speaker).VendorBuy(player), TextId: textId);
}

[SerializationGenerator(0)]
public partial class DanAsmodeus : AuthoredMerchant
{
    private const int Black = 0x455;
    private const string Greeting = "Responsible potions. A little life, a little mana. I suppose that is all we can responsibly promise.";
    private static readonly ScriptedDialogue.Reply _buy = BuyStock("Buy potions", "dan_asmodeus.buy_potions");
    private static readonly ScriptedDialogue.Reply _stronger = new("Stronger potions", 2, TextId: "dan_asmodeus.stronger_potions");
    private static readonly ScriptedDialogue.Reply _responsible = new("What makes your potions responsible?", 3, TextId: "dan_asmodeus.responsible");
    private static readonly ScriptedDialogue.Node[] _dialogue =
    [
        new(Greeting, [_buy, _stronger, _responsible],
            LineId: "dan_asmodeus.greeting", SpeakerId: "dan_asmodeus"),
        new(Greeting, [_buy, _stronger, _responsible,
            new("How much healing is in that bottle?", 8, TextId: "dan_asmodeus.bottle_strength")],
            LineId: "dan_asmodeus.greeting", SpeakerId: "dan_asmodeus"),
        new("I cannot in good conscience sell you that potion. Its stronger formulation, however, is available to approved customers.",
            [_buy], LineId: "dan_asmodeus.approved_customers", SpeakerId: "dan_asmodeus"),
        new("Every formulation undergoes rigorous testing. I must be certain it cannot be misused.",
            [new("I need a healing potion.", 4, TextId: "dan_asmodeus.need_healing")],
            LineId: "dan_asmodeus.rigorous_testing", SpeakerId: "dan_asmodeus"),
        new("And what do you intend to do once healed?",
            [new("Continue fighting.", 5, TextId: "dan_asmodeus.continue_fighting")],
            LineId: "dan_asmodeus.intent", SpeakerId: "dan_asmodeus"),
        new("You see the difficulty.",
            [new("You sell explosion potions.", 6, TextId: "dan_asmodeus.explosion_potions")],
            LineId: "dan_asmodeus.difficulty", SpeakerId: "dan_asmodeus"),
        new("To the city watch. They’re an approved partner.",
            [new("What if a watchman threw one at a beggar?", 7, TextId: "dan_asmodeus.watchman_question")],
            LineId: "dan_asmodeus.city_watch", SpeakerId: "dan_asmodeus"),
        new("An individual incident, hypothetically. You must consider the broader benefits of our partnership.",
            [_buy], LineId: "dan_asmodeus.hypothetical_incident", SpeakerId: "dan_asmodeus"),
        new("Our latest formulation encourages responsible risk-taking.",
            [new("You watered it down.", 9, TextId: "dan_asmodeus.watered_down")],
            LineId: "dan_asmodeus.latest_formulation", SpeakerId: "dan_asmodeus"),
        new("We reduced its capacity to enable dangerous behaviour.",
            [new("Without telling me?", 10, TextId: "dan_asmodeus.without_telling_me")],
            LineId: "dan_asmodeus.dangerous_behaviour", SpeakerId: "dan_asmodeus"),
        new("Had we announced the change, reckless customers might have stockpiled the effective—",
            [new("Continue", 11, TextId: "dan_asmodeus.pause")],
            LineId: "dan_asmodeus.stockpiled", SpeakerId: "dan_asmodeus"),
        new("He adjusts his spectacles.\n\n“The previous formulation.”",
            [_buy], LineId: "dan_asmodeus.previous_formulation", SpeakerId: "dan_asmodeus")
    ];

    [Constructible]
    public DanAsmodeus() : base("Dan Asmodeus", "the alchemist")
    {
        Hue = 0x83EA;
        AddItem(new Robe(Black));
        AddItem(new LongPants(Black));
        AddItem(new Boots(Black));
    }

    protected override NpcPortrait Portrait => NpcPortrait.DanAsmodeus;
    private protected override MerchantVisits Visit => MerchantVisits.DanAsmodeus;
    internal override IReadOnlyList<ScriptedDialogue.Node> Dialogue => _dialogue;
}

[SerializationGenerator(0)]
public partial class SamuelNewman : AuthoredMerchant
{
    private static readonly ScriptedDialogue.Reply _buy = BuyStock("Buy weapons", "samuel_newman.buy_weapons");
    private static readonly ScriptedDialogue.Node[] _dialogue =
    [
        new("We believe everyone should have access to a sword. That’s why we’re buying all the iron.",
            [_buy, new("Your plans", 1, TextId: "samuel_newman.plans"),
                new("You bought all the iron. How is anyone else supposed to forge a sword?", 2, TextId: "samuel_newman.all_the_iron")],
            LineId: "samuel_newman.greeting", SpeakerId: "samuel_newman"),
        new("My weapons will probably end everyone, but in the meantime, a few crafters will get really rich.",
            [_buy], LineId: "samuel_newman.future", SpeakerId: "samuel_newman"),
        new("The shortage was coming regardless. We simply had the foresight to secure our supply.",
            [new("From whom?", 3, TextId: "samuel_newman.from_whom")],
            LineId: "samuel_newman.foresight", SpeakerId: "samuel_newman"),
        new("Everyone.",
            [new("And now you’re charging twice as much.", 4, TextId: "samuel_newman.twice_as_much")],
            LineId: "samuel_newman.everyone", SpeakerId: "samuel_newman"),
        new("To fund the expansion. Eventually, swords will be so plentiful you won’t need to think about the price.",
            [new("What about this sword?", 5, TextId: "samuel_newman.this_sword")],
            LineId: "samuel_newman.expansion", SpeakerId: "samuel_newman"),
        new("That one? Price tag is under the hilt. I like people to feel the balance before they put it down again.",
            [_buy], LineId: "samuel_newman.price_tag", SpeakerId: "samuel_newman")
    ];

    [Constructible]
    public SamuelNewman() : base("Samuel Newman", "the weaponsmith")
    {
        Hue = 0x83E9;
        AddItem(new Shirt(0x66D));
        AddItem(new FullApron(0x3E9));
        AddItem(new LongPants(0x455));
        AddItem(new Boots(0x3E9));
    }

    protected override NpcPortrait Portrait => NpcPortrait.SamuelNewman;
    internal override IReadOnlyList<ScriptedDialogue.Node> Dialogue => _dialogue;
}

[SerializationGenerator(0)]
public partial class LongWinfeng : AuthoredMerchant
{
    internal const int FeeMultiplier = 5;
    private const string Greeting = "Sixfold profits are an insult to honest craftsmanship. My fee is merely fivefold.";
    private static readonly ScriptedDialogue.Reply _service =
        new("Repair or recharge", 0, (player, speaker) => RepairGump.Target(player, null, (BaseVendor)speaker),
            TextId: "long_winfeng.repair_or_recharge");
    private static readonly ScriptedDialogue.Reply _sixfold =
        new("You said sixfold profits were shameful.", 2, TextId: "long_winfeng.sixfold_profits");
    private static readonly ScriptedDialogue.Node[] _dialogue =
    [
        new(Greeting, [_service, _sixfold], LineId: "long_winfeng.greeting", SpeakerId: "long_winfeng"),
        new(Greeting, [_service, _sixfold,
            new("How much to recharge this wand?", 6, TextId: "long_winfeng.recharge_price")],
            LineId: "long_winfeng.greeting", SpeakerId: "long_winfeng"),
        new("They are. A craftsman should prosper through honest work, not another man’s desperation.",
            [new("Then why does repairing my sword cost more than buying it?", 3, TextId: "long_winfeng.more_than_buying")],
            LineId: "long_winfeng.honest_work", SpeakerId: "long_winfeng"),
        new("Because when you bought it, it wasn’t broken.",
            [new("That makes no sense.", 4, TextId: "long_winfeng.no_sense")],
            LineId: "long_winfeng.wasnt_broken", SpeakerId: "long_winfeng"),
        new("You were free to choose any sword in the shop. Now you want this particular one repaired. It is a more exacting service.",
            [new("You mean I’m desperate.", 5, TextId: "long_winfeng.desperate")],
            LineId: "long_winfeng.exacting_service", SpeakerId: "long_winfeng"),
        new("I would never insult a customer.",
            [_service], LineId: "long_winfeng.insult", SpeakerId: "long_winfeng"),
        new("That depends on the piece. My gold fee is five times the usual fee for its tier. Then there are the materials.",
            [new("How many charges does that buy?", 7, TextId: "long_winfeng.how_many_missing")],
            LineId: "long_winfeng.fee_by_tier", SpeakerId: "long_winfeng"),
        new("How many are missing? Tell me how many of those you want back. I can write a much more handsome estimate once we have a number.",
            [new("Would your handwriting change the price?", 8, TextId: "long_winfeng.handwriting")],
            LineId: "long_winfeng.selected_charges", SpeakerId: "long_winfeng"),
        new("My handwriting is included. Fivefold is a very comprehensive fee.",
            [new("And I still bring the materials?", 9, TextId: "long_winfeng.bring_materials")],
            LineId: "long_winfeng.inclusive_fee", SpeakerId: "long_winfeng"),
        new("Of course. I can hardly charge you for bringing them myself. There’s a separate fee for that sort of imagination.",
            [new("May I see it before I pay?", 10, TextId: "long_winfeng.see_estimate")],
            LineId: "long_winfeng.itemised_bill", SpeakerId: "long_winfeng"),
        new("Certainly. Show me the piece. You can read every figure before you part with a coin.",
            [_service], LineId: "long_winfeng.quote_before_payment", SpeakerId: "long_winfeng")
    ];
    private static readonly ScriptedDialogue.Node[] _repairDialogue =
    [
        new("There. The work is done.",
            [new("That took you three hammer blows.", 1, TextId: "long_winfeng.three_hammer_blows")],
            LineId: "long_winfeng.repair_complete", SpeakerId: "long_winfeng"),
        new("Would you prefer twelve?",
            [new("I’d prefer a lower price.", 2, TextId: "long_winfeng.lower_price")],
            LineId: "long_winfeng.prefer_twelve", SpeakerId: "long_winfeng"),
        new("Then you should have become a smith. I have made the work remarkably easy.",
            [], LineId: "long_winfeng.become_a_smith", SpeakerId: "long_winfeng")
    ];

    [Constructible]
    public LongWinfeng() : base("Long Winfeng", "the gear merchant")
    {
        Hue = 0x83EF;
        AddItem(new HakamaShita(0x5AD));
        AddItem(new Hakama(0x455));
        AddItem(new SamuraiTabi(0x455));
    }

    public override bool IsActiveSeller => false;
    protected override NpcPortrait Portrait => NpcPortrait.LongWinfeng;
    private protected override MerchantVisits Visit => MerchantVisits.LongWinfeng;
    internal override IReadOnlyList<ScriptedDialogue.Node> Dialogue => _dialogue;

    internal void AfterRepair(PlayerMobile player)
    {
        if (StatNetwork.SupportsCurrentProtocol(player) && ScriptedDialogue.CanTalk(player, this))
            ScriptedDialogue.Show(player, this, _repairDialogue);
    }
}
