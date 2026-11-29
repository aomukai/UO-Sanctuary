// SPDX-License-Identifier: BSD-2-Clause
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace Sanctuary;

public static class StoryJournal
{
    // These IDs appear in bookmarks and companion memory. Titles can change independently.
    public const string Return = "britannia-return", Despise = "despise-sapling", Cove = "cove-siege",
        Gnaw = "gnaw", Celeste = "celeste", Maze = "hedge-maze", Investigation = "royal-investigation",
        Destard = "destard-court", Merydwen = "merydwen", Grind = "grind", Wolfgang = "wolfgang",
        Nightwind = "nightwind";

    internal const StoryDiscoveries CelesteMilestones = StoryDiscoveries.CelesteDrake | StoryDiscoveries.CelesteWaiting
        | StoryDiscoveries.CelesteAbandoned | StoryDiscoveries.CelesteRescued | StoryDiscoveries.CelestePast
        | StoryDiscoveries.CelesteTrinsicReport;

    public enum Status { Open, Completed, Closed }

    public sealed record Topic(string Id, string Title);
    public sealed record Entry(string Id, string Title, string Body);
    public sealed record Chapter(Topic Topic, IReadOnlyList<Entry> Entries, Status Status, string NextStep);

    public static readonly IReadOnlyList<Topic> Contents = Array.AsReadOnly<Topic>(
    [
        new(Return, "The Return to Britannia"), new(Investigation, "The Royal Investigation"),
        new(Despise, "The Sapling of Despise"), new(Cove, "The Siege of Cove"), new(Maze, "The Hedge Maze"),
        new(Destard, "The Court of Destard"), new(Gnaw, "Gnaw"), new(Celeste, "Celeste"),
        new(Merydwen, "Merydwen"), new(Grind, "Grind"), new(Wolfgang, "Wolfgang"), new(Nightwind, "Nightwind")
    ]);

