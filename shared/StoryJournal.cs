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
        Nightwind = "nightwind", Rainsong = "rainsong", Zevior = "zevior", Fujimoto = "fujimoto", RedMoon = "red-moon";

    // First 64 journal IDs are the bit positions in StoryDiscoveries. Later entries use the saved discovery order.
    public enum CompanionEntry : byte { Letter = 64, RoninJoined, MetRedMoon, NinjaJoined, FoxRevealed, MetZevior, FoxConfided, FoldedFanPact, BloodChallenge, IncubusHeart, RetainerRecognised, FalseDaimyo, ShigemoriWitness, SisterUndercover, SisterReturned, ZentoAudience, MissingValve, GuildPromise, SewerDirections, ValveBuyer, ValveTaken, ValveEscape, BessReturns, ValveRestored, BessApprentice, WolfgangLeft, VaelChamber, CoffinAsh, CoffinThread, CoffinAwake, VampireFallen, GreenEyes, LakeshireLead, SisterNamed, LethielNote, VaelReturned, VaelTruth, LastRequest, LastLight, VaelAtRest }
    public const int DiscoveryCount = (int)CompanionEntry.VaelAtRest + 1;
    private static readonly (CompanionEntry Id, string Topic, string Title, string Body)[] CompanionEntries =
    [
        (CompanionEntry.Letter, Fujimoto, "A Letter from Shigemori", "Shigemori gave me a letter for an old friend. Fujimoto lives in exile on Isamu-Jima. His house is at 917, 635."),
        (CompanionEntry.RoninJoined, Fujimoto, "A Promise to His Lord", "Fujimoto recognised the seal. His dying daimyo made him promise to live, and he kept his word. He's taken up his no-dachi to find who paid for the killing. We're travelling together."),
        (CompanionEntry.MetRedMoon, RedMoon, "A Bell on Homare-Jima", "I surprised a woman searching a dead Iron Reed ronin. She caught a little brass bell in her palm before it could ring."),
        (CompanionEntry.NinjaJoined, RedMoon, "The Folded Fan", "Red Moon recognised the mark on the bell. The Folded Fan once warned foxes away from their snares. Now their bells turn up in bait animals. She's headed to the Fan Dancer Dojo to learn what changed, and she's letting me come along."),
        (CompanionEntry.FoxRevealed, RedMoon, "A Fox in the Fight", "I saw Red Moon change shape in the middle of a fight. For a moment there was a bake kitsune where she'd been standing. Then she slipped back into human shape."),
        (CompanionEntry.MetZevior, Zevior, "A Leaf of Copper", "I met a gargoyle with a hurt wing near the wyrm den in Ice Dungeon. The leaf he held to the light was a page from a book."),
        (CompanionEntry.FoxConfided, RedMoon, "Spying on the Spies", "Red Moon told me she is a kitsune. The Iron Reed once protected the dens on Isamu-Jima. The Folded Fan warned foxes away from their traps. Both clans turned on the creatures of the island in the same spring. We’ll look for answers in the Fan Dancer Dojo."),
        (CompanionEntry.FoldedFanPact, RedMoon, "The Counterseal", "Inside the Last Lantern’s brass bell we found a pact signed by the Folded Fan. Its other signatory was Vareth, an incubus who holds court in the Blood dungeon of Ilshenar. Red Moon copied his seal."),
        (CompanionEntry.BloodChallenge, RedMoon, "A Name for the Fox", "Vareth recognised Red Moon on sight. He remembered the bells on Isamu-Jima and knew what the ninja had done with them."),
        (CompanionEntry.IncubusHeart, RedMoon, "Something to Take Home", "Red Moon took Vareth’s heart. Killing him won’t undo what the Folded Fan did, but she can bring the island’s creatures his seal and teach them what to watch for."),
        (CompanionEntry.RetainerRecognised, Fujimoto, "The Bodyguard on the Road", "Fujimoto recognised one of the ronin we killed. The man had guarded the Iron Reed daimyo’s door for years. What took him so far from his post? Fujimoto wants to visit the Citadel and speak to his master."),
        (CompanionEntry.FalseDaimyo, Fujimoto, "An Empty Seat", "At the Citadel, the Iron Reed daimyo drew his sword on us. Wounded, he shed his shape and rose again as a daemon. Fujimoto says we killed an impostor. What became of the true daimyo is still unknown."),
        (CompanionEntry.ShigemoriWitness, Fujimoto, "The Other Funerals", "Shigemori remembered more funerals on the morning after the assassination. The master of the bushido dojo was among the dead. Ronin hold his school now. Shigemori thinks the Folded Fan would know who gave the orders."),
        (CompanionEntry.SisterUndercover, Fujimoto, "Under the Folded Fan", "The lookout lowered her blade when she recognised Fujimoto. She was Sayaka, Harunobu’s elder sister. She traced her father’s murder to the Last Lantern. We agreed to face the fan dancer while Sayaka made her way out."),
        (CompanionEntry.SisterReturned, Fujimoto, "An Open Screen", "Fujimoto and I defeated the Last Lantern. Someone watching from the gallery slipped away. Fujimoto wants to return to Zento."),
        (CompanionEntry.ZentoAudience, Fujimoto, "Two Cushions", "Sayaka holds Zento’s seal now. Harunobu sits beside her and is glad to have his sister home. She asked us to stay and tell them the whole story."),
        (CompanionEntry.MissingValve, Wolfgang, "The Dry Pump", "Julia’s deep-well pump could give every court in Britain free clean water. Someone lifted its brass valve plate from her bench."),
        (CompanionEntry.GuildPromise, Wolfgang, "My Word to Wolfgang", "Wolfgang told me about Bess Wren, the girl he loved before Geoffrey took him in. I promised to keep the guards out of it."),
        (CompanionEntry.SewerDirections, Wolfgang, "Under Britain", "Wolfgang remembers where the guild gathers, in the northwestern arm of the sewers."),
        (CompanionEntry.ValveBuyer, Wolfgang, "A Customer in Trinsic", "Bess took the plate on commission. Merrick Vale lives at the northern end of Trinsic. We gave Bess our word that we would take it back quietly."),
        (CompanionEntry.ValveTaken, Wolfgang, "Out the Window", "Wolfgang slipped through a window in plain clothes. He came back clutching Julia’s plate, with the household close behind him."),
        (CompanionEntry.ValveEscape, Wolfgang, "Clear of the House", "We shook off pursuit in Trinsic. Wolfgang has the plate. Julia or Bess can see it home."),
        (CompanionEntry.BessReturns, Wolfgang, "By Her Own Hand", "Bess agreed to return the plate to Julia herself. Wolfgang promised to stand beside her."),
        (CompanionEntry.ValveRestored, Wolfgang, "The First Pail", "We told Julia who commissioned the theft. Vale sold well cordial in the poorest courts. With the public pump working he’ll lose his best customers. Wolfgang knows whom he wears the shield for."),
        (CompanionEntry.BessApprentice, Wolfgang, "Room at the Bench", "Bess returned the valve herself. Julia offered to keep the watch out of it if Bess would consider an apprenticeship. Wolfgang stayed to help draw the first pail."),
        (CompanionEntry.WolfgangLeft, Wolfgang, "A Promise Refused", "I refused to spare Bess from prosecution. Wolfgang handed back his orders and left my company for good."),
        (CompanionEntry.VaelChamber, Nightwind, "The Way Back", "Nightwind asked to see the chamber where I fought her father. She wants to examine the three stone coffins herself."),
        (CompanionEntry.CoffinAsh, Nightwind, "Dust on the Lid", "The western coffin held old ash. Nightwind found no sign of a recent burial."),
        (CompanionEntry.CoffinThread, Nightwind, "A Thread in the Hinge", "Inside the southern coffin Nightwind found a torn shroud. A black thread caught on the hinge led her to look at the northeastern coffin."),
        (CompanionEntry.CoffinAwake, Nightwind, "The Third Coffin", "An elven woman with black hair rose from the third coffin."),
        (CompanionEntry.VampireFallen, Nightwind, "The Woman in the Shroud", "We defeated the vampire in the burial chamber. Nightwind knelt to examine her."),
        (CompanionEntry.GreenEyes, Nightwind, "Green Eyes", "Nightwind made certain the stranger could never rise. We left Vael whole after his death. Nightwind believes her father may have risen again. The stranger was no one she knew from Heartwood."),
        (CompanionEntry.LakeshireLead, Nightwind, "Another Elven Town", "In Lakeshire, Nightwind wondered if someone might remember the stranger’s black hair and green eyes."),
        (CompanionEntry.SisterNamed, Nightwind, "A Name After Fifty Years", "Thaelion remembered Lethiel, missing for more than fifty years. He sent us north to the tree village, where her brother still lives."),
        (CompanionEntry.LethielNote, Nightwind, "What She Left Behind", "Eranil told us his sister Lethiel left a note saying she had gone with the love of her life. Nightwind wondered if that was Vael. Why, then, did he keep Rainsong’s ring and letter?"),
        (CompanionEntry.VaelReturned, Nightwind, "A Familiar Voice", "Vael appeared in town and recognised both Nightwind and the Avatar who slew him."),
        (CompanionEntry.VaelTruth, Nightwind, "Whose Spell It Was", "Vael said Lethiel had enthralled and bitten him while he explored the ruins. He never knew the lover in her note. He could not leave her, even when Rainsong needed him."),
        (CompanionEntry.LastRequest, Nightwind, "Outside the Walls", "Vael asked his daughter for a final death. Nightwind agreed to go beyond the town with him."),
        (CompanionEntry.LastLight, Nightwind, "The Last Light", "We found a quiet place outside town. Nightwind asked us to stay beside her."),
        (CompanionEntry.VaelAtRest, Nightwind, "The Nick in the Ring", "Nightwind granted her father’s last request. He can rest now. She carries his ring and the memory of his hand around hers.")
    ];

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
        new(Merydwen, "Merydwen"), new(Grind, "Grind"), new(Wolfgang, "Wolfgang"), new(Rainsong, "Rainsong’s Letter"), new(Nightwind, "Nightwind"), new(Zevior, "Zevior"), new(Fujimoto, "Fujimoto"), new(RedMoon, "Red Moon")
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
        (Zevior, StoryDiscoveries.ZeviorRescued, "A Broken Wing",
            "I found Zevior in Ice Dungeon above the wyrm tracks. He'd found a copper leaf from a lost expedition's book, but the wyrm caught his wing. He's travelling with me. He asked for his old friend Merryn. She learnt to set gargoyle wings in Ter Mur, then returned home to Britannia. He thinks she still practises as a healer."),
        (Zevior, StoryDiscoveries.ZeviorTreated, "The Splint",
            "Merryn set the bone and fitted her old friend with a splint. She asked me to keep an eye on him, especially around inscriptions."),
        (Zevior, StoryDiscoveries.ZeviorDeparted, "Alone on the Ice",
            "I refused to help Zevior out of Ice Dungeon. He tucked the copper leaf inside his coat and set off alone. He will no longer travel with me."),
        (Wolfgang, StoryDiscoveries.MetWolfgang, "Met Wolfgang",
            "I met Wolfgang at the guard tower in Britain. He's one of Captain Geoffrey's young recruits. He's still finding his feet in the guard, but he's steady behind a shield."),
        (Rainsong, StoryDiscoveries.RainsongLetter, "A Light in the Window",
            "Vael carried a letter from Rainsong. She wished him well on his expedition to Yew and reminded him that two people were waiting for him at home. I wondered who the other one was."),
        (Rainsong, StoryDiscoveries.RainsongAbbey, "A Name at Empath Abbey",
            "Aldwyn, the mayor of Yew, knew neither name. He suggested asking at Empath Abbey, where the clerics remember the old families."),
        (Rainsong, StoryDiscoveries.RainsongFamily, "Sister Meriel’s Letter",
            "Sister Meriel remembered Rainsong. She had kept a candle burning for Vael for years and died without learning what became of him. Meriel gave me a recommendation for the mayor so I could reach their daughter, Nightwind, in Heartwood."),
        (Rainsong, StoryDiscoveries.RainsongPassage, "The Old Tree",
            "Aldwyn read Sister Meriel’s recommendation and gave me leave to enter Heartwood. He pointed me toward the passage in the old tree west of his house."),
        (Rainsong, StoryDiscoveries.RainsongRing, "Her Father’s Ring",
            "Nightwind remembered the nick in her father’s wedding ring. As a child she used to trace it while she sat on his knee. I left the ring with her."),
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
            if (bit < 64) recorded |= (StoryDiscoveries)(1UL << bit);
        if (topic.Id == Merydwen)
            return ReadMerydwen(topic, merydwen, now, (recorded & StoryDiscoveries.MetMerydwen) != 0);
        if (topic.Id == Grind)
            return ReadGrind(topic, grind);
        if ((recorded & CelesteMilestones) != 0)
            recorded |= StoryDiscoveries.MetCeleste;

        var entries = _discoveries.Where(entry => entry.Topic == topic.Id && (entry.Flag & recorded) != 0)
            // The meeting precedes existing entries even if it was recorded by a save upgrade.
            .Select(entry => (Entry: Discovery(entry.Flag, entry.Title, entry.Body),
                Rank: entry.Flag == StoryDiscoveries.MetCeleste ? -2 : Rank((byte)BitOperations.TrailingZeroCount((ulong)entry.Flag), order)))
            .Concat(CompanionEntries.Where(e => e.Topic == topic.Id && order.Contains((byte)e.Id))
                .Select(e => (Entry: new Entry("discovery-" + (byte)e.Id, e.Title, e.Body), Rank: Rank((byte)e.Id, order))))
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
            Zevior when Has(StoryDiscoveries.ZeviorDeparted) => (Status.Closed, ""),
            Zevior when Has(StoryDiscoveries.ZeviorTreated) => (Status.Completed, ""),
            Nightwind when order.Contains((byte)CompanionEntry.VaelAtRest) => (Status.Completed, ""),
            Nightwind when order.Contains((byte)CompanionEntry.LastLight) => (Status.Open, "Stay with Nightwind through her farewell."),
            Nightwind when order.Contains((byte)CompanionEntry.LastRequest) => (Status.Open, "Go outside town with Nightwind and Vael."),
            Nightwind when order.Contains((byte)CompanionEntry.VaelTruth) => (Status.Open, "Hear Vael’s request with Nightwind."),
            Nightwind when order.Contains((byte)CompanionEntry.VaelReturned) => (Status.Open, "Speak with Vael and Nightwind."),
            Nightwind when order.Contains((byte)CompanionEntry.LethielNote) => (Status.Open, ""),
            Nightwind when order.Contains((byte)CompanionEntry.SisterNamed) => (Status.Open, "Visit Lethiel’s brother in the tree village north of Lakeshire."),
            Nightwind when order.Contains((byte)CompanionEntry.LakeshireLead) => (Status.Open, "Ask around Lakeshire with Nightwind."),
            Nightwind when order.Contains((byte)CompanionEntry.GreenEyes) => (Status.Open, ""),
            Nightwind when order.Contains((byte)CompanionEntry.VampireFallen) => (Status.Open, "Speak with Nightwind in the coffin chamber."),
            Nightwind when order.Contains((byte)CompanionEntry.CoffinAwake) => (Status.Open, "Defeat the vampire with Nightwind."),
            Nightwind when order.Contains((byte)CompanionEntry.CoffinThread) => (Status.Open, "Examine the northeastern coffin together."),
            Nightwind when order.Contains((byte)CompanionEntry.CoffinAsh) => (Status.Open, "Search the southern coffin with Nightwind."),
            Nightwind when order.Contains((byte)CompanionEntry.VaelChamber) => (Status.Open, "Return with Nightwind to Vael’s burial chamber in the ruins near Yew."),
            Wolfgang when order.Contains((byte)CompanionEntry.WolfgangLeft) => (Status.Closed, ""),
            Wolfgang when order.Contains((byte)CompanionEntry.BessApprentice) => (Status.Completed, ""),
            Wolfgang when order.Contains((byte)CompanionEntry.ValveRestored) => (Status.Completed, ""),
            Wolfgang when order.Contains((byte)CompanionEntry.BessReturns) => (Status.Open, "Accompany Bess to Julia’s bench."),
            Wolfgang when order.Contains((byte)CompanionEntry.ValveEscape) => (Status.Open, "Return with Wolfgang to Julia in Britain or to Bess in the sewers."),
            Wolfgang when order.Contains((byte)CompanionEntry.ValveTaken) => (Status.Open, "Get clear of the house with Wolfgang."),
            Wolfgang when order.Contains((byte)CompanionEntry.ValveBuyer) => (Status.Open, "Approach the house near 1903, 2687 in northern Trinsic with Wolfgang."),
            Wolfgang when order.Contains((byte)CompanionEntry.SewerDirections) => (Status.Open, "Look for Bess in the northwestern guildroom with Wolfgang."),
            Wolfgang when order.Contains((byte)CompanionEntry.GuildPromise) => (Status.Open, "Enter the sewers beneath Britain with Wolfgang."),
            Wolfgang when order.Contains((byte)CompanionEntry.MissingValve) => (Status.Open, "Travel with Wolfgang and talk to him about Julia’s missing valve."),
            RedMoon when order.Contains((byte)CompanionEntry.IncubusHeart) => (Status.Completed, ""),
            RedMoon when order.Contains((byte)CompanionEntry.BloodChallenge) => (Status.Open, "Defeat Vareth with Red Moon in Blood."),
            RedMoon when order.Contains((byte)CompanionEntry.FoldedFanPact) => (Status.Open, "Take Red Moon to the Blood dungeon in Ilshenar."),
            RedMoon when order.Contains((byte)CompanionEntry.FoxConfided) => (Status.Open, "Face the Last Lantern together in the Fan Dancer Dojo."),
            RedMoon when order.Contains((byte)CompanionEntry.NinjaJoined) => (Status.Open, "Travel with Red Moon and speak to her as she comes to trust you."),
            Fujimoto when order.Contains((byte)CompanionEntry.ZentoAudience) => (Status.Completed, ""),
            Fujimoto when order.Contains((byte)CompanionEntry.SisterReturned) => (Status.Open, "Visit the siblings at court in Zento."),
            Fujimoto when order.Contains((byte)CompanionEntry.SisterUndercover) => (Status.Open, "Defeat the Last Lantern with Fujimoto in the Fan Dancer Dojo."),
            Fujimoto when order.Contains((byte)CompanionEntry.ShigemoriWitness) => (Status.Open, "Bring Fujimoto to the Fan Dancer Dojo and look for someone who knows about the assassinations."),
            Fujimoto when order.Contains((byte)CompanionEntry.FalseDaimyo) => (Status.Open, "Bring Fujimoto back to his friend Shigemori in Zento."),
            Fujimoto when order.Contains((byte)CompanionEntry.RetainerRecognised) => (Status.Open, "Go with Fujimoto to the arena at the end of the Citadel."),
            Fujimoto when order.Contains((byte)CompanionEntry.Letter) && !order.Contains((byte)CompanionEntry.RoninJoined) =>
                (Status.Open, "Bring Shigemori’s letter to Fujimoto on Isamu-Jima."),
            Zevior when Has(StoryDiscoveries.ZeviorRescued) => (Status.Open, "Look for Merryn among the healers of Britannia. Bring Zevior with you."),
            Celeste when Has(StoryDiscoveries.CelesteAbandoned) => (Status.Closed, ""),
            Celeste when Has(StoryDiscoveries.CelesteTrinsicReport) => (Status.Open, "Go to Trinsic with Celeste to report what we found."),
            Celeste when Has(StoryDiscoveries.CelesteWaiting) => (Status.Open, "Ask Ayila in Britain to send for Celeste."),
            Celeste when Has(StoryDiscoveries.CelesteDrake) && !Has(StoryDiscoveries.CelesteRescued) =>
                (Status.Open, "Look for Celeste’s equipment in Covetous."),
            Destard when Has(StoryDiscoveries.DestardAftermath) => (Status.Completed, ""),
            Rainsong when Has(StoryDiscoveries.RainsongRing) => (Status.Completed, ""),
            Rainsong when Has(StoryDiscoveries.RainsongPassage) => (Status.Open, "Take Vael’s wedding ring to Nightwind in Heartwood."),
            Rainsong when Has(StoryDiscoveries.RainsongFamily) => (Status.Open, "Take Sister Meriel’s recommendation to the mayor of Yew."),
            Rainsong when Has(StoryDiscoveries.RainsongAbbey) => (Status.Open, "Ask about Rainsong at Empath Abbey."),
            Rainsong => (Status.Open, "Ask the mayor of Yew about Rainsong’s letter."),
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

    /// <summary>
    /// Derives the 64-bit discovery mask from the canonical ordered list. Ids at or above 64 are
    /// ordered companion events with no mask bit and are ignored. Paired with
    /// <see cref="LegacyOrder"/> so the mask can never drift from the order.
    /// </summary>
    public static StoryDiscoveries MaskFromOrder(IReadOnlyList<byte> order)
    {
        var mask = StoryDiscoveries.None;
        if (order == null)
            return mask;
        for (int i = 0; i < order.Count; i++)
            if (order[i] < 64)
                mask |= (StoryDiscoveries)(1UL << order[i]);
        return mask;
    }

    /// <summary>
    /// Ensures every id present in <paramref name="mask"/> has an entry in the canonical ordered
    /// list, appending any missing ids in ascending order. Repairs legacy or partially migrated
    /// saves so deriving the mask from the order cannot lose a discovery.
    /// </summary>
    public static void ReconcileOrder(List<byte> order, StoryDiscoveries mask)
    {
        for (ulong bits = (ulong)mask; bits != 0; bits &= bits - 1)
        {
            byte bit = (byte)BitOperations.TrailingZeroCount(bits);
            if (!order.Contains(bit))
                order.Add(bit);
        }
    }

    private static int Rank(byte bit, IReadOnlyList<byte> order)
    {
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
