# After Diablo · dungeon and spawner proposals

A placement book for the first five endgame regions. All the spawner names below are proposals. The room descriptions are landmarks for the person placing them. Moving a pool to the other side of a bridge, leaving a room empty, or building a side story around one of its inhabitants are all intended uses. The footprint comes from the [UOGuide dungeon index](https://www.uoguide.com/Dungeons). The resident selections draw on the [pinned UO spawn tables](../upstream/ModernUO/Distribution/Data/Spawns).

[Outdoor approaches](#outdoor-approaches) · [Tokuno](#tokuno) · [Ilshenar](#ilshenar) · [Malas](#malas) · [Ter Mur](#ter-mur) · [Lost Lands](#lost-lands) · [Trammel](#trammel) · [Placement trials](#placement-trials)

## Regional rules

| Region | Nightmare outdoors | Hell in dungeons | NPC repertoire |
| --- | --- | --- | --- |
| Ilshenar | Poison resistant | Poison immune | Spellweaving and proposed bard skills |
| Malas | Cold resistant | Cold immune | Necromancy |
| Ter Mur | Fire resistant | Fire immune | Mysticism |
| Tokuno | Lightning resistant | Lightning immune | Bushido and Ninjitsu |
| Lost Lands | Physical resistant | Physical immune | Magery |

- Start outdoor paths at levels 60–66 and 65% regional resistance. Use 70–75% on levels 67–74 and 80% on levels 75–80. A Paragon can be dangerous in Nightmare while still taking damage from its region's element.
- In Hell, use 100% regional resistance. Start entrances at 75–82, inner rooms at 83–92, and reserve 93–99 for deep wings and bosses. Ordinary monsters, Champion packs and minions get the one regional immunity. A Paragon or Unique rolls one additional immunity once per life, uniformly from the other four. I'd use the same roll for Super Uniques so repeat visits to a named boss can play differently. An elite's minions keep their own grade rules.
- Apply this policy only to these authored encounters. Resolve species and elite modifiers first, set the prescribed immunities, and cap the remaining base resists at 85%. In Nightmare cap all five and Magic at 85%, even after an elite roll. Magic is Sanctuary's sixth damage channel and stays outside the immunity lottery. Preserve combat-time resistance breaks and their usual effectiveness. Persist the selected immunity across saves and show both on inspection. Level numbers below are final targets, including a hard ceiling of 99 after grade adjustments. [Creature resistances](../src/Sanctuary.Content/CreatureProfiles.cs) · [Encounter grades and modifiers](../src/Sanctuary.Content/EncounterProfiles.cs)
- Assign difficulty by named play area and spawner. Tokuno interiors can occupy Malas map space, and an entrance on Fire Island can lead to a Ter Mur dungeon. A dungeon arrival should identify the region and its immunity before the first pull. Apply the rules to hostile authored monsters only. Townspeople, pets, guild members and ambient wildlife keep their own profiles.
- Each table row is one placeable spawner with one live creature. Percentages are chances per replacement. Start common respawns at 75–120 seconds and named **SU** spawners at 5–7 minutes after defeat. Use the existing ordinary Paragon rate of 5%. Give named spawners a single boss per site. Start at Players 3 outdoors and Players 5 in Hell, then test with a solo character and a companion. Those settings already scale HP and XP. The separate support tiles below let a builder control how many healers or disablers can join a pull. [Existing spawner and scaling conventions](worldbuilding.md)
- Parentheses give the active moves. Plain-language bites, breath, bow shots and similar attacks mean the creature's basic attack or a specified native special. Capitalized UO moves use Sanctuary's catalogue and cost NPCs zero mana. Use each move's existing windup and cooldown. Equip bow users with a ranged attack and give users of weapon enchantments and Bushido stances a compatible weapon or shield. For example, the goblin alchemist carries a knife, the Yomotsu elder a hammer, and the furnace daemon a blade. Boss tells, switches and environmental interactions described below are proposals for encounter scripting. [NPC ability bank](npc-uo-abilities.md)
- Three bard skills marked † need NPC versions. **Discordance†** plays a dissonant phrase and briefly lowers the target's defense. **Peacemaking†** interrupts one attack windup with a cadence that ends on damage. **Provocation†** makes one nearby, already-hostile ally hit harder on its next swing. Give each a visible instrument cue, one active effect per target, and a cooldown longer than its effect. Until those exist, use Curse, Sleep and Bless respectively. Instrument users should stay audible and visible from the approach.

## Outdoor approaches

A route has two ends. Put the first pool near a settlement's outskirts and the second at a recognisable landmark on the way to a dungeon. Keep an open return lane to each town or gate.

| Place | Spawner | Weighted residents · level (moves) | Placement |
| --- | --- | --- | --- |
| Ilshenar, forest road | `[add IlshThornRoad` | 65% whipping vine 61 (lash), 35% hostile satyr piper 66 (Discordance†) | Beyond the last friendly camp. The pipe gives away a satyr even in dense trees. |
| Ilshenar, ruined foundry road | `[add IlshFoundryRoad` | 65% rogue gargoyle 72 (spear thrust), 35% renegade controller 78 (Immolating Weapon, Attunement) | At the first discarded machine part on the way to Exodus. |
| Malas, Umbra road | `[add MalGraveRoad` | 65% ghoul 60 (claws), 35% bone magus 66 (Evil Omen, Pain Spike) | On a grave spur off the road. The player can walk around it. |
| Malas, broken caravan | `[add MalCaravanDead` | 65% patchwork skeleton 72 (Crushing Blow), 35% wraith 79 (Wraith Form, Strangle) | Among the wagons toward Bedlam. |
| Ter Mur, scrub | `[add TerSlithBank` | 65% toxic slith 62 (venomous bite), 35% kepetch 67 (tusk charge) | On opposite banks of a shallow crossing. |
| Ter Mur, cliffs | `[add TerRaptorRidge` | 65% raptor 73 (claws), 35% skree 79 (Eagle Strike) | Open rock gives the player time to see the incoming bird. |
| Tokuno, roads outside Zento | `[add TokuRoninRoad` | 70% wild ronin 63 (Confidence), 30% ronin duelist 68 (Counter Attack) | Past the last government patrol. Leave the gate and fields safe. |
| Tokuno, Isamu crossroads | `[add TokuBlackRoad` | 70% black-clad scout 72 (Focus Attack), 30% elite ninja courier 79 (Shadow Jump, Surprise Attack) | At an abandoned toll post between the rival clans. |
| Lost Lands, Delucia trail | `[add LostScaleTrail` | 65% ophidian warrior 62 (spear thrust), 35% ophidian apprentice 66 (Fireball, Weaken) | Along a side trail outside town. This is a forgiving physical-resistance test. |
| Lost Lands, web frontier | `[add LostWebFront` | 60% terathan warrior 74 (claws), 40% terathan field-matriarch 80 (Poison, Greater Heal) | Near the Keep approach. The surface remains viable for physical builds. |

## Tokuno

**The Citadel, Fan Dancer’s Dojo and Yomotsu Mines belong to Tokuno.** The dungeon spawns are lightning immune. The outdoor Dojo entrance follows the surface curve, which starts at 75% through level 65 and reaches 95% at level 86. The stock region file stores the interiors on the Malas map sheet and the outdoor entrance on Tokuno. [Stock dungeon regions](../upstream/ModernUO/Distribution/Data/regions.json) · [Stock dojo entrance](../upstream/ModernUO/Distribution/Data/Locations/tokuno.json)

**Three factions make two different dungeons.** Zento collects taxes and controls the port. The Iron Reed samurai of the Citadel claim the right to govern Isamu-Jima and collect openly at checkpoints. The Folded Fan clan of the dojo moves people and stolen goods through the Demon House. Both prey on the city's interests and fight each other for the same toll road. Zento patrols are neutral to the player. A ransacked government wagon outside each stronghold can tell the story without committing either clan to a quest. The Yomotsu have their own business underground.

The stock dojo supplies fan dancers, ronin and an oni. The third-floor passage continues into the Demon House caverns. Replace their headless ones, hellcats and hellhounds with equipped human ninjas in black hoods, jackets, hakama and tabi. The Citadel traditionally houses several assassin groups and Travesty. Giving its halls to a samurai clan is the deliberate departure here. Use lacquered armour and visible clan colours so the player can tell who holds each room. [Dojo layout and residents](https://uo.com/wiki/ultima-online-wiki/world/dungeons/fan-dancer-dojo/) · [Citadel layout and route](https://uo.com/wiki/ultima-online-wiki/gameplay/quests/peerless-quests/the-citadel-route-finder/) · [Tokuno stock tables](../upstream/ModernUO/Distribution/Data/Spawns/shared/tokuno)

| Place | Spawner | Weighted residents · level (moves) | Placement |
| --- | --- | --- | --- |
| Fan Dancer Dojo, practice floor | `[add DojoLow` | Hell, Players 5. Five equally weighted ninja roles at 75–83. [Lower ninja pool](worldbuilding.md#lower-ninja-pool) | Separate the practice mats with a clear aisle. One visible student, one concealed flank. |
| Dojo, upper galleries and Demon House | `[add DojoHigh` | Hell, Players 5. Five equally weighted shinobi roles at 86–96. [Higher ninja pool](worldbuilding.md#higher-ninja-pool) | Choose a balcony with reachable stairs or a post near the Demon House descent. |
| Dojo, third-floor side chamber | `[add DojoBoundOni` | 100% bound oni 91 (Crushing Blow) | Keep the familiar oni in its own chamber on the opposite branch from the passage to the Demon House. |
| Dojo, inner rooms | `[add DojoFanDancer` | Hell, Players 5. Fan Dancer (70%), Hinoenma, Yuki Onna or Ubume (10% each), all at 90–95. [Fan dancer pool](worldbuilding.md#fan-dancer-pool) | Leave two tiles of space for the dancer’s sidestep. |
| Dojo, second-floor lookout | `[add DojoLookoutPost` | One Folded Fan lookout | At 110, 540, −1. Fujimoto can recognise the woman under the hood after speaking with Shigemori. |
| Dojo, third-floor master | `[add DojoLastLantern` | 100% SU Last Lantern 90 (Mirror Image, Focus Attack, three-tile sidestep, Blade Sentinel, Blade Shield) | Installed at 110, 649, −1 on the dojo’s third floor. A hit has a 10% chance to make her sidestep. Bring the companion whose investigation you want to advance. |
| Citadel, outer checkpoints | `[add CitadelLow` | Hell, Players 5. Equal chances for kensai (74–76), yari ashigaru (75–77), kyuudouka (75–77), warrior monk (75–77) and ninja scout (78–80). | Put the archer down the length of a hall and the footman at its bend. |
| Citadel, clan hall | `[add CitadelHigh` | Hell, Players 5. 20% each nodachi kenshi (86–88), naginata ashigaru (88–90) and dokyuu ashigaru (90–92). 5% each kogashira (92–94) and kumigashira (93–95). 30% Tetsubo Oni (90–92). | Keep the room wide enough to spread out during Momentum Strike. |
| Citadel, final arena | `[add CitadelEmptySeat` | 100% SU Iron Reed daimyo 90 (two-handed Parry, Lightning Strike, Counter Attack, Confidence, Momentum Strike, Honorable Execution) | Installed at 86, 1955, 0. At half life he takes daemon form, heals to full and keeps his Bushido kit. |
| Yomotsu Mines | `[add Yomotsu` | Hell, Players 5. Miners (40%), warriors (20%), priests (15%), elders (15%) and fire beetles (10%), level 65–75. [Yomotsu Mines pool](worldbuilding.md#yomotsu-mines-pool) | Keep neighboring posts within five tiles where beetles and mining crews can support one another. |
| Yomotsu Mines, seam | `[add YomoDeepElder` | 100% SU Elder of the Last Seam 94 (Earthquake, Confidence) | A hammer strike on the floor announces the quake. Turn the corner behind a buttress before it lands. |
| Homare-Jima, outdoors | `[add HiryuSpawner` | Nightmare, Players 3. Hiryu 80–82 (45%), Lesser Hiryu 75–77 (35%), Hiryu Fledgeling 70–72 (10%), and Bake Kitsune 75–77 (10%). | The fledgeling is a neutral mount that requires 110 Animal Taming. The kitsune appears as “an unassuming traveler” and draws a name when dialogue opens. Bring Red Moon to keep the conversation peaceful. |
| Tokuno, outdoors | `[add TokunoSpider` | Nightmare, Players 3. Dread Spider 72–74 (50%), Giant Black Widow 74–76 (30%), and Rune Beetle 76–78 (20%). | [Tokuno spider pool](worldbuilding.md#tokuno-spider-pool) |
| Tokuno, outdoors | `[add TokunoUndead` | Nightmare, Players 3. Five equally weighted undead at 60–68. | The Poisonous Corpse poisons attackers who land melee hits. [Tokuno undead pool](worldbuilding.md#tokuno-undead-pool) |
| Tokuno, swamp | `[add TokunoSwamp` | Nightmare, Players 3. Five equally weighted swamp residents at 65–75. | Leave room for the Bog Thing’s reinforcements. [Tokuno swamp pool](worldbuilding.md#tokuno-swamp-pool) |

**Finger exchange.** Credited wild ninja and ronin kills award one finger outdoors and in dungeons. Fan dancers have a 50% chance in Tokuno, Fan Dancer’s Dojo and Yomotsu Mines. Shigemori pays 200 gold each and unlocks level 60–99 gambling at 50 lifetime fingers. [Current kill and region checks](../src/Sanctuary.Content/RegionalGambling.cs)

**Access.** The Citadel entrance on Tokuno at (320, 408, 32) leads to (101, 1884, 0) in Malas. The return pad at (106, 1884, 0) in Malas lands beside the entrance at (320, 409, 32). The original Sleeping Dragon champion site on Isamu can have an outdoor capstone in the following pool. [Champion sites](https://uo.com/wiki/ultima-online-wiki/combat/champion-spawns/)

The Fan Dancer’s Dojo entrance pads span the stair around (987, 196, 12) on Tokuno and lead to (67, 337, −1) on Malas. The first-floor return stair leads to (983, 195, 24) on Tokuno. Both indoor stairways have walk-on pads across their full width in both directions. [Passage setup](../src/Sanctuary.Content/PactDungeonPassage.cs)

The Yomotsu Mines entrance pads span the mouth of the mine around (259, 784, 63) on Tokuno and lead to (5, 127, −1) on Malas. Step south onto the return pads at (3–8, 128, −1) to exit at (259, 785, 64) on Tokuno. [Passage setup](../src/Sanctuary.Content/PactDungeonPassage.cs)

| Place | Spawner | Resident · level (moves) | Placement |
| --- | --- | --- | --- |
| Isamu, Sleeping Dragon site | `[add TokuSleepingRidge` | 100% SU Stormcrest Hiryu 80 (bite, Lightning) | Nightmare lightning resistance. Its silhouette announces a swoop over the ridge. |

### Citadel routes from the garden

At each hidden door, double-click the clay wall panel from up to two tiles away, or step on the sparkle directly in front of it. Both lead to the same room. The opposite doorway works the same way. [Travesty guide and numbered map](https://uodemiseguide.spokland.com/mobile/peerless/travesty)

| From the garden | Route |
| --- | --- |
| Northwest garden, north wall. Pad at (77, 1872, 0) | Climb the stairs, then use the hidden door at the far end of the inner passage to reach the Master Thief hall. The northwest corner has a return pad to the garden. |
| Southwest garden, west wall. Pad at (72, 1890, 0) | Follow the hall south and east to the fork. The descending stairs lead to the Executioner hall. The ascending stairs lead to the long corridor. The tile between the flights returns to the garden. |
| Southeast garden, east wall. Pad at (102, 1891, 0) | Climb the east stairwell for a second entrance to the long corridor. The corridor also has a chute to the Executioner hall. |
| Long corridor to the Grand Mage hall | Take the south-wall passage at (156, 1873, 0). Cross the upper gallery and descend at (123, 1877, −11). On the middle landing, the southern flight continues down to the Grand Mage hall and the northern flight goes back up. |
| Grand Mage hall to the arena | Take the east-wall passage at (143, 1950, 0), follow the garden passage and climb the stairs at (181, 1932, 12). The arena pad in the garden chamber is at (91, 1883, 0). It leads to (111, 1955, 0). |

The garden-house shortcut at (83, 1870, 0) also leads into the garden chamber. From there, (83, 1885, 0) enters the lower passage and (85, 1880, 0) returns to the main garden. To leave the arena, take the pad at (114, 1955, 0) back to the entrance house.

## Ilshenar

Give the music to creatures that could plausibly make it. The satyr has pipes, a controller can ring a work bell, and a wraith can sing. A rat or a wyrm needs no instrument. Poison immunity is the common rule across an otherwise diverse region. [Ilshenar spawn tables](../upstream/ModernUO/Distribution/Data/Spawns/shared/ilshenar) · [Ilshenar dungeon and landmark list](https://www.uoguide.com/Ilshenar)

| Place | Spawner | Weighted residents · level (moves) | Placement |
| --- | --- | --- | --- |
| Ankh, burial galleries | `[add AnkhProcession` | 65% bone knight 76 (Block), 35% embalmed guardian 79 (heavy fists) | The dead still march the processional way. Give the player a side aisle to pass them. |
| Ankh, reliquary | `[add AnkhReliquary` | 60% lich cantor 86 (Essence of Wind, Discordance†), 40% serpentine dragon 91 (breath, Attunement) | The old rite survives with a singer and a creature sacred to the shrine. Place one at the relic. |
| Blood, sluices | `[add BloodSluice` | 70% blood elemental 78 (heavy slam), 30% imp tender 80 (Fireball) | The imps keep the channels running. Put the elemental in a basin where players can circle it. |
| Blood, inner court | `[add BloodIncubus` | 100% SU Vareth 95 (barbed whip, follower charm, three calls for attendants) | Installed at 2113, 1017, −30. Each threshold calls five unarmed level-75 women. The fight concludes Red Moon’s investigation. |
| Blood, offerings | `[add BloodChoir` | 55% succubus soloist 87 (Discordance†, Essence of Wind), 45% balron 93 (blade strike, Immolating Weapon) | Place the soloist's pool on the sacrificial dais. Use a single sluice pool below as its audience. |
| Exodus, assembly line | `[add ExodusAssembly` | 55% golem 79 (heavy slam), 30% enslaved gargoyle 80 (spear thrust), 15% controller 83 (Gift of Renewal) | Pull constructs away from the controller's repair station. |
| Exodus, control room | `[add ExodusBellCrew` | 60% Exodus minion 86 (blade strike), 40% Exodus overseer 90 (Provocation†, Thunderstorm) | The shift bell tells the player which machine is about to strike harder. |
| Exodus, engine | `[add ExodusFirstHammer` | 100% SU First Hammer 98 (Thunderstorm, Word of Death) | Recast Exodus's encounter as the last working siege engine. Amber lamps mark the active lane. A service alcove gives shelter during discharge. |
| Rock, quarry | `[add RockFault` | 65% stone gargoyle 77 (heavy slam), 35% acid elemental 81 (acid spit) | Stone cut from the walls has opened a corrosive spring. Put the spitter at a cut the player can cross. |
| Rock, execution floor | `[add RockHeadsman` | 60% hooded executioner 85 (Mortal Strike), 40% quarry magus 88 (Attunement, Wildfire) | Prisoners once worked the quarry. The execution block gives the distinctive stock headsman a home. |
| Sorcerers, observation cells | `[add SorcSpecimens` | 55% gazer larva 76 (bite), 30% gazer 80 (Mind Blast), 15% evil mage 82 (Attunement, Harm) | Loose specimens around broken pens. Keep the first intact observation cell quiet. |
| Sorcerers, lens chamber | `[add SorcLens` | 55% elder gazer 87 (Mind Blast, Paralyze), 45% sorcerer lord 91 (Arcane Empowerment, Thunderstorm) | Columns give cover. Only one disabling caster should see the same doorway. |
| Spectre, village dead | `[add SpectreMourners` | 65% ghoul 75 (claws), 35% shade 79 (Harm) | Low graves and abandoned doorways. The approach should feel inhabited before a ghost appears. |
| Spectre, funeral choir | `[add SpectreVigil` | 60% wraith mourner 85 (Peacemaking†, Harm), 40% spectre bellkeeper 89 (Essence of Wind) | A pause in the keening is the opening to cross the chamber. Keep the upper exit clear. |
| Twisted Weald, glade | `[add WealdBrokenRevel` | 45% satyr piper 79 (Provocation†), 35% maddened dryad 82 (Gift of Renewal), 20% cu sidhe 85 (bite) | Split the musicians from the hounds along a loop through the trees. |
| Twisted Weald, blight | `[add WealdBriar` | 55% whipping vine 86 (lash), 45% changeling 90 (Reaper Form, Wildfire) | The vegetation closes in as the revel gives way to the blight. |
| Twisted Weald, glade altar | `[add WealdLastPiper` | 100% SU Last Piper of the Glade 94 (Provocation†, Essence of Wind) | The glade champion's place. One existing hound can hear his tune. Lead it out of earshot. |
| Twisted Weald, final clearing | `[add WealdSplitAntler` | 100% SU Split Antler 98 (gore, Wildfire, Word of Death) | Dread Horn's corrupted woodland beast becomes a scarred horned steed. Burning hoofprints mark its run. |
| Wisp, outer lights | `[add WispTorchwalk` | 70% cyclops 77 (heavy club), 30% evil mage 80 (Magic Arrow, Attunement) | Leave the guiding wisps friendly. Hostiles occupy the dark spaces between the lights. |
| Wisp, lower seal | `[add WispSeal` | 65% titan 86 (Lightning, Thunderstorm), 35% bound balron 93 (blade strike, Immolating Weapon) | Reveal the prisoner as the player rounds the last lit corner. |

The small sites each need only one pool to earn their place on the map. Lizard Passage is an especially good place to resist filling space. Its village is outside, and the passage works as a route even with only a single occupied post. Wyrm Mountain is a separate open-air hunt. [Ancient Citadel](https://www.uoguide.com/Ancient_Citadel) · [Ancient Lair](https://www.uoguide.com/Ancient_Lair) · [Lizard Passage](https://www.uoguide.com/Lizard_Passage) · [Rat Cave](https://www.uoguide.com/Rat_Cave) · [Spider Cave](https://www.uoguide.com/Spider_Cave) · [Wyrm Mountain](https://www.uoguide.com/Wyrm_Mountain)

| Place | Spawner | Weighted residents · level (moves) | Placement |
| --- | --- | --- | --- |
| Ancient Citadel, abandoned library | `[add IlshAshLibrary` | 65% skeletal scribe 78 (Harm), 35% bone magus 84 (Wildfire, Attunement) | The resident undead still guard the books upstairs. Leave the desks downstairs for exploration. |
| Ancient Lair, volcanic shelf | `[add IlshCinderLair` | 55% lava lizard 81 (bite), 35% fire elemental 86 (Fireball), 10% ancient wyrm 94 (breath) | Use the enclosed high shelf for the wyrm roll. Provide a fixed climb or winch where reaching it traditionally takes Teleport. |
| Lizard Passage, post | `[add IlshScalePost` | 65% lizardman spearman 75 (Armor Pierce), 35% lizardman slinger 78 (ranged shot) | One village picket just inside the mouth. Leave the otherwise quiet passage traversable. |
| Rat Cave, two floors | `[add IlshRatWarren` | 50% ratman spearman 77 (Bleed Attack), 30% ratman archer 80 (bow shot), 20% ratman mage 83 (Gift of Renewal) | Upper burrows. For the bones below use `IlshRatBoneDrake`, a separate den detailed below. |
| Rat Cave, lower den | `[add IlshRatBoneDrake` | 100% skeletal dragon 91 (breath, claws) | One beast among the remains of the colony's meals. |
| Spider Cave, silken crossing | `[add IlshSilkBridge` | 55% giant black widow 78 (venomous bite), 30% dread spider 82 (Poison), 15% terathan matriarch 87 (Gift of Renewal) | Web pockets line the approach. Leave the exit toward Reg Volom and its onward Spectre route usable. |
| Wyrm Mountain, open sky | `[add IlshWyrmThermal` | 75% wyvern 76 (venomous bite), 25% ancient wyrm 80 (breath, claws) | **Outdoor Nightmare.** Use one at the summit so the wyrm has room to turn. |

**Access.** A mushroom ring at the cave entrance opens the Weald after Diablo. Inside Exodus, a local breaker restores the lift. Both returns work from inside. This keeps the approach, machinery and glade recognisable without importing stock quests or raid keys. [Original Exodus encounter](https://uo.com/wiki/ultima-online-wiki/world/dungeons/exodus-dungeon/) · [Glade and champion locations](https://uo.com/wiki/ultima-online-wiki/combat/champion-spawns/champion-spawns-no-pvp/)

## Malas

Bedlam is a school where anatomy lessons went wrong. Doom is where the finished things go. Labyrinth belongs to an organised society of minotaurs who use the maze to hunt. All three resist cold, but only the anatomists and the dead need to wield Necromancy. [Malas spawn tables](../upstream/ModernUO/Distribution/Data/Spawns/shared/malas) · [Champion and Peerless sites](https://uo.com/wiki/ultima-online-wiki/combat/champion-spawns/)

| Place | Spawner | Weighted residents · level (moves) | Placement |
| --- | --- | --- | --- |
| Bedlam, dissecting rooms | `[add BedlamAnatomy` | 55% patchwork skeleton 76 (Crushing Blow), 30% rotting corpse 79 (claws), 15% bone demonstrator 82 (Corpse Skin, Pain Spike) | Place the caster at the lectern where someone can flank it. |
| Bedlam, fever ward | `[add BedlamFeverWard` | 60% gore fiend 85 (Bleed Attack), 40% red death 89 (Evil Omen, Strangle) | Pull the fiend into an empty ward to break the pair. |
| Bedlam, plague ground | `[add BedlamFirstPatient` | 100% SU First Patient 94 (Poison Strike, Wither) | A walking source of infection in the pestilence champion's place. A coughing fit signals the pulse. |
| Bedlam, theatre | `[add BedlamDemonstrator` | 100% SU Final Demonstration 97 (Horrific Beast, Pain Spike) | Grizzle's space holds the faculty's final specimen. Straps snap as the creature changes form. |
| Doom, ossuary | `[add DoomBoneWorks` | 55% gibberling 77 (claws), 30% flesh golem 82 (heavy slam), 15% devourer 86 (Wither) | Bones arrive here by cart. Leave the ferry landing quiet and audible from the last bend. |
| Doom, ferry approach | `[add DoomBoneToll` | 100% bone daemon 91 (Blood Oath, Mortal Strike) | An optional toll keeper beside the ferry. A permanent bell calls the boat after Diablo. |
| Labyrinth, outer turns | `[add LabHornScouts` | 55% minotaur scout 77 (spear thrust), 30% minotaur guard 81 (Block), 15% reptalon 83 (breath) | Set the slow guard where its shield is visible around the first turn. |
| Labyrinth, hunt pens | `[add LabHuntPens` | 50% minotaur captain 86 (Concussion Blow, Confidence), 30% giant scorpion 88 (venomous sting), 20% minotaur bone-reader 90 (Curse Weapon, Evil Omen) | The scorpion evokes Miasma. A gap in the pens lets the player approach the handler first. |
| Labyrinth, bull ring | `[add LabBronzeHorn` | 100% SU Bronze Horn 97 (Crushing Blow, Whirlwind Attack) | Meraktus's champion ring. His horn scrapes the paving before the sweep. Leave the outer arc open. |

**Doom Gauntlet.** Keep the five fixed chambers and the final confrontation. The pleasure is learning which door leads to which fight. Each anchor below is a single fixed SU. One circuit opens the final room once. A party arriving late cannot duplicate an active encounter. [Original Doom circuit](https://uo.com/wiki/ultima-online-wiki/world/dungeons/dungeon-doom/)

| Stock room | Spawner | Resident · level (moves) | How the room plays |
| --- | --- | --- | --- |
| Darknight Creeper | `[add DoomCreeper` | 100% SU Candle Eater 92 (Poison Strike, Wraith Form) | Snuffed candles trace its approach. |
| Flesh Renderer | `[add DoomRenderer` | 100% SU The Unstitched 93 (Horrific Beast, Bleed Attack) | The seam opens before its close-range flurry. |
| Impaler | `[add DoomImpaler` | 100% SU White Thorn 94 (Armor Pierce, Mortal Strike) | A floor scrape marks the thrust line. Step sideways. |
| Shadow Knight | `[add DoomKnight` | 100% SU The Hollow Rider 95 (Curse Weapon, Blood Oath) | Watch the sword darken and hold burst damage during the oath. |
| Abysmal Horror | `[add DoomHorror` | 100% SU Mouth of the Pit 96 (Evil Omen, Wither) | The open maw gives time to leave pulse range. |
| Dark Father | `[add DoomBellFather` | 100% SU Father of Bells 99 (Corpse Skin, Wither, Strangle) | Each bell announces the next cast. The gaps between the pillars let a solo player re-engage. |

**Access.** Bedlam's gravedigger leaves the cellar key on a peg beside the freshly opened grave. Keep the existing crystal approach to Labyrinth northwest of Umbra. Doom keeps the ferry. Pulling its bell replaces the stock bone hand-in. Each return remains free. [UO Peerless entry conventions](https://uo.com/wiki/ultima-online-wiki/gameplay/quests/peerless-quests/)

## Ter Mur

Mysticism suits the gargoyle dead in the Tomb, a goblin experimenting with a stolen focus in the Underworld, and an elemental born in the Abyss. Use ordinary animals between those encounters. Fire immunity describes what the region can endure. The attacks can still be stone, venom, cold or magic. [Ter Mur and Underworld stock spawns](../upstream/ModernUO/Distribution/Data/Spawns/post-uoml/termur) · [Tomb of Kings](https://www.uoguide.com/Tomb_of_Kings) · [Underworld](https://uo.com/wiki/ultima-online-wiki/world/dungeons/underworld/)

| Place | Spawner | Weighted residents · level (moves) | Placement |
| --- | --- | --- | --- |
| Tomb of Kings, processional | `[add TombRoyalWatch` | 65% putrid guardian 76 (spear thrust), 35% silver serpent 79 (venomous bite) | One on each side of an empty ceremonial path. The serpents occupy the broken masonry. |
| Tomb, burial lamps | `[add TombLampKeepers` | 60% gargoyle shade 84 (Nether Bolt, Sleep), 40% stone-faced tomb guard 87 (Stone Form, heavy slam) | A slow guard buys its keeper one cast. A side aisle reaches the lamps. |
| Tomb, royal treasury | `[add TombLastTribute` | 100% SU The Last Tribute 93 (Purge Magic, Bombard) | Niporailem's treasury inspires a gargoyle buried under its own gold. Coins spilling across the floor mark where the bombardment falls. |
| Underworld, goblin works | `[add UnderGoblinToll` | 50% gray goblin scout 75 (bow shot), 35% green goblin bruiser 78 (Crushing Blow), 15% goblin alchemist 81 (Nether Bolt, Enchant) | One contested bridge. Put a scout high enough to see but within reach by ramp. |
| Underworld, damp galleries | `[add UnderRotBed` | 50% rotworm 79 (bite), 30% bloodworm 83 (bite), 20% iron beetle 85 (armoured shove) | Damp soil and ore lead the player away from the goblins naturally. |
| Underworld, web vault | `[add UnderWebVault` | 70% wolf spider 83 (venomous bite), 30% sentinel spider 87 (web snare) | Two separate ledges before the brood chamber. Keep the Abyss route clear of its aggro. |
| Underworld, brood chamber | `[add UnderGlassEye` | 100% SU Glass-Eye Broodmother 95 (web snare, Eagle Strike) | Navrey's lair. Egg sacs shiver along one wall before a snare. Use the opposite side to approach. |
| Stygian Abyss, clan frontier | `[add AbyssClanCrossing` | 40% Clan Chitter scout 80 (bow shot), 35% Clan Scratch clawfighter 83 (Double Strike), 25% Clan Ribbon adept 86 (Nether Bolt, Cleansing Winds) | Three contested camps on the early route. Anchor each roll away from the arrival tile. |
| Abyss, lava works | `[add AbyssFurnace` | 60% lava elemental 86 (heavy slam), 40% fire daemon 90 (Bombard, Hail Storm) | A basalt causeway gives time to see falling projectiles. |
| Abyss, buried court | `[add AbyssPaleCourt` | 60% armoured revenant 87 (Block), 40% lich oracle 92 (Spell Plague, Nether Bolt) | The colder, quieter fork leads to the lich wing. |
| Abyss, infernal champion site | `[add AbyssKilnSaint` | 100% SU Kiln Saint 96 (Stone Form, Nether Cyclone) | Ash pulls inward before the cyclone. Retreat across the furnace threshold. |
| Abyss, lich champion site | `[add AbyssFirstMourner` | 100% SU First Mourner 96 (Mass Sleep, Nether Bolt) | Extinguishing the lectern lamp interrupts the long sleep cast. |
| Abyss, wyvern roost | `[add AbyssCrownWyrm` | 100% SU Crown of Cinders 99 (breath, Bombard) | The Stygian Dragon's perch. Its head follows the breath target while falling gravel marks the bombard lane. |
| Abyss, serpent lair | `[add AbyssStoneGaze` | 100% SU Stone-Eyed Sister 98 (Sleep, Spell Plague) | Medusa's lair. Her raised mirror gives the player a chance to take cover behind a statue. |
| Abyss, rift | `[add AbyssVeilCutter` | 100% SU Veil Cutter 97 (blade strike, Nether Cyclone) | The Slasher of Veils inspires a moving duel. Leave the central floor open for circling. |

**Access.** Keep the opposed lamps in the Tomb. Carved symbols tell the player the order to light them. The Underworld's Fire Island entrance and the Tomb's Ter Mur approach each check Diablo credit at the endgame threshold. Open the Abyss branches with local levers, then allow return from either side. The two Peerless rooms can each open by interacting with an object in their own wing, a cracked dragon egg or a polished stone shield. Neither route requires a UO quest or a particular player class. [Original Underworld entry quest](https://uo.com/wiki/ultima-online-wiki/gameplay/quests/garamons-quest/) · [Abyss mini-champions](https://uo.com/wiki/ultima-online-wiki/combat/pvm-player-versus-monster/stygian-abyss-mini-champion-spawns/) · [Original boss access](https://uo.com/wiki/ultima-online-wiki/combat/pvm-player-versus-monster/stygian-abyss-peerless-access/)

## Lost Lands

Use the **Felucca copy of the Lost Lands** to get Khaldun. Keep Papua and Delucia as the familiar destinations, redirecting their post-Diablo gates to verified safe tiles on that copy. Today both point to Trammel. Allow travel only within the selected Lost Lands surface footprint and the explicit interior/entrance pairs below. Keep Sanctuary PvE rules there. Check gates, caves, boats, recall, companion returns and death recovery at the boundary before moving the public destinations. A character saved at the old Papua gate should still have a way home. [Campaign travel today](campaign.md) · [Lost Lands and passage geography](https://www.uoguide.com/Lost_Lands)

| Place | Spawner | Weighted residents · level (moves) | Placement |
| --- | --- | --- | --- |
| Khaldun, dig camp | `[add KhaldunLostSurvey` | 55% expedition ghost 77 (Harm), 30% cursed excavator 80 (pick strike), 15% zealot 82 (Curse, Fireball) | Bedrolls and abandoned tools introduce the failed expedition. One lantern still burns beside a safe retreat. |
| Khaldun, reliquary | `[add KhaldunBlackVigil` | 55% spectral armour 86 (Block, Double Strike), 45% cult summoner 90 (Energy Bolt, Magic Reflection) | Give the player a way behind the armoured screen. |
| Khaldun, inner pit | `[add KhaldunUnburied` | 100% SU The Unburied Surveyor 97 (Teleport, Earthquake, Energy Bolt) | A ghost of the expedition maps a line in dust before each quake. The safe route follows the last survey flags. |
| Terathan Keep Underground, brood tunnels | `[add KeepBroodLine` | 50% terathan drone 77 (bite), 35% terathan warrior 81 (claws), 15% terathan matriarch 86 (Greater Heal, Poison Field) | Place successive pools along the inner brood wall. Players can pull a guard through an arch. |
| Terathan Keep, breached wall | `[add KeepScaleBreach` | 55% ophidian knight 84 (Armor Pierce), 30% ophidian mage 87 (Lightning, Curse), 15% ophidian archmage 92 (Chain Lightning, Magic Reflection) | The ophidians come from the breach. Leave a gap between the two species so the player chooses a front. |
| Terathan Keep, deep clutch | `[add KeepWidowRegent` | 100% SU Widow Regent 96 (Poison Field, Explosion) | She corrals intruders between egg banks. Preserve two lanes around the clutch. |
| Palace of Paroxysmus, acid river | `[add PalaceSludge` | 50% corrosive slime 78 (acid spit), 30% plague spawn 81 (claws), 20% acid elemental 84 (Poison Field) | Leave the stepping stones themselves safe to land on. |
| Palace, rendering vats | `[add PalaceRenderers` | 60% plague beast 87 (bite), 40% plague lord 91 (Poison, Explosion) | The Putrefier's part of the palace becomes the source of the river's waste. |
| Palace, feast hall | `[add PalaceTallowKing` | 100% SU Tallow King 98 (Earthquake, Poison Field, heavy cleaver) | Chief Paroxysmus's place at the table. His cleaver stuck in the floor gives a melee fighter time to swap to an elemental attack. |

**Access and physical immunity.** At the Palace, use an acid-proof rope for sale at the pit and a free fixed line back out. A sluice wheel drains the final crossing. Open Khaldun through its Lost Lands entrance and Terathan Keep through its surface fort. Give players a readable physical-immune target at each first room and space to test elemental gear, a second damage skill or a companion before committing. Preserve the native poison threat in the Palace while capping its ordinary poison resistance below immunity. [Felucca dungeon spawn tables](../upstream/ModernUO/Distribution/Data/Spawns/shared/felucca) · [Palace approach and stock residents](https://uo.com/wiki/ultima-online-wiki/world/dungeons/palace-of-paroxysmus/)

## Trammel

### The four reassigned sites

Britain Sewers serves the city. Delucia Passage serves travellers. Fire and Ice serve players looking for a level 65–75 **high Nightmare** hunt before committing to Hell. Give Fire and Ice their respective outdoor-style resistance bands and cap elite resistances below immunity. A character specialising in fire or cold should still be able to finish both.

| Place | Spawner | Weighted residents · level (moves) | Placement |
| --- | --- | --- | --- |
| Britain Sewers, wet cul-de-sac | `[add SewerHideBank` | 100% stock alligator, native UO stats (bite) | One in a shallow side pool well beyond the guild. Use its normal carve and award zero combat XP to player or companion. |
| Britain Sewers, drains | `[add SewerDrainLife` | 60% stock sewer rat, 40% stock bullfrog, both native UO stats (bite) | Sparse wildlife at the dead ends. Resource/ambient encounters get no combat XP, gear roll or trophy. |
| Delucia Passage, warm side tunnel | `[add DeluciaVent` | 60% lava lizard 62 (bite), 25% lava snake 64 (venomous bite), 15% fire elemental 66 (Fireball) | The Trammel transit lane stays quiet. Put the heat and the creatures beyond the turn into the vent. |
| Delucia Passage, abandoned dig | `[add DeluciaSilkCut` | 75% dread spider 68 (Poison), 25% efreet 72 (Fireball, Fire Field) | A hot seam behind the webs explains why both creatures live here. Give each a retreat pocket. |
| Fire Dungeon, vents | `[add FireVentPack` | 50% hell hound 65 (fire breath), 30% lava snake 67 (bite), 20% fire elemental 69 (Fireball) | The beasts warm themselves by the vents. Keep one cool strip along the wall. |
| Fire Dungeon, furnace cult | `[add FireKilnCult` | 55% red-robed fire mage 70 (Fire Field, Fireball), 30% efreet 72 (Flamestrike), 15% daemon 74 (blade strike, Immolating Weapon) | A cult tending the furnace explains the mages among the fire creatures. Put one caster beside a reachable flank. |
| Fire Dungeon, kiln heart | `[add FireAshWarden` | 100% SU Ash Warden 75 (Fire Field, Meteor Swarm) | A furnace door opens before the volley. The warden supplies a predictable end to a short run. |
| Ice Dungeon, ratman camp | `[add IceFurCamp` | 50% fur-clad ratman 65 (spear thrust), 30% ratman archer 67 (bow shot), 20% ratman mage 69 (Harm, Heal) | A lit camp and fur clothing explain how the colony survives here. |
| Ice Dungeon, ice shelf | `[add IceShelf` | 45% frost troll 70 (Crushing Blow), 35% ice elemental 72 (Hail Storm), 20% arctic ogre lord 74 (heavy club) | Keep the ogre on the broad shelf. A frost spider or ooze would suit a later side cave. |
| Ice Dungeon, wyrm den | `[add IcePaleMother` | 100% SU Pale Mother 75 (cold breath, heavy claws) | The stock white wyrm makes a better finish here than another caster. Give its breath a long, clear lane. |

**Britain Sewers.** From the existing Britain ladder, the player can walk to the large T-shaped room without drawing aggro. Put the thieves’ lookout in one arm, a table and seats in the crossbar, and leave an empty seat facing the way in. Someone at the table might recognise Wolfgang while he is wearing Geoffrey's colours. Reserve that encounter for his Justice story so the reason he joined the guard and his response can be written together. The guild is neutral, with no respawning combat loot. Close a door or shorten the wildlife leash where a pull could reach the guild. The stock alligator already yields 12 spined hides once carved. Test the actual Sanctuary yield and crafting value before setting the final respawn. [Britain sewer ladders](../src/Sanctuary.Content/BritanniaFrontier.cs) · [Stock alligator](../upstream/ModernUO/Projects/UOContent/Mobiles/Animals/Reptiles/Alligator.cs)

**Delucia Passage.** Keep the Britain sewer ladder, Delucia Passage and the Fire and Ice entrances assigned to Trammel. Where a route actually crosses into the Felucca Lost Lands play area, check Diablo credit at that crossing and give the traveller a clearly marked return to Trammel. Inspect both mouths in-game before assigning a destination. A side door, recalled pet or death return should never strand a pre-Diablo character on the far side. [Delucia Passage geography](https://www.uoguide.com/Delucia_Passage) · [Trammel stock tables](../upstream/ModernUO/Distribution/Data/Spawns/shared/trammel)

### Britannia wildcards

Use one local rule per site. The following new wildcard encounters are optional Nightmare side trips unless explicitly marked Hell. The proposed Hell wildcards use their own named regional element and follow the same one/two immunity budget. Set the endgame gate at the new wing wherever an earlier campaign route runs through the location.

| Place | Spawner | Weighted residents · level (moves) | Placement |
| --- | --- | --- | --- |
| Blackthorn's Dungeon, captured street | `[add BlackthornOccupiedWard` | 50% occupation footman 72 (Block), 30% occupation bowman 74 (Double Shot), 20% signal captain 77 (Bless, Momentum Strike) | Use one copied city block as an occupied ward. Freeing a signal tower gives the visit a finish independent of the campaign's Blackthorn. |
| Blighted Grove, roots · Hell poison | `[add GroveRootCut` | 50% whipping vine 77 (lash), 30% bog thing 80 (heavy slam), 20% mad dryad 83 (Gift of Renewal) | The machete opens a path between roots. Place a dry branch just beyond the first bend where players can stand and recover. |
| Grove, tainted water · Hell poison | `[add GroveBlackWater` | 60% hydra 87 (multiple bites), 40% reaper 90 (Wildfire, root lash) | Use the waterline for the hydra and dry bank for the reaper. |
| Grove, heartwood · Hell poison | `[add GroveRootWidow` | 100% SU Root Widow 96 (Reaper Form, Strangle) | Lady Melisande's place. A visible root tightens before Strangle. Cutting a hanging root opens the boss clearing. |
| Orc Dungeon, powder gallery | `[add OrcPowderCrew` | 45% orc bomber 69 (thrown bomb), 35% orc brute 72 (Crushing Blow), 20% orcish mage 75 (Fireball) | The bombers guard a powder magazine. Put shield cover at the turn where the first bomb lands. |
| Orc Dungeon, champion workshop | `[add OrcMasterFuse` | 100% SU Master Fuse 79 (thrown bomb, Concussion Blow) | The workshop champion lights the long fuse on the floor. Players can retreat into a spent blast bay. |
| Painted Caves, hunting ground | `[add PaintedHunt` | 65% troglodyte hunter 66 (spear thrust), 35% cave bear 70 (claws) | Borrow Lurg and Grobu's hunter-and-bear relationship. Keep the ochre-painted walls visible and the cave small. |
| Prism of Light, fractured lens · Hell lightning | `[add PrismLensBeds` | 45% crystal lattice seeker 78 (Eagle Strike), 35% crystal vortex 83 (Lightning), 20% crystal daemon 86 (Energy Bolt) | The first gallery refracts the light. A support column breaks the long sightline. |
| Prism, flooded gallery · Hell lightning | `[add PrismRefraction` | 60% crystal hydra 88 (multiple bites), 40% crystal sea serpent 90 (breath) | The water catches light before a breath attack. Keep a dry route to the next descent. |
| Prism, final lens · Hell lightning | `[add PrismSeventhFace` | 100% SU Seventh Face 96 (Chain Lightning, Magic Reflection) | The Shimmering Effusion site becomes a fractured living crystal. Rotate a lens to open the chamber and watch its facets to read the reflection window. |
| Sanctuary, occupied approach | `[add SanctuarySiegeCamp` | 45% ratman archer 68 (bow shot), 35% orc scout 71 (Bleed Attack), 20% gargoyle enforcer 75 (heavy slam) | The stock mixed population makes sense as a siege. Face the attackers toward the enclave. The settlement and its vendors remain a refuge. |

For **Blighted Grove**, sell a reusable bone machete at a nearby provisioner and place a guaranteed spare in a forester's abandoned pack outside the roots. Either lets a post-Diablo player cut a temporary opening for the party. For **Prism**, keep the ticket-seller beside the entrance, use a marked return crystal at each one-way descent and let the aligned final lens replace the key hand-in. For **Blackthorn**, open the stairs to the optional occupied ward after Diablo while preserving existing campaign audiences. [Blighted Grove entry](https://uo.com/wiki/ultima-online-wiki/gameplay/quests/entrance-to-blighted-grove/) · [Prism of Light layout](https://uo.com/wiki/ultima-online-wiki/world/dungeons/prism-of-light/) · [Castle Blackthorn](https://uo.com/wiki/ultima-online-wiki/world/dungeons/dungeon-castle-blackthorn/)

Two wildcards already have strong Sanctuary identities. **Wind** has `WindOutside` and `WindInside` drake/wyvern encounters at levels 16–20 and 22–28. Keep the town and those hunts at their current levels. **Solen Hives** already has `SolenLow`, `SolenHigh`, spiderlings, ant-lion sand pools and authored queen sites. Keep the two-colony story. Either place can receive a physically separate wing later if a placement idea warrants it. [Wind encounters](../src/Sanctuary.Content/WindSpawners.cs) · [Solen Hive encounters](../src/Sanctuary.Content/SolenHivePopulation.cs)

**Covetous, Deceit, Despise, Destard, Hythloth, Shame and Wrong** keep their campaign populations and boss progression. In particular, the pirate expedition in Shame is the model for leaving a room available until the builder has a story for it. [Campaign](campaign.md) · [Hand-placed dungeon encounters](worldbuilding.md)

## Placement trials

1. **Tokuno first.** Place two `DojoLow` anchors one turn apart, one `DojoHigh` at the branch into the Demon House, and a `DojoFanDancer` in an inner room. Across Isamu, try one `CitadelLow` and one `CitadelHigh` near the checkpoint and clan hall respectively. Walk in from each Tokuno entrance, then leave with a companion. Check eligible kills on both sides of the dojo entrance and inside both linked buildings. Use a clone and a Zento guard as negative controls.
2. **Fire and Ice as a matched pair.** Run both at levels 65, 70 and 75 with one melee build and one single-element caster. Compare the time to cross a camp, escape a bad pull and kill the boss. Narrow return lanes or overlapping caster sightlines are reasons to move an anchor before changing global damage.
3. **Test the hardest immunity early.** With a physical specialist, first cross the Delucia trail, then take one ordinary pull in Khaldun, then inspect a Paragon. Check the physical damage falloff outdoors, the switch to elemental damage indoors, the displayed second immunity after reload, and a free return to town. Repeat with a companion and from a corpse-recovery route.
4. **Walk the sewer before populating it.** Take Wolfgang from the Britain ladder to the T-room, linger there, and walk to the hide pool. Try dragging an alligator back. Move the pool or tighten its leash until a conversation at the guild table can finish undisturbed.
