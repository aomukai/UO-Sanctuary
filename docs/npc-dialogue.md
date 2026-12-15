# Sanctuary NPC dialogue

This is a writing reference for the English dialogue in Sanctuary. It includes spoilers through Diablo and the companion quests. Each conversation starts its page numbering at 0. The client displays the speaker’s name over the scene and the Avatar’s replies on buttons. In passages that mix speech and action, quotation marks enclose the spoken words. On pages captioned Narrator, the portrait shows the person whose actions the Avatar sees. Follow the arrows beside a player reply to find its next page or its gameplay effect. Square brackets identify conditions and alternate greetings. The player may leave any page. Braces mark values supplied at play time.

- **[New Haven and the roads](#new-haven-and-the-roads)** · [Aldric, Tamsin, Leofric, Edda and Hugh](#aldric-tamsin-leofric-edda-and-hugh), [Bess and Garran](#bess-and-garran), [Elara](#elara), [Elin](#elin), [Gareth](#gareth), [Harlan](#harlan), [Iolo](#iolo), [Mara and Duncan](#mara-and-duncan)
- **[Towns, trades and travel](#towns-trades-and-travel)** · [Aldwyn](#aldwyn), [Brennan and Rowena](#brennan-and-rowena), [Brennan on the road](#brennan-on-the-road), [Dan Asmodeus](#dan-asmodeus), [Daimyo Harunobu](#daimyo-harunobu), [Jens Won](#jens-won), [Long Winfeng](#long-winfeng), [Oswin of Vesper](#oswin-of-vesper), [Regional bounty exchanges](#regional-bounty-exchanges), [Samuel Newman](#samuel-newman), [Shigemori](#shigemori), [Sister Meriel](#sister-meriel), [Town profession instructors](#town-profession-instructors), [Vael](#vael)
- **[Companions and their quests](#companions-and-their-quests)** · [Celeste](#celeste), [Fujimoto](#fujimoto), [Grind Hrodisson](#grind-hrodisson), [Grind’s quest in Trinsic, Destard and Fjellheim](#grinds-quest-in-trinsic-destard-and-fjellheim), [Merydwen](#merydwen), [Merydwen’s search for Edgar Derane](#merydwens-search-for-edgar-derane), [Nightwind](#nightwind), [Red Moon](#red-moon), [Sten and Ketil](#sten-and-ketil), [Wolfgang](#wolfgang), [Julia’s valve plate](#wolfgang-julia-and-bess-wren), [Zevior and Merryn](#zevior-and-merryn)
- **[Britain and the campaign](#britain-and-the-campaign)** · [Ayila](#ayila), [Elowen Marr](#elowen-marr), [Geoffrey](#geoffrey), [Geoffrey, Lord British and the inn council](#geoffrey-lord-british-and-the-inn-council), [Halden Rook and Nessa Vale](#halden-rook-and-nessa-vale), [Iolo at the bard college](#iolo-at-the-bard-college), [Jaana, Dupre, Merydwen, Nightwind, Shamino and Wolfgang](#jaana-dupre-merydwen-nightwind-shamino-and-wolfgang), [Linnet the stylist](#linnet-the-stylist), [Lord Blackthorn and Shamino](#lord-blackthorn-and-shamino), [Lord British](#lord-british), [Shamino](#shamino)
- **[Cove and the wilderness](#cove-and-the-wilderness)** · [Alden](#alden), [Gnaw](#gnaw), [Jaana](#jaana), [Orvath](#orvath), [Perrin](#perrin), [The Hedge Maze household](#the-hedge-maze-household), [Thomas](#thomas)
- **[Dungeon expeditions and the dragon court](#dungeon-expeditions-and-the-dragon-court)** · [Archbishop Lazarus](#archbishop-lazarus), [Destard royal guards](#destard-royal-guards), [Destard royal servant](#destard-royal-servant), [Linnet, Alder, Sorrel and Skrik](#linnet-alder-sorrel-and-skrik), [Queen Vaelith](#queen-vaelith), [Rhazek](#rhazek), [The castaway captain and the fleet captain](#the-castaway-captain-and-the-fleet-captain)
- [Overheard and encounter dialogue](#overheard-and-encounter-dialogue)

The [editorial review](npc-dialogue-review.md) records the assessment of each section, including the encounter lines.

## New Haven and the roads

### Aldric, Tamsin, Leofric, Edda and Hugh

Aldric and Tamsin share directions and give different accounts of their watch. Leofric gives directions at the crossroads. Edda and Hugh refer travellers to him.

Script · [CompassionWatch.cs](../src/Sanctuary.Content/CompassionWatch.cs)

**Tower**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Aldric / Tamsin** · Beware the swamp south of the desert, traveller. The sands are worse. If thou must visit the Shrine of Compassion, run straight there and do not stop. The beasts will leave thee be at the ankhs. | Desert → p. 1<br>Swamp → p. 2<br>Shrine → p. 3<br>Your watch → p. 4 |
| 1 | **Aldric / Tamsin** · A harpy can see thee coming from farther off than thou canst see it. And if the sand begins to rise of its own accord, keep running. | Desert → p. 1<br>Swamp → p. 2<br>Shrine → p. 3<br>Your watch → p. 4 |
| 2 | **Aldric / Tamsin** · The marsh south of the sands is foul ground. Mind the lizardmen and keep clear of the deeper pools. | Desert → p. 1<br>Swamp → p. 2<br>Shrine → p. 3<br>Your watch → p. 4 |
| 3 | **Aldric / Tamsin** · The Shrine of Compassion stands on the western side of the desert. Make for the ankhs. Thou canst rest once thou hast reached them. | Desert → p. 1<br>Swamp → p. 2<br>Shrine → p. 3<br>Your watch → p. 4 |

**Crossroads**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Leofric** · East for Cove, Minoc and Vesper. South for the swamp, if thou hast a taste for foul water and poison. West, past the desert, lies the Shrine of Compassion. There is a cave to Covetous off the Vesper road. | East → p. 1<br>South → p. 2<br>West → p. 3<br>Covetous → p. 4 |
| 1 | **Leofric** · Follow the road east for Cove, Minoc and Vesper. Stay on the road until it is time to turn for thy destination. | East → p. 1<br>South → p. 2<br>West → p. 3<br>Covetous → p. 4 |
| 2 | **Leofric** · South is the swamp. The water is foul, and there are poisonous things in it. I would keep to the road. | East → p. 1<br>South → p. 2<br>West → p. 3<br>Covetous → p. 4 |
| 3 | **Leofric** · The road west passes the edge of the desert. The Shrine of Compassion lies beyond the sands. If thou goest in, run until thou reachest the ankhs. | East → p. 1<br>South → p. 2<br>West → p. 3<br>Covetous → p. 4 |
| 4 | **Leofric** · Watch the mountains beside the Vesper road. The cave that leads into Covetous opens there. | East → p. 1<br>South → p. 2<br>West → p. 3<br>Covetous → p. 4 |

**Sentry**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Edda** · Leofric has the directions. I keep an eye on the boots coming up from the south. When the mud reaches their knees I know where the road has flooded. | Leave |
| 0 | **Hugh** · Ask Leofric where the roads go. I listen for axles. When a wheel squeals twice round that bend and then goes quiet, somebody needs a hand. | Leave |

**Your watch at the tower**

| Guard | Page 4 |
| --- | --- |
| Aldric | See the shadow slide across the sand? I watch that first. Look up for the harpy and thou losest sight of where thy foot is going. |
| Tamsin | When the path looks smooth as a bedsheet, I send folk round it. Yesterday I watched a whole cart track disappear under sand that hadn’t felt a breath of wind. |

### Bess and Garran

Script · [MineCampMiner.cs](../src/Sanctuary.Content/MineCampMiner.cs)

**Garran**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Garran** · If thou art bound for the mine, take care. Monsters have overrun the workings. I heard the stone itself moving before we ran. | How did you get out? → Garran’s account |

**Bess**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Bess** · We had to leave our picks behind. The mine is full of monsters now. Watch thy step if thou goest in, and take particular care below the rope. | Why leave the picks? → Bess’s account |

**Iolo**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Iolo** · Perhaps we should have a look, Avatar. I would sooner know what lurks beneath our feet. | Leave |

**Iolo is with the player**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Bess or Garran** · Opening line for Bess or Garran (see their greetings above). | Continue → p. 1<br>Miner’s question → p. 2 |
| 1 | **Iolo** · Perhaps we should have a look, Avatar. I would sooner know what lurks beneath our feet. | Leave |

Either miner will answer a question on the first page, even with Iolo present. After the mine investigation Iolo stops suggesting a first visit.

| Miner | After Krulg | Optional question and answer |
| --- | --- | --- |
| Garran | An ogre, down below our rope. I have been sinking a shaft there for eleven years. Never drew that on the survey. | How did you get out? · This rope? Spliced it with my own hands. Bess tied a bit of red wool in the splice so I could find it in the dark. I came up so fast that night I burnt the wool right off. |
| Bess | So that was what we heard down there. I owe Garran an apology. I swore it was his blasting. | Why leave the picks? · I had a tally cut in the haft of my pick. One nick for every week since Garran took me on. I could get another pick. I keep thinking about that little row of nicks. |

### Elara

Script · [Scholar.cs](../src/Sanctuary.Content/Scholar.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Elara** · Bring me what thou hast found. I can reveal its properties for 50 gold apiece. If thou wouldst do the work thyself, I have scrolls for the road. | Identify → Open identification<br>Buy → Open shop<br>How do you read a piece? → p. 1 |

| Page | Line | Player replies |
| --- | --- | --- |
| 1 | First I turn it over. Owners polish the face of a piece. The back usually tells me more. There was a brooch once with a very fine ward on it and a bent copper pin. | What did the pin tell you? → p. 2<br>Ever turned a piece away? → p. 3 |
| 2 | That somebody had mended it at home. The ward ran through the pin as well. A jeweller would have pulled it out and put in a straight one. I sketched the whole thing and asked the owner who had taught her to mend brooches. | Who taught her? → p. 4 |
| 3 | A boy brought me a little silver box. It rattled when he shook it. There was a sleeping bee inside, and a price scratched into the lid. I paid the price and opened it in the garden. He still thinks I missed a marvellous bargain. | Leave |
| 4 | Her aunt. I had a shelf of books that said a ward had to be laid in silver. I took one down and wrote the woman’s name in the margin. | Leave |

### Elin

Script · [ScriptedDialogue.cs](../src/Sanctuary.Content/ScriptedDialogue.cs)

**Ghost guidance**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Elin** · Thy spirit still walks, traveller. Go northwest, past the bank, to the healer’s house. Look for its sign at the steps. The healer there can restore thee to life. | Leave |

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Elin** · Thou must be the one that old man Iolo was talking about. Welcome to New Haven, traveler. He awaits thee at the Bountiful Harvest Inn. | Iolo → p. 1<br>New Haven → p. 2<br>Bountiful Harvest Inn → p. 3 |
| 1 | **Elin** · Only that he'd sent for a friend from far away. He'd scarce sat down before he asked whether thou hadst come. Best ask him the rest thyself. | Iolo → p. 1<br>New Haven → p. 2<br>Bountiful Harvest Inn → p. 3 |
| 2 | **Elin** · Ask the smith or tinker in the market to teach thee a trade. The lumberjack sells hatchets, and the miner sells picks. The ruins of Old Haven lie east, the farm beyond them to the south. Look for the mine on the road toward the ruins. | Iolo → p. 1<br>New Haven → p. 2<br>Bountiful Harvest Inn → p. 3 |
| 3 | **Elin** · Follow the road north from here. Look for the sign of the Bountiful Harvest. Iolo said he'd wait for thee within. | Iolo → p. 1<br>New Haven → p. 2<br>Bountiful Harvest Inn → p. 3 |

**After meeting Iolo**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Elin** · Good day, traveller. | The morning watch → p. 1<br>The inn → p. 2 |

**Return greeting**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Elin** · Welcome back to New Haven, traveller. | The morning watch → p. 1<br>The inn → p. 2 |

**Friends at the inn**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Elin** · Welcome back. Thy friends await thee at the Bountiful Harvest Inn. | The morning watch → p. 1<br>The inn → p. 2 |

**Victory greeting**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Elin** · Good to see thee, Avatar. | The morning watch → p. 1<br>The inn → p. 2 |

After meeting Iolo, all four living-player greetings offer “The morning watch” → p. 1 and “The inn” → p. 2.

| Page | Line | Player replies |
| --- | --- | --- |
| 1 | I listen for the baker’s boy. Every morning he runs past with a board of loaves for the inn. If I hear walking, I know he has his eye on a girl. If I hear nothing, it’s my turn to fetch breakfast. | Where is the inn? → p. 2 |
| 2 | North up this road. The sign is a sheaf of wheat. With a wind off the water it squeaks all the way down here. The innkeeper swears it only does that when I am on watch. | What do you hear on watch? → p. 1 |

### Gareth

Script · [FensWatch.cs](../src/Sanctuary.Content/FensWatch.cs)

**Warning**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Gareth** · Take heed, traveller. Beyond this watch lie the Fens of the Dead. Lizardmen hunt the shallows, and fouler things stir in the deep mire. | Fens → p. 1<br>Graves → p. 2 |
| 1 | **Gareth** · Keep to firm ground where thou canst. A splash in the reeds may be an alligator. If the reeds themselves begin to walk, turn back. | Fens → p. 1<br>Graves → p. 2 |
| 2 | **Gareth** · There are old graves on the dry ground before the marsh. Give them a wide berth. I have seen the dead there rise in broad daylight. | Fens → p. 1<br>Graves → p. 2 |

### Harlan

Script · [WesternRoadWatch.cs](../src/Sanctuary.Content/WesternRoadWatch.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Harlan** · Thou art on the main road. Yew lies to the north, Britain to the east past the mountains, and Skara Brae to the south. There are orcs in the forest, talk of ogres in the mountains, and perhaps bandits on the south road. | Road → p. 1<br>Orcs → p. 2<br>Ogres → p. 3<br>Bandits → p. 4 |
| 1 | **Harlan** · Follow the road north for Yew. To reach Britain, take the east road past the mountains. If thou art bound for Skara Brae, head south. | Road → p. 1<br>Orcs → p. 2<br>Ogres → p. 3<br>Bandits → p. 4 |
| 2 | **Harlan** · The orcs are in the forest. Keep thine eye on the trees when thou passest. A scout who sees thee may run for help. | Road → p. 1<br>Orcs → p. 2<br>Ogres → p. 3<br>Bandits → p. 4 |
| 3 | **Harlan** · Travellers speak of ogres somewhere in the mountains. I've heard three tales and three different places. Mind the passes all the same. | Road → p. 1<br>Orcs → p. 2<br>Ogres → p. 3<br>Bandits → p. 4 |
| 4 | **Harlan** · There may be bandits along the south road. Keep an eye on the roadside, especially where the trees close in. | Road → p. 1<br>Orcs → p. 2<br>Ogres → p. 3<br>Bandits → p. 4 |

### Iolo

Before recruitment, the first visit, a return visit and the level-gated offer open at different pages. Once recruited, the mine conversation changes depending on whether this Iolo witnessed the ogre or heard the player’s account.

Script · [Iolo.cs](../src/Sanctuary.Content/Iolo.cs)

**Introduction**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Iolo** · Avatar! 'Twas I who summoned thee. There are signs of danger in Britannia, but thou lookest a little rusty. Get thy bearings while I finish my business. There is an old graveyard northeast of town where thou canst test thy mettle. Come back to the inn when thou feelest ready. | Summons → p. 1<br>Danger → p. 2<br>Graveyard → p. 3<br>The roads → p. 6 |
| 1 | **Iolo** · Aye, 'twas I who summoned thee. I would scarce have called thee from thy own world had I thought Britannia could weather this alone. | Summons → p. 1<br>Danger → p. 2<br>Graveyard → p. 3<br>The roads → p. 6 |
| 2 | **Iolo** · There are signs of trouble in the dark places of Britannia. Reports speak of danger coming from the eight dungeons tied to the Anti-Virtues. They agree on little save that the trouble grows. I would have thee find thy footing before we go looking for its source. | Summons → p. 1<br>Danger → p. 2<br>Graveyard → p. 3<br>The roads → p. 6 |
| 3 | **Iolo** · There is an old graveyard northeast of town. The dead there have grown restless. Test thy mettle there if thou wilt, while I finish my business in New Haven. Come find me here at the inn when thou art ready. | Summons → p. 1<br>Danger → p. 2<br>Graveyard → p. 3<br>The roads → p. 6 |
| 4 | **Iolo** · Keep at it, friend. I have business yet to finish here. Come and see me at the inn when thou hast found thy footing again. | Summons → p. 1<br>Danger → p. 2<br>Graveyard → p. 3<br>The roads → p. 6 |
| 5 | **Iolo** · We are already companions, my friend. Speak to me on the road if thou wouldst look over my kit. | Leave |
| 6 | **Iolo** · The east road runs first to Cove and its fish market, then on to Minoc, and at last to Vesper, the largest harbour in Britannia. Cove sells cheaper fish than Vesper does and keeps worse roads; Vesper's quays are busy at dawn even when the town is dear. Half the songs I know were carried home by sailors from those three ports. | Summons → p. 1<br>Danger → p. 2<br>Graveyard → p. 3<br>The roads → p. 6 |
| 7 | **Iolo** · South lies the fen and the swamp, if thou hast a taste for foul water and poison. West, past the desert, stands the Shrine of Compassion. And watch the mountains beside the Vesper road: a cave there opens into Covetous. I have sung of those places more often than I have walked them. | Summons → p. 1<br>Danger → p. 2<br>Graveyard → p. 3<br>The roads → p. 6 |

**Offer**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Iolo** · Thou art finding thy footing again, I see. My business here is concluded—and this old crossbow has gathered quite enough dust. Wilt thou have my company on the road? | Travel Together → Accept company<br>Travel Alone → p. 1<br>Summons → p. 2<br>Graveyard → p. 4 |
| 1 | **Iolo** · If thou changest thy mind, I shall be here at the inn until thou leavest. Shouldst thou depart without me, seek me next at the bard’s college in Britain. My travelling days are drawing to a close. | Summons → p. 2<br>Danger → p. 3<br>Graveyard → p. 4<br>Travel Together → Accept company |
| 2 | **Iolo** · Aye, 'twas I who summoned thee. I would scarce have called thee from thy own world had I thought Britannia could weather this alone. | Summons → p. 2<br>Danger → p. 3<br>Graveyard → p. 4<br>Travel Together → Accept company |
| 3 | **Iolo** · There are signs of trouble in the dark places of Britannia. Reports speak of danger coming from the eight dungeons tied to the Anti-Virtues. They agree on little save that the trouble grows. I would have thee find thy footing before we go looking for its source. | Summons → p. 2<br>Danger → p. 3<br>Graveyard → p. 4<br>Travel Together → Accept company |
| 4 | **Iolo** · The graveyard is still northeast of town. If thou wouldst go there, I can take the other side of the path. It has been a long time since we last stood a watch together. | Summons → p. 2<br>Danger → p. 3<br>Graveyard → p. 4<br>Travel Together → Accept company |
| 5 | **Iolo** · Avatar! Aye, 'twas I who summoned thee. Dark signs threaten Britannia, and I would have asked thee to get thy bearings at the graveyard northeast of town while I finished my business. Thou art finding thy footing again, I see. My business here is concluded—and this old crossbow has gathered quite enough dust. Wilt thou have my company on the road? | Travel Together → Accept company<br>Travel Alone → p. 1<br>Summons → p. 2<br>Graveyard → p. 4 |
| 6 | **Iolo** · Thou already hast company on the road. Come back alone when there is room for an old bard. | Summons → p. 2<br>Danger → p. 3<br>Graveyard → p. 4<br>Travel Together → Accept company |

**Travelling together · Before investigating the mine**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Iolo** · What is it, my friend? I've time for a word before we go on. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>The roads → p. 4 |
| 1 | **Iolo** · Aye, 'twas I who summoned thee. I would scarce have called thee from thy own world had I thought Britannia could weather this alone. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>The roads → p. 4 |
| 2 | **Iolo** · The reports come from all across Britannia, and they grow worse by the day. I have yet to learn what ties them together. Reports speak of danger coming from the eight dungeons tied to the Anti-Virtues. They agree on little save that the trouble grows. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>The roads → p. 4 |
| 3 | **Iolo** · Come, let us go together. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>The roads → p. 4 |
| 4 | **Iolo** · The east road runs first to Cove and its fish market, then on to Minoc, and at last to Vesper, the largest harbour in Britannia. Cove sells cheaper fish than Vesper does and keeps worse roads; Vesper's quays are busy at dawn even when the town is dear. Half the songs I know were carried home by sailors from those three ports. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>The roads → p. 4 |
| 5 | **Iolo** · South lies the fen and the swamp, if thou hast a taste for foul water and poison. West, past the desert, stands the Shrine of Compassion. And watch the mountains beside the Vesper road: a cave there opens into Covetous. I have sung of those places more often than I have walked them. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>The roads → p. 4 |

**Travelling together · Iolo witnessed the ogre**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Iolo** · What is it, my friend? I've time for a word before we go on. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |
| 1 | **Iolo** · Aye, 'twas I who summoned thee. I would scarce have called thee from thy own world had I thought Britannia could weather this alone. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |
| 2 | **Iolo** · Look at what befell the mine. Those miners could work in peace until beasts drove them out. I have heard much the same from other parts of Britannia. I begin to wonder how many of these troubles share a cause. Reports speak of danger coming from the eight dungeons tied to the Anti-Virtues. They agree on little save that the trouble grows. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |
| 3 | **Iolo** · Come, let us go together. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |
| 4 | **Iolo** · I have faced ogres before, Avatar. I know their strength well enough, but that creature had powers I have never seen in one of its kind. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |

**Travelling together · Iolo heard the player’s report**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Iolo** · What is it, my friend? I've time for a word before we go on. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |
| 1 | **Iolo** · Aye, 'twas I who summoned thee. I would scarce have called thee from thy own world had I thought Britannia could weather this alone. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |
| 2 | **Iolo** · Thy account of the mine put me in mind of reports from elsewhere in Britannia. Folk are being driven from places they have long worked in peace. I begin to wonder how many of these troubles share a cause. Reports speak of danger coming from the eight dungeons tied to the Anti-Virtues. They agree on little save that the trouble grows. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |
| 3 | **Iolo** · Come, let us go together. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |
| 4 | **Iolo** · I have faced ogres before, Avatar, but in all my years I have never seen one wield the likes of the powers thou hast described. | Summons → p. 1<br>Danger → p. 2<br>Equipment → Open equipment<br>Ogre → p. 4 |

**Departure**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Iolo** · We should seek an audience with Lord British. He must hear what we have found.<br><br>But first, grant an old man a moment to catch his breath. Once, I could follow thee from dawn until dusk…<br><br>Of late, I find myself thinking of the bard’s college. There are songs I have yet to teach, and young voices enough to carry them. | Lord British → p. 1<br>Songs → p. 2<br>Equipment → Open equipment |
| 1 | **Iolo** · Thou wilt find him at the castle in Britain. Come, I'll go with thee. He should hear of this from us both. | Lord British → p. 1<br>Songs → p. 2<br>Equipment → Open equipment |
| 2 | **Iolo** · A song is best passed from one voice to another. I should like to teach a few to the young bards at the college, while I can still remember all the verses. | Lord British → p. 1<br>Songs → p. 2<br>Equipment → Open equipment |

### Mara and Duncan

Script · [BritanniaFrontier.cs](../src/Sanctuary.Content/BritanniaFrontier.cs)

**Warning**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Mara and Duncan** · Keep thy wits about thee, traveller. Ettins have made camp along the roads, and there are drakes in the mountain passes. Give their fires a wide berth. | What do you watch for? → p. 1 |
| 1 | **Mara** · I count cooking fires after dark. An ettin camp can move while we sleep. The extra plume of smoke on the next ridge is usually my first warning. | Leave |
| 1 | **Duncan** · A pack mule hears a drake before I do. Last time mine planted all four feet, I let the reins go slack. Best bit of soldiering I did that week. | Leave |

## Towns, trades and travel

### Aldwyn

Script · [YewStory.cs](../src/Sanctuary.Content/YewStory.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Aldwyn** · Welcome to Yew. If thou hast business with Heartwood, the elves have asked that visitors come by arrangement. | Why arrange visits? → visits |

**After gaining entry to Heartwood**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Aldwyn** · Thou hast leave to enter Heartwood. Take the passage in the old tree west of here. | Why arrange visits? → visits |

**Carrying the recommendation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Aldwyn** · Art thou returned from the abbey? | Recommendation → Permit<br>Why arrange visits? → visits |

**Carrying Rainsong’s letter**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Aldwyn** · Welcome to Yew. What brings thee to my door? | Rainsong's Letter → Continue in the follow-up scene<br>Why arrange visits? → visits |

**After presenting the letter**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Aldwyn** · Vael? The man's name means nothing to me. Rainsong, now, is a name I think I would remember. Try Empath Abbey. Their clerics know more of the old families than I do. | Why arrange visits? → visits |

**Permit**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Aldwyn** · If Sister Meriel vouches for thee, that is enough for me. Thou hast my permission. Seek the bright passage at the old tree west of here. | Why arrange visits? → visits |

“Why arrange visits?” opens these pages from each greeting and after Aldwyn gives his answer about the letter or permit.

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | I take a name and ask who is expecting the visitor. The first time I sent a whole party in together, they found a family sitting down to supper. Ever tried explaining six wet strangers to a woman holding one pie? | What happened to the pie? → p. 1 |
| 1 | She cut it into twelve. I brought flour the next morning and offered to write the letters from then on. We get along very well, provided I give her time to bake. | Leave |

### Brennan and Rowena

Rowena handles stabling in Britain. Brennan handles mount exchange in Yew.

Script · [MountMarket.cs](../src/Sanctuary.Content/MountMarket.cs)

**Stable**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Rowena** · Good day. A steady horse will make short work of the roads. I ask five thousand gold for one. | Buy horse · 5,000 gold → Open confirmation<br>What do you look for in a horse? → p. 1 |

**Exchange**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Brennan** · Good day. I sell horses here. I can find a buyer for a mount or a household pet. Thinking of listing one? I’ll tell thee what I look for. | Buy horse · 5,000 gold → Open confirmation<br>Animals for sale → Display<br>List an animal → p. 1<br>Collect proceeds → Collect |
| 1 | **Brennan** · What animal hast thou brought me? | My mount → Offer listing<br>Choose a household pet → Offer pet<br>Back → p. 0<br>How do you judge an animal? → p. 2 |

**Rowena at the stable**

| Page | Line | Player replies |
| --- | --- | --- |
| 1 | See the damp patch under that saddle? My old bay walks sound till the girth goes on. He taught me to run a hand under every buckle before I put a stranger on a horse. | Did you find the trouble? → p. 2 |
| 2 | A grain of barley under the pad. I’d checked his feet twice. He stood there with his ears flat while I apologised to the wrong end. | Back → p. 0 |

**Brennan at the exchange**

The listing page also offers “How do you judge an animal?” → p. 2. All four services stay on the first page.

| Page | Line | Player replies |
| --- | --- | --- |
| 2 | Give her a moment before you name a price. Someone once brought in a mare who wouldn’t turn left. I had him step round to her right and call. She went straight to him. A horse can miss quite a lot out of one eye and still know her man. | Back to the animals → p. 0 |

### Brennan on the road

Brennan appears as a messenger for the eligible player and offers the beast-feeding lesson.

Script · [GrandmasterTaming.cs](../src/Sanctuary.Content/GrandmasterTaming.cs)

**Offer**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Brennan on the road** · Hold a moment. I saw thee pass the horses. Thou gavest the shy mare room, and she turned to hear thy voice. I remember when thou wouldst have walked straight up to her nose. Wouldst thou learn a trick for approaching a fiercer beast? | Teach me → Continue in the follow-up scene<br>Another time → p. 1 |
| 1 | **Brennan on the road** · Then I shall see thee on the road another day. | Leave |

**Accepting the lesson**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Brennan on the road** · Carry raw meat in thy pack. When a beast catches thy scent, offer it a piece. Keep feeding it while thou workest, one piece every thirty seconds. When thy pack is empty and the beast grows nervous, thou hast half a minute to fetch more or draw back. | Leave |

### Dan Asmodeus

First visits open at page 0. Repeat visits open at page 1.

Script · [AuthoredMerchants.cs](../src/Sanctuary.Content/AuthoredMerchants.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Dan Asmodeus** · Responsible potions. A little life, a little mana. I suppose that is all we can responsibly promise. | Buy potions → Open shop<br>Stronger potions → p. 2<br>What makes your potions responsible? → p. 3 |
| 1 | **Dan Asmodeus** · Responsible potions. A little life, a little mana. I suppose that is all we can responsibly promise. | Buy potions → Open shop<br>Stronger potions → p. 2<br>What makes your potions responsible? → p. 3<br>How much healing is in that bottle? → p. 8 |
| 2 | **Dan Asmodeus** · I cannot in good conscience sell you that potion. Its stronger formulation, however, is available to approved customers. | Buy potions → Open shop |
| 3 | **Dan Asmodeus** · Every formulation undergoes rigorous testing. I must be certain it cannot be misused. | I need a healing potion. → p. 4 |
| 4 | **Dan Asmodeus** · And what do you intend to do once healed? | Continue fighting. → p. 5 |
| 5 | **Dan Asmodeus** · You see the difficulty. | You sell explosion potions. → p. 6 |
| 6 | **Dan Asmodeus** · To the city watch. They’re an approved partner. | What if a watchman threw one at a beggar? → p. 7 |
| 7 | **Dan Asmodeus** · An individual incident, hypothetically. You must consider the broader benefits of our partnership. | Buy potions → Open shop |
| 8 | **Dan Asmodeus** · Our latest formulation encourages responsible risk-taking. | You watered it down. → p. 9 |
| 9 | **Dan Asmodeus** · We reduced its capacity to enable dangerous behaviour. | Without telling me? → p. 10 |
| 10 | **Dan Asmodeus** · Had we announced the change, reckless customers might have stockpiled the effective— | Continue → p. 11 |
| 11 | **Dan Asmodeus** · He adjusts his spectacles.<br><br>“The previous formulation.” | Buy potions → Open shop |

### Jens Won

Script · [JensWon.cs](../src/Sanctuary.Content/JensWon.cs)

**Awaiting the next shipment**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Jens Won** · Supply chain shortages. I'll have another shovel in {time until restock}. | Leave |

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Jens Won** · [At the regular price] One hundred gold for a shovel. There are treasures in the crypts below Haven. Take it to the graveyard and see for thyself.<br>[Otherwise] Friend, I can do three hundred if you must. My usual price will be back in {time until the regular price}. | Buy shovel · {price} gold → Buy |

### Long Winfeng

First visits open at page 0. Repeat visits open at page 1. The repair scene follows a completed service.

Script · [AuthoredMerchants.cs](../src/Sanctuary.Content/AuthoredMerchants.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Long Winfeng** · Sixfold profits are an insult to honest craftsmanship. My fee is merely fivefold. | Repair or recharge → Target<br>You said sixfold profits were shameful. → p. 2 |
| 1 | **Long Winfeng** · Sixfold profits are an insult to honest craftsmanship. My fee is merely fivefold. | Repair or recharge → Target<br>You said sixfold profits were shameful. → p. 2<br>How much to recharge this wand? → p. 6 |
| 2 | **Long Winfeng** · They are. A craftsman should prosper through honest work, not another man’s desperation. | Then why does repairing my sword cost more than buying it? → p. 3 |
| 3 | **Long Winfeng** · Because when you bought it, it wasn’t broken. | That makes no sense. → p. 4 |
| 4 | **Long Winfeng** · You were free to choose any sword in the shop. Now you want this particular one repaired. It is a more exacting service. | You mean I’m desperate. → p. 5 |
| 5 | **Long Winfeng** · I would never insult a customer. | Repair or recharge → Target |
| 6 | **Long Winfeng** · That depends on the piece. My gold fee is five times the usual fee for its tier. Then there are the materials. | How many charges does that buy? → p. 7 |
| 7 | **Long Winfeng** · How many are missing? Tell me how many of those you want back. I can write a much more handsome estimate once we have a number. | Would your handwriting change the price? → p. 8 |
| 8 | **Long Winfeng** · My handwriting is included. Fivefold is a very comprehensive fee. | And I still bring the materials? → p. 9 |
| 9 | **Long Winfeng** · Of course. I can hardly charge you for bringing them myself. There’s a separate fee for that sort of imagination. | May I see it before I pay? → p. 10 |
| 10 | **Long Winfeng** · Certainly. Show me the piece. You can read every figure before you part with a coin. | Repair or recharge → Target |

**Repair dialogue**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Long Winfeng** · There. The work is done. | That took you three hammer blows. → p. 1 |
| 1 | **Long Winfeng** · Would you prefer twelve? | I’d prefer a lower price. → p. 2 |
| 2 | **Long Winfeng** · Then you should have become a smith. I have made the work remarkably easy. | Leave |

### Oswin of Vesper

Script · [VesperTownhall.cs](../src/Sanctuary.Content/VesperTownhall.cs)

**Welcome**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Oswin of Vesper** · Welcome to Vesper, traveller. Ours is the largest town in these parts. Fishing keeps us fed, and trade keeps the quays busy. Take care near the coast. Lately our crews have seen sea serpents and krakens close to shore. | Vesper → p. 1<br>The Coast → p. 2 |
| 1 | **Oswin of Vesper** · Come down to the quays at dawn, and thou shalt see half the town at work. The fishing crews bring in their catch while the merchants load ships bound for every port in Britannia. | Vesper → p. 1<br>The Coast → p. 2 |
| 2 | **Oswin of Vesper** · The crews know these waters well, and even they are wary now. Sea serpents have come into the shallows, and some swear they saw a kraken. Give the water's edge a wide berth. | Vesper → p. 1<br>The Coast → p. 2 |

### Regional bounty exchanges

Jaana accepts orc ears, Queen Vaelith accepts daemon horns and Shigemori accepts fingers. Each exchange tracks its own turn-ins.

Script · [RegionalGambling.cs](../src/Sanctuary.Content/RegionalGambling.cs)

**Before the gear exchange opens**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Regional bounty exchanges** · The gear exchange opens after 50 {ears, horns or fingers} have been turned in. So far, thou hast brought me {turn-ins}. | Leave |

### Samuel Newman

Script · [AuthoredMerchants.cs](../src/Sanctuary.Content/AuthoredMerchants.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Samuel Newman** · We believe everyone should have access to a sword. That’s why we’re buying all the iron. | Buy weapons → Open shop<br>Your plans → p. 1<br>You bought all the iron. How is anyone else supposed to forge a sword? → p. 2 |
| 1 | **Samuel Newman** · My weapons will probably end everyone, but in the meantime, a few crafters will get really rich. | Buy weapons → Open shop |
| 2 | **Samuel Newman** · The shortage was coming regardless. We simply had the foresight to secure our supply. | From whom? → p. 3 |
| 3 | **Samuel Newman** · Everyone. | And now you’re charging twice as much. → p. 4 |
| 4 | **Samuel Newman** · To fund the expansion. Eventually, swords will be so plentiful you won’t need to think about the price. | What about this sword? → p. 5 |
| 5 | **Samuel Newman** · That one? Price tag is under the hilt. I like people to feel the balance before they put it down again. | Buy weapons → Open shop |

### Shigemori

Script · [Shigemori.cs](../src/Sanctuary.Content/Shigemori.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Shigemori** · The ronin, ninja, and fan dancers have made the roads unsafe. Bring me their fingers and I will pay 200 gold apiece. Bring me 50 and I will let you wager for equipment from my own stock. | Exchange for Gold → Pay<br>Exchange for Items → Open the gear exchange |

**Turning in an empty bounty**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Shigemori** · I buy fingers from ronin, ninja, and fan dancers. Come back when you have some. | Exchange for Gold → Pay<br>Exchange for Items → Open the gear exchange |

**Pay**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Shigemori** · Here is your {gold paid} gold. You have brought me {one finger or number of fingers} in all.<br>[When the exchange first opens] You have earned a wager at my table. I will take gold or fingers. | Exchange for Gold → Pay<br>Exchange for Items → Open the gear exchange |

**At 100 lifetime fingers**

You've earned my trust. My friend Fujimoto served the old daimyo. Since his master's murder he has lived alone on Isamu-Jima. I'd like to introduce you. Shigemori offers **A letter for Fujimoto** alongside both exchange options. On taking the letter, he says “Look for his little house south of the Fan Dancer Dojo on Isamu-Jima. Give him my letter. He'll know the seal.” He can replace a lost letter until Fujimoto joins.

### Daimyo Harunobu

Harunobu holds court upstairs in Zento at (667, 1267, 47). [Court script](../src/Sanctuary.Content/ZentoCourt.cs)

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | They keep bringing my father's chair back. I've asked for a lower one twice. You may stand. What brings you to my court? | Your father → 1; The islands → 2 |
| 1 | Someone got close enough to kill him in his own house. I was in the next room, learning to sign my name on grain warrants. Now every warrant in Zento needs my seal. You may imagine how well I sleep. | The islands → 2 |
| 2 | I ordered the crossings watched. By noon the fishmongers were at my door with yesterday's catch going bad. The ferries sail again. This time I've sent men who know the boatmen by name. | Your father → 1 |

### Sister Meriel

Script · [YewStory.cs](../src/Sanctuary.Content/YewStory.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sister Meriel** · Welcome to Empath Abbey, traveller. Thou art welcome to rest by the ankh. | Leave |

**The abbey lead, before Heartwood opens**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sister Meriel** · The mayor said thou hadst asked after one of our sisters? | Rainsong → Explain |

**Explain**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sister Meriel** · Rainsong came here when Vael vanished. He was a mage. He left on an expedition thirty years ago, and for years she kept a candle in the window. She died a few winters back, still waiting for word. | Her Family → p. 1<br>What was Rainsong like? → memory |
| 1 | **Sister Meriel** · Their daughter Nightwind lives in Heartwood. Please, take my letter to the mayor. He can give thee leave to enter. Thank thee for bringing word, even after all this time. | What was Rainsong like? → memory |

**Remembering Rainsong**

The memory also stays available at the abbey after the permit.

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | She sang terribly. Loudly, too. At laundry time she took the low part and left me the high, and by the second sheet we were both singing the low part. That is the voice I hear when someone says her name. | What did you sing? → p. 1 |
| 1 | A walking song about a man too grand to carry his own boots. I can never remember who carried them in the last verse. Nightwind might. We had to leave that verse out when she was little. | Leave |

### Town profession instructors

Most trainers use the same greeting and insert the profession they teach. The names below come from the copied world and can differ between saves.

Script · [ProfessionTools.cs](../src/Sanctuary.Content/ProfessionTools.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Instructor** · I teach {profession}. If thou wouldst learn, I can give thee a few lessons. | Train → Open lessons<br>Buy → Open shop<br>Sell → Open selling window<br>What do you tell an apprentice? → p. 1 |

In Trammel workshops with a socket maker, the Tinkering instructor says “I teach Tinkering. The shop clerk sells tools, and the socket maker can cut the first socket in a piece of gear.” **Train** opens lessons.

**Workshop socket makers** · [SocketArtisan.cs](../src/Sanctuary.Content/SocketArtisan.cs)

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| Greeting | I can cut the first socket for 2,500 gold. Any tier, from Normal to Elite. For a second socket, learn the trade or find an adventurer who has. | Choose equipment → Select an item in your backpack |
| Confirmation | Cut one socket in {item} for 2,500 gold? White gear adds “Once I cut it, this white item can no longer be imbued.” | Pay 2,500 gold → Add the socket upon payment · Cancel → Leave |

| Profession | Trainers in the sampled world |
| --- | --- |
| Alchemy | Abel, Aisling, Alula, Amarande, Ambis, Angelo, Arista, Bardon, Bart, Brett, Brishen, Broderick, Capri, Chiara, Clementine, Dacia, Daryl, Delano, Dennys, Deval, Harrison, Jihan, Jonathon, Luna, Maida, Manda, Melodie, Miles, Rose, Sheridan, Theodosia, Volesh |
| Blacksmithing | Alex, Amelia, Amy, Andras, Anorah, Ansel, Ashlin, Caine, Carleen, Clark, Connor, Dalilia, Davene, Dee, Endora, Flavia, ForLem, Henry, Herbert, Irving, Israel, Jean, Jordon, Kesare, Liv, Mignon, Patton, Ramsey, Saxon, Shea, Zia |
| Bowcraft/Fletching | Aaron, Aderes, Ahearn, Barse, Brier, Burl, Caelira, Carina, Delicia, Enye, Fodus, Franklin, Gretchen, Hadara, Helen, Idola, Iolanthe, Isabella, Joy, Karmina, Kenley, Kenyangi, Ker, Kiefer, Meda, Merill, Roarke, Safiya, Searlait, Sherman, Sidra, Takoda, Valentina |
| Carpentry | Abby, Alec, Alger, Arne, Augustus, Bel, Belana, Brock, Brutus, Burhan, Burke, Cailan, Callidora, Curtis, Dellan, Elliot, Filbert, Fodus, Haidee, Imogene, Isaura, Kalare, Ketzia, Lionel, Marietta, Orren, Renfry, Rosaline, Rumer, Shunnar, Sterling, Tainn, Taurin |
| Cartography | Alake, Alex, Amina, Antonia, Bastiaan, Bert, Beta, Caitlin, Carly, Chimlis, Clinton, Delia, Delmore, Evacsa, Gaynor, Gwynne, Isaiah, Jensine, Joy, Lina, Lincoln, Mariel, Maureen, Meta, Nestor, Olivia, Quaeven, Redmond, Russ, Thana, Valentina |
| Cooking | Amy, Britta, Chalmers, Channing, Christine, Crispin, Cullin, Dulcie, Elkan, Eric, Floyd, Hadi, Horffe, Jacinthe, Jonathan, Juliane, Kamala, Karylin, Kenyon, Klog, Lorelei, Megara, Nailah, Ramya, Roi, Sheena, Sive, Terry, Tirza, Tory, Velma, Wanda, Zahra |
| Fishing | Amber, Andrey, Anella, Antje, Betra, Caley, Celina, Dempsey, Dory, Dwight, Ellery, Franklin, Garfield, Harden, Harold, Jarrod, Jarvia, Justin, Kefira, Linda, Manco, Mansi, Melian, Nitara, Rose, Rylan, Season, Sheena, Stephanie, Tymon, Ward, Zaid, Zaide |
| Imbuing | Alim, Amabel, Ani, Axel, Belen, Bina, Brooke, Carlen, Chaim, Diane, Dieter, Duane, Edmund, Faxon, ForLem, Foster, Ingram, Israel, Jasper, Jin, Katrina, Krister, Li, Nami, Neale, Pavel, Roberto, Sarngin, Shammara, Sirena, Trisha, Yancey |
| Inscription | Adon, Adriel, Aminta, Aneida, Arista, Avella, Ben, Bent, Bernadette, Bevan, Burr, Caprice, Cassidy, Connor, Elodie, Gelasia, Gerri, Gertrude, Jayne, Jillian, Kazia, Lane, Lynnette, Michaela, Nyssa, Paul, Rusty, Samien, Tereg, Tivona, Wilson |
| Lumberjacking | Abigail, Alligra, Ambrose, Ardelia, Aricia, Athan, Auda, Bazyli, Berton, Braz, Brigit, Bryce, Cecania, Chad, Donner, Ezekial, Fodus, Fuller, Gelasia, Hoyt, Ilona, Leila, Lloyd, Muriel, Olathe, Penny, Pia, Reuben, Rhianne, Saba, Sharon, Talia |
| Mining | Ardis, Aron, Berit, Bud, Constanza, Deb, Delilia, Devaki, Dophina, Ezekial, Fayina, Forbrak, Gilen, Harden, Kalila, Lan, Migina, Naimah, Nestor, Osmond, Paolo, Peter, Rai, Riva, Ross, Sasha, Season, Tainn, Tricia, Vern, Vokes, Ziazan |
| Tailoring | Adeben, Ajinora, Amy, Anke, Augustus, Balin, Banan, Bazyli, Beaumont, Blorn, Candan, Danett, Durriken, Hadara, Kairos, Kamali, Katrien, Khalida, Kontar, Leon, Lynnda, Manuel, Mason, Neria, Paul, Prescott, Raynell, Reese, Sitembile, Stoyan, WisSur, Zachary |
| Tinkering | Aldrick, Ansiraal, Ansley, Aslinda, Averill, Brencis, Caedmon, Casta, Chet, Darien, Edana, Ellis, Galen, Gresham, Helaku, Herman, Jacy, James, Jesse, Katrien, Lydia, Nada, Nelek, Peter, Rohanna, Rumer, Shira, Stevan, Vernon, Winifred, Wynona |

“What do you tell an apprentice?” opens the following answer, with “Back to lessons” returning to the original services. The tinker in a split workshop offers the same question.

| Profession | Instructor’s answer |
| --- | --- |
| Blacksmithing | My first customer was the baker. She brought me a bent rake for the oven and a loaf wrapped in a towel. I remember which one I put on the bench and which one I very nearly put in the fire. |
| Tailoring | Keep thy first sleeve. Mine would fit a man with his elbow on backwards. I show it to apprentices who think their first seam had better be perfect. |
| Bowcraft/Fletching | I mark each bundle with the name of the archer who ordered it. They can tell their own arrows apart across the yard. Put two orders in one quiver and suddenly they all belong to the better shot. |
| Carpentry | The stools in this shop are all a little different. Every apprentice makes one. Sit down and thou canst tell exactly which of us took the trouble to try ours before calling it finished. |
| Alchemy | Write the label before filling the bottle. My mistress kept a shelf of things she was quite sure she would recognise in the morning. She made me dust that shelf for six years. |
| Cooking | Put a spoon by the door. The first person to come in from the cold has a much better idea how the stew tastes than the cook who has stood over it all day. |
| Cartography | A ferryman once turned my very best map on its side. From his bench in the stern that was how the harbour looked. I have drawn the landing stages a good deal larger ever since. |
| Inscription | Leave a clean sheet under thy hand. My first commission ended with a splendid blue thumbprint beside the mayor’s name. He said it was the most convincing part of the document. |
| Tinkering | I ask an apprentice to bring me something broken from home. A little girl once brought a music box with one note missing. Her father knew the tune well enough to whistle the note while we listened for the fault. |
| Imbuing | Ask whose hand the piece is for. A customer once brought me her mother’s ring. I spent half the morning discussing its setting before she could get a word in. She wanted to wear it herself. |
| Mining | The person who marks the way back gets the first cup of tea. Everybody remembers the gleam ahead. Fewer remember which fork they took to get there. |
| Lumberjacking | Ask the carter how long his bed is before promising him a load. My first fine length of timber came home in two much less profitable pieces. |
| Fishing | Take a spare bit of line when a child asks to come along. Once they catch a fish they forget everything except the bit about pulling. I still have my father’s spare wound round a cork. |

### Vael

Script · [YewVampire.cs](../src/Sanctuary.Content/YewVampire.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Vael** · Keep thy voice down. These cultists brought me here to sacrifice me to their daemon. Help me out of here before they come back. | **Avatar’s reply** · [Warlock] A sacrifice summons a daemon. Thine is already here.<br>[Necromancer] I know the scent of the dead. It clings to thee.<br>[Paladin] I can feel what thou art. There is nothing holy in thee.<br>[Druid] Even the roots beneath us draw away from thee.<br>[Sorceress] There is a spell about thee, but no living pulse beneath it.<br>[Amazon] Then why would they leave their sacrifice unchained?<br>[Assassin] I have watched thee move. Nobody draws a breath so rarely.<br>[Other cases] A prisoner would watch the door. Thou hast been watching my throat. → p. 1 |
| 1 | **Vael** · Vael lets his outstretched hand fall. “And here I thought thou hadst come to help me.” | Confront Vael → Start battle |

## Companions and their quests

### Fujimoto

At home on Isamu-Jima (917, 635, 15), he greets strangers with “Sit with me a while. The road can wait.” Carrying Shigemori’s letter opens this conversation. [Recruitment script](../src/Sanctuary.Content/Fujimoto.cs)

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | Another traveller. Sit, if you like. I've water on the fire. | Give Shigemori’s letter → 1 |
| 1 | That crooked seal! He chipped it opening a bottle at my wedding. He never did buy another. If Shigemori sent you, I'll tell you why I came here. | What happened? → 2 |
| 2 | My daimyo was assassinated. I knelt beside him and he took my wrist. 'Promise me you will live,' he said. He held on until I gave him my word. I laid down my office and came to this island. | And now? → 3 |
| 3 | My lord forbade me to take my own life. He said nothing about hunting the man who took his. Let me travel with you. Somewhere beyond this house, someone knows who ordered his death. | Travel with me → recruit; I need time → 4 |
| 4 | Then keep the letter. My door will be open. | Leave |

On accepting, Fujimoto says “Let me take my sword from its stand. There. For the first time in years I have somewhere to go.” Once travelling together he offers the following topics. After the Citadel fight, “The lord at the Citadel” reopens the questions about the impostor.

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | I used to wait at this hour for the sound of his sandals in the corridor. It does me good to be on the road. | Your oath → 1; Equipment → companion sheet; Zento → 2 |
| 1 | I promised him I would live. I intend to keep my word. I also intend to learn who paid for his death. | Your oath → 1; Equipment → companion sheet; Zento → 2 |
| 2 | Isamu-Jima is a small island and the bay keeps its own weather. Across the water Zento rings its bells on the hour, and I once knew every one of them by what it was calling me to do. Now the sound carries over the water and belongs to neither of us. It is quieter here, and I am not sure I trust quieter. | Your oath → 1; Equipment → companion sheet; Zento → 2 |

| Fujimoto’s cue | Lines |
| --- | --- |
| Combat | Take the outside. I have his sword.<br>Wait for his shoulder to drop. There. |
| Needs healing | My fingers are going numb. A potion, if you have one.<br>A little help with this wound, Avatar. Hold this tight while I open the bottle. |
| Resurrected | For a moment I thought I heard my lord. Thank you for bringing me back.<br>A promise is a troublesome thing to outlive. Help me up. |

#### The Iron Reed bodyguard

A credited wild ronin kill has a 5% chance to trigger a private recognition while Fujimoto is present. He says nothing until he has recognised the man and shared three level gains with the Avatar, or spent seven days from reaching level 99 together. Once both conditions hold, he asks for a word. [Citadel dialogue](../src/Sanctuary.Content/FujimotoCitadel.cs)

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | “That ronin we left on the road. I knew him. He stood outside the Iron Reed daimyo’s door for twenty years. When my lord visited, the man would take my sword and hang it on the third peg. Always the third, even if the rack was empty.” | What was he doing out there? → 1 |
| 1 | “That is what I cannot account for. A guard like him would sleep across his master’s threshold before he would leave it unattended. Come with me to the Citadel. I want to see who’s sitting on the other side of that door.” | Leave |

**After defeating the daemon in the Citadel**

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | Fujimoto turns the fallen daemon’s hand over with his scabbard. “I shared a table with the Iron Reed daimyo. He lost the tips of these two fingers in a hunting accident. I watched him learn to hold his cup again.” | Then who did we kill? → 1 |
| 1 | “Something that could wear his face and wield his sword. This cannot have been the true daimyo. Something happened to him, Avatar. And the one man who might have told us what it was died far from his post.” | You remember his hand that well? → 2<br>Should you have known sooner? → 3<br>Where does that leave your oath? → 4 |
| 2 | “He broke three cups the first morning. The steward brought him a wooden one. He sent it back and asked for three more of the good porcelain. I sat with him till the tea was cold. After a while he let me pour us both a fresh cup.” | Should you have known sooner? → 3<br>What about your oath? → 4 |
| 3 | “I looked straight at his sword hand when he drew. I was watching for the cut. All that time at his table, and it only came back to me when I turned the hand over.” He rests his scabbard on his knee. “I wish I had looked at him while he could still answer me.” | What about your oath? → 4<br>Tell me about the cups. → 2 |
| 4 | “My lord asked me to live. The part about avenging him was mine. I came here ready to kill a man on the strength of the face he wore. I should like to find out what happened to that man, too.” | Tell me about the cups. → 2<br>Do you blame yourself? → 3 |

**Shigemori and Fujimoto**

Shigemori offers his usual gold and item exchanges and the option “Ask about the night of the murders” when the Avatar returns with Fujimoto after the Citadel fight.

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Shigemori** · “We buried your lord that morning. You remember the bell. Do you remember hearing it again before the smoke had cleared? And again? The master of the bushido dojo died the same night. The ronin moved into his school before his pupils had collected his ashes.” | Let Fujimoto speak. → 1 |
| 1 | **Fujimoto** · “I heard it ringing. I thought they were still tolling for my lord. All these years I never asked who else had died.” | Who would know what happened? → 2 |
| 2 | **Shigemori** · “Ask the people who had to carry the orders. A Folded Fan runner came through here before dawn with mud to her knees. If anybody knows which deaths belong together, look among the ninja at the Fan Dancer Dojo.” | Leave |

**The Folded Fan lookout**

Bring Fujimoto to the second floor of the dojo after speaking to Shigemori. The undercover lookout recognises him. She departs when the player accepts her request. [Sayaka and the court](../src/Sanctuary.Content/ZentoSuccession.cs)

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | **Fujimoto** · The lookout lowers her blade the moment she sees Fujimoto. He catches her wrist and stares. “Lady Sayaka? What are you doing in a Folded Fan hood? Your brother thinks you’re dead.” | Give them a moment. → 1 |
| 1 | “He was meant to. I took this hood off the woman who let them through our gate. I’ve been passing messages for the Last Lantern ever since. I wanted to get close enough to hear her give an order in her own voice.” | Did she order your father’s death? → 2 |
| 2 | “I heard her tell a captain where they’d buried the sword that killed him. I dug it up myself. She gave the order, Fujimoto. Her chamber is deeper in the dojo. I can slip past her guard alone. Meet me back at court when it’s done.” | Go. We’ll see you in Zento. → depart |

Defeating the Last Lantern with Fujimoto brings Sayaka home. Fujimoto looks up to the gallery. The screen above us swings shut. “She stayed to see it through. Come, Avatar. I think we’ll find the two of them in Zento.”

**At court with Sayaka and Harunobu**

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | **Harunobu** · Harunobu has set a second cushion beside the chair. When the clerk brings the day’s warrants, he passes them straight to his sister. “She can read the last one aloud. I never could make out that man’s handwriting.” | You’re happy with this? → 1 |
| 1 | **Harunobu** · “Happy? Yesterday she signed the ferry order and I took a boat across the bay. First time since Father died that I’ve seen our city from the water. Yes, Avatar, I’m happy.” | And you, Sayaka? → 2 |
| 2 | **Sayaka** · “I wanted to come home to a brother, and there he is. The warrants can wait another minute.” She motions for the clerk to bring two more cushions. “Tell me how you found him, from the beginning.” | Leave |

### Red Moon

Approach the fallen Iron Reed ronin on Homare-Jima at (371, 336, 29). Red Moon also speaks when approached again after declining. [Roadside dialogue](../src/Sanctuary.Content/RedMoon.cs)

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | Her hand comes out of the dead man's purse with a little brass bell in it. She closes her fist before it can ring. “How long have you been standing there?” | What are you looking for? → 1<br>I’ll leave you to it. → 5 |
| 1 | “My own business. You might try taking up the same trade.” She slips the bell up her sleeve. | If you killed him, that’s between you and the Iron Reed. I came looking for them. → 2<br>Fair enough. → 5 |
| 2 | “Did you, now?” She takes her knee off the ronin's wrist. “You know the iron reed on his cuff. Where does your trail lead?” | The ronin here and at Sanctuary. I want to know how the ninja at the Fan Dancer Dojo fit in. → 3 |
| 3 | She opens her hand. A folded fan is stamped inside the bell. “The Folded Fan used to hang these by their snares so the foxes could lead their young around them. Last spring I found one stitched inside a bait animal. Now an Iron Reed courier has one in his purse. I'd like to know who gave it to him.” | You’re going to the dojo. → 4 |
| 4 | “You're quick when somebody draws you a picture. I'm Red Moon. You can come as far as the dojo. One condition. When I stop, you stop. No reaching over my shoulder to see what I've found.” | Agreed. Let’s go. → recruit<br>Some other time. → 5 |
| 5 | **Narrator** · She wraps the bell in a scrap of cloth and goes back to the lining of his coat. | Leave |

On joining she says, “Good. You can start by taking your foot off my scarf.”

| While travelling | Replies |
| --- | --- |
| “Something on your mind? Walk while you tell me.” | The investigation → her childhood memory or latest discovery<br>Equipment → companion sheet<br>The island → p. 2 |
| “When I was small you could hear the whole hillside ringing on a windy day. These days you can walk right up to the dojo in silence. I want to ask the woman who used to hang those bells what happened.” | The investigation → her childhood memory or latest discovery<br>Equipment → companion sheet<br>The island → p. 2 |
| “The foxes on Isamu-Jima mind their own business better than any clan does. We hung bells on the snares so the kits would learn the round of them and steer around trouble. Now the hillside is quiet and the snares still catch, which tells you everything about what changed.” | The investigation → her childhood memory or latest discovery<br>Equipment → companion sheet<br>The island → p. 2 |

| Cue | Lines |
| --- | --- |
| First witnessed shift before her confession | Oh, for— Close your mouth, Avatar. You've seen a fox before. Watch his hands! |
| Combat | Mind the one on your left.<br>He's watching my hands. Keep it that way.<br>Let him come another step. |
| Needs healing | My hand won't close. Get me a potion.<br>I'd bind it myself if I had a third hand. A little help? |
| Resurrected | I heard you calling. Next time, a little quieter.<br>Give me a moment. Even my shadow feels a step behind. |

#### Spying on the Spies

Speak with Red Moon after three level gains together. At level 99, seven days from reaching or joining at the cap also earns her trust. Start at page 1 if she has been seen shifting and at page 0 otherwise. [Investigation dialogue](../src/Sanctuary.Content/RedMoonPact.cs)

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | “I’m a fox, Avatar. A kitsune. Before you ask, yes, I’ve always had the ears. These little round ones take practice.” She watches your face for a moment. | Why tell me now? → 2<br>Was any of what you told me true? → 4<br>What took the most practice? → 5 |
| 1 | “Remember when you saw me change? You kept your mouth shut. I appreciated that. I’m a kitsune. There’s something you ought to know about my people.” | I’m listening. → 2<br>Was any of what you told me true? → 4<br>What took the most practice? → 5 |
| 2 | “When the river flooded, Iron Reed riders carried our kits up the bank in their helmets. The Folded Fan hung bells by their snares. Then one spring the riders started digging out dens. The ninja baited their traps with those same bells. Both clans, in the space of a week.” | What happened that spring? → 3 |
| 3 | “That’s what I went among them to learn. Imagine it. A fox spying on spies, and you caught me going through a dead man’s pockets.” She gives you a thin smile. “Come with me to the Fan Dancer Dojo. Their master keeps the old bells.” | How did the kits get clear? → 6 |
| 4 | “I told you to keep out of my way. I meant that.” She nudges your boot with hers. “You’ve done a tolerable job since.” | What took the most practice? → 5<br>Tell me about your people. → 2 |
| 5 | “Shoes. Someone says there’s a mouse under the floor and I have to stand there in shoes and pretend I can’t tell them precisely which board to lift.” | Could I see your fox ears? → 7<br>Tell me about your people. → 2 |
| 6 | “We carried the little ones. The older ones had learned to freeze when they heard a bell. Try calling a kit out of cover when staying put is the one thing you taught her would keep her alive.” | Leave |
| 7 | “When I choose. And if they turn up halfway through supper, you can pass the salt and carry on eating.” | Tell me about your people. → 2 |

**The Last Lantern’s counterseal**

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | Red Moon prises the clapper out of the Last Lantern’s bell. A strip of paper comes away with it, rolled tight around the pin. “A counterseal. I wondered where she kept her half.” | Whose seal is that? → 1 |
| 1 | “The Folded Fan signed here. Underneath, in a different hand … Vareth. An incubus. It gives his court as Blood, in Ilshenar.” She takes a rubbing of the seal against her sleeve. “I’d like to hear what he promised them.” | Leave |

**Vareth in Blood**

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | **Vareth** · “Little fox. I remember a bell that rang like your laugh. We hung it at the mouth of a den and waited. Shall I tell your friend what came out first?” | Let Red Moon answer. → 1 |
| 1 | Red Moon’s ears show for an instant. “You’d like me close enough to touch. Come and fetch me.” | Leave |

**After Vareth’s death**

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | Red Moon kneels beside Vareth, takes his heart with her small knife and wraps it in the cloth that held the bell. “This goes home with me.” | Will the clans come to their senses? → 1 |
| 1 | “The snares are still out there. Tomorrow there’ll be kits on that hillside who’ve never heard a warning bell.” She folds away her rubbing. “But I know his mark now. I can teach them to smell out a trap. That’s a start.” | Will you go back to the kits? → 2 |
| 2 | “Of course. My sister can show the little ones his mark as well as I can, once I’ve shown her. Then I’ll catch up with you. One of us ought to be out here finding where else the bells turn up.” She tucks the bundle into her pack. “You’ll be easy enough to track in those shoes.” | Leave |

### Zevior and Merryn

In Ice Dungeon on Trammel, speak to Zevior near the wyrm den. Closing the conversation leaves the decision open. Explicit refusal ends recruitment for that Avatar. [Rescue and treatment](../src/Sanctuary.Content/Zevior.cs)

| Speaker | Dialogue | Replies |
| --- | --- | --- |
| Zevior | The gargoyle has one wing folded tight against his side. He angles a loose copper leaf toward you. “Come closer. You can see the writing in the copper when it catches the light.” | What book is that? → expedition<br>You’re bleeding. → request |
| Zevior | “Field notes. The expedition engraved each page because ink freezes in the nib down here. This leaf was caught under a shed scale. I saw the binding farther in. Then the scale’s owner came home.” | Can you walk? → request |
| Zevior | “Walk, yes. Climb, if somebody takes my good arm. I can close the cut, but I need Merryn to set the wing. She lived in Ter Mur for years. She's the only healer I know on this side who can set a gargoyle’s wing. Will you take me out? If you won't, say so now. I'll make my own way.” | Take my arm. We’ll go to Merryn. → recruit injured<br>Go alone. I won’t recruit you. → permanent refusal |

On refusal, Zevior pockets the copper leaf and sets off alone.

While injured and immediately after recruitment, he says “The dressings will hold. The bone is another matter. Merryn went home to Britannia. I never asked which town. Once, in Ter Mur, I saw her set a wing by touch in a room with all the lamps blown out. Find the healers. I can’t imagine her doing anything else.”

Bring Zevior within four tiles of Merryn in her New Haven practice. Their exchange opens on approach. Speaking to Merryn reopens it if interrupted.

| Speaker | Dialogue | Replies |
| --- | --- | --- |
| Merryn | “Zevior. On the bench. I know which wing it is. You're holding it the way you did after that roof in Ter Mur.” | Help him sit down. |
| Zevior | “That roof gave way under me. This time I can say with some confidence it was the wyrm.” | Let Merryn examine the wing. |
| Merryn | She runs her thumb along the joint and reaches for a splint. “A wyrm. Are you still after that book?” | Wait for his answer. |
| Zevior | “I am. I brought you a page.” He fishes the copper leaf out with his good hand. Merryn sets it on the shelf, just beyond his reach. | Hold the splint steady. |
| Merryn | Merryn shakes her head and winds the last strip of linen. “Avatar, look after this one for me. He'll tell you he's only going to read the inscription. That's the moment to get a hand on his belt.” | I’ll keep an eye on him. → treatment complete |

Treatment restores Zevior’s health before page 3 opens. Speak to him later to start at page 0.

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | “Merryn took one look at that leaf and put it on her highest shelf. She’s been doing that with my things since Ter Mur. I suppose it can stay there until we find the binding.” | You could have mentioned the wing before the book. → 1<br>Why this particular book? → 2<br>Ter Mur → 4 |
| 1 | “The wing was rather obvious. You hadn’t seen the book.” | You could have mentioned the wing before the book. → 1<br>Why this particular book? → 2<br>Ter Mur → 4 |
| 2 | “There’s a little place where the engraver’s tool slipped. Beside it someone else has scratched a tiny hand pointing back to the right line. I spent years in Ter Mur copying fair versions of other people’s journeys. Things like that disappear in a fair copy. I should like to spend an evening with the people who made the mistakes.” | You could have mentioned the wing before the book. → 1<br>Why this particular book? → 2<br>Ter Mur → 4 |
| 3 | Zevior opens his wing a little. “It doesn't catch any more.” He looks up. “Thank you, Merryn.” For once he leaves the page on the shelf. | You could have mentioned the wing before the book. → 1<br>Why this particular book? → 2<br>Ter Mur → 4 |
| 4 | “Ter Mur kept me copying for years: other people's journeys in a hand so fair that the mistakes vanished into it. The roof that let me go was less ruinous than that. What came after — Merryn setting my wing by touch with every lamp blown out — handed me back to the unfinished parts of my life.” | You could have mentioned the wing before the book. → 1<br>Why this particular book? → 2<br>Ter Mur → 4 |

| Cue | Lines |
| --- | --- |
| Combat | Stand clear of the dark stone.<br>The air is turning. Stay close. |
| Needs healing | My hands are shaking. A potion, if you have one. |
| Resurrected | I could hear thunder the whole time. |

### Celeste

Her dialogue follows rescue, recovery of her equipment and return to the inn. The shield topic depends on learning about her father.

Script · [Celeste.cs](../src/Sanctuary.Content/Celeste.cs), [CelesteDeparture.cs](../src/Sanctuary.Content/CelesteDeparture.cs)

**Rescue**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Celeste** · I'm Celeste, a paladin. I came to investigate the rumours of an evil stirring in the depths of the anti-virtue dungeons. Is that why thou art here too? | Art Thou All Right? → p. 1 |
| 1 | **Celeste** · Aye, I am well enough. The man in the next cell fared worse. They dragged him into the torture chamber next door. I can still hear his screams when I close my eyes. | Didst Thou Find Anything? → p. 2 |
| 2 | **Celeste** · I went after what I took for an ordinary drake. Then it worked magic stronger than anything I was prepared for. I came to in this cell without my armour or weapons. They most likely took them to the torture chamber next door. | Canst Thou Get Out Alone? → Send to inn<br>Join My Investigation → Recruit |

**Unarmed**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Celeste** · They carried my kit into the torture chamber next door. I'll keep close until we find it. | Leave |

**Armed**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Celeste** · My father's shield is back where it belongs. I'm ready when thou art. | Equipment → Open equipment<br>Covetous → p. 1<br>Trinsic → p. 2 |
| 1 | **Celeste** · Covetous keeps its own hours. I went in believing a drake no worse than any beast on a patrol road, and it answered with magic I had no answer for. The torture chamber next door is where they dragged the prisoner from my cell. Ask me to go back and I will go; ask me to pretend I know the deeper passages and I will not. | Equipment → Open equipment<br>Covetous → p. 1<br>Trinsic → p. 2 |
| 2 | **Celeste** · The paladins of Trinsic keep their own discipline, or are supposed to. My father was captain of them, and half the city said every place I earned on a patrol was put there by his name. I came to Covetous to prove otherwise, badly and at short notice. The keep's bell still calls me to hours I no longer answer. | Equipment → Open equipment<br>Covetous → p. 1<br>Trinsic → p. 2 |

**Ready**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Celeste** · My father's shield, and the rest of my kit. I'm ready now. Let's go. | Leave |

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Celeste** · My father's shield is back where it belongs. I'm ready when thou art. | Equipment → Open equipment<br>Thy Father’s Shield → p. 1<br>Report to Trinsic → p. 2 (page 3 if already agreed), after hearing her past and earning a report |
| 1 | **Celeste** · My father was captain of the paladins of Trinsic. If I earned a place on a patrol, people said he'd put me there. I wanted to show I could earn my place through patience and discipline. Then I followed those rumours to Covetous and took on more than I could handle. It took a while for me to admit that. | Report to Trinsic → p. 3 if already agreed, otherwise p. 2 [A report is ready]<br>Back → p. 0 [A report is ready]<br>Back → p. 0 [otherwise] |
| 2 | **Celeste** · [Skeleton King] King Leoric has fallen.<br>[Lazarus] Lazarus has fallen.<br>[Diablo] Diablo has fallen.<br>[Veteran companion after campaign completion] I've had time to put what I saw in Covetous in order. Travelling with thee helped me see where it fits.<br><br>[All report openings continue] Now I have something to report. Shall we go back to Trinsic and tell the paladins what we found? | We'll Go to Trinsic → p. 3<br>Another Time → p. 0 |
| 3 | **Celeste** · Then we shall make for Trinsic. Thank thee. I'd like to give that report with thee beside me. | Leave |

**Send to inn**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Celeste** · Aye. I can slip out once the passage is clear. I'll get my things and make for Ayila's inn in Britain. Come find me there if thou still needest me. | Leave |

**Recruiting Celeste while travelling with a speaking companion**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Previous companion** · I'll wait for thee at Ayila's inn in Britain. | Farewell for Now → p. 1 |
| 1 | **Celeste** · I will join thee. Help me fetch my kit from the torture chamber first, and I'll be of some use in a fight. | Leave |

**Recruiting Celeste without a speaking companion**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Celeste** · I will join thee. Help me fetch my kit from the torture chamber first, and I'll be of some use in a fight. | Leave |

**Stop departure**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Celeste** · Wait. We still haven't found my armour or weapons. Wilt thou come back with me for them? | I'll Go Back with Thee → End conversation<br>Where Is Thy Gear? → p. 1<br>We Have to Leave → p. 2 |
| 1 | **Celeste** · Most likely in the torture chamber next to my cell. That's where I last saw the gaoler take my things. | I'll Go Back with Thee → End conversation<br>We Have to Leave → p. 2 |
| 2 | **Celeste** · My father gave me that Order Shield. I will not leave without it. If thou must go, I'll have to get it back alone. | I'll Help Thee Find It → End conversation<br>Leave Without Celeste → Open confirmation |

### Grind Hrodisson

Grind starts in a cell in Trinsic. His companion conversations change with trust, the search for Bragi and the return to Fjellheim.

Script · [GrindHrodisson.cs](../src/Sanctuary.Content/GrindHrodisson.cs)

**Cell**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · What do you want? If the watch sent you to preach, save your breath. I started a brawl at the Keg and Anchor. Now I'm here. | What happened at the inn? → p. 1<br>Trinsic → p. 3<br>Go back to the guards → Leave jail |
| 1 | **Grind Hrodisson** · I struck him. I struck his hired men. And when the watch laid hands on me, I struck one of them too. You needn’t dress it up. | Would you do it again? → p. 2<br>Trinsic → p. 3<br>Go back to the guards → Leave jail |
| 2 | **Grind Hrodisson** · I’d ask the serving woman to stand farther back. | Go back to the guards → Leave jail |
| 3 | **Grind Hrodisson** · Trinsic keeps its laws clean and its ledgers cleaner. The watch writes down every fine, the council fathers protect their sons, and the city’s only complaint box is a tavern keeper’s barred door. I brawled at the Keg and Anchor, so believe it when I say the city earned none of my respect. | What happened at the inn? → p. 1<br>Trinsic → p. 3<br>Go back to the guards → Leave jail |

**Company**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · My swords are ready. What is on your mind? | The incident at the inn → p. 1<br>Fjellheim → p. 3<br>The Ostmen → p. 4<br>Equipment → Open equipment |
| 1 | **Grind Hrodisson** · I struck him. I struck his hired men. And when the watch laid hands on me, I struck one of them too. You needn’t dress it up. | Would you do it again? → p. 2<br>Back → p. 0 |
| 2 | **Grind Hrodisson** · I’d ask the serving woman to stand farther back. | Back → p. 0 |
| 3 | **Grind Hrodisson** · Fjellheim is a trading outpost of the Ostmen. Our ships put in there with furs and timber, and we trade with Britannia under the Jarl's laws. | The incident at the inn → p. 1<br>Fjellheim → p. 3<br>The Ostmen → p. 4<br>Equipment → Open equipment |
| 4 | **Grind Hrodisson** · Ostmen is what we call the northern tribes together. We live along the shores of the continent north of here. The coast gives us harbours and land we can work. The interior is frozen waste, and large inland settlements never took hold. | The incident at the inn → p. 1<br>Fjellheim → p. 3<br>The Ostmen → p. 4<br>Equipment → Open equipment |

**Trust**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · We've travelled long enough that I trust you with this. I'm one of Jarl Asbjorn's men. His son, Bragi Asbjornsson, ran off after his parents chose a bride for him. They would not hear his protests. I lost his trail in Trinsic, but I mean to find him. | What does he look like? → p. 1<br>Help Grind look for Bragi → p. 3 |
| 1 | **Grind Hrodisson** · The spitting image of his mother, the seer Herkja. Tall as an oak, like her. He towers even over his father. I'll know him when I see him. | Tell me about Herkja → p. 2<br>Help Grind look for Bragi → p. 3 |
| 2 | **Grind Hrodisson** · Herkja once stopped a shouting match at the Thing by setting down her cup. We all heard it land. Bragi could always make her laugh, though. I wish he’d tried that before he ran. | Help Grind look for Bragi → p. 3 |
| 3 | **Grind Hrodisson** · Keep an eye out for any trace of Bragi. Trinsic was the last place I knew where to look. | Leave |

**After the cell opens**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · The watch opened the cell. You paid my fine? I'll walk out with you. I've had enough of Trinsic. | Come with me, Grind → Release |

**Searching for Bragi**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · I'm still looking for Bragi. Have you seen anything that might tell us where he went? | Tell me about Bragi again → p. 1<br>Other matters → Begin conversation |
| 1 | **Grind Hrodisson** · We've travelled long enough that I trust you with this. I'm one of Jarl Asbjorn's men. His son, Bragi Asbjornsson, ran off after his parents chose a bride for him. They would not hear his protests. I lost his trail in Trinsic, but I mean to find him. | What does he look like? → p. 2 |
| 2 | **Grind Hrodisson** · The spitting image of his mother, the seer Herkja. Tall as an oak, like her. He towers even over his father. I'll know him when I see him. | Tell me about Herkja → p. 3 |
| 3 | **Grind Hrodisson** · Herkja once stopped a shouting match at the Thing by setting down her cup. We all heard it land. Bragi could always make her laugh, though. I wish he’d tried that before he ran. | Leave |

**Showing Grind the totem**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · Let me see the totem. Aye, this was Bragi's. He would never have let it go. They must have pried it out of his dead hands. I need to know for sure. We must go back in. | We'll go back into Destard → Continue in the follow-up scene<br>Not yet. We need time to prepare → p. 1<br>I refuse to go back → Open confirmation |
| 1 | **Grind Hrodisson** · Then get what you need. I'll stand by you until we can go in together. | Leave |

**Agreeing to return to Destard**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · Speak to the queen's consort. If anyone saw Bragi, he will know. | Leave |

**Carrying news of the totem**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · Keep that totem safe. Let me see it when we're out of Destard. | Other matters → Begin conversation |

**On the way back to Destard**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · Ask the queen's consort in Destard what became of Bragi. | Other matters → Begin conversation |

**After Rhazek gives evidence**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · Take me to the Thing in Fjellheim. I must speak to Herkja and the Jarl. | Other matters → Begin conversation |

### Grind’s quest in Trinsic, Destard and Fjellheim

In Trinsic, Sergeant Alban controls entry to the jail. Marta Venn and Captain Marius hear the case at the Keg and Anchor. Later, Rhazek gives evidence about Bragi in Destard. Sten and Ketil control entrance to the Thing, where Seer Herkja and Jarl Asbjorn Isisson hear Grind.

Script · [GrindQuest.cs](../src/Sanctuary.Content/GrindQuest.cs), [GrindTrinsic.cs](../src/Sanctuary.Content/GrindTrinsic.cs)

**Ask Rhazek about Bragi**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Rhazek** · Rhazek’s current greeting (see his court dialogue). | Current greeting options<br>Ask about Bragi Asbjornsson → p. 1 |
| 1 | **Rhazek** · There was a mortal here who looked like your axe-man, only much taller. A cocky little brat. Had the queen allowed it, I would have eaten him alive on the spot. | What happened to him? → p. 2 |
| 2 | **Rhazek** · I saw the demons kill him. They likely devoured the body. I would not have thee search for traces. | Speak to Grind → Grind asks to return to Fjellheim |

**Grind hears Rhazek’s news**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · Then I must bring the news home. Herkja will be heartbroken, but with his totem she can put her son's spirit to rest. Take me to Fjellheim. | Leave |

**Sten and Ketil at the Thing**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sten / Ketil** · Grind! When your business is done, come down to the pier and have a drink with us. | Continue → p. 1 |
| 1 | **Grind Hrodisson** · Another time, comrade. I am here on the Jarl's business. | Continue → p. 2 |
| 2 | **Sten / Ketil** · I see. Go in. They are by the hearth. | Enter the Thing → Advance to thing access |

**The Thing after the hearing**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **At the Thing** · You will always have a place at our hearth. | Leave |

**Audience with the Jarl and the seer**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind Hrodisson** · Herkja. My Jarl. I found Bragi's trail in Destard. Rhazek saw the demons kill him. This was Bragi's. | Continue → p. 1 |
| 1 | **Seer Herkja** · He asked me to hear him. I told him what had already been decided. | Continue → p. 2 |
| 2 | **Jarl Asbjorn Isisson** · It is the way of our people. I thought that would be enough. Thank you for finding out what happened to our son. You will always be welcome in Fjellheim. | Speak to Grind → p. 3 |
| 3 | **Grind Hrodisson** · My own quest is done. My swords will always be at your service. | Farewell → Advance to complete |

**First visit to Sergeant Alban**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sergeant Alban** · Hold there. The jail is closed to visitors. Make it a thousand gold and I could let you through. | Pay 1,000 gold → Advance to jail access |

**After paying for jail access**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sergeant Alban** · One inmate. He's dangerous, so mind yourself around him. | Enter the jail → Enter or leave the jail |

**Ask about the charges**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sergeant Alban** · You're back. Was there something you wanted to ask about the inmate? | What did Grind do? → p. 1<br>Enter the jail → Enter or leave the jail |
| 1 | **Sergeant Alban** · He beat Peregrine, the son of a rich citizen. Then he resisted arrest and hurt one of our own. | Is parole possible? → Continue in the follow-up scene |

**Ask about parole**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sergeant Alban** · Parole? For him? Ha! Speak to the captain if you like. I've no idea where he is, and I wouldn't hold my breath. | Enter the jail → Enter or leave the jail |

**Present the writ**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sergeant Alban** · That's the captain's seal, all right. His fine is paid. I'll unlock the cell. Get him out of Trinsic, or else. | Hand over the writ → Unlock cell<br>Enter the jail → Enter or leave the jail |

**After the cell opens**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sergeant Alban** · The cell is open. Go fetch him. | Enter the jail → Enter or leave the jail |

**Return to the jailer**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sergeant Alban** · [Quest complete] The captain has lifted Grind's exclusion.<br>[Otherwise] Grind's cell is empty. | Leave |

**Leaving the cell**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Grind** · Come on. I've had enough of their hospitality. My swords are yours while we travel together. | Leave |

**Replacing the captain’s writ**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Captain Marius** · Take my sealed writ to the jailers. That is all they need. | Replace my sealed writ → Try drop item |

**Marta Venn before the charges come up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Marta Venn** · Welcome to the Keg and Anchor. | Has there been trouble here? → p. 1 |
| 1 | **Marta Venn** · Fights are nothing new here, but Peregrine and his rich friends have been plaguing this place for months. I filed a complaint with the watch. I've had enough of waiting for it to do any good. I'm barring the lot of them from my tavern. | Will their parents object? → p. 2 |
| 2 | **Marta Venn** · They’re welcome to entertain their sons in their own dining rooms. | Leave |

**Captain Marius off duty**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Captain Marius** · I'm off duty. What is it? | Leave |

**The fight at the Keg and Anchor**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Marta Venn** · Peregrine kept at him, Captain. Dirty, uneducated, bad-mannered. He was a fine one to lecture anyone on manners. | Listen → p. 1 |
| 1 | **Captain Marius** · And what turned it into a fight? | Listen → p. 2 |
| 2 | **Marta Venn** · Peregrine groped the serving woman. Grind snapped. His two bodyguards brought him to the healer, and they could barely walk themselves. | Listen → p. 3 |
| 3 | **Marta Venn** · Fights are nothing new here, but Peregrine and his rich friends have been plaguing this place for months. I filed a complaint with the watch. I've had enough of waiting for it to do any good. I'm barring the lot of them from my tavern. | Ask the captain about Grind → p. 4<br>Will their parents object? → p. 6 |
| 4 | **Captain Marius** · His father sits on the city council and has friends there. It was Peregrine's own damn fault he got beaten. But resisting arrest is still a crime in Trinsic. | What will it cost to release him? → p. 5 |
| 5 | **Captain Marius** · Fifty thousand gold, an official fine entered in the watch ledger. I'll seal a writ for the jailers. Once he is free, Grind is barred from Trinsic. The watch will turn you away while you bring him along. Dismiss him to the inn, and you may enter without him. | Pay the official fine of 50,000 gold → Pay fine |
| 6 | **Marta Venn** · They’re welcome to entertain their sons in their own dining rooms. | Ask the captain about Grind → p. 4 |

**Paying Grind’s fine**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Captain Marius** · The fine is recorded. Here is my letter and seal. Give it to the watch at the jail. | Leave |

### Merydwen

Choosing “Our business” in company opens the current stage of her quest. See Merydwen’s search for Edgar Derane below.

Script · [Merydwen.cs](../src/Sanctuary.Content/Merydwen.cs)

**Inn**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · You look like someone with a job. Please tell me it pays better than sitting here. | Work → p. 1<br>Join me → Offer<br>The Den → p. 6<br>Stories → p. 7 |
| 1 | **Merydwen** · I'm looking for work. I can put an arrow through a sail rope in a stiff wind. Mind you, I'd rather the next job kept my boots dry. | Work → p. 1<br>Join me → Offer<br>The Den → p. 6<br>Stories → p. 7 |
| 2 | **Merydwen** · Five thousand gold up front and I'll come with you. We can argue over who buys the drinks later. | Pay 5,000 gold → Accept<br>Later → Close |
| 3 | **Merydwen** · I don't like big crews anymore. Why? You don't know me well enough to ask that. Come back when you're on your own. | Leave |
| 4 | **Merydwen** · Five thousand, darling. Come see me when you've got the coin. | Work → p. 1<br>Join me → Offer<br>The Den → p. 6<br>Stories → p. 7 |
| 5 | **Merydwen** · Let's try that again when we've got a little room to move. | Work → p. 1<br>Join me → Offer<br>The Den → p. 6<br>Stories → p. 7 |
| 6 | **Merydwen** · The Den suits me. No harbour master, no crown tax, and a dartboard I've beaten three crews straight. What it hasn't got is honest work. That's why you're still standing here. | Work → p. 1<br>Join me → Offer<br>The Den → p. 6<br>Stories → p. 7 |
| 7 | **Merydwen** · I've stories. Half of them end with somebody owing me a drink, and the other half end with somebody not owing me one, which is worse. You'll have to buy the first one yourself. | Work → p. 1<br>Join me → Offer<br>The Den → p. 6<br>Stories → p. 7 |

**Company**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · Right, captain. You've bought yourself a bow. Where are we taking it? | Work → p. 1 [mid-quest this slot becomes Our business → Open Merydwen’s current quest scene]<br>Bow → p. 2<br>The road → p. 3<br>Equipment → Open equipment |
| 1 | **Merydwen** · You pay, I shoot. If we both keep our end of that bargain, I expect we'll get on splendidly. | Work → p. 1 [mid-quest this slot becomes Our business → Open Merydwen’s current quest scene]<br>Bow → p. 2<br>The road → p. 3<br>Equipment → Open equipment |
| 2 | **Merydwen** · Give me room to draw and I'll find them. Give me a whole crowd and I'll find something to do with the rest of my arrows. | Work → p. 1 [mid-quest this slot becomes Our business → Open Merydwen’s current quest scene]<br>Bow → p. 2<br>The road → p. 3<br>Equipment → Open equipment |
| 3 | **Merydwen** · You walk like a person who's never been paid to walk. Give it a week. You'll match my pace, complain about my pace, then defend my pace to strangers. It's a lovely little cycle. | Work → p. 1 [mid-quest this slot becomes Our business → Open Merydwen’s current quest scene]<br>Bow → p. 2<br>The road → p. 3<br>Equipment → Open equipment |

### Merydwen’s search for Edgar Derane

The shipbroker points Merydwen to Captain Mara Vale. In Nujel’m the trail runs from Silas Venn to Ovummutt and finally to Edgar Derane. Replies to Merydwen about continuing alone can lead to a permanent departure confirmation.

Script · [MerydwenQuestDialogue.cs](../src/Sanctuary.Content/MerydwenQuestDialogue.cs), [MerydwenQuestWorld.cs](../src/Sanctuary.Content/MerydwenQuestWorld.cs)

**The invitation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · You ever wonder how I came to be stranded in Buccaneer’s Den? The captain I sailed with sold us out. | What happened? → p. 1 |
| 1 | **Merydwen** · Another ship was racing us for a very fat merchantman. We sank her, but of four hundred aboard when we started, scarcely forty of us made it. We still caught the merchant. We did the impossible, and every one of us had earned a share worth retiring on. | What did the captain do? → p. 2<br>What about the rest of them? → p. 4 |
| 2 | **Merydwen** · Shore leave while the ship was repaired. He bought rum for the whole crew the first night. By morning the old ship had been sold and Edgar Derane was gone. He left us with sore heads and empty pockets. | Where do we start? → p. 3 |
| 3 | **Merydwen** · I know where we berthed. The shipbroker who lives up by the dry dock might know where Derane went. Come with me and we’ll ask him. | Let’s find him → Advance to broker<br>Later → Open company |
| 4 | **Merydwen** · Forty of four hundred. That’s the count I kept. The rest are in the water, on the reef, or in the ground of some port that took them in. I didn’t stop to bury them. You don’t stop for funerals when you’re the one doing the sinking. | And the captain? → p. 2<br>Where do we start? → p. 3 |

**After confronting Derane**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · Where to, darling? I’m ready for whatever comes next, as long as it isn’t boring. | Derane → p. 1<br>What was in the bag? → p. 2<br>What now? → p. 3<br>Work → Open company |
| 1 | **Merydwen** · He’s paid what he owed me. That’s the last thing he’ll ever be to me — a settled account. | Back → Open companion |
| 2 | **Merydwen** · A few gold pieces, some gems. And this. | Look at the medallion → Open medallion |
| 3 | **Merydwen** · Somewhere with a horizon and a wind at our backs. You keep finding things worth shooting at, darling. I keep finding it profitable to stand beside you. | Derane → p. 1<br>What was in the bag? → p. 2<br>What now? → p. 3<br>Work → Open company |

**Broker · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · The broker lives in the house above the dry dock in Buccaneer’s Den. That’s where we start. | Leave |

**Passage · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · Derane ran for Nujel’m. There’s a captain at the docks who can take us there. | Leave |

**Tavern · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · Let’s try the eastern tavern in Nujel’m. Someone will know the name Edgar ‘Deceiver’ Derane. In hindsight, he earned it. | Leave |

**Waiting · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · [Silas has finished asking around] Silas ought to be back at the tavern. Let’s hear what he found.<br>[Otherwise] Silas said he’d ask around. I’ve put the time in your journal. | Leave |

**Witness · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · Ovummutt. Silas said he lives in the pens in the slave quarter. Let’s find him. | Leave |

**Open medallion · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen’s medallion** · Merydwen opens the medallion. Inside is a tiny portrait of a woman who looks a lot like her. She closes it again and slips it back into the bag. | Leave |

**Open passage · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Captain Mara Vale** · You’ll need five thousand gold before we can sail. | Leave |

**Open balance · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · All right. We’ll earn it, then come back. | Leave |

**Pay balance · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · We’ll have to earn it first. Come on, darling. | Leave |

**Open decision · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · His house is at the north-eastern edge of town. Come with me. | Leave |

**Open decision · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · All right. Just don’t make me wait forever. | Leave |

**Open derane · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · Right, darling. I’m ready for whatever comes next, as long as it isn’t boring. | Leave |

**Witness · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Silas Venn** · Ovummutt, in the pens in the slave quarter. That’s the man to ask. | Leave |

**Ovummutt · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Ovummutt** · Derane bought the house at the north-eastern edge of town. | Leave |

**Complete · follow-up**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Edgar Derane** · Leave me alone, Avatar. Don’t come back. | Leave |

**The shipbroker at the dry dock**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Shipbroker** · Derane? I bought his ship. He took an unusually low price, on condition I pay him then and there. He asked which ships were leaving for Nujel’m. | Continue → p. 1 |
| 1 | **Merydwen** · He haggled over every rotten biscuit we brought aboard. But he sold his ship cheap? | Continue → p. 2 |
| 2 | **Shipbroker** · A man buying haste seldom gets a bargain. | Ask Merydwen → p. 3<br>One more thing → p. 4<br>Any word from the ports? → p. 5 |
| 3 | **Merydwen** · He’ll never crew a pirate ship again after what he did. Nujel’m, though? A rich man can buy his way into the slave trade there. It would suit him. Let’s try Captain Mara Vale on the main pier. | Find passage to Nujel’m → Advance to passage |
| 4 | **Shipbroker** · He wouldn’t take a bill of exchange. Coin only, counted, then and there. A man who won’t trust a promise isn’t planning to keep one. That, at least, was consistent of him. | Ask Merydwen → p. 3 |
| 5 | **Merydwen** · Vesper is the largest harbour in Britannia and the dearest. Its quays are busy at dawn, and every merchant on them knows it. Cove sells cheaper fish and keeps worse roads; the Den charges no harbour master at all, which is why I keep sliding back to it. | Ask Merydwen → p. 3<br>One more thing → p. 4 |

**Returning to Captain Mara Vale with passage paid**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Captain Mara Vale** · Your fare is paid. I make the crossing whenever you need me. | [Return crossing] Sail to Buccaneer’s Den<br>[Otherwise] Sail to Nujel’m → Sail<br>Later → Close<br>What is the crossing like? → p. 1 |

**Buying passage from Captain Mara Vale**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Captain Mara Vale** · Five thousand gold for the round trip. That covers this crossing, the return, and any future crossings between here and Nujel’m. | Buy permanent passage for 5,000 gold → Pay and sail, or hear the captain’s shortfall reply<br>Later → Close<br>What is the crossing like? → p. 1 |

**First conversation with Silas**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · Edgar ‘Deceiver’ Derane. A fitting name, now I think on it. Has anyone here heard of him? | Hear Silas out → p. 1 |
| 1 | **Silas Venn** · I can ask around. Two hundred and fifty gold up front, then come back in an hour. | Pay 250 gold → Pay deposit<br>Let Merydwen pay → Pay deposit<br>Later → Close |

**Short of the deposit**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · You’re short. Shall I cover it? | Let Merydwen pay → Pay deposit<br>Later → Close |

**Putting the deposit on the table**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · [pay] Merydwen gives you a big smile. “Look at you, buying information and everything.”<br>[Otherwise] Merydwen puts the coins on the table. “Cheap, darling. That’s what you are.” | Leave |

**Silas names his new price**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Silas Venn** · I found your man. Another two thousand two hundred and fifty, and I’ll tell you who to ask. | Continue → p. 1 |
| 1 | **Merydwen** · Two hundred and fifty. That was our agreement. | Continue → p. 2 |
| 2 | **Silas Venn** · That was before I knew whose name I was asking after. | Continue → p. 3 |
| 3 | **Merydwen** · And now it’s two thousand five hundred? | Continue → p. 4 |
| 4 | **Silas Venn** · Would you like to know why? | Continue → p. 5 |
| 5 | **Merydwen** · No. I think I can count. | Pay the remaining 2,250 gold → Pay balance [Can pay]<br>We’ll have to earn it first → Continue in the follow-up scene [otherwise]<br>2,500? → p. 6<br>Later → Close<br>I won’t help with this → p. 7 |
| 6 | **Merydwen** · I’m the best investment you ever made, and for only five thousand. Besides, I watched you loot enough to cover it. Whether you’ve still got it is another matter. | Pay the remaining 2,250 gold → Pay balance [Can pay]<br>We’ll have to earn it first → Continue in the follow-up scene [otherwise]<br>2,500? → p. 6<br>Later → Close<br>I won’t help with this → p. 7 |
| 7 | **Merydwen** · Are you serious? If you walk away from this, I’ll sort it out alone. I won’t be coming back. | Pay the remaining 2,250 gold → Pay balance [Can pay]<br>We’ll have to earn it first → Continue in the follow-up scene [otherwise]<br>Later → Close<br>Leave her to it permanently → Confirm departure |

**The balance is paid**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · I knew I could count on you. | Hear what Silas learned → p. 1 |
| 1 | **Silas Venn** · Speak to Ovummutt. He’s a gargoyle who lives in the pens in the slave quarter. Ask about Derane. | Leave |

**Ovummutt in the slave quarter**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Ovummutt** · Can I help you? | Silas sent us. → p. 1 |
| 1 | **Ovummutt** · Silas Venn? At least he remembered my name. Why do you want to know about Edgar Derane? | Let Merydwen answer → p. 2 |
| 2 | **Merydwen** · I have business with the man. It’d be better for you if you didn’t know the details. | Hear Ovummutt out → p. 3 |
| 3 | **Ovummutt** · I understand. Derane bought a house on the north-eastern edge of town. He’s hired thugs and slave hunters. I helped carry his furniture and chests into the house. | How do you know it was him? → p. 4 |
| 4 | **Ovummutt** · They spoke freely while we carried the chests. Men who buy people seldom wonder whether we have ears. | What happened to the old owner? → p. 5<br>Did you ever try to stop it? → p. 6 |
| 5 | **Ovummutt** · He had debts. They say Derane paid them off and bought the house for a pittance. The old man disappeared suddenly. I knew him, and I’m glad he’s gone. | Speak to Merydwen → Advance to decision |
| 6 | **Ovummutt** · Stop it? A gargoyle in the pens stops nothing. But I remember. Every chest I carried, every name on every manifest, every word they spent in front of me. That much they cannot take from me. | What happened to the old owner? → p. 5 |

**Deciding whether to confront Derane**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · I want to confront Derane. Will you come with me? | Let’s confront him → Seek Derane at his house<br>Later → Continue in the follow-up scene<br>What about his guards? → p. 1<br>I won’t go with you → p. 4 |
| 1 | **Merydwen** · He can surround himself with all the thugs in Nujel’m. He won’t dare touch me. | Why not? → p. 2 |
| 2 | **Merydwen** · You’ll have to trust me on that. | Trust? → p. 3 |
| 3 | **Merydwen** · Merydwen laughs. “You’re right to be careful with the word of a pirate. I found that out myself.” | Let’s confront him → Seek Derane at his house<br>Later → Continue in the follow-up scene<br>What about his guards? → p. 1<br>I won’t go with you → p. 4 |
| 4 | **Merydwen** · Are you sure? If you give up on this, I’ll go alone. You won’t see me again. | Keep helping → Open decision<br>Later → Defer the confrontation<br>Leave her to it permanently → Confirm departure |

**At Derane’s house**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Edgar Derane** · “Stand down. I know her.” | Continue → p. 1 |
| 1 | **Edgar Derane** · “Look at you. Back on your feet, and clever enough to find me. I knew you would manage.” | Continue → p. 2 |
| 2 | **Merydwen** · “You left me penniless.” | Continue → p. 3 |
| 3 | **Edgar Derane** · “And yet here you stand.” | Continue → p. 4 |
| 4 | **Merydwen** · “What would Mother have said? Her husband robbing his own daughter?” | Continue → p. 5 |
| 5 | **Edgar Derane** · “Don’t you dare bring your mother into this!” | Wait → p. 6 |
| 6 | **Edgar Derane** · Derane lets out a slow breath. “I’m sorry, Merydwen.” | Continue → p. 7 |
| 7 | **Merydwen** · “I’m not that quick to forgive. You still have something that belongs to me.” | Continue → p. 8 |
| 8 | **Edgar Derane** · “Get that bag from my chest. Give it to her.” | Watch → p. 9 |
| 9 | **Narrator** · One of the thugs fetches the bag from Derane’s chest and hands it to Merydwen. | Continue → p. 10 |
| 10 | **Merydwen** · Merydwen takes the bag and looks him in the eyes. “You’re a stranger to me now.” | Speak to Merydwen → Hear her closing line |

On both paid and unpaid passage menus, “What is the crossing like?” opens a page with “Back to passage”.

| Destination | Mara’s answer |
| --- | --- |
| Nujel’m | Nujel’m looks white as a gull’s breast from out here. The first things you can make out are the marble steps. By the time you can see who is down on their knees scrubbing them, we are nearly alongside. |
| Buccaneer’s Den | I know the Den by the smell of pitch. Half my passengers on that run owe somebody money. They always want to know which side we are tying up on before they show their faces. |

### Nightwind

The ring changes the Heartwood greeting. Training, the invitation to travel and the active companion’s equipment use separate replies.

Script · [Nightwind.cs](../src/Sanctuary.Content/Nightwind.cs)

**Heartwood**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Nightwind** · Welcome to Heartwood. Thou hast walked a long way to reach us. | Leave |

**Travelling**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Nightwind** · I shall keep watch ahead. If I see a scout, I can put an arrow at their feet before they get far. | Equipment → Open equipment<br>The roads → p. 1 |
| 1 | **Nightwind** · The roads through these woods keep their own weather and their own sounds. I read them the way other folk read a face: a snapped twig ahead of me is news, and a bird that will not sing is louder than any scout. Heartwood taught me that listening is a kind of travel. | Equipment → Open equipment<br>The roads → p. 1 |

**Nightwind as a companion before the taming lesson**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Nightwind** · I shall keep watch ahead. If I see a scout, I can put an arrow at their feet before they get far. | Equipment → Open equipment<br>Animal Taming → Teach<br>The roads → p. 1 |

**Showing Nightwind her father’s ring**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Nightwind** · Sister Meriel sent thee? I have known her since I was small. | Wedding Ring → Return ring |

**Offer**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Nightwind** · [Ring returned, before recruitment] I keep Father's ring with me now. I had wondered about setting out beyond these woods myself.<br>[Return ring] Father's ring. I remember tracing that nick in the gold when I sat on his knee. Thank thee for bringing it home. Mother would have wanted to know.<br>[Teach] There is an art to asking an animal for its trust. We seldom teach it beyond Heartwood. Begin with the creatures that already know the sound of footsteps. | Animal Taming → Teach [Before the taming lesson]<br>Equipment → Open equipment [Recruited]<br>Travel Together → Invite [Before Nightwind joins] |

**Invite**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Nightwind** · [Travelling alone] I would travel with thee, if thou wilt have me.<br>[Otherwise] I would travel with thee. {previous companion} can wait for thee at Ayila's inn in Britain. | Accept → Recruit<br>Later → Begin conversation |

#### Nightwind, Lethiel and Vael

The chapter opens after three levels together or seven days at the level cap. Vael’s original encounter is at (1004, 771, −60) on Trammel. After his first defeat the Avatar can recover a lost keepsake at a coffin candle. The third coffin holds a level-36 vampire. Both witnesses live on Ilshenar. After Eranil speaks, each new town entry with Nightwind has a 1% chance to start the reunion.

[NightwindStory.cs](../src/Sanctuary.Content/NightwindStory.cs)

| Scene | Speaker and line | Player reply or next event |
| --- | --- | --- |
| After trust | **Nightwind** · I keep turning Father’s ring round my finger. I should like to see where thou found him, if thou canst bear to go back. There were three coffins, thou saidst? Let me open them myself. We’ll start on the west side. | Return to the chamber. |
| Western coffin | **Nightwind** · Nothing here but ash. See how even the dust lies? No hand has touched this lid in years. Help me with the southern one. | Search the southern coffin. |
| Southern coffin | **Nightwind** · A shroud. Empty. This black thread’s caught in the hinge, though. Look across the room. The one in the northeast has a corner of the same cloth sticking out. | Search the northeastern coffin. |
| After the fight | **Nightwind** · Nightwind brushes the hair from the woman’s face and looks closely at her eyes. “I never saw her in Heartwood. Pass me the blade, please. If we leave her head on her shoulders she’ll get up again. Thou didst take Father’s head?” | No. I had no idea. |
| After the answer | **Nightwind** · “I was afraid of that.” Nightwind finishes what has to be done, cleans the blade and folds the shroud over the stranger. “Then he may still be walking somewhere. I wish I knew whose daughter this was.” | Leave. |
| Entering Lakeshire | **Nightwind** · Listen. They speak our tongue here. That woman looked young, for all the years she may have seen. Long black hair, green eyes. Most of us have blue eyes, or brown. Someone in Lakeshire might remember hers. | Ask the old assistant about the woman. |
| At the counter | **Nightwind** · Long black hair, eyes as green as new leaves. She looked young. Wouldst thou have known her? | Let him think. |
| Recognition | **Thaelion** · Lethiel! Used to lean on that very counter. Haven’t seen her in more than fifty years. One of those feral ones, she was. Her brother Eranil still lives up north, among the tree houses. Only family she has left, so far as I know. | Visit her brother. |
| In the tree village | **Nightwind** · We found thy sister in a stone coffin in the ruins near Yew. She had become a vampire. We had to kill her. I am sorry to bring thee news like this. | Stay with Nightwind. |
| The note | **Eranil** · The morning she went, I found a note beneath her cup. ‘I’ve found the love of my life. I’m going with him.’ No name. For years I used to put a second cup out when I made the tea. Thank thee for coming all this way. | Walk a little with Nightwind. |
| Leaving Eranil | **Nightwind** · Could she have meant my father? He took Mother’s letter with him. He kept her ring on his hand. I keep thinking about that little nick in it. Why would he keep them both? | Optional conversation below. |
| Vael appears | **Vael** · I remember thee, Avatar. Thine was the last face I saw in the ruins. And thou … Nightwind. Thou hast thy mother’s way of standing when there’s bad news. | Was Lethiel your lover? |
| What happened | **Vael** · Her lover? I never knew who he was. Perhaps he was the one who turned her. I was taking measurements in the ruins when she spoke. By the time I felt her teeth I could no more turn away than I could stop my heart. I tried that door a thousand times. I could never go out. | And Rainsong? |
| His request | **Vael** · I pictured her getting up each evening to light the window. Then one evening she couldn’t. I should have been there to do it for her. Daughter, I cannot go on like this. Will you see that I stay dead this time? | Let Nightwind answer. |
| Inside town | **Nightwind** · “Yes, Father.” She slips her bow over her shoulder and offers him her arm. “Come outside the walls with me.” | Walk out together, or close the page to go outside. |
| Outside | **Nightwind** · Nightwind settles her father beneath the open sky. He puts his hand out, and for a while she just lets him hold hers. “Stay with me, Avatar. I can do it if thou wilt stay.” | I’ll stay. |
| Farewell | **Nightwind** · She grants his request and takes his head so he cannot rise. For a long time she sits beside him. At last her thumb finds the nick in the ring. “I thought it would hurt less to know he wanted it. It doesn’t. But he can rest now.” | Optional conversation below. |
| Ordinary greeting | **Thaelion** · Mind the blue jug there. The glaze has been cracked since my grandfather kept this counter. | Leave. |
| Ordinary greeting | **Eranil** · The ladder gives a little on the third rung. I’ll fix it when the wood dries. | Leave. |

After Eranil, the Avatar can ask about the note on the walk or bring it up with Nightwind before Vael appears.

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | Could she have meant my father? He took Mother’s letter with him. He kept her ring on his hand. I keep thinking about that little nick in it. Why would he keep them both? | What if he did choose to leave? → 1<br>What do you make of the letter? → 2 |
| 1 | Then he could have written. Mother would have read it and wept, and I would have sat with her. Instead she kept sending me down the path to see who was coming. I am angry enough to tell him that to his face. I only wish I knew if it was his to answer for. | And the letter? → 2 |
| 2 | Some days I think he must have read it so often he knew every word. Today I wonder if he ever unfolded it at all. I can make that scrap of paper say whatever I most fear. Eranil never said whose name belonged in the note. | What if he did choose to leave? → 1 |

After the farewell, the player can speak, sit with her, or leave. Speaking to Nightwind later gives access to page 1.

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | She grants his request and takes his head so he cannot rise. For a long time she sits beside him. At last her thumb finds the nick in the ring. “I thought it would hurt less to know he wanted it. It doesn’t. But he can rest now.” | Do you want to talk about him? → 1 |
| 1 | Not about how he died. | What was he like at home? → 2<br>I can sit with you a while. → 3 |
| 2 | “He peeled apples for me. He could take the skin off in one long curl. I used to hang them over my ears, and he would bow and call me Lady Longlocks. Mother had to sweep up after the pair of us.” Nightwind rubs her cheek with her sleeve. “I had forgotten that silly name.” | Leave |
| 3 | **Narrator** · Nightwind makes room for you beside her. After a while she leans her shoulder against yours. | Leave |

### Sten and Ketil

Script · [FjellheimGuards.cs](../src/Sanctuary.Content/FjellheimGuards.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sten** · Hold there. The Thing is closed. A few steps back, if you please. | May I speak with the Jarl? → p. 1 |
| 1 | **Ketil** · Jarl Asbjorn receives no visitors just now. If it’s something we can answer, ask away. | What sort of man is the Jarl? → p. 2<br>Tell me about Fjellheim. → p. 3<br>Why is the Thing closed? → p. 4 |
| 2 | **Sten** · Asbjorn Isisson. The winter the ice took our pier, he stood waist-deep in the water and held a rope till the last man was ashore. That’s the man whose door I guard. | Tell me about Fjellheim. → p. 3<br>Why is the Thing closed? → p. 4 |
| 3 | **Ketil** · Fjellheim’s an old trading outpost of the Ostmen. The northern tribes bring their furs here, and ships from Britannia meet them at our pier. See the warehouse down the road? You can buy wares there yourself. | What sort of man is the Jarl? → p. 2<br>Why is the Thing closed? → p. 4 |
| 4 | **Sten** · Something serious has happened. We’ve been asked to hold this door and keep our counsel. That’s all I’m at liberty to say. | What sort of man is the Jarl? → p. 2<br>Tell me about Fjellheim. → p. 3 |

### Wolfgang

Script · [Wolfgang.cs](../src/Sanctuary.Content/Wolfgang.cs)

**Recruit**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Wolfgang** · Good day, Avatar. The captain says I ought to look people in the eye when I speak. I am working on it. | Leave |

**Company**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Wolfgang** · I am ready when thou art, Avatar. At least, I think I am. | Training → p. 1<br>Justice → p. 2<br>Equipment → Open equipment<br>The City → p. 3 |
| 1 | **Wolfgang** · Captain Geoffrey put me on shield drill all winter. If something comes at us, let me take the first blow. That part I know. | Training → p. 1<br>Justice → p. 2<br>Equipment → Open equipment<br>The City → p. 3 |
| 2 | **Wolfgang** · If a man is about to hurt someone, I'll kick his knee out and answer for it after. The captain says I ought to learn to tell when someone is about to hurt a soul and when he is merely loud. I think I understand. In the yard, anyway. | Training → p. 1<br>Justice → p. 2<br>Equipment → Open equipment<br>The City → p. 3 |
| 3 | **Wolfgang** · Britain rings by its bells and answers by its gates. I know the castle yard where Captain Geoffrey drilled me all winter, the market steps where the watch buys its bread, and the streets I walk now as a guard are the ones I walked as a boy stealing bread. Same city either way. Different man on the pavement. | Training → p. 1<br>Justice → p. 2<br>Equipment → Open equipment<br>The City → p. 3 |

**Trusted dialogue**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Wolfgang** · I am ready when thou art, Avatar. At least, I think I am. | Training → p. 1<br>Justice → p. 2<br>Equipment → Open equipment<br>The Streets → p. 3 |
| 1 | **Wolfgang** · Captain Geoffrey put me on shield drill all winter. If something comes at us, let me take the first blow. That part I know. | Training → p. 1<br>Justice → p. 2<br>Equipment → Open equipment<br>The Streets → p. 3 |
| 2 | **Wolfgang** · If a man is about to hurt someone, I'll kick his knee out and answer for it after. The captain says I ought to learn to tell when someone is about to hurt a soul and when he is merely loud. I think I understand. In the yard, anyway. | Training → p. 1<br>Justice → p. 2<br>Equipment → Open equipment<br>The Streets → p. 3 |
| 3 | **Wolfgang** · I did not learn to fight in the yard. I learned in the alleys. I stole bread and fought whoever meant to take it back. One night I picked a fight I could not finish. Geoffrey pulled me out, still breathing. I wanted to be the sort of guard who would do that for someone like me. That is why I signed on. | Training → p. 1<br>Justice → p. 2<br>Equipment → Open equipment<br>The Streets → p. 3 |

### Wolfgang, Julia and Bess Wren

Julia leads the Britain tinkers at 1425, 1653. Ask her about the space in the pump. Wolfgang needs three travelling levels, his existing difficult-victory trust, or a week at the level cap. He must accompany the Avatar for the promise, the burglary and the return. [Quest script](../src/Sanctuary.Content/WolfgangQuest.cs)

**At the tinker’s bench**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Julia | Avatar! Hold this end a moment. Still got a steady hand, I see. I run the shop now. The others mind the counter, which leaves me time for this contraption. | What are you making?<br>It’s good to see you again. |
| Julia | A pump for the courts down by the river. Their shallow wells go sour whenever the river rises. This draws from the clean gravel below. One handle, two bolts. Anyone with a spanner can mend it. I wish we'd had one at the shelter in Minoc. | What goes in that gap? |
| Julia | A brass valve plate. I filed it true against that seat, then put it down to answer the door. When I turned back it was gone. Pennies for the brass. A fortnight to fit another. I haven't the first idea where it's gone. | Leave |
| Julia | Last time I put a tool in thy hand we ended up walking halfway across Britannia. Come and see what I'm making when thou hast a moment. | Leave |

**Wolfgang’s confidence**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Wolfgang | I know somebody who could take a plate off a bench without shifting the filings. We used to run together. I was the lad who stood at the alley mouth and hit people when they asked for their money back. | What became of the others? |
| Wolfgang | Some went to Nujel’m. A few catch slaves up by Wrong. Geoffrey found me bleeding on a doorstep. He sat there till morning, then took me to his yard. I never told him about Bess. | Who was Bess? |
| Wolfgang | My best friend. I used to mend the same hole in her glove just for an excuse to hold her hand. Never did tell her. She joined the thieves’ guild here in Britain. I'll take thee to her, but give me thy word she won't be prosecuted. | You have my word. No charges.<br>What if I refuse?<br>Let me think. |
| Wolfgang | Then we part here. I wore that shield because Geoffrey gave me a chance. I won’t use it to bring her in. If thou refusest, I leave thy company for good. Thou wilt never recruit me again. | Refuse. Wolfgang leaves permanently.<br>I promise to spare her.<br>Leave this undecided. |
| Wolfgang | Aye. Come find me when thou knowest. | Leave |

**Down the ladder**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Wolfgang | Thank thee. There’s a ladder by the canal in Britain. Come down into the sewers with me. | Leave |
| Wolfgang | Mind the step. I used to take it two at a time. The guild has the big room in the northwestern corner. Bess always liked the seat where she could see who came in. | Leave |

**The guild in the northwestern sewer room**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Wolfgang | “Still sit facing the door, Bess?” She looks at his shield. “Still stand in it, Wolf?” He takes the shield off his arm. “You took a brass plate from Julia’s bench. That pump was for the courts. Your mother still draws her water there.” | Let her answer. |
| Bess | “I thought it was a bit of scrap. Man in Trinsic paid me to lift it. Paid on delivery, so you can stop looking at my pockets.” Her hand goes to the patch on her glove. | Who paid you? |
| Bess | “You walk up to his door in that coat and demand it back, the guild has sold a customer’s name to a guard. Nobody will ever trust us again. You want it, you steal it. Promise me, Wolf.” | Wait for Wolfgang. |
| Wolfgang | “I’ll do it myself. No warrant. No one will hear your name.” Bess looks past him. “And you, Avatar?” | Agreed. We’ll take it back quietly.<br>We’ll come back. |
| Bess | “Merrick Vale. Big house at the northern end of Trinsic. You can see his upstairs windows from the road. And Wolf? Keep that shield. It suits you.” | Leave |
| Bess | “Then his name stays here.” | Leave |

**The house at the northern end of Trinsic**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Wolfgang | That must be Vale’s house. Stay where thou canst see the windows. If anyone asks, thou art waiting for a friend. It’ll even be true. | I’ll wait here. |

**Wolfgang changes into plain clothes**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Narration | Wolfgang rolls his guard coat around his shield. In a plain carter’s smock he scarcely draws a glance. You keep your distance. He walks once round the house. At the dark window his head dips out of sight, then one boot disappears over the sill. | Keep watch. |
| Narration | Light spills across the cobbles. A man shouts upstairs. Another voice answers much nearer the window. You hear the long scrape of swords leaving their scabbards. | Look for Wolfgang. |

**The getaway**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Wolfgang | Wolfgang lands beside you, panting. Something brass is digging a circle into his palm. “Got it. They’ve gone for the front door. Come on!” | Run with him or close → 1842, 2779 |

Once clear of the house, Wolfgang can talk on the road. “About the break-in…” reopens the conversation while he carries the plate. Either return is available immediately.

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | Give me a breath. There. Back to Britain. We can put this straight into Julia’s hand, or we can take it to Bess. Here, feel how little the thing weighs. All that fuss getting it back. | You promised her rather quickly. → 1<br>Did you enjoy getting back in that window? → 3 |
| 1 | She asked whether my word still meant anything. I wanted to say yes. | And what makes you trust her word? → 2<br>Did you enjoy the climb? → 3 |
| 2 | She knew where I slept when there was money on my head. I woke up one morning with her coat over me. She’d sat up in her shirtsleeves all night. I reckon I know what her word costs her. | And the climb? → 3 |
| 3 | Getting the sash up with one finger? Aye. I was grinning like a fool. Then somebody inside called out to his little girl to get back in bed. I used to hear a voice like that and think only of how long I had to get clear. | You promised Bess rather quickly. → 1 |

**Return the plate directly**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Julia | That’s my plate. See the crescent where my file slipped? Whoever wanted this went to a great deal of trouble for three pennies’ worth of brass. | Merrick Vale of Trinsic paid to have it taken. |
| Julia | Merrick Vale! He sells little blue bottles of ‘well cordial’ down by the river. A widow from Bell Court gave me a taste. Cloves and burnt sugar. Her water still turned brown. A working pump would cost him a whole street of customers. | Hand Julia the valve. |

**Give Bess the chance to return it**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Bess | “You got it. So why bring it back down here?” Bess keeps both hands flat on the table. | Hear Wolfgang out. |
| Wolfgang | “When Geoffrey picked me up I thought the most I could hope for was that he’d forget my face. He did better than that. Take it back yourself, Bess. I'll go in with you.” | We’ll both stand beside you. |

**Bess agrees**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Bess | Bess takes the plate by its edges. “I’d sooner face those swords of yours. Oh, give it here. Before I find a reason to sit down again.” | Go to Julia together or close → Britain workshop |

**At the bench together**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Bess | Bess lays the plate on the bench. “I took this. Merrick Vale hired me. I thought if I did it myself I could give you a clever reason. I haven’t got one. I’m sorry.” | Let Julia answer. |
| Julia | “Vale? The man with the well cordial? He's down in Bell Court every time the river floods. Those little blue bottles cost a day’s bread. I wondered why he took such an interest in my pump.” Julia turns the brass over. | What will you do? |
| Julia | “There was a wet thumbprint on that bench. No scratch on the seat, though. Steady fingers. I need a second pair here. I’ll keep this between us if you promise me one thing. Think about an apprenticeship. Honestly think about it.” | Look at Bess. |
| Bess | “I could come tomorrow. Just to see.” She glances at Wolfgang. “Do you think the coat would suit me?” He lays his shield down to work the handle. “I think I'd like to find out.” | Help them draw the first pail. |

**After either return**

| Speaker | Dialogue | Player replies |
| --- | --- | --- |
| Wolfgang | Wolfgang waits until the little girl at the head of the queue has both hands on her pail. Then he picks up his shield. “When Geoffrey took me in, I thought wearing this meant nobody would ever ask who I’d been. Now I hope somebody does. Come on, Avatar. Let’s walk her home.” | Leave |
| Julia | Hear that squeak? Neither do I. Three courts have put their own pumps together from my drawings. One of them’s sent me a better handle. | Leave |

**On a later visit**

| Speaker | When | Dialogue |
| --- | --- | --- |
| Bess | At Julia’s shop after she returned the valve | She’s let me take the lock on the tool drawer apart. I’ve got to put it back by dinner. |
| Bess | In the guildroom without a quest conversation | If you came down here looking for something, take care nobody finds you first. |
| Wolfgang | Greeting after either return | Ready, Avatar. Give me the street side. I like to see who might need a hand. |
| Wolfgang | Asked about Justice afterwards | Geoffrey could have locked me up. Instead he sat with me till I could stand. Next lad I find bleeding in an alley gets the same chance. |
| Wolfgang | Rejoining from the inn afterwards | Shield’s by the door. I’m ready, Avatar. |
| Geoffrey | Asked about his recruit after Wolfgang leaves for good | He handed in his orders. He didn’t tell me where he was going. |

The final page uses Wolfgang’s veteran portrait. Julia continues to lead the shop. Bess appears there for the Avatar who brought her back, and stays in the guildroom for the Avatar who returned the plate directly. Choosing the permanent refusal closes the journal chapter and ends recruitment for that Avatar. Closing the choice before confirming leaves it open.

## Britain and the campaign

### Ayila

Script · [AyilaInn.cs](../src/Sanctuary.Content/AyilaInn.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Ayila** · Good day. I am Ayila. If you have left a travelling companion in my care, I would be delighted to send for them. Should your present companion require a room, that too can be arranged. | Call Companion → Show roster<br>Dismiss Companion → Offer dismissal<br>About the inn → inn topics |

**Say to**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Ayila** · [No companions at the inn] I am afraid none of your companions are in residence at present.<br>[Travelling alone] You appear to be travelling alone at present. Do let me know if that changes.<br>[Companion could not stay] I am afraid I cannot receive your companion just now.<br>[Dismiss] Very good. I shall see that {companion name} is made comfortable.<br>[Already travelling with a companion] One travelling companion at a time, if you please. I would be happy to arrange a room for the one accompanying you.<br>[Unable to pay 500 gold] I am afraid the 500 gold must be paid in full before I send anyone down.<br>[No space to meet] The room I had in mind is occupied. If you would be so kind as to try again in a moment.<br>[Companion could not be called] I am afraid I cannot send for that companion at present. | Call Companion → Show roster<br>Dismiss Companion → Offer dismissal<br>About the inn → inn topics |

**Show roster**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Ayila** · Whom shall I send for? The charge is 500 gold, payable when you call them. | {companion name} → Call<br>Previous → Show roster [Previous roster page available]<br>Next → Show roster [More companions to list] |

**Offer dismissal**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Ayila** · Shall I make up a room for {companion name}? I can send for them at your convenience. | Leave {companion name} Here → Dismiss<br>Keep Travelling → Begin conversation |

**Reunion with a companion called to the inn**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Returning companion** · [Iolo] It is good to see thee again, my friend. Quite a tale thou hast brought back. Give me a moment for my crossbow, and we shall be on our way.<br>[Wolfgang after the pump is restored] Shield’s by the door. I’m ready, Avatar.<br>[Wolfgang] I think I've got it. I should have taken notes, but I was listening. Just let me fetch my shield and I'm ready.<br>[Nightwind] I am glad thou hast come. My bow is close at hand.<br>[Merydwen] I leave you alone for a little while and you come back with a story like that. Right, let me get my bow.<br>[Celeste with her equipment recovered] I have my kit, and my father's shield is with me. Shall we carry on with our investigation?<br>[Celeste] I'm ready to travel, but my kit is still in the torture chamber in Covetous. Wilt thou help me fetch it?<br>[Grind] My axes are here. Good. Hold the door a moment, would you? These ceilings were built for shorter men.<br>[Fujimoto] I will leave the room as I found it. One moment while I put away the cup.<br>[Red Moon] I heard your step on the stairs. You still put the left foot down harder.<br>[Zevior before treatment] My satchel, if you would. I can manage the stairs. It is the turn at the bottom that gives this wing trouble.<br>[Zevior] There you are. Ayila kept my place with a spoon. Let me find something flatter to put in my notebook.<br>[Other cases] I'm glad to see thee again. Thank thee for bringing me up to date. Shall we set out? | Leave |

**About the inn**

If Wolfgang is currently in residence and alive, page 0 also offers “How is Wolfgang settling in?” → p. 3.

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | Mind the third stair. It creaks. I had a man in to mend it once, and spent a whole night getting up to see whether the late coach had come. I paid him to put it back. | Who takes the late rooms? → p. 1<br>Has business changed? → p. 2 |
| 1 | Carters. People coming in to see a healer. Yesterday a girl arrived with six hens in a basket. I charged for one bed. The hens were at work long before the cook. | Has business changed? → p. 2 |
| 2 | People used to book by the night. Now they ask if I will keep a key till someone comes back. I had to have a second row of hooks put in behind the desk. | Who takes the late rooms? → p. 1 |
| 3 | He asked whether breakfast had a muster bell. I told him it had a smell, and he would learn to recognise it. | Did he? → p. 4 |
| 4 | He went straight into the kitchen to learn what it smelt like. Cook gave him a pan to scour. I fancy he will recognise porridge in any company now. | Leave |

### Elowen Marr

Script · [CampaignActors.cs](../src/Sanctuary.Content/CampaignActors.cs)

**Dialogue for**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Elowen Marr** · Elowen Marr. If it takes on cargo, lets down a gangplank, or makes trouble at my docks, I hear about it. What can I do for thee? | About the harbour → p. 1<br>Sail to Fire Island → Sail to fire [Fire Island passage unlocked]<br>Sail to Fjellheim (Dagger Isle) → Sail to dagger [Dagger Isle passage unlocked] |
| 1 | **Elowen Marr** · What wouldst thou know about Britain’s harbour? | Ships → p. 2<br>Trade → p. 3<br>Other harbours → p. 4<br>Back → p. 0 |
| 2 | **Elowen Marr** · A stout keel matters more than a fine figurehead. Ships wear out from the bottom. That's where I look first. | Ships → p. 2<br>Trade → p. 3<br>Other harbours → p. 4<br>Back → p. 0 |
| 3 | **Elowen Marr** · Britain takes in grain, timber and fish. We send out finished goods. Let one cargo run late and you'll hear from every shop on the quay. | Ships → p. 2<br>Trade → p. 3<br>Other harbours → p. 4<br>Back → p. 0 |
| 4 | **Elowen Marr** · Vesper's built around its water. Jhelom's sailors know every little island to the south. If thou art bound for Moonglow, watch for the light from the Lycaeum. | Ships → p. 2<br>Trade → p. 3<br>Other harbours → p. 4<br>Back → p. 0 |

### Geoffrey

Script · [BritainStory.cs](../src/Sanctuary.Content/BritainStory.cs)

**Before**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Geoffrey** · Avatar. It has been too long. I captain the city guard now, as thou canst see. Go and finish whatever business brought thee to Britain. Come back when thou art free. I have someone I should like thee to meet. | Leave |

**After**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Geoffrey** · I heard Iolo has hung up his crossbow. This is Wolfgang, one of my recruits. He's steady behind a shield and green as spring grass. A spell on the road with thee would do him good. Wilt thou take him along? | Wolfgang → p. 1<br>Travel Together → Recruit<br>Later → p. 2 |
| 1 | **Wolfgang** · If the captain thinks I am ready, then I am ready. I should like to come, if thou wilt have me. | Travel Together → Recruit<br>Later → p. 2 |
| 2 | **Geoffrey** · I shall keep him on drill until thou returnest. | Leave |

**Joined**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Geoffrey** · How fares my recruit? Watch what he does when trouble comes. That will tell thee more than anything he tells thee here. | Leave |

**Recruit**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Geoffrey** · I did not send thee with the Avatar to learn how to win fights, lad. I sent thee to learn which fights are worth having. | Wolfgang → p. 1 |
| 1 | **Wolfgang** · Aye, Captain. I shall try to remember. I have all my kit, Avatar. I checked twice. | Leave |

### Geoffrey, Lord British and the inn council

Geoffrey’s summons changes as the campaign advances. Lord British grants passage and later receives the victorious player. The final scene takes place with Jaana, Iolo and Dupre at the New Haven inn.

Script · [CampaignActors.cs](../src/Sanctuary.Content/CampaignActors.cs)

**Geoffrey after the proclamation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Geoffrey** · Listen to the streets, Avatar. I had almost forgotten how Britain sounds with her people home. | Leave |

**Geoffrey**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Geoffrey** · [British] Avatar! At last. I've been looking for thee everywhere. Lord British has called for thee. He has urgent news and needs thy help. Come to the castle as soon as thou canst.<br>[Blackthorn] Avatar, a moment. I've worn myself to the bone trying to keep order. Lord British fell ill, and Lord Blackthorn asks for thee. Half the guard no longer reports. Some who do are drunk. I've caught men taking bribes, and there aren't enough honest hands to replace them. Thou wilt find Blackthorn and Shamino in the throne room at Castle Britannia.<br>[Victory] Avatar! Everyone has heard what thou didst. I can hardly walk the bridge without someone wanting to shake my hand on thy behalf. Lord British asks for thee at the castle. I think he has something for thee.<br>[Empty towns] The king is gravely ill. Blackthorn too, now. Most folk have gone to ground. There must be one last source of this evil. A dungeon, perhaps, as before. I wish I could tell thee more. The others are meeting at the Bountiful Harvest Inn in New Haven. I cannot leave my post, even with no one left to guard. | Leave |

**Lord British after the proclamation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord British** · The streets have filled again, Avatar. Britannia remembers what thou didst for her. | Leave |

**The victory audience**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord British** · When I could scarcely rise from my bed, thou foughtest on for all of us. By my word and in the hearing of Britannia, I name thee Hero of the People. Thou hast earned use of our wardrobes and the right to make a home here. | Thank thee → Proclaim |

**British**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord British** · Mariah and the mages of the Lycaeum have felt waves of magical energy rising from Hythloth. Fire Island trembles with each one. They fear the very ground beneath it will give way. I need thee to find what stirs below and put an end to it. | Fire Island → p. 1 |
| 1 | **Lord British** · I will give thee passage by ship. Speak to Elowen Marr at the Britain docks. She has my orders to take thee to the island whenever thou hast need. | I’ll speak to Elowen → Grant passage |

**The king grants passage to Fire Island**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord British** · Then go with my blessing, Avatar. | Leave |

**The royal proclamation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord British** · Go where thou wilt, Hero of the People. Thou art always welcome in Britain. | Leave |

**Inn council**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Jaana** · I keep thinking of the mages in Shame. Such power, held for so long beneath the earth. If something has stirred them, it could reach further than we think. | Iolo → p. 1 |
| 1 | **Iolo** · I would look in Wrong. A place may keep its doors barred long after the gaolers have fled. What if something is still inside? | At the door → p. 2 |
| 2 | **Dupre** · The tavern door opens and Dupre steps in. “Thy guesses are as good as mine, but consider Destard. Dragons and wyrms dwell there, and they suffer no lesser foe to live among them. What could make even those beasts afraid?” | Iolo → p. 3 |
| 3 | **Iolo** · Destard? I don't know. I would still wager on Wrong. | Jaana → p. 4 |
| 4 | **Jaana** · Dupre has a point. If evil has settled among such creatures, it had to be stronger than they are. I would begin in Destard. | Leave |

### Halden Rook and Nessa Vale

Script · [CampaignActors.cs](../src/Sanctuary.Content/CampaignActors.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Halden Rook and Nessa Vale** · [Dagger Isle] I’m Halden Rook. The wind’s turning, but we can still make Britain before dark.<br>[Otherwise] Nessa Vale. I’ve a boat ready for Britain if thou hast finished on the island. | Sail to Britain → Sail to britain<br>What do you carry? → p. 1 |

“What do you carry?” → p. 1. Both answers offer “Back to the crossing”.

| Skipper | Answer |
| --- | --- |
| Halden | Furs outward, flour on the way home. Once a little lad paid me with a mitten to take a letter to his father in Britain. The reply came back wrapped round the other mitten. |
| Nessa | I keep a bucket by the plank. Shake the black grit out of thy boots before coming aboard. A fellow once brought half the island into my bunk by way of a borrowed blanket. |

### Iolo at the bard college

When Iolo has retired, he opens at page 2 when he gives the runebook, page 3 if the pack is full, or page 0 on a return visit. Recovering his gear opens page 5. The solo greeting applies when he went ahead to the college.

Script · [BritainStory.cs](../src/Sanctuary.Content/BritainStory.cs)

**College**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Iolo at the bard college** · My first class knew every tune and none of the words. We shall get there. If thou hast something mysterious in thy pack, let me look it over. For thee, there is no charge. | Runes → p. 1<br>Identify Pack → Identify pack<br>Recover Gear → Recover stored equipment and open college p. 5<br>Dungeon Reports → p. 4 |
| 1 | **Iolo at the bard college** · There may be more travel runes out there. If thou findest one already marked, slip it into the book. An old road is worth keeping, even when thou hast no plans to take it. | Runes → p. 1<br>Identify Pack → Identify pack<br>Recover Gear → Recover stored equipment and open college p. 5<br>Dungeon Reports → p. 4 |
| 2 | **Iolo at the bard college** · Here is my runebook. I've put a rune to this college inside it. More marked runes may be out there for thee to find. And shouldst thou find something thou canst not identify, bring it here. An old friend pays nothing. | Runes → p. 1<br>Identify Pack → Identify pack<br>Recover Gear → Recover stored equipment and open college p. 5<br>Dungeon Reports → p. 4 |
| 3 | **Iolo at the bard college** · I have the runebook here. Make a little room in thy pack, and I shall give it to thee. | Identify Pack → Identify pack<br>Recover Gear → Recover stored equipment and open college p. 5<br>Dungeon Reports → p. 4 |
| 4 | **Iolo at the bard college** · Reports speak of danger coming from the eight dungeons tied to the Anti-Virtues. They agree on little save that the trouble grows. | Runes → p. 1<br>Identify Pack → Identify pack<br>Recover Gear → Recover stored equipment and open college p. 5<br>Dungeon Reports → p. 4 |
| 5 | **Iolo at the bard college** · Thy pack has all it could hold. If there is aught left, I shall keep it here for thee. | Runes → p. 1<br>Identify Pack → Identify pack<br>Recover Gear → Recover stored equipment and open college p. 5<br>Dungeon Reports → p. 4 |

**Solo**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Iolo at the bard college** · I came on ahead to the college. They have given me a room full of eager voices and only one lute between them. I think we shall manage. | Identify Pack → Identify pack<br>Dungeon Reports → p. 1 |
| 1 | **Iolo at the bard college** · Reports speak of danger coming from the eight dungeons tied to the Anti-Virtues. They agree on little save that the trouble grows. | Identify Pack → Identify pack |

### Jaana, Dupre, Merydwen, Nightwind, Shamino and Wolfgang

These versions appear while the towns are empty. Speaking to Jaana or Dupre opens the inn council. Nightwind has her own shore greeting.

Script · [CampaignActors.cs](../src/Sanctuary.Content/CampaignActors.cs)

**Conversation · Wolfgang**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Wolfgang** · I keep thinking about the men who stayed behind. Here, at least, I can keep a watch for those who got out. | Leave |

**Conversation · Merydwen**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Merydwen** · I have walked through empty towns before. Never so many in one journey. I'm glad there's still a fire here. | Leave |

**Conversation · Shamino**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Shamino** · I’ve walked the roads between villages at dusk. I never heard them this quiet when folk were still about. | Leave |

**Nightwind at the shore**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Nightwind** · I keep catching myself looking for chimney smoke across the water. When there was smoke I never gave it a thought. | Leave |

### Linnet the stylist

For an eligible companion nearby, Linnet adds a second mirror option beside the player’s own. Browsing either mirror is free.

Script · [HavenHairStylist.cs](../src/Sanctuary.Content/HavenHairStylist.cs)

**With a companion at the mirror**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Linnet the stylist** · Come, have a look in my mirror. A cut is ten thousand gold, and so is a dye. Trying them on costs thee nothing. | Look in the mirror → Open the player’s styling mirror<br>Style {companion name} → Open the companion’s styling mirror<br>How do you choose a colour? → p. 1 |

**At the mirror**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Linnet the stylist** · Come, have a look in my mirror. A cut is ten thousand gold, and so is a dye. Trying them on costs thee nothing. | Look in the mirror → Open the player’s styling mirror<br>How do you choose a colour? → p. 1 |

“How do you choose a colour?” → p. 1, whether the Avatar visits alone or with a companion.

| Page | Line | Player replies |
| --- | --- | --- |
| 1 | A woman once brought me a lock of hair in a locket and asked for that exact brown. I mixed three pots before she told me it was her own hair, from when she was twelve. We took it to the window to see it properly. | Did she choose it? → p. 2 |
| 2 | She chose the silver she came in with. Asked me to trim it above her ears so her grandchild could see her earrings. I like a mirror that earns its keep either way. | Leave |

### Lord Blackthorn and Shamino

Script · [CampaignActors.cs](../src/Sanctuary.Content/CampaignActors.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord Blackthorn** · The king is resting. If thou hast business with the guard, find Geoffrey at the bridge. | Leave |

**After the campaign**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord Blackthorn** · The king is well enough to hold court again. Have you been to see him? | Leave |

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord Blackthorn** · The king cannot rise from his bed. I have requisitions from every town and scarcely a guard to send them. Where is it coming from? It must be one of the anti-virtue dungeons. Beyond that, I have nothing. | Shamino → p. 1 |
| 1 | **Shamino** · I have no proof. But we found one evil nesting on Fire Isle. I would see what another island conceals before dismissing it. | Which island? → p. 2 |
| 2 | **Shamino** · Dagger Isle. Deceit lies there, and a boat from Britain can take thee across. | Blackthorn → p. 3 |
| 3 | **Lord Blackthorn** · Islands and symmetry. Childish reasoning, Shamino. Still, if the Avatar wishes to follow that lead, I can provide passage. Elowen Marr will take thee to Dagger Isle. | I’ll look in Deceit → Grant passage |

**Passage arranged with the harbour master**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord Blackthorn** · I will send word to the docks. If Shamino is right, I shall be glad to hear it. | Leave |

### Lord British

Script · [BritainStory.cs](../src/Sanctuary.Content/BritainStory.cs)

**Waiting**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord British** · Avatar, it is good to see thee in Britain. I have heard Iolo is looking into the trouble. If he travels with thee, bring him here. I would hear what he has learned. | Leave |

**After**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord British** · Follow what leads thou findest, Avatar. I must see to matters here, but my door is open when thou hast news. | Leave |

**Audience for**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Lord British** · Welcome, old friend. Iolo, thou hast brought the Avatar a long way. What news dost thou bring? | Reports → p. 1 |
| 1 | **Iolo** · I have heard the same story from too many corners of Britannia. Creatures are driving folk from places where they once worked in peace. Reports speak of danger coming from the eight dungeons tied to the Anti-Virtues. They agree on little save that the trouble grows.<br>[After the mine investigation] [Iolo witnessed the fight]  We fought an ogre below the New Haven mine. It had powers I have never seen in one of its kind.<br>[Otherwise]  The Avatar tells me an ogre below the New Haven mine wielded powers unknown to me. | How can I help? → p. 2 |
| 2 | **Lord British** · The reports that reach me grow more troubling by the day. Find out what lies behind them, Avatar. My duties bind me to Britain, but I can hear whatever thou learnest. | Iolo → p. 3 |
| 3 | **Iolo** · Here we part ways, my friend. I have carried this crossbow further than I meant to. There are young bards at the college who ought to learn these songs while I can still remember the verses. | The Bard's College → p. 4 |
| 4 | **Iolo** · [Already met Geoffrey] Geoffrey asked thee to return when our business was done. Before thou settest out again, find me at the bard's college. I have something for thee.<br>[Otherwise] Before thou settest out again, find me at the bard's college. I have something for thee. | Until Then → Finish audience |

### Shamino

Script · [CampaignActors.cs](../src/Sanctuary.Content/CampaignActors.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Shamino** · Blackthorn is taking every report himself these days. If the captain sent thee, speak with him first. | Leave |

## Cove and the wilderness

### Alden

Script · [CoveStory.cs](../src/Sanctuary.Content/CoveStory.cs)

**Waiting**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Alden** · Jaana's got the ferry on town business just now. You'll need her word before I can take you across. | Who knows your boat? → p. 1 |

**Destinations**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Alden** · Jaana said you'd come by. Boat should be back any moment, with any luck. Britain or Vesper today? | Britain → Depart<br>Vesper → Depart<br>Who knows your boat? → p. 1 |

**The landing is crowded**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Alden** · The landing is crowded. Give it a minute and ask me again. | Leave |

Before and after Jaana grants passage, “Who knows your boat?” → p. 1.

In Vesper the children fish off the landing. They know my wake well enough to lift their lines without looking up. First time I took a bigger boat in, I owed three of them new floats.

### Gnaw

Script · [CoveGnaw.cs](../src/Sanctuary.Content/CoveGnaw.cs)

**Pact**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Gnaw** · Master's dead. Left Gnaw in the dirt with his chalk and his bones. I can smell the Abyss through the circle, but I can't find the way back. | The Abyss → p. 1<br>A Bargain → p. 2 |
| 1 | **Gnaw** · Home. I don't care if it burns. Anywhere but sitting here till the rain washes the circle clean. | A Bargain → p. 2 |
| 2 | **Gnaw** · Help me through and you can have what's left of my gold and my things. Just get me out of this forest. | Speak the Dispel → Dispel |

**Pack too full for the reward**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Gnaw** · Make room for my things first. I'm holding up my end of the bargain. | Speak the Dispel → Dispel |

### Jaana

Script · [CoveStory.cs](../src/Sanctuary.Content/CoveStory.cs)

**Show**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Jaana** · [Druid] [First visit] Avatar! Come, sit with me a while. It does my heart good to see another druid in Cove. I have spent so much time listening for the orcs that I almost missed what the woods were telling me.<br>[Otherwise] Welcome back, my friend. I'm glad thou hast come. I have been out among the trees again, trying to make sense of what I feel there.<br><br>I cannot put my finger on it, but something feels wrong of late. Even on still days, the woods have the hush that comes before the first frost, as if all of nature were bracing for winter. I cannot tell what it is bracing against.<br>[Other classes, first visit] Avatar. Oh, it is good to see thee. Come in. I had begun to wonder whom I might ask for help. The orcs have worn the guard thin, and I would be grateful for anything thou canst do to give them some rest.<br>[Otherwise] Welcome back, my friend. How hast thou fared on the road?<br>[Discussing Covetous] [After a report] Covetous is the nearest dungeon to Cove. It was dangerous long before any of this began, and it sprawls. Go prepared if thou meanest to explore it. A short way down can turn into a long way back.<br>[Read letter] I kept hoping they had simply been delayed. Thank thee for finding them, my friend. I cannot bring them home now, but at least I know what became of them. Tell the ferryman I sent thee. Cove will cover thy passage to Britain or Vesper whenever thou needest it. | The Orcs → p. 1<br>Orc Bounty → Show exchange<br>The Ferry → p. 2 [Unlocked]<br>The Messenger's Letter → Read letter [Carrying the letter before unlocking the ferry]<br>Signs in the Wild → Discuss signs [Druid] |
| 1 | **Jaana** · [After receiving the letter] The orcs still come back, and my guards still need their sleep. I have set money aside for every ear from the raiders. Fifty gold. That promise stands.<br>[Before] They raid often enough that the guards hardly sleep. The town will pay fifty gold for each orc ear from this tribe. I had hoped Vesper would send help, but my messenger has yet to return. | The Orcs → p. 1<br>Orc Bounty → Show exchange<br>The Ferry → p. 2 [Unlocked]<br>The Messenger's Letter → Read letter [Carrying the letter before unlocking the ferry]<br>Signs in the Wild → Discuss signs [Druid] |
| 2 | **Jaana** · The ferryman waits at the north end of the docks. Tell him I sent thee. He will take thee to Britain or Vesper whenever thou hast need. | The Orcs → p. 1<br>Orc Bounty → Show exchange<br>The Ferry → p. 2 [Unlocked]<br>The Messenger's Letter → Read letter [Carrying the letter before unlocking the ferry]<br>Signs in the Wild → Discuss signs [Druid] |

**Discuss signs**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Jaana** · Thou hast been farther afield than I. Tell me what thou hast learned, and perhaps we can make better sense of what the woods are telling us. | Lord British's Quest → Discuss covetous [Heard the royal investigation or audience]<br>Iolo's Reports → Discuss covetous [Heard Iolo’s dungeon reports]<br>The Ogre in the Mine → Discuss covetous [Krulg defeated]<br>The Nearest Dungeon → Discuss covetous |

**Show exchange**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Jaana** · [Unlocked] Cove still pays fifty gold per ear. I can also offer thee some of the gear we've set aside for those who defend the town.<br>[Otherwise] Cove pays fifty gold per ear. The gear exchange opens after 50 ears have been turned in. So far, thou hast brought me {turn-ins}.<br>[Pack has no trophies] I see no ears from the raiders in thy pack. Come back when thou hast some. Every one makes the guard's next watch a little easier.<br>[Pay bounty] The town owes thee {gold paid} gold. Thou hast brought {total turned in} {ear or ears} in all. [The exchange has just opened] You've done our town a great service. I can offer thee gear in exchange from now on.<br>[Other turn-ins] It will do the guards good to know they have someone to share the work. | Exchange for Gold → Pay bounty<br>Exchange for Items → Open the gear exchange<br>Back → Begin conversation |

**Reports to Jaana and her belt reward**

- So Lord British has asked thee to learn what lies behind the trouble. I'm glad he is listening. By the time word reaches the throne, folk out here have usually been living with it for weeks.
- All eight dungeons? I trust Iolo to know the difference between a rumour and a warning. If the trouble has stirred in so many places at once, I wonder what else he and I have been overlooking.
- I am glad thou brought down that ogre. Powers like those in the New Haven mine give me more cause for worry than its size or its strength ever could.
- I have a belt for thee. Make some room in thy pack and ask me about Covetous again before thou goest.
- Cove owes thee, my friend. Take this belt. It holds eight potions, and down there thou wilt need them.

### Orvath

Each question disappears once asked. After two questions Orvath gives the warning below. A third question starts combat unless the speaker is a Warlock. A Warlock can ask him to return to the Abyss after all three.

Script · [HedgeDaemon.cs](../src/Sanctuary.Content/HedgeDaemon.cs)

**Show questions**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Orvath** · Who art thou? How didst thou get here? | “What Happened” → What happened here is none of thy business.<br>“Thy Watch” → My master summoned me to watch over the Hedge Maze. He has been gone a long time now, but I was never relieved.<br>“Thy Master” → My master's name is none of thy business either.<br>Challenge → Begin battle<br>Return to the Abyss → Offer dispel [Warlock after all three questions] |

**Offer dispel**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Orvath** · The Abyss? Yes. I've watched this place long enough. Speak the words and I will go. | Speak the Dispel → Dispel<br>Challenge → Begin battle |

**Pack too full for Orvath’s reward**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Orvath** · Make room for what I leave behind, and then speak the words. | Speak the Dispel → Dispel<br>Challenge → Begin battle |

After two questions · “Two questions I have suffered. Ask a third, mortal, and thou shalt learn how little patience remains.”

### Perrin

Script · [CoveStory.cs](../src/Sanctuary.Content/CoveStory.cs)

**News**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Perrin** · Perrin, town crier. I used to cry the price of fish in this square. These days folk ask me whether the roads are safe. What wouldst thou hear? | Graveyard → p. 1<br>Orcs → p. 2<br>Cove → p. 3 |
| 1 | **Perrin** · The old graveyard lies northeast of town. I used to pass it on my rounds. Then I saw footprints in the mud leading away from the graves, with none leading in. Folk say the ground's cursed. I take the long way round now. | Graveyard → p. 1<br>Orcs → p. 2<br>Cove → p. 3 |
| 2 | **Perrin** · The orcs send a few to watch the road, then come back in numbers. Ask Thomas what his guards have seen. I can tell thee what I hear when the alarm goes up. Doors bolt, shutters close, and folk count who's still outside. | Graveyard → p. 1<br>Orcs → p. 2<br>Cove → p. 3 |
| 3 | **Perrin** · Cove's small enough that I know who's behind every door. Hardened folk, fierce as any I've met. At the first bell, fishers drop their nets and take up spears. Every raid costs us another night's sleep. I wonder how many we have left to spare. | Graveyard → p. 1<br>Orcs → p. 2<br>Cove → p. 3 |

### The Hedge Maze household

Nella is the frightened girl, Tobin the younger son. Hester and Edith share the kitchen conversation. Aldous, Maren, Bram and Roderic each have a single scene.

Script · [HedgeHouseGhost.cs](../src/Sanctuary.Content/HedgeHouseGhost.cs)

**Girl**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Nella** · Her eyes drift toward thee slowly, as if thy presence were reaching her from a great distance. For a heartbeat she sees thee clearly. “Monster!” she screams, and vanishes. | Leave |

**Boy**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Tobin** · Oh, a visitor! I'm Tobin. Mother said there'd be company. I can speak a little while, but I must finish this page before supper. | Family → p. 1<br>Death → p. 6<br>Ghosts → p. 7 |
| 1 | **Tobin** · We're all about the house somewhere. Who were you looking for? | Parents → p. 2<br>Grandparents → p. 3<br>Brother → p. 4<br>Sisters → p. 5 |
| 2 | **Tobin** · Father is upstairs with his papers. His name's Roderic, if you've come on business. Mother's Edith. She's in the kitchen. If you hear an argument, I'd wait a little before going in. | Family → p. 1<br>Death → p. 6<br>Ghosts → p. 7 |
| 3 | **Tobin** · Grandmother Hester is baking today. It's her birthday. Grandfather Aldous is upstairs in his workroom. He says we must keep away from the bottles with the round stoppers. | Family → p. 1<br>Death → p. 6<br>Ghosts → p. 7 |
| 4 | **Tobin** · My brother Bram is down by the tree splitting wood. If he says he's nearly done, you'll know he hasn't really started. | Family → p. 1<br>Death → p. 6<br>Ghosts → p. 7 |
| 5 | **Tobin** · Maren is out with the chickens. Our little sister Nella was inside a moment ago. She goes quiet when there are strangers. | Family → p. 1<br>Death → p. 6<br>Ghosts → p. 7 |
| 6 | **Tobin** · I don't know anything about that. Could we speak of something else? | Family → p. 1<br>Death → p. 6<br>Ghosts → p. 7 |
| 7 | **Tobin** · Ghosts? I haven't seen any. Please, I don't want to talk about that. | Family → p. 1<br>Death → p. 6<br>Ghosts → p. 7 |

**Kitchen**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Narrator** · Hester hums as she stirs a bowl. A dusting of flour lies at her feet. | Listen → p. 1 |
| 1 | **Edith** · Mother! Look at the floor. That was the good flour, and I've scarcely enough left to make the cake. | Listen → p. 2 |
| 2 | **Hester** · There's plenty in the sack, love. Sweep it up and give the batter a stir. The visitors will be here any minute. | Listen → p. 3 |
| 3 | **Edith** · Your birthday, and somehow I'm the one in a hurry. | Listen → p. 4 |
| 4 | **Hester** · Well, I can't very well turn a year older and sweep at the same time, can I? | Leave |

**Aldous**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Aldous** · Where are my ingredients? And the recipe book was right here. Those grandchildren are playing tricks again. Let them try making sense of my notes without it. | Leave |

**Maren**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Maren** · Come on, hens, no loafing today. We need proper eggs for Grandmother's birthday cake. And you, cock: if you crow after I'm already up, what good are you to me? | Leave |

**Bram**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Bram** · He brings the hatchet down on a stubborn log. “Of course I have to split the wood. Everyone else gets to bake or read. The fire can have what I've cut and like it.” | Leave |

**Roderic**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Roderic** · He reads a page of figures, then straightens the stack. “Let the royal mage bring every apprentice he has. He may hear me plainly. This farm has been in my family for generations. Under no circumstances will I sell it.” | Leave |

### Thomas

Script · [CoveStory.cs](../src/Sanctuary.Content/CoveStory.cs)

**Report**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Thomas** · Mind yourself outside the walls. The orcs have been testing our gates for weeks. We've held so far, but I'm running out of rested guards, and the messenger we sent to Vesper still hasn't come back. | The Raids → p. 1<br>Vesper → p. 2<br>Bounty → p. 3 |
| 1 | **Thomas** · We drive them off and they come back a few nights later. They can wait. My people cannot. Every guard on this gate has worked more watches than I care to count. | Vesper → p. 2<br>Bounty → p. 3 |
| 2 | **Thomas** · Mayor Jaana sent a messenger to Vesper for help. A month now, and no word from either. I'd send someone after them if I had a guard to spare. | The Raids → p. 1<br>Bounty → p. 3 |
| 3 | **Thomas** · Cove pays fifty gold per ear from the orcs in these woods or their fort. Take them to Mayor Jaana. She handles the payments herself. | Leave |

After Jaana receives the messenger’s letter, the greeting and the Vesper answer change. The raid and bounty topics stay available.

| Page | Line |
| --- | --- |
| 0 | Jaana sent word to the gate about the messenger. I took their name off the list of people to let in after dark. Had to do it myself. I wrote it there. |
| 2 | We know now why no answer came from Vesper. I send word by the docks when I can. My people still have this gate to hold. |

## Dungeon expeditions and the dragon court

### Archbishop Lazarus

Script · [ArchbishopLazarus.cs](../src/Sanctuary.Content/ArchbishopLazarus.cs)

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Archbishop Lazarus** · Abandon your foolish quest! All that awaits you is the wrath of my master! You have come too late, Avatar. I lacked only an offering, and you have walked willingly to my altar. | Leave |

### Destard royal guards

Script · [DestardCourtAttendants.cs](../src/Sanctuary.Content/DestardCourtAttendants.cs)

**Fewer than 20 horns turned in**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Destard royal guards** · I have my eye on thee. Try nothing while thou art in the Queen’s halls. | Leave |

**From 20 horns turned in**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Destard royal guards** · Word of thy deeds has reached my post. Thank thee for standing with us. | Leave |

**From 50 horns turned in**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Destard royal guards** · Well met, trusted ally. Thou art welcome among the Queen’s people. | Leave |

### Destard royal servant

Script · [DestardCourtAttendants.cs](../src/Sanctuary.Content/DestardCourtAttendants.cs)

**After meeting Vaelith, when the Destard rune is awarded**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Destard royal servant** · I am only a servant and cannot take up arms. But I can do this much. I have marked the entrance to Destard in thy runebook. | Use the replies on page 0 of “The history of the brood” |

**After meeting Vaelith, without a runebook**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Destard royal servant** · Bring me a runebook and I shall mark the entrance to Destard for thee. It would mean much if I could do my part. | Use the replies on page 0 of “The history of the brood” |

**The history of the brood**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Destard royal servant** · [After Diablo] The voice from below has fallen silent. Diablo is dead, though his daemons still prowl our halls. I can tell thee how they came here.<br>[Otherwise] I served these halls before the daemons came. Ask what thou wilt, and I shall tell thee what I saw. | The Queen → p. 1<br>The Consort → p. 2<br>What Happened? → p. 3<br>More → p. 4 |
| 1 | **Destard royal servant** · We love Queen Vaelith. She barred the halls against the invaders, but no door could keep out the voice that turned our own kin against us. She could not shield us from its reach. | Back → p. 0 |
| 2 | **Destard royal servant** · Rhazek held the passage while the brood withdrew. None among us doubts his courage. Even he could not stop what came through the gate from driving us out of our home. | Back → p. 0 |
| 3 | **Destard royal servant** · [After Diablo] It began in the far quarters, in the old nursery. Daemons and corruption poured through a red gate. We held them at first, until the wyrms and wyverns struck from behind. We fell back. Thou hast slain what came through that gate.<br>[Otherwise] Go to the far quarters, where our nursery used to be. That is where the red gate opened. Daemons poured through and brought the corruption with them. We held them at first, until wyrms and wyverns struck from behind. We had to fall back. | Back → p. 0 |
| 4 | **Destard royal servant** · There are some I still hope to see come home. Others chose their side well enough. | Betrayal → p. 5<br>Daemons → p. 6<br>The Enslaved and the Young → p. 7<br>Back → p. 0 |
| 5 | **Destard royal servant** · The wyrms and wyverns have always coveted power over our shared home. When the daemons came, they saw their chance. They chose to turn on us while we held the line. | Back → p. 4 |
| 6 | **Destard royal servant** · [After Diablo] Diablo’s influence came with his daemons through the red gate. His voice is gone, but some of his servants remain. The Queen still pays for their horns.<br>[Otherwise] The daemons came through the red gate. With them came a voice that bent many to its will. The Queen pays for their horns. Every one thou bringest her is one less down there. | Back → p. 4 |
| 7 | **Destard royal servant** · Some of our drakes and dragons were overcome and made to serve. The hatchlings in the nursery were corrupted before they could fly. The young never had a choice. Remember that when thou seest what has become of them. | Back → p. 4 |

### Linnet, Alder, Sorrel and Skrik

The three pixies share a scene with alternating speakers. Finding the letter changes the opening. Skrik has a separate conversation.

Script · [DespiseStory.cs](../src/Sanctuary.Content/DespiseStory.cs)

**Pixies**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Linnet** · Careful, traveller. These caves were our home. Then the ratmen came and drove our friends away. We stood no chance against them. | Home → p. 1 |
| 1 | **Alder** · We used to know every sound in these caves. Now we keep close to the ankh. If thou findest anything that might explain why the ratmen came, bring it to us here. | Leave |

**With letter**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Linnet** · Thou hast found something? Come closer. Let us see what thou hast brought. | Show them the letter → Reveal<br>Home → p. 1 |
| 1 | **Alder** · We used to know every sound in these caves. Now we keep close to the ankh. If thou findest anything that might explain why the ratmen came, bring it to us here. | Show them the letter → Reveal |

**Sapling**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sorrel** · The thing this letter speaks of was a sapling from the Tree of Life in Ilshenar. It vanished, and shortly after that, the ratmen came. I know nothing more of them, or of the one who carried thy letter. | Leave |

**Gift**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Linnet** · Thank thee for coming back to us. I have marked the mouth of the caves in thy runebook, shouldst thou need to return. | Leave |

**Needs runebook**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Linnet** · Come back with a runebook and I shall mark the mouth of the caves for thee. | Leave |

**Ratman**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Skrik** · Careful. Something drives my tribe. They do things they never did before. I alone seem free of it. I cannot tell thee what it is, or why it passed me by. | What changed first? → p. 1<br>Who do you miss? → p. 2<br>How do you stay out of sight? → p. 3 |

**Reveal**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Sorrel** · The thing this letter speaks of was a sapling from the Tree of Life in Ilshenar. It vanished, and shortly after that, the ratmen came. I know nothing more of them, or of the one who carried thy letter. | Continue → Give rune |

**Skrik’s tribe**

| Page | Line | Player replies |
| --- | --- | --- |
| 1 | We used to knock twice against the wall before we crossed into another family’s run. One morning I heard feet coming and waited for the knocks. They went straight through. Even my sister went through. | Did you try to reach her? → p. 2 |
| 2 | I miss my sister. She looked right at me. I whistled through my teeth the way we did when we were stealing supper. Usually she can’t keep from laughing. She went on looking till I backed away. | How do you stay out of sight? → p. 3 |
| 3 | I sleep where the roof dips. My sister always hated crawling on her belly. I still leave room for two. Mind thy head if thou goest out that way. | Leave |

### Queen Vaelith

Script · [DestardCourt.cs](../src/Sanctuary.Content/DestardCourt.cs)

**Victory**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Queen Vaelith** · Thou hast freed our home. My brood can return to its halls, and for that thou hast my thanks. Daemons still linger here. I will pay one hundred gold for each horn thou bringest me. | Exchange for Gold → Pay<br>Exchange for Items → Open the gear exchange<br>Tell me about your brood. → brood topics |

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Queen Vaelith** · My brood hears a voice from below, and its servants crawl over our stones. Bring me their horns. I will give thee one hundred gold for each. | Exchange for Gold → Pay<br>Exchange for Items → Open the gear exchange<br>Tell me about your brood. → brood topics |

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Rhazek** · A small meal, but we have endured worse. | Continue → p. 1 |
| 1 | **Queen Vaelith** · Be silent. This one may yet prove useful. | Continue → p. 2 |
| 2 | **Queen Vaelith** · My brood hears a voice from below, and its servants crawl over our stones. Bring me their horns. I will give thee one hundred gold for each. | Exchange for Gold → Pay<br>Exchange for Items → Open the gear exchange<br>Tell me about your brood. → brood topics |

**Turning in an empty bounty**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Queen Vaelith** · Thou hast brought no horns. I pay for those of the lesser daemons, daemons, and archdaemons. | Exchange for Gold → Pay<br>Exchange for Items → Open the gear exchange<br>Tell me about your brood. → brood topics |

**Pay**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Queen Vaelith** · Here is thy {gold paid} gold. Thou hast brought me {total turned in} {horn or horns} in all. [The exchange has just opened] Thou hast done a great service for my brood. From now on, thou mayest exchange thy horns for gear from our stores.<br>[Other turn-ins] [After Diablo] The voice is gone, yet its servants remain. I still honour our bargain.<br>[Other turn-ins] Thou hast my thanks. | Exchange for Gold → Pay<br>Exchange for Items → Open the gear exchange<br>Tell me about your brood. → brood topics |

**Tell me about your brood**

| Page | Line | Player replies |
| --- | --- | --- |
| 0 | Rhazek brought the last hatchling to me in his mouth. He set her down as gently as he could. She went straight back between his teeth. It was the only safe place she knew. | Did he mind? → p. 1<br>And the ones who turned? → p. 2 |
| 1 | He stood there with his jaws apart until she fell asleep. Should he tell thee how long he held that passage, listen. Should he tell thee what a terror he was that night, remember the little tail sticking out of his mouth. | And the ones who turned? → p. 2 |
| 2 | A drake came at me crying my name, begging me to get out of her way. A wyrm waited until my back was turned. I have had to give orders concerning them both. I remember the difference. | Leave |

Rhazek interrupts the first pre-victory audience if he is present. Later visits open directly on the queen’s exchange and brood topics.

### Rhazek

Script · [DestardCourt.cs](../src/Sanctuary.Content/DestardCourt.cs)

**Victory**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Rhazek** · I took thee for a morsel. I was wrong. There, I have said it. My people have their home again, and I owe thee for that. | Leave |

**Conversation**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **Rhazek** · The wyverns and wyrms betrayed us at the first whisper of power. The drakes and dragons heard the same voice and were enslaved. I shall remember who chose to kneel. | Leave |

### The castaway captain and the fleet captain

Script · [ShamePirateGhosts.cs](../src/Sanctuary.Content/ShamePirateGhosts.cs)

**Castaway**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **The castaway captain** · Hold there, ye’ve got living feet. What business brings thee to these rocks? | What happened to your crew? → p. 1 |
| 1 | **The castaway captain** · We came for gemstones and found a curse. My crew are bound to these rocks, and so am I. An elemental crushed my body years ago. It’s the one thing down here I can’t haul back aboard. | Do you regret coming here? → p. 2<br>What’s on the last isle? → p. 3 |
| 2 | **The castaway captain** · Regret? Booty is a pirate’s life. I’d sail for it again tomorrow, if I had a ship and hands to hold the wheel. | What’s on the last isle? → p. 3 |
| 3 | **The castaway captain** · The fleet captain. Death made him stronger than he ever was in life. Leave him his rock, if ye have any liking for the surface. | How do I get off this island? → p. 4 |
| 4 | **The castaway captain** · The shield of Order will put solid ground beneath thy feet. Chaos will take thee to the fleet captain. I’ve given thee directions, not encouragement. | Leave |

**Fleet script**

| Page | Speaker and line | Player replies |
| --- | --- | --- |
| 0 | **The fleet captain** · Expecting thanks? Ye’ve broken nothing but me bones. The curse holds. Take yer plunder and get off my island. | Leave |

## Overheard and encounter dialogue

These lines play on approach, during fights or after a quest event. Lines sharing a combat cue are alternate barks. Cutwater and Cinders speak in pairs.

### Lazarus’s guardian

[ArchbishopLazarus.cs](../src/Sanctuary.Content/ArchbishopLazarus.cs)

| Cue | Spoken text |
| --- | --- |
| Advance | The guardian binds its life to the seal. |

### Ada and Rowan at Blackthorn’s bridge

[BlackthornKeepClosure.cs](../src/Sanctuary.Content/BlackthornKeepClosure.cs)

| Cue | Spoken text |
| --- | --- |
| Warn | The old castle is off-limits to visitors. It's fallen into disrepair, and it isn't safe inside. |

### Iolo at the Britain bridge

[BritainStory.cs](../src/Sanctuary.Content/BritainStory.cs)

| Cue | Spoken text |
| --- | --- |
| At bridge | Britain at last. It is good to see her again. Come, let us find Lord British. |


### The player and Gnaw

[CoveGnaw.cs](../src/Sanctuary.Content/CoveGnaw.cs)

| Cue | Spoken text |
| --- | --- |
| Player speaks the dispel | An Ort! |

### Freed captives in Deceit

[DeceitEncounter.cs](../src/Sanctuary.Content/DeceitEncounter.cs)

| Cue | Spoken text |
| --- | --- |
| Freed lines | Where… what have I done? |
| Freed lines | Their voices… they’re gone! |
| Freed lines | I can move… I can move! |
| Freed lines | Please—let me leave! |

### Rhazek fighting beside the player

[DestardAid.cs](../src/Sanctuary.Content/DestardAid.cs)

| Cue | Spoken text |
| --- | --- |
| Arrive | Stand aside, little morsel. This grievance is mine. |
| Damage | Any time now, little mortal. I am doing my part. |

### The enslaved drake and dragon

[DestardEncounter.cs](../src/Sanctuary.Content/DestardEncounter.cs)

| Cue | Spoken text |
| --- | --- |
| destard.enslaved_drake | Free… at last. |
| destard.enslaved_dragon | The voice… is gone. |


### Grind finds the totem

[GrindQuest.cs](../src/Sanctuary.Content/GrindQuest.cs)

| Cue | Spoken text |
| --- | --- |
| Collect totem | Let me see that totem when we are outside. It is too dangerous here. |

### The healer

[HealerAid.cs](../src/Sanctuary.Content/HealerAid.cs)

| Cue | Spoken text |
| --- | --- |
| On approach | Let me tend thy wounds. |

### Orvath’s warnings

[HedgeDaemon.cs](../src/Sanctuary.Content/HedgeDaemon.cs)

| Cue | Spoken text |
| --- | --- |
| Greet returning player | [Previously defeated Orvath] Didst thou think one death would finish me?<br>[Otherwise] [Previously banished Orvath] Thou didst cheat me! The old summons dragged me back from the Abyss. Now thou shalt die.<br>[Otherwise] Thou again. This time, mortal, I mean to kill thee. |
| Answer | Thou hast asked too many questions. Now thou shalt die. |
| Player speaks the dispel | An Ort! |
| Challenge | Very well. Come and see what my master left behind. |

### The Hythloth court

[HythlothEncounter.cs](../src/Sanctuary.Content/HythlothEncounter.cs)

| Cue | Spoken text |
| --- | --- |
| Call escort | Hear ye! {guest name}, an unwelcome guest of His Majesty! |
| Jester barks | Do try to die amusingly. His Majesty tires of the usual. |
| Jester barks | Ah, a warm audience! We so rarely get those. |
| Jester barks | Hold still! This next trick requires a volunteer. |
| Jester barks | Nothing up my sleeves! Nothing in them, either. |
| Jester barks | Thou hast a lovely skeleton. Why hide it? |
| Jester barks | A little frost to preserve thee for the encore! |
| Jester barks | Missed me! In fairness, there’s less of me to hit. |
| Jester barks | The last fellow died laughing. Well… I was laughing. |
| Jester barks | No applause? A tough crowd. Usually ours falls apart. |
| Jester barks | If thou must heckle, kindly wait until I’ve finished killing thee! |
| Chamberlain barks | That dust is older than the king! Remove it! |
| Chamberlain barks | We lay places for twelve. We have always laid places for twelve. |
| Chamberlain barks | Whose finger is in the soup? Account for yourselves! |
| Chamberlain barks | Straighten thy livery. Death is no excuse for slovenliness. |
| Chamberlain barks | The west corridor smells of intruders. Fetch a mop. |
| Chamberlain barks | His Majesty’s wine has turned to vinegar. Again. |
| Chamberlain barks | Stop polishing that skull. It belongs to the ambassador. |
| Chamberlain barks | The silver is for our guests. Put thy teeth away. |
| Chamberlain barks | I requested fresh candles. These were burnt out when we were alive. |
| Chamberlain barks | If thy arm falls off once more, carry the tray with the other! |

### Iolo in combat

[IoloCombatBarks.cs](../src/Sanctuary.Content/IoloCombatBarks.cs)

| Cue | Spoken text |
| --- | --- |
| Entering combat | Ah. An audience. Shall we give them something memorable? |
| Entering combat | Thou hast the front, Avatar. I shall supply the objections. |
| Entering combat | Let them come. No sense doing their walking for them. |
| Entering combat | I was hoping we could settle this over supper. |
| Entering combat | Steady. We have faced worse with poorer equipment. |
| Entering combat | My knees warned me of this! |
| Entering combat | Let us make this brief. I have plans involving a chair. |
| Entering combat | Mind the flanks. Enthusiasm is no substitute for watching them. |
| Entering combat | Well, this ought to loosen my shoulders. |
| Entering combat | Still a steady hand. That is what matters. |
| Entering combat | Stay close. I have no wish to explain this to Lord British. |
| Entering combat | Some creatures will not appreciate a peaceful retirement. |
| Composed warning | A little aid, Avatar? My potion pouch is empty. |
| Composed warning | They have found their aim. I could use a moment. |
| Composed warning | I am holding, but I would welcome some healing. |
| Composed warning | No potions left, Avatar! |
| Composed warning | A brief rest would do. Preferably behind something solid. |
| Composed warning | That shall ache tomorrow. Help me ensure there is a tomorrow. |
| Urgent warning | Avatar, I need healing! |
| Urgent warning | Keep them off me! I have nothing left to mend this. |
| Urgent warning | Cover me! I must fall back! |
| Urgent warning | My friend, this grows serious. Help me! |
| Urgent warning | Too much blood lost. We need some distance! |
| Urgent warning | I have a few more songs to teach. A hand, please! |
| Urgent warning | Keep me upright, Avatar. I can still shoot! |
| Reached in melee | A little room for the crossbow! |
| Reached in melee | Avatar, one of thine has taken an interest in me! |
| Reached in melee | Too close. Let us remedy that. |
| Reached in melee | I preferred thee at a distance! |
| Reached in melee | Kindly occupy this fellow while I reload. |
| Reached in melee | There is a reason I brought a crossbow! |
| After difficult fight | Victory deserves a chair. |
| After difficult fight | We should replenish our potions before testing our luck again. |
| After difficult fight | A good tale, that. Once my hands stop shaking. |
| After difficult fight | Thou didst well. Next time, let us leave less to chance. |
| After difficult fight | I have earned something warm and a very soft chair. |

### Merydwen and Nightwind in combat

[MerydwenBarks.cs](../src/Sanctuary.Content/MerydwenBarks.cs)

| Cue | Spoken text |
| --- | --- |
| Opening | Well. There goes the quiet afternoon. |
| Opening | Hold still. I’m earning my fee. |
| Opening | You picked an expensive fight. |
| Opening | Let’s see how brave you are with holes in you. |
| Opening | I’ve had worse trouble over a bar tab. |
| Opening | You take the ugly one. Oh, that’s unfortunate. |
| Opening | Try to leave my arrows in one piece. |
| Opening | Finally. Something I can settle with a bow. |
| Guided | Run. It likes a chase. |
| Guided | That one’s got your name on it. |
| Guided | Go on, duck. See if it cares. |
| Sight | Found your weak spot. |
| Sight | There. Make it hurt. |
| Sight | There’s a gap in that armour. Use it. |
| Strafe | Enough for the whole crew! |
| Strafe | One each. Mind your manners. |
| Strafe | Stand closer. Saves me turning. |
| Closing | You’re supposed to stay over THERE. |
| Closing | A little room to draw, darling! |
| Closing | Get this bastard off me! |
| Closing | Careful. I bite closer up. |
| Closing | Don’t leave me boxed in! |
| Closing | You’re still behind me, yes? |
| Wounded | Spare a potion? Mine seem to have deserted. |
| Wounded | I’m bleeding on perfectly good boots. |
| Wounded | Healing would be a sound investment. |
| Wounded | A bottle, please. The useful kind. |
| Wounded | I’d rather not earn the whole fee in scars. |
| Urgent | I can’t—cover me! |
| Urgent | Don’t you bloody leave me here. |
| Urgent | Tell me you’ve got a potion. |
| Urgent | I’m still here. Help me! |
| Urgent | I thought I could take that. |
| Urgent | Please. I need a hand. |
| Nightwind urgent | Cover me, Avatar. I need healing. |
| Nightwind urgent | I am badly hurt. Help me fall back. |
| Nightwind urgent | Keep them off me. My last potion is gone. |
| Healed | Good. I was rather attached to my blood. |
| Healed | That goes on your side of the ledger. |
| Healed | You came back. …Good. |
| Healed | Thanks. Don’t make a ceremony of it. |
| Healed | Right. Who was trying to kill me? |
| After fight | Everyone still breathing? On our side, I mean. |
| After fight | Let me count my arrows. |
| After fight | Five thousand. A bargain. |
| After fight | That’ll make a decent tavern story. |
| After fight | You held your ground. I noticed. |
| After fight | Give me a moment. Just catching my breath. |
| After resurrection | That is staying out of the tavern story. |
| After resurrection | Did you keep my bow? |
| After resurrection | You paid to bring me back? |
| After resurrection | I remember falling. Then… nothing. |
| After resurrection | Let’s not do that again. |
| After resurrection | Next time, remind me to duck. |

### Merydwen on the road

[MerydwenQuest.cs](../src/Sanctuary.Content/MerydwenQuest.cs)

| Cue | Spoken text |
| --- | --- |
| Observe | There’s something I’d like to talk to you about, when you’ve a moment. |
| On move | Don’t forget our business in Nujel’m, darling. |
| Derane’s guard when approached | *reaches for his sword* |

### The stablehand

[MountTravel.cs](../src/Sanctuary.Content/MountTravel.cs)

| Cue | Spoken text |
| --- | --- |
| Stable interaction | [Stall occupied] My stall is full. Try another stable.<br>[Otherwise] Thou hast already filled five stalls. |

### Nightwind spotting a scout

[Nightwind.cs](../src/Sanctuary.Content/Nightwind.cs)

| Cue | Spoken text |
| --- | --- |
| Scout barks | Scout ahead. Hold a moment. |
| Scout barks | Hold. A scout is moving ahead. |
| Scout barks | Wait. That scout must not reach the fort. |

### The orc defenders

[OrcFortEncounter.cs](../src/Sanctuary.Content/OrcFortEncounter.cs)

| Cue | Spoken text |
| --- | --- |
| Rally | To da shaman! |
| Rally | Guard da shaman! |
| Rally | Keep 'em off da shaman! |

### The orc scout

[OrcFortScout.cs](../src/Sanctuary.Content/OrcFortScout.cs)

| Cue | Spoken text |
| --- | --- |
| Spotted | Humie?! |
| Spotted | Gah! Humie! |
| Spotted | Ug! Intruda! |
| Warning | Da fort! Gotta warn 'em! |
| Warning | Me tell da guards! |
| Warning | Da shaman gotta know! |
| Deliver warning | Intruda! Watch da gate! |

### Jaana and Shigemori at the exchange

[RegionalGambling.cs](../src/Sanctuary.Content/RegionalGambling.cs)

| Cue | Spoken text |
| --- | --- |
| jaana | Ah, too bad. But don't worry, they can't hear you getting angry over what you bought for their ears. |
| shigemori | An unfortunate draw. Still, those weren’t your fingers. You remain ahead. |

### Leoric and Diablo

[CampaignArenas.cs](../src/Sanctuary.Content/CampaignArenas.cs)

| Cue | Encounter text |
| --- | --- |
| Leoric prepares his strike | The Skeleton King raises his weapon to break the floor. |
| Diablo prepares his strike | Heat gathers in the stone under Diablo's mark. |

### Cutwater and Cinders

[ShameExpedition.cs](../src/Sanctuary.Content/ShameExpedition.cs)

| Cue | Spoken text |
| --- | --- |
| Cutwater → Cinders | Ye sold our navigator for a cask of rum! → And he found his way home, didn’t he? |
| Cutwater → Cinders | Mind where ye cast, ye bilge rat! → Mind where ye stand, ye walking kindling! |
| Cutwater → Cinders | I outrank ye! → Then die in command and leave me to it! |


### Town recognition

[TownRecognition.cs](../src/Sanctuary.Content/TownRecognition.cs)

| Cue | Spoken text |
| --- | --- |
| Claim | {player name}, we recognize you as {earned title}. May your deeds inspire our people. |

### Wolfgang in combat

[WolfgangCombatBarks.cs](../src/Sanctuary.Content/WolfgangCombatBarks.cs)

| Cue | Spoken text |
| --- | --- |
| Opening | Behind me, Avatar. I shall—come on, then, you bastards! |
| Opening | Captain Geoffrey sends his regards! |
| Opening | Pick on someone carrying a sword! |
| Opening | Another step and I’ll take your bloody legs off! |
| Opening | You want a fight? You’ve bloody well found one! |
| Opening | I’ll nail your hide to the gate! |
| Opening | Not one of you gets past me! |
| Opening | Right. Just like the drills. Only uglier. |
| Opening | Come on, then! I’m not afraid of you! |
| Opening | Stay behind me! I can handle this! |
| Opening | You there! Leave the Avatar alone! |
| Shouts | ME! You’re fighting ME! |
| Shouts | Eyes here, you ugly bastard! |
| Shouts | Come and break yourselves! |
| Shouts | Is that all you’ve got? |
| Shouts | Try that again! I dare you! |
| Shouts | You’ll have to go through me! |
| Shouts | Form on me, Avatar! |
| Shouts | Come on! I’m right here! |
| Composed | If thou hast a spare potion… mine are gone. |
| Composed | A potion, please. Merely a precaution. |
| Composed | I can hold. Some healing would help, though. |
| Composed | Nothing serious. Have we any potions? |
| Composed | My potions are gone. Canst thou spare one? |
| Composed | No need to stop. Just… a potion, if thou hast one. |
| Composed | I should have brought more potions. Hast thou one? |
| Composed | It looks worse than it feels. A potion, please. |
| Urgent | I’m still—ah! Help me stay standing! |
| Urgent | A potion. Please. Now. |
| Urgent | I can take another—no. No, I can’t. Help! |
| Urgent | That’s… rather a lot of blood. I need healing! |
| Urgent | Avatar? Stay close. I need help. |
| Urgent | I’m not afraid. It just bloody hurts! Help! |
| Urgent | Don’t tell the captain. Just help me. |
| Urgent | Cover me! I need to step back. |
| Urgent | I thought the armour would… please, help! |
| Rare urgent | I don’t want to die here! |
| Healed | My thanks. I can hold again. |
| Healed | There. Much better. I told thee it was nothing. |
| Healed | I… needed that. Thank thee. |
| Healed | Forgive the shouting. |
| Healed | Right, you bastards. Where were we? |
| Healed | Please forget whatever I just said. |
| After fight | Was that… satisfactory? |
| After fight | Captain Geoffrey would have wanted us to keep formation. |
| After fight | My hands? They do that after a fight. Apparently. |
| After fight | I thought that last one had me. |
| After fight | We won. That’s what matters, isn’t it? |
| After fight | I shall clean my sword. Give me something to do. |
| After fight | About my language earlier… my apologies. |
| After fight | Thou wilt not mention that to the captain, I hope? |

### Wonk, Uruk, Glokurg and Goegork

[WrongBarks.cs](../src/Sanctuary.Content/WrongBarks.cs)

| Cue | Spoken text |
| --- | --- |
| Wonk · arrival | How fortunate. I was just lamenting the limitations of our pantry. |
| Wonk · combat | Rosemary, perhaps. Though I must first establish what you’ve been eating. |
| Wonk · combat | Please refrain from perspiring. I prefer to administer the salt myself. |
| Wonk · combat | An adventurous bouquet. Have you recently been resurrected? |
| Wonk · combat | I assure you, the marinade will accomplish what your upbringing could not. |
| Wonk · death | My notes… do not let Uruk… improvise… |
| Uruk · arrival | Welcome. Have you a preference regarding doneness? I shall, of course, exercise my own judgement. |
| Uruk · combat | A brief sear, followed by a period of rest. The latter should come naturally to you. |
| Uruk · combat | Do stop moving. An uneven crust reflects poorly upon the establishment. |
| Uruk · combat | Well-done? Certainly not. We are civilised. |
| Uruk · combat | Wonk would drown you in sauce. A tragic lack of confidence in the ingredients. |
| Uruk · death | Take me… off the heat… |
| Glokurg · arrival | An intriguing specimen. Let us discover where your merits lie. |
| Glokurg · combat | The shoulder suggests a rustic preparation. The cheeks, however, show considerable promise. |
| Glokurg · combat | Something acidic to accompany you. You strike me as rather rich. |
| Glokurg · combat | I should serve you in several courses. It would be discourteous to overlook your versatility. |
| Glokurg · combat | Uruk sees a meal. I see a tasting menu. |
| Glokurg · death | Such talent… wasted on… an ungrateful palate… |
| observe-human | Rounded ears, no horns. Human. An elementary beginning. |
| observe-elf | Pointed ears. Elven ancestry. Let us proceed beyond the obvious. |
| observe-gargoyle | Horns and wings. Gargoyle. I shall spare us both the pretence that this required deduction. |
| observe-zeal-holy-shield | Zeal, followed by Holy Shield. Your training is becoming quite apparent. |
| Next | {observed skill}. A most instructive choice. |
| observe-class-necromancer-summons | A necromancer, then. Your companions had already suggested as much. |
| Next | {class with article}, then. Two demonstrations are quite sufficient. |
| Next | I would place your development at precisely the {level in words} degree. I take some pride in these assessments. |
| observe-conclusion | Excellent. You shall provide my darlings with a suitably demanding practical examination. |

### Goegork, Xoldred and Suldri

[WrongBossSite.cs](../src/Sanctuary.Content/WrongBossSite.cs)

| Cue | Spoken text |
| --- | --- |
| Engage | Darlings, we have a visitor. Remember what we practised. |
| xoldred-injury | Easy, my brave boy. Give yourself room. |
| suldri-injury | Suldri! Away from there, sweetheart! |
| first-pet-death | No… Oh, my darling. You did so well. |
| Tick | They trusted me to keep them safe. I brought you to them. |
| Tick | You shall have my undivided attention. |
| Tick | Beautifully executed, Xoldred. Though do mind your footing. |
| Tick | Steady, Suldri. Show our visitor how patiently we practised. |

### Goegork’s final line

[WrongEncounter.cs](../src/Sanctuary.Content/WrongEncounter.cs)

| Cue | Spoken text |
| --- | --- |
| On death | Darlings… I’m coming… |

### Vael before the fight

[YewVampire.cs](../src/Sanctuary.Content/YewVampire.cs)

| Cue | Spoken text |
| --- | --- |
| Start battle | Thou shouldst have walked away. |