    private static readonly (string Topic, StoryDiscoveries Flag, string Title, string Body)[] _discoveries =
    [
        (Return, StoryDiscoveries.UnexpectedSummons, "An Unexpected Summons",
            "I'd come home late again. We'd been working overtime for weeks, and I barely had the energy to turn on the computer. Then the room fell away.\n\n"
            + "I found Iolo at the Bountiful Harvest Inn in New Haven. He admitted he'd called me back. There were signs of danger in Britannia, but he'd taken one look at me and suggested I get my feet under me first. The old graveyard northeast of town, he said, would tell me how rusty I really was."),
        (Return, StoryDiscoveries.MetGeoffrey, "An Old Friend in Armour",
            "I found Geoffrey at the guard tower in Britain. My old friend had traded the road for a captain's post. He still spoke to me as plainly as he ever had, even with his guards watching."),
        (Return, StoryDiscoveries.RoyalAudience, "An Audience in Britain",
            "Iolo told Lord British what he'd heard on the road. The king had been getting more reports of dangerous creatures from all over Britannia. He asked me to find out what was behind them. His duties kept him in Britain, but I could bring him word of anything I found."),
        (Return, StoryDiscoveries.IoloRetired, "The Bard's Last Journey",
            "Iolo retired after our audience with Lord British. He told me where I could find him, teaching his old songs at the bard's college. Walking out of the castle without the sound of his crossbow behind me felt strange."),
        (Despise, StoryDiscoveries.DisplacedPixies, "The Pixies of Despise",
            "I found a few pixies sheltering around an ankh in Despise. They told me these caves had been their home. Then the ratmen came, and their friends had to flee. The ones who stayed warned me to tread carefully."),
        (Despise, StoryDiscoveries.UnquietRatman, "One Voice Apart",
            "A ratman called Skrik had taken shelter at another ankh. He said something was driving his tribe. Whatever held them seemed to have passed him by. He could tell me neither what it was nor why he was free of it."),
        (Despise, StoryDiscoveries.DespiseLetter, "A Letter in Despise",
            "I found a dead adventurer beside an ankh in Despise. He carried a letter ordering him to steal something it called 'the pixie artifact' and return to the guild. The writer hadn't signed it."),
        (Despise, StoryDiscoveries.StolenSapling, "A Sapling from Ilshenar",
            "When I showed the pixies the letter, they told me what had been taken. It was a sapling of the Tree of Life in Ilshenar. I'd never heard that name before. The ratmen came soon after the theft. The pixies couldn't say who sent them or what had become of the sapling."),
        (Cove, StoryDiscoveries.CoveSiege, "The Watch at Cove",
            "Thomas looked as though he had been on his feet for days. The orcs kept coming back to the gate. Cove had held so far, but every raid took a little more out of the watch. A messenger they had sent to Vesper had been gone a month."),
        (Cove, StoryDiscoveries.CoveJaana, "An Old Friend in Cove",
            "I found Jaana in the mayor's office. I remembered how steady she was when we used to travel together. She was still steady now, but her relief when she saw me was plain. She hoped I could give her guards some respite."),
        (Cove, StoryDiscoveries.CoveMessenger, "A Letter That Never Arrived",
            "In the orc fort I found a dead messenger laid out on a table. The letter they carried was from Jaana, asking Vesper for guards or supplies. It had never reached the mayor."),
        (Cove, StoryDiscoveries.CoveFerry, "Passage from Cove",
            "I returned the letter to Jaana. She had been holding on to the hope that the messenger was simply delayed. When we had finished talking, she told me the town would cover my passage on the ferry to Britain or Vesper."),
        (Gnaw, StoryDiscoveries.GnawFreed, "An Imp in the Circle",
            "I met an imp named Gnaw in a pentagram in the woods. His master was dead, and he knew no way back to the Abyss. We made a bargain. I spoke the dispel, he left me his gold and a piece of gear, and the clearing was suddenly quiet."),
        (Cove, StoryDiscoveries.CoveChief, "A Rune from the Orc Fort",
            "The chief of the Cove raiders was carrying a marked rune. It led straight to Cove's gates. I wondered how often he had stood on that same road and watched Thomas's guards change shifts."),
        (Celeste, StoryDiscoveries.MetCeleste, "Met Celeste",
            "I found Celeste in a cell in Covetous. She introduced herself as a paladin. She'd gone into the dungeon to find out if there was any truth to the rumours of evil stirring in the depths."),
        (Celeste, StoryDiscoveries.CelesteDrake, "The Drake in Covetous",
            "Celeste had gone after what looked like an ordinary drake. It overcame her with powerful magic, and she woke in the cell without her armour or weapons. She thought the gaoler had taken them to the torture chamber next door."),
        (Celeste, StoryDiscoveries.CelesteWaiting, "Celeste at the Inn",
            "Celeste went to Ayila’s inn in Britain and left word that I could ask Ayila to send for her."),
        (Celeste, StoryDiscoveries.CelesteAbandoned, "Celeste Went Back Alone",
            "Celeste went back into Covetous alone to recover the Order Shield her father gave her. She will no longer join me."),
        (Celeste, StoryDiscoveries.CelestePast, "The Captain's Daughter",
            "Celeste's father captained the paladins of Trinsic. Her fellow paladins thought he gave her advantages. She set out to prove she had earned her place through patience and discipline. She told me she had taken on more than she could handle in Covetous."),
        (Celeste, StoryDiscoveries.CelesteTrinsicReport, "A Report for Trinsic",
            "I agreed to go to Trinsic with Celeste so we can tell the paladins what we discovered."),
        (Wolfgang, StoryDiscoveries.MetWolfgang, "Met Wolfgang",
            "I met Wolfgang at the guard tower in Britain. He's one of Captain Geoffrey's young recruits. He's still finding his feet in the guard, but he's steady behind a shield."),
        (Nightwind, StoryDiscoveries.MetNightwind, "Met Nightwind",
            "I met Nightwind in Heartwood, the elven settlement in the woods near Yew. She's a ranger and keeps watch with a bow."),
        (Maze, StoryDiscoveries.HedgeTobin, "Supper in the Maze",
            "I found Tobin in the study at the Hedge Maze farm, bent over a book. He took me for one of the visitors his mother had promised and said he had to finish the page before supper. For a moment, I almost expected to hear someone call him to the table."),
        (Maze, StoryDiscoveries.HedgeRoderic, "Roderic's Answer",
            "Upstairs at the farm, I heard Roderic rehearse what he meant to tell the royal mage and his apprentices when they arrived. His family had lived there for generations. Whatever the mage might offer, Roderic wouldn't sell. I wondered whether he'd already given them that answer once."),
        (Maze, StoryDiscoveries.HedgeOrvath, "Orvath's Watch",
            "I met a daemon named Orvath beside a pentagram in the Hedge Maze. He said his master had summoned him to watch over the maze. His master had been gone a long time, and no one had come to relieve him. I wondered what he'd seen while he waited."),
        (Investigation, StoryDiscoveries.CampaignSummons, "The King's Call",
            "Geoffrey caught me as I entered Britain. He'd been looking for me everywhere. Lord British had important news and wanted me at the castle as soon as I could come."),
        (Investigation, StoryDiscoveries.FireIsland, "Tremors on Fire Island",
            "Mariah and the mages of the Lycaeum traced the tremors on Fire Island to an outpouring of magic from Hythloth. Lord British asked me to investigate. Elowen Marr at the Britain docks can arrange passage on the king's authority."),
        (Investigation, StoryDiscoveries.SkeletonKing, "The Skeleton King",
            "I defeated the Skeleton King in the chamber below Hythloth."),
        (Investigation, StoryDiscoveries.BlackthornSummons, "A Guard in Disarray",
            "Geoffrey told me Lord British had fallen ill. Too few guards answer his call. Some are turning up drunk or taking bribes, and he has no one to replace them. Blackthorn is receiving reports at his keep on Britain's north side."),
        (Investigation, StoryDiscoveries.DaggerIsle, "Shamino's Guess",
            "Blackthorn could narrow the search only to the anti-virtue dungeons. Shamino suggested Deceit on Dagger Isle. After the Skeleton King at Hythloth, he thought it fitting that the next enemy might hide on an island too. Blackthorn scoffed, but offered to arrange a ship from Britain through Elowen Marr."),
        (Investigation, StoryDiscoveries.Lazarus, "Lazarus",
            "I defeated Lazarus at the bottom of Deceit."),
        (Investigation, StoryDiscoveries.EmptyTowns, "The Empty Streets",
            "I found Geoffrey alone at the guard tower by the bridge. Both Lord British and Blackthorn are gravely ill. Most folk on the mainland have gone into hiding. Geoffrey thinks one more source of evil remains in another dungeon, but he cannot tell me which."),
        (Investigation, StoryDiscoveries.DestardLead, "Three Guesses at the Harvest",
            "At the Bountiful Harvest Inn in New Haven, Jaana suspected the mages in Shame. Iolo favoured Wrong. Dupre came in and suggested Destard. A great evil could find shelter among dragons and wyrms, he said. Iolo remained unconvinced. Jaana agreed that Destard was worth a look."),
        (Destard, StoryDiscoveries.DestardQueen, "Vaelith, Queen of the Brood",
            "The royal servant told me the dragons love Queen Vaelith. She barred their halls against the daemons, but could not shield her people from the influence that reached them even there."),
        (Destard, StoryDiscoveries.DestardConsort, "The Consort's Stand",
            "The royal servant said the consort Rhazek held a passage to give his people time to withdraw. Even he could not keep the invaders from driving them out of their home."),
        (Destard, StoryDiscoveries.DestardNursery, "The Red Gate in the Nursery",
            "I learned where the invasion began. The red gate opened in the old nursery, in the far quarters of Destard. The daemons brought corruption through with them. The dragons held them at bay until the wyrms and wyverns attacked from behind and forced the brood to retreat."),
        (Destard, StoryDiscoveries.DestardBetrayal, "The Wyrms and Wyverns",
            "The wyrms and wyverns had long sought power over the home they shared with the dragons. They chose to betray the brood while it was holding back the daemons."),
        (Destard, StoryDiscoveries.DestardDaemons, "The Daemons of Destard",
            "The royal servant said the daemons brought a voice through the red gate that bent many to its will. Vaelith pays for daemon horns, even after the source of the corruption has been defeated."),
        (Destard, StoryDiscoveries.DestardEnslaved, "The Enslaved and the Young",
            "Some drakes and dragons were overcome and forced to serve. The hatchlings were corrupted in the nursery before they could fly. The royal servant asked me to remember that the young never had a choice."),
        (Investigation, StoryDiscoveries.Diablo, "The Depths of Destard",
            "I defeated Diablo in the arena beneath Destard."),
        (Destard, StoryDiscoveries.DestardAftermath, "The Voice Falls Silent",
            "The royal servant confirmed that Diablo's defeat silenced the voice below Destard. Some daemons still prowl the halls, and the queen still honours her bounty."),
        (Investigation, StoryDiscoveries.RoyalProclamation, "Hero of the People",
            "I returned to Britain and saw the streets full again. Lord British named me Hero of the People. Britannia's wardrobes are open to me, and I may purchase a home here.")
    ];

