// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Mobiles;

namespace Sanctuary;

internal static partial class MerydwenQuest
{
    private const int PassagePrice = 5000, SilasDeposit = 250, SilasBalance = 2250;
    private static readonly ScriptedDialogue.Voice _merydwen = new("Merydwen", PortraitProtocol.MerydwenPortrait);

    internal static void OpenCompanion(PlayerMobile player, Merydwen merydwen)
    {
        var stage = Stage(player);
        switch (stage)
        {
            case MerydwenStage.Invitation:
                ScriptedDialogue.Show(player, merydwen,
                [
                    new("You ever wonder how I came to be stranded in Buccaneer’s Den? The captain I sailed with sold us out.", [new("What happened?", 1)]),
                    new("Another ship was racing us for a very fat merchantman. We sank her, but of four hundred aboard when we started, scarcely forty of us made it. We still caught the merchant. We did the impossible, and every one of us had earned a share worth retiring on.", [new("What did the captain do?", 2), new("What about the rest of them?", 4)]),
                    new("Shore leave while the ship was repaired. He bought rum for the whole crew the first night. By morning the old ship had been sold and Edgar Derane was gone. He left us with sore heads and empty pockets.", [new("Where do we start?", 3)]),
                    new("I know where we berthed. The shipbroker who lives up by the dry dock might know where Derane went. Come with me and we’ll ask him.", [new("Let’s find him", 0, (owner, _) => Advance(owner, MerydwenStage.Invitation, MerydwenStage.Broker)), new("Later", 0, (owner, _) => merydwen.OpenCompany(owner))]),
                    new("Forty of four hundred. That’s the count I kept. The rest are in the water, on the reef, or in the ground of some port that took them in. I didn’t stop to bury them. You don’t stop for funerals when you’re the one doing the sinking.", [new("And the captain?", 2), new("Where do we start?", 3)])
                ]);
                return;
            case MerydwenStage.Broker:
                Show(player, merydwen, "The broker lives in the house above the dry dock in Buccaneer’s Den. That’s where we start.");
                return;
            case MerydwenStage.Passage:
                Show(player, merydwen, "Derane ran for Nujel’m. There’s a captain at the docks who can take us there.");
                return;
            case MerydwenStage.Tavern:
                Show(player, merydwen, "Let’s try the eastern tavern in Nujel’m. Someone will know the name Edgar ‘Deceiver’ Derane. In hindsight, he earned it.");
                return;
            case MerydwenStage.Waiting:
                Show(player, merydwen, SilasReady(player, DateTime.UtcNow)
                    ? "Silas ought to be back at the tavern. Let’s hear what he found."
                    : "Silas said he’d ask around. I’ve put the time in your journal.");
                return;
            case MerydwenStage.Witness:
                Show(player, merydwen, "Ovummutt. Silas said he lives in the pens in the slave quarter. Let’s find him.");
                return;
            case MerydwenStage.Decision:
            case MerydwenStage.Deferred:
            case MerydwenStage.Confront:
                OpenDecision(player, merydwen);
                return;
            case MerydwenStage.Complete:
                ScriptedDialogue.Reply[] topics =
                [
                    new("Derane", 1), new("What was in the bag?", 2), new("What now?", 3),
                    new("Work", 0, (owner, _) => merydwen.OpenCompany(owner))
                ];
                ScriptedDialogue.Show(player, merydwen,
                [
                    new("Where to, darling? I’m ready for whatever comes next, as long as it isn’t boring.", topics),
                    new("He’s paid what he owed me. That’s the last thing he’ll ever be to me — a settled account.",
                        [new("Back", 0, (owner, _) => OpenCompanion(owner, merydwen))]),
                    new("A few gold pieces, some gems. And this.", [new("Look at the medallion", 0, OpenMedallion)]),
                    new("Somewhere with a horizon and a wind at our backs. You keep finding things worth shooting at, darling. I keep finding it profitable to stand beside you.", topics)
                ]);
                return;
        }
    }

    private static void OpenMedallion(PlayerMobile player, Mobile merydwen)
    {
        var journey = Progress(player);
        if (journey.Stage != MerydwenStage.Complete)
            return;
        if ((journey.Scenes & MerydwenJournalState.MedallionShown) == 0)
        {
            _profiles.Journeys[player.Serial] = journey with { Scenes = (byte)(journey.Scenes | MerydwenJournalState.MedallionShown) };
            SendJournal(player);
        }
        Show(player, merydwen, "Merydwen opens the medallion. Inside is a tiny portrait of a woman who looks a lot like her. She closes it again and slips it back into the bag.",
            new("Merydwen’s medallion", (ushort)NpcPortrait.MerydwenMedallion));
    }

    private static bool ValidScene(PlayerMobile player, Mobile speaker) =>
        Present(player) != null && ScriptedDialogue.CanTalk(player, speaker);