    public static Chapter Read(Topic topic, StoryDiscoveries known, IReadOnlyList<byte> order,
        MerydwenJournalState merydwen, GrindStage grind, DateTimeOffset now)
    {
        var recorded = known;
        foreach (byte bit in order)
            recorded |= (StoryDiscoveries)(1UL << bit);
        if (topic.Id == Merydwen)
            return ReadMerydwen(topic, merydwen, now, (recorded & StoryDiscoveries.MetMerydwen) != 0);
        if (topic.Id == Grind)
            return ReadGrind(topic, grind);
        if ((recorded & CelesteMilestones) != 0)
            recorded |= StoryDiscoveries.MetCeleste;

        var entries = _discoveries.Where(entry => entry.Topic == topic.Id && (entry.Flag & recorded) != 0)
            // The meeting precedes existing entries even if it was recorded by a save upgrade.
            .Select(entry => (Entry: Discovery(entry.Flag, entry.Title, entry.Body),
                Rank: entry.Flag == StoryDiscoveries.MetCeleste ? -2 : Rank(entry.Flag, order)))
            .OrderBy(entry => entry.Rank)
            .Select(entry => entry.Entry)
            .ToArray();

        bool Has(StoryDiscoveries flag) => (known & flag) != 0;
        var (status, next) = topic.Id switch
        {
            Return when Has(StoryDiscoveries.RoyalAudience) => (Status.Completed, ""),
            Return when Has(StoryDiscoveries.MetGeoffrey) => (Status.Open, "Speak to Lord British at the castle in Britain."),
            Return => (Status.Open, "Iolo suggested visiting the old graveyard northeast of New Haven."),
            Investigation when Has(StoryDiscoveries.RoyalProclamation) => (Status.Completed, ""),
            Investigation when Has(StoryDiscoveries.Diablo) => (Status.Open, "Return to Lord British in Britain."),
            Investigation when Has(StoryDiscoveries.DestardLead) => (Status.Open, "Investigate Destard."),
            Investigation when Has(StoryDiscoveries.EmptyTowns) => (Status.Open, "Ask the survivors at the Bountiful Harvest Inn in New Haven."),
            Investigation when Has(StoryDiscoveries.Lazarus) => (Status.Open, "Return to Britain and report on Deceit."),
            Investigation when Has(StoryDiscoveries.DaggerIsle) => (Status.Open, "Ask Elowen Marr at the Britain docks for passage to Deceit."),
            Investigation when Has(StoryDiscoveries.BlackthornSummons) => (Status.Open, "Find Blackthorn at his keep in northern Britain."),
            Investigation when Has(StoryDiscoveries.SkeletonKing) => (Status.Open, "Return to Britain and report on Hythloth."),
            Investigation when Has(StoryDiscoveries.FireIsland) => (Status.Open, "Ask Elowen Marr at the Britain docks for passage to Fire Island."),
            Investigation => (Status.Open, "Answer Lord British’s summons at the castle."),
            Despise when Has(StoryDiscoveries.StolenSapling) => (Status.Open, "The sapling is still missing."),
            Despise when Has(StoryDiscoveries.DespiseLetter) => (Status.Open, "Show the letter to the pixies in Despise."),
            Cove when Has(StoryDiscoveries.CoveFerry) => (Status.Completed, ""),
            Cove when Has(StoryDiscoveries.CoveMessenger) => (Status.Open, "Take the messenger’s letter back to Jaana in Cove."),
            Cove when Has(StoryDiscoveries.CoveSiege) || Has(StoryDiscoveries.CoveJaana) =>
                (Status.Open, "Look for Cove’s missing messenger at the orc fort."),
            Celeste when Has(StoryDiscoveries.CelesteAbandoned) => (Status.Closed, ""),
            Celeste when Has(StoryDiscoveries.CelesteTrinsicReport) => (Status.Open, "Go to Trinsic with Celeste to report what we found."),
            Celeste when Has(StoryDiscoveries.CelesteWaiting) => (Status.Open, "Ask Ayila in Britain to send for Celeste."),
            Celeste when Has(StoryDiscoveries.CelesteDrake) && !Has(StoryDiscoveries.CelesteRescued) =>
                (Status.Open, "Look for Celeste’s equipment in Covetous."),
            Destard when Has(StoryDiscoveries.DestardAftermath) => (Status.Completed, ""),
            Gnaw => (Status.Completed, ""),
            _ => (Status.Open, "")
        };
        return new(topic, entries, status, next);
    }

    // Discovery bit positions are part of the save format and also identify these entries.
    private static Entry Discovery(StoryDiscoveries flag, string title, string body) =>
        new("discovery-" + BitOperations.TrailingZeroCount((ulong)flag).ToString(CultureInfo.InvariantCulture), title, body);

    public static List<byte> LegacyOrder(StoryDiscoveries known)
    {
        var order = new List<byte>();
        foreach (var entry in _discoveries)
        {
            if ((entry.Flag & known) == 0)
                continue;
            order.Add((byte)BitOperations.TrailingZeroCount((ulong)entry.Flag));
            known &= ~entry.Flag;
        }
        for (ulong bits = (ulong)known; bits != 0; bits &= bits - 1)
            order.Add((byte)BitOperations.TrailingZeroCount(bits));
        return order;
    }

    private static int Rank(StoryDiscoveries flag, IReadOnlyList<byte> order)
    {
        byte bit = (byte)BitOperations.TrailingZeroCount((ulong)flag);
        for (int i = 0; i < order.Count; i++)
            if (order[i] == bit)
                return i;
        // Older saves have discovery flags without an acquisition order. Keep their authored order.
        return -1;
    }

    private static Chapter ReadMerydwen(Topic topic, MerydwenJournalState journey, DateTimeOffset now, bool met)
    {
        var stage = journey.Stage;
        var reached = stage == MerydwenStage.Abandoned
            ? (journey.AbandonedFrom == MerydwenStage.None ? MerydwenStage.Waiting : journey.AbandonedFrom)
            : stage;
        var entries = new List<Entry>();
        if (met || stage != MerydwenStage.None)
            entries.Add(new("met", "Met Merydwen",
                "I met Merydwen in a tavern in Buccaneer’s Den. She was a freebooter with a bow, looking for work ashore. She wanted to know whether I had a job for her."));
        if (reached >= MerydwenStage.Invitation)
            entries.Add(new("invitation", "A Word With Merydwen", "Merydwen told me she had something to say when we had a moment."));
        if (reached >= MerydwenStage.Broker)
            entries.Add(new("betrayal", "Forty of Four Hundred",
                "Merydwen told me how she was stranded in Buccaneer’s Den. Her crew sank a rival ship, and scarcely forty of the four hundred sailors survived. They took the merchantman anyway. Everyone who lived was due a share worth retiring on.\n\n"
                + "On their first evening ashore, Captain Derane bought rum for everyone. By morning he had sold the damaged ship and vanished with the crew’s shares. Merydwen remembered where it had been berthed."));
        if (reached >= MerydwenStage.Passage)
            entries.Add(new("broker", "A Man Buying Haste",
                "The shipbroker remembered Derane. The man who haggled over rotten biscuits took an unusually low price for his ship so long as the broker paid on the spot. Derane asked which ships were leaving for Nujel’m."));
        if (journey.PassagePaid)
            entries.Add(new("passage", "Passage to Nujel’m",
                "I paid Captain Mara Vale 5,000 gold for passage between Buccaneer’s Den and Nujel’m. She’ll carry us in either direction whenever we need to cross again."));
        if (reached >= MerydwenStage.Waiting)
            entries.Add(new("silas", "The Price of a Name",
                "We asked about Edgar ‘Deceiver’ Derane at the eastern tavern in Nujel’m. Silas Venn took 250 gold to ask around and told us to come back in an hour."));
        if (reached >= MerydwenStage.Witness)
            entries.Add(new("lead", "Silas’s Lead",
                "When Silas returned, he wanted another 2,250 gold. He put us in touch with Ovummutt, a gargoyle who lives in the pens in the slave quarter."));
        if (reached >= MerydwenStage.Decision)
            entries.Add(new("witness", "What Ovummutt Heard",
                "Ovummutt helped carry Derane’s chests into his new house. Men who buy people seldom wonder whether they have ears, he said. He heard how Derane hired thugs and slave hunters and paid off the former owner’s debts to buy the house for a pittance. The old owner vanished.\n\n"
                + "Merydwen wanted to confront Derane. She was certain he would never let his thugs touch her."));
        bool postponed = (journey.Scenes & MerydwenJournalState.Postponed) != 0 || stage == MerydwenStage.Deferred;
        bool afterAcceptance = (journey.Scenes & MerydwenJournalState.PostponedAfterAcceptance) != 0;
        var postponement = new Entry("postponed", "Give Her Time",
            "I asked Merydwen to wait before we dealt with Derane. She asked me not to make her wait forever.");
        if (postponed && !afterAcceptance)
            entries.Add(postponement);
        if (reached >= MerydwenStage.Confront || (journey.Scenes & MerydwenJournalState.Accepted) != 0)
            entries.Add(new("confrontation", "Derane’s House", "I agreed to go with Merydwen to the house on the north-eastern edge of Nujel’m."));
        if (postponed && afterAcceptance)
            entries.Add(postponement);
        if (stage == MerydwenStage.Complete)
            entries.Add(new("settled", "A Settled Account",
                "Derane called off his thugs the moment he saw Merydwen. She asked what her mother would have made of a man robbing his own daughter. He lost his temper, then apologised and returned a bag that belonged to her. She looked him in the eye and called him a stranger."));
        if (stage == MerydwenStage.Complete && (journey.Scenes & MerydwenJournalState.MedallionShown) != 0)
            entries.Add(new("medallion", "The Medallion",
                "Merydwen showed me what was in the bag. Among the gold and gems was a medallion. Inside was a miniature of a woman who looked a great deal like her."));
        if (stage == MerydwenStage.Abandoned)
            entries.Add(new("left", "Merydwen Left", "Merydwen went to deal with Derane alone. She has left my company for good."));

        var (status, next) = stage switch
        {
            MerydwenStage.Invitation => (Status.Open, "Talk to Merydwen."),
            MerydwenStage.Broker => (Status.Open, "Take Merydwen to the shipbroker’s house above the dry dock in Buccaneer’s Den."),
            MerydwenStage.Passage => (Status.Open, "Find Captain Mara Vale on the main pier in Buccaneer’s Den. She can take us to Nujel’m for 5,000 gold."),
            MerydwenStage.Tavern => (Status.Open, "We can travel with Captain Mara Vale. Ask about Derane at the eastern tavern in Nujel’m."),
            MerydwenStage.Waiting => (Status.Open, SilasNextStep(journey.SilasReturnsUnix, now)),
            MerydwenStage.Witness => (Status.Open, "Find Ovummutt in the slave pens near 3665, 1074 in northern Nujel’m."),
            MerydwenStage.Decision => (Status.Open, "Talk to Merydwen about confronting Derane."),
            MerydwenStage.Deferred => (Status.Open, "Tell Merydwen when I’m ready to face Derane."),
            MerydwenStage.Confront => (Status.Open, "Go with Merydwen to Derane’s house near 3779, 1135 in north-eastern Nujel’m."),
            MerydwenStage.Complete => (Status.Completed, ""),
            MerydwenStage.Abandoned => (Status.Closed, ""),
            _ => (Status.Open, "")
        };
        return new(topic, entries, status, next);
    }