    private static void Show(PlayerMobile player, Mobile speaker, string line, ScriptedDialogue.Voice voice = null) =>
        ScriptedDialogue.Show(player, speaker, [new(line, [], voice)]);

    private static void OpenBroker(PlayerMobile player, Mobile broker) =>
        ScriptedDialogue.Show(player, broker,
        [
            new("Derane? I bought his ship. He took an unusually low price, on condition I pay him then and there. He asked which ships were leaving for Nujel’m.", [new("Continue", 1)]),
            new("He haggled over every rotten biscuit we brought aboard. But he sold his ship cheap?", [new("Continue", 2)], _merydwen),
            new("A man buying haste seldom gets a bargain.", [new("Ask Merydwen", 3), new("One more thing", 4), new("Any word from the ports?", 5)]),
            new("He’ll never crew a pirate ship again after what he did. Nujel’m, though? A rich man can buy his way into the slave trade there. It would suit him. Let’s try Captain Mara Vale on the main pier.", [new("Find passage to Nujel’m", 0, (owner, _) =>
                Advance(owner, MerydwenStage.Broker, MerydwenStage.Passage))], _merydwen),
            new("He wouldn’t take a bill of exchange. Coin only, counted, then and there. A man who won’t trust a promise isn’t planning to keep one. That, at least, was consistent of him.", [new("Ask Merydwen", 3)]),
            new("Vesper is the largest harbour in Britannia and the dearest. Its quays are busy at dawn, and every merchant on them knows it. Cove sells cheaper fish and keeps worse roads; the Den charges no harbour master at all, which is why I keep sliding back to it.", [new("Ask Merydwen", 3), new("One more thing", 4)])
        ], canReply: ValidScene);

    private const string NujelmCrossing = "Nujel’m looks white as a gull’s breast from out here. The first things you can make out are the marble steps. By the time you can see who is down on their knees scrubbing them, we are nearly alongside.", DenCrossing = "I know the Den by the smell of pitch. Half my passengers on that run owe somebody money. They always want to know which side we are tying up on before they show their faces.";

    private static void OpenPassage(PlayerMobile player, MerydwenStoryNpc captain)
    {
        if (PassagePaid(player))
        {
            bool returnTrip = captain.Role == MerydwenRole.ReturnCaptain;
            ScriptedDialogue.Show(player, captain,
            [
                new("Your fare is paid. I make the crossing whenever you need me.",
                    [new(returnTrip ? "Sail to Buccaneer’s Den" : "Sail to Nujel’m", 0, (owner, _) => Sail(owner, returnTrip)), ScriptedDialogue.Later, new("What is the crossing like?", 1)]),
                new(returnTrip ? DenCrossing : NujelmCrossing, [new("Back to passage", 0)])
            ]);
            return;
        }

        ScriptedDialogue.Show(player, captain,
        [
            new("Five thousand gold for the round trip. That covers this crossing, the return, and any future crossings between here and Nujel’m.",
                [new("Buy permanent passage for 5,000 gold", 0, (owner, _) =>
                {
                    var journey = Progress(owner);
                    if (journey.Stage != MerydwenStage.Passage || journey.PassagePaid || !ValidScene(owner, captain))
                        return;
                    if (!SanctuaryBanking.TryPay(owner, PassagePrice))
                    {
                        Show(owner, captain, "You’ll need five thousand gold before we can sail.");
                        return;
                    }
                    _profiles.Journeys[owner.Serial] = journey with { Stage = MerydwenStage.Tavern, PassagePaid = true };
                    SendJournal(owner);
                    owner.SendMessage("Permanent round-trip passage between Buccaneer’s Den and Nujel’m unlocked.");
                    Sail(owner, false);
                }), ScriptedDialogue.Later, new("What is the crossing like?", 1)]),
            new(NujelmCrossing, [new("Back to passage", 0)])
        ], canReply: ValidScene);
    }

    private static void Sail(PlayerMobile player, bool returnTrip)
    {
        if (!PassagePaid(player))
            return;
        if (!BritanniaCampaign.Sail(player, returnTrip ? BucsLanding : NujelmLanding))
            player.SendMessage("There’s no room to disembark just now. Your passage is still paid.");
    }

    private static void OpenSilas(PlayerMobile player, Mobile silas)
    {
        if (Stage(player) == MerydwenStage.Tavern)
        {
            ScriptedDialogue.Show(player, silas,
            [
                new("Edgar ‘Deceiver’ Derane. A fitting name, now I think on it. Has anyone here heard of him?", [new("Hear Silas out", 1)], _merydwen),
                new("I can ask around. Two hundred and fifty gold up front, then come back in an hour.",
                    [new("Pay 250 gold", 0, (owner, npc) => PayDeposit(owner, npc, pay: true)),
                        new("Let Merydwen pay", 0, (owner, npc) => PayDeposit(owner, npc, pay: false)), ScriptedDialogue.Later])
            ], canReply: ValidScene);
            return;
        }
        if (SilasReady(player, DateTime.UtcNow))
            OpenBalance(player, silas);
    }