    private static string SilasNextStep(long seconds, DateTimeOffset now)
    {
        var due = DateTimeOffset.FromUnixTimeSeconds(seconds);
        return due <= now ? "Silas should be back at the eastern tavern in Nujel’m."
            : "Silas will return to the eastern tavern on " + due.ToLocalTime().ToString("g") + " (local time).";
    }

    private static Chapter ReadGrind(Topic topic, GrindStage stage)
    {
        var entries = new List<Entry>();
        var reached = stage == GrindStage.Abandoned ? GrindStage.TotemFound : stage;
        if (reached >= GrindStage.Met)
            entries.Add(new("jail", "Met Grind Hrodisson",
                "I met Grind Hrodisson, an Ostman, in Trinsic jail. He told me he'd started a brawl at the Keg and Anchor and the watch had locked him up for it."));
        if (reached >= GrindStage.Recruited)
            entries.Add(new("recruited", "Out of Trinsic Jail", "Grind left the jail and joined me on the road."));
        if (reached >= GrindStage.Searching)
            entries.Add(new("bragi", "The Jarl’s Son",
                "Grind serves Jarl Asbjorn of Fjellheim. The jarl’s son Bragi ran away when his parents chose a bride for him. Grind had lost the trail in Trinsic."));
        if (reached >= GrindStage.TotemFound)
            entries.Add(new("totem", "A Totem in Destard", "We found a carved totem in Destard. It may be a clue to what brought Bragi here."));
        if (reached >= GrindStage.ReturnToDestard)
            entries.Add(new("identified", "Bragi’s Totem", "Grind knew the carving. It belonged to Bragi. The totem alone couldn’t tell us whether Bragi still lived."));
        if (reached >= GrindStage.Witness)
            entries.Add(new("witness", "What Rhazek Saw", "Rhazek told us he saw the daemons kill Bragi. Grind wanted to bring the news and Bragi’s totem home to Fjellheim."));
        if (stage == GrindStage.Complete)
            entries.Add(new("home", "News at the Thing", "We brought Bragi’s totem and the news of his death to Herkja and Jarl Asbjorn in Fjellheim."));
        if (stage == GrindStage.Abandoned)
            entries.Add(new("left", "Grind Left", "Grind left to learn what happened to Bragi on his own."));

        var (status, next) = stage switch
        {
            >= GrindStage.Met and < GrindStage.Recruited => (Status.Open, "Speak to the Trinsic watch about Grind’s release."),
            GrindStage.Searching => (Status.Open, "Look for a trace of Bragi while travelling with Grind."),
            GrindStage.TotemFound => (Status.Open, "Show Grind the carved totem outside Destard."),
            GrindStage.ReturnToDestard => (Status.Open, "Ask Rhazek about Bragi in Destard."),
            GrindStage.Witness or GrindStage.ThingAccess => (Status.Open, "Bring the news and Bragi’s totem to the Thing in Fjellheim."),
            GrindStage.Complete => (Status.Completed, ""),
            GrindStage.Abandoned => (Status.Closed, ""),
            _ => (Status.Open, "")
        };
        return new(topic, entries, status, next);
    }
}