    private static void PayDeposit(PlayerMobile player, Mobile silas, bool pay)
    {
        if (Stage(player) != MerydwenStage.Tavern || !ValidScene(player, silas))
            return;
        if (pay && !SanctuaryBanking.TryPay(player, SilasDeposit))
        {
            ScriptedDialogue.Show(player, silas,
            [
                new("You’re short. Shall I cover it?", [new("Let Merydwen pay", 0, (owner, npc) => PayDeposit(owner, npc, pay: false)),
                    ScriptedDialogue.Later], _merydwen)
            ], canReply: ValidScene);
            return;
        }
        BeginSilasWait(player, DateTime.UtcNow);
        ScriptedDialogue.Show(player, silas,
        [
            new(pay ? "Merydwen gives you a big smile. “Look at you, buying information and everything.”"
                : "Merydwen puts the coins on the table. “Cheap, darling. That’s what you are.”", [], _merydwen)
        ], onLeave: HideSilas);
    }

    private static void OpenBalance(PlayerMobile player, Mobile silas)
    {
        bool canPay = SanctuaryBanking.CanPay(player, SilasBalance);
        var pay = new ScriptedDialogue.Reply("Pay the remaining 2,250 gold", 0, PayBalance);
        var earn = new ScriptedDialogue.Reply("We’ll have to earn it first", 0, (owner, npc) =>
            Show(owner, npc, "All right. We’ll earn it, then come back.", _merydwen));
        var go = new ScriptedDialogue.Reply("I won’t help with this", 7);
        var options = new ScriptedDialogue.Reply[] { canPay ? pay : earn, new("2,500?", 6), ScriptedDialogue.Later, go };
        ScriptedDialogue.Show(player, silas,
        [
            new("I found your man. Another two thousand two hundred and fifty, and I’ll tell you who to ask.", [new("Continue", 1)]),
            new("Two hundred and fifty. That was our agreement.", [new("Continue", 2)], _merydwen),
            new("That was before I knew whose name I was asking after.", [new("Continue", 3)]),
            new("And now it’s two thousand five hundred?", [new("Continue", 4)], _merydwen),
            new("Would you like to know why?", [new("Continue", 5)]),
            new("No. I think I can count.", options, _merydwen),
            new("I’m the best investment you ever made, and for only five thousand. Besides, I watched you loot enough to cover it. Whether you’ve still got it is another matter.", options, _merydwen),
            new("Are you serious? If you walk away from this, I’ll sort it out alone. I won’t be coming back.",
                [canPay ? pay : earn, ScriptedDialogue.Later, new("Leave her to it permanently", 0, (owner, npc) =>
                    ConfirmDeparture(owner, npc, MerydwenStage.Waiting))], _merydwen)
        ], canReply: ValidScene);
    }

    private static void PayBalance(PlayerMobile player, Mobile silas)
    {
        if (!SilasReady(player, DateTime.UtcNow) || !ValidScene(player, silas))
            return;
        if (!SanctuaryBanking.TryPay(player, SilasBalance))
        {
            Show(player, silas, "We’ll have to earn it first. Come on, darling.", _merydwen);
            return;
        }
        Advance(player, MerydwenStage.Waiting, MerydwenStage.Witness);
        ScriptedDialogue.Show(player, silas,
        [
            new("I knew I could count on you.", [new("Hear what Silas learned", 1)], _merydwen),
            new("Speak to Ovummutt. He’s a gargoyle who lives in the pens in the slave quarter. Ask about Derane.", [])
        ]);
    }

    private static void OpenWitness(PlayerMobile player, Mobile witness) =>
        ScriptedDialogue.Show(player, witness,
        [
            new("Can I help you?", [new("Silas sent us.", 1)]),
            new("Silas Venn? At least he remembered my name. Why do you want to know about Edgar Derane?", [new("Let Merydwen answer", 2)]),
            new("I have business with the man. It’d be better for you if you didn’t know the details.", [new("Hear Ovummutt out", 3)], _merydwen),
            new("I understand. Derane bought a house on the north-eastern edge of town. He’s hired thugs and slave hunters. I helped carry his furniture and chests into the house.", [new("How do you know it was him?", 4)]),
            new("They spoke freely while we carried the chests. Men who buy people seldom wonder whether we have ears.", [new("What happened to the old owner?", 5), new("Did you ever try to stop it?", 6)]),
            new("He had debts. They say Derane paid them off and bought the house for a pittance. The old man disappeared suddenly. I knew him, and I’m glad he’s gone.", [new("Speak to Merydwen", 0, (owner, _) =>
            {
                if (Advance(owner, MerydwenStage.Witness, MerydwenStage.Decision) && Present(owner) is { } companion
                    && ScriptedDialogue.CanTalk(owner, companion))
                    OpenDecision(owner, companion);
            })]),
            new("Stop it? A gargoyle in the pens stops nothing. But I remember. Every chest I carried, every name on every manifest, every word they spent in front of me. That much they cannot take from me.", [new("What happened to the old owner?", 5)])
        ], canReply: ValidScene);

    private static void OpenDecision(PlayerMobile player, Mobile speaker)
    {
        var expected = Stage(player);
        var choices = new ScriptedDialogue.Reply[]
        {
            new("Let’s confront him", 0, (owner, npc) =>
            {
                if ((expected == MerydwenStage.Confront || Advance(owner, expected, MerydwenStage.Confront))
                    && !TryStartDeraneScene(owner))
                    Show(owner, npc, "His house is at the north-eastern edge of town. Come with me.", _merydwen);
            }),
            new("Later", 0, (owner, npc) =>
            {
                if (expected == MerydwenStage.Deferred || Advance(owner, expected, MerydwenStage.Deferred))
                    Show(owner, npc, "All right. Just don’t make me wait forever.", _merydwen);
            }),
            new("What about his guards?", 1), new("I won’t go with you", 4)
        };
        ScriptedDialogue.Show(player, speaker,
        [
            new("I want to confront Derane. Will you come with me?", choices, _merydwen),
            new("He can surround himself with all the thugs in Nujel’m. He won’t dare touch me.", [new("Why not?", 2)], _merydwen),
            new("You’ll have to trust me on that.", [new("Trust?", 3)], _merydwen),
            new("Merydwen laughs. “You’re right to be careful with the word of a pirate. I found that out myself.”", choices, _merydwen),
            new("Are you sure? If you give up on this, I’ll go alone. You won’t see me again.",
                [new("Keep helping", 0, (owner, npc) => OpenDecision(owner, npc)),
                    new("Later", 0, choices[1].Select), new("Leave her to it permanently", 0, (owner, npc) =>
                       ConfirmDeparture(owner, npc, expected))], _merydwen)
        ], canReply: ValidScene);
    }

    private static void ConfirmDeparture(PlayerMobile player, Mobile speaker, MerydwenStage expected)
    {
        if (!ValidScene(player, speaker))
            return;
        if (Abandon(player, expected))
            player.SendMessage("Merydwen: Fine. I’ll sort this out alone.");
    }

    private static bool ValidDeraneScene(PlayerMobile player, Mobile derane) =>
        player is { Alive: true, NetState.Running: true } && InDeraneRoom(player)
        && derane is { Alive: true, Deleted: false } && derane.Map == player.Map && player.CanSee(derane)
        && Stage(player) == MerydwenStage.Confront && Present(player) != null;

    private static void OpenDerane(PlayerMobile player, Mobile derane)
    {
        _deraneRoomVisits.Add(player.Serial);
        foreach (var guard in _deraneGuards)
            if (!guard.Deleted && player.NetState is { Running: true } connection && player.CanSee(guard))
                guard.PrivateOverheadMessage(MessageType.Emote, 0x3B2, false, "*reaches for his sword*", connection);
        ScriptedDialogue.Show(player, derane,
        [
            new("“Stand down. I know her.”", [new("Continue", 1)]),
            new("“Look at you. Back on your feet, and clever enough to find me. I knew you would manage.”", [new("Continue", 2)]),
            new("“You left me penniless.”", [new("Continue", 3)], _merydwen),
            new("“And yet here you stand.”", [new("Continue", 4)]),
            new("“What would Mother have said? Her husband robbing his own daughter?”", [new("Continue", 5)], _merydwen),
            new("“Don’t you dare bring your mother into this!”", [new("Wait", 6)]),
            new("Derane lets out a slow breath. “I’m sorry, Merydwen.”", [new("Continue", 7)]),
            new("“I’m not that quick to forgive. You still have something that belongs to me.”", [new("Continue", 8)], _merydwen),
            new("“Get that bag from my chest. Give it to her.”", [new("Watch", 9)]),
            new("One of the thugs fetches the bag from Derane’s chest and hands it to Merydwen.", [new("Continue", 10)], ScriptedDialogue.Voice.Narration((ushort)NpcPortrait.EdgarDerane)),
            new("Merydwen takes the bag and looks him in the eyes. “You’re a stranger to me now.”", [new("Speak to Merydwen", 0, (owner, npc) =>
            {
                if (Advance(owner, MerydwenStage.Confront, MerydwenStage.Complete))
                    Show(owner, npc, "Right, darling. I’m ready for whatever comes next, as long as it isn’t boring.", _merydwen);
            })], _merydwen)
        ], canReply: ValidDeraneScene);
    }
}
