# Worldbuilding and GM catalog

Build towns around residents, trades, homes, and roads. Give recurring enemies places to live and each encounter room enough space for an approach and a retreat. Sanctuary’s world installer handles stock Britannia decoration, doors, signs, vendors, and wildlife. The tables below cover Sanctuary’s custom population and placement tools. [World installer](../src/Sanctuary.Content/BritanniaWorld.cs)

## Spawners

### Britannia wildlife

Trammel’s ambient wildlife provides hides, meat, wool and scenery. Grey wildlife gives no kill rewards. Stock sites keep small groups of up to four animals. In the outdoor parts of the map between them, each suitable 64-by-64-tile area can support another pair. Deer and birds frequent woodland, cows and bulls appear at farm sites, and rabbits populate snowfields. The four authored New Haven wildlife sites also supply prey.

Use the mob creator and a dedicated spawner for a predatory encounter. Give it a level, a place in the world and a reason to fight. Ordinary bears, wolves, big cats, snakes and alligators have been retired from the automatic wildlife pools. The Fens’ levelled alligators are authored encounters. Regular alligators yield plain hides even when their combat level is high. [Wildlife population](../src/Sanctuary.Content/BritanniaWildlife.cs) · [Corpse skinning](../src/Sanctuary.Content/CorpseSkinning.cs)

### Draft a spawn plan

Browse the illustrated [custom asset catalogue](custom-assets.md) for monster appearances, summon costumes, boss arenas and their in-game IDs.

Run `./dev mob-creator` from a Sanctuary checkout with Python and Tkinter. Type into **Base mob** to search the reviewed creature catalogue, and press Enter to select the first match. Pick a difficulty and set **Min level**. Leave **Max level** blank for a fixed level or enter a maximum for an inclusive range. The editor suggests the minimum from that counterpart and previews HP, defense, damage, and XP across the selected levels. Check the abilities you want from the NPC spell schools and weapon specials. Use **Notes** for encounter instructions, custom behaviour and other details. [NPC ability catalogue](npc-uo-abilities.md)

Set **Players** per creature. Players 1 previews the base values. Players 3 doubles HP and XP and is common outdoors. Players 5 triples them and covers dungeons and tougher outdoor encounters such as the Wind drakes. The editor caps scaled HP at 65,000.

**Appearance** offers warrior, archer, rogue and caster looks for orcs, lizardmen, ratmen, ogres and trolls. Leave it on **Base mob appearance** for the creature's usual body. The selected look is recorded alongside the base type and skills. For example, a ratman carrying a bow still needs a ranged base or an authored ranged attack to shoot.

A GM can use the same appearance ID in game. Type `[SpawnVariant Normal RatmanArcher ratman-archer` and click a tile. In a spawner entry, use the sheet's numeric `body` as the Body property. Encounter authors can also use `MonsterVariants.FindAppearance("lizardman-caster").Body` for the body in a dungeon profile. [Appearance IDs and body numbers](../data/Sanctuary/Balance/monster-appearances.json)

For a weighted pool, enter a whole **Spawn chance (%)** for each mob. The running total shows how close the pool is to 100%. Leave the field blank for mobs without an assigned chance. You can save a draft at any total. Select a creature in the spawn plan and click **Edit** to revise any of its fields, then **Save changes** to update the entry.

Click **Add monster** for each creature, then **Save Markdown** for the full plan. Each entry includes the base type, Diablo II counterpart, level, difficulty, player count, generated stats, and authored abilities. Ranged entries use `level` as the minimum, `maximumLevel` as the inclusive maximum and `levelStats` for the values at each level. HP uses the counterpart’s maximum roll. The editable JSON includes the one-player HP and XP in `baseStats` for spawners that apply the multiplier themselves. Attack stats are numeric references for the source attack modes.

The editor uses the pinned Diablo II level factors for levels 1–99. If the source is updated, regenerate the level table with `python3 tools/mob_creator.py --build-level-table PATH/MonLvl.txt` after updating the creature pins and counterpart catalogue.

Use `[Add <type>` and target the tile. The spawners in this first table maintain one encounter. The values are per draw, so a 10% entry replaces the common spawn.

| Type | Draw and behavior | Respawn |
| --- | --- | --- |
| `HavenBogling` | Slow bogling, level 1–3. 25% chance of one plain log. | 75–120 seconds |
| `HavenBandit` | 90% farm bandit, 10% Haven thief, level 4–6. Both melee. A thief can vanish for three seconds once, on a 30% roll below half health. | 75–120 seconds |
| `HavenUndead` | Equal draw of slow melee skeleton or zombie, level 4–6. | 75–120 seconds |
| `HavenGhost` | 10% spectre caster (6–8), 40% wraith melee (6–8), 20% skeleton knight (8–10), 30% ghoul (9–11). A ghoul can feed at a nearby corpse for 25% maximum health, with a one-minute cooldown. The corpse stays, and healing requires a corpse. | 75–120 seconds |
| `HavenMines` | 90% earth elemental (6–8), with a 10% iron ore drop. 10% granite elemental (7–9), which throws rocks. | 75–120 seconds |
| `DespiseTroll` | Troll or harpy, level 24–28, equal weights. | 75–120 seconds |
| `DespiseOgre` | Ogre or stone harpy, level 26–30, equal weights. | 75–120 seconds |
| `DespiseOgreLord` | 80% ogre lord, 20% ogre mage, level 28–30. Lord variants can roll Champion. | 75–120 seconds |
| `DespiseEttinSpawner` | Wandering level 22 ettin warlord. Uses built-in Despise spawn points, so use it at its authored site. | 5–7 minutes |
| `YewCultist` | 75% black-robed mage and 25% red-robed healer. Black becomes a level 28–34 imp, hell hound, hell cat, or gargoyle (70/10/10/10). Red heals an ally within eight tiles for 30% maximum life and transforms into a level 25 daemon. | 2–4 minutes |
| `HedgeGazer` | 30% larva or 30% imp (30–35), 15% gazer or 15% gargoyle (33–38), 5% elder gazer or 5% stone gargoyle (38–42). | 2–4 minutes |
| `SwampLiz` | Normal, Players 1. 30% lizard man (55, Infectious Strike), 30% hunter (57, Bleed Attack), 30% slingshot (57, shortbow and Dismount), 10% medic (57, Block). The medic heals one nearby wounded lizardman for 25% maximum life once per 30 seconds. | 75–120 seconds |

[Haven spawners](../src/Sanctuary.Content/HavenSpawners.cs) · [Haven specials](../src/Sanctuary.Content/HavenEncounterSpecials.cs) · [Despise spawners](../src/Sanctuary.Content/DespiseSpawners.cs) · [Ettin warlord](../src/Sanctuary.Content/BritanniaFrontier.cs) · [Yew cult](../src/Sanctuary.Content/YewEncounter.cs) · [Hedge encounters](../src/Sanctuary.Content/HedgeEncounter.cs)

The default Haven monster population was retired for hand placement. The named mine ogre **Krulg** and wildlife are retained. Haven surface encounters scale at Players 3 and the mines at Players 5. Saved placements can differ from a fresh world. [Haven encounter data](../data/Sanctuary/new-haven-encounters.json)

### Tokuno, the Citadel and Fan Dancer’s Dojo

Enter a placement command and target a walkable tile. Each post keeps one creature active and respawns after 75–120 seconds. Each draw picks a role by the listed chance, then rolls an inclusive level for that role.

| Placement | Difficulty | Scaling | Pool |
| --- | --- | --- | --- |
| `[Add RoninLow` | Nightmare | Players 3 | [Lower ronin pool](#lower-ronin-pool) |
| `[Add NinjaLow` | Nightmare | Players 3 | [Lower ninja pool](#lower-ninja-pool) |
| `[Add NinjaHigh` | Nightmare | Players 3 | [Higher ninja pool](#higher-ninja-pool) |
| `[Add RoninHigh` | Nightmare | Players 3 | [Higher ronin pool](#higher-ronin-pool) |
| `[Add Tsuki` | Nightmare | Players 3 | [Tsuki pool](#tsuki-pool) |
| `[Add HiryuSpawner` | Nightmare | Players 3 | [Hiryu pool](#hiryu-pool) for Homare-Jima |
| `[Add TokunoSpider` | Nightmare | Players 3 | [Tokuno spider pool](#tokuno-spider-pool) |
| `[Add TokunoUndead` | Nightmare | Players 3 | [Tokuno undead pool](#tokuno-undead-pool) |
| `[Add TokunoSwamp` | Nightmare | Players 3 | [Tokuno swamp pool](#tokuno-swamp-pool) |
| `[Add CitadelLow` | Hell | Players 5 | [Lower ronin pool](#lower-ronin-pool) for the Citadel checkpoints |
| `[Add CitadelHigh` | Hell | Players 5 | [Higher ronin pool](#higher-ronin-pool) for the Citadel clan hall |
| `[Add DojoLow` | Hell | Players 5 | [Lower ninja pool](#lower-ninja-pool) for Fan Dancer’s Dojo |
| `[Add DojoHigh` | Hell | Players 5 | [Higher ninja pool](#higher-ninja-pool) for Fan Dancer’s Dojo |
| `[Add DojoFanDancer` | Hell | Players 5 | [Fan dancer pool](#fan-dancer-pool) |
| `[Add Yomotsu` | Hell | Players 5 | [Yomotsu Mines pool](#yomotsu-mines-pool) |

The Citadel and Dojo ninja pools carry over the weights, equipment and abilities of their respective ronin and ninja pools. Every level range shifts up by ten, and the stats are baked for Hell. The dungeon pools have lightning immunity. Outdoor Tokuno spawns have at least 75% lightning resistance through level 65, rising to 95% at level 86, the current upper end of NinjaHigh. [Citadel variant settings](../src/Sanctuary.Content/CitadelRonin.cs) · [Dojo variant settings](../src/Sanctuary.Content/DojoNinja.cs) · [Tokuno entrances and routes](post-diablo-dungeon-spawners.md#tokuno)

#### Lower ronin pool

| Creature | Chance | RoninLow level | CitadelLow level | Weapon | Abilities |
| --- | ---: | ---: | ---: | --- | --- |
| Kensai | 20% | 64–66 | 74–76 | No-Dachi | Confidence, Evasion |
| Yari Ashigaru | 20% | 65–67 | 75–77 | Bladed staff | Lightning Strike |
| Kyuudouka | 20% | 65–67 | 75–77 | Yumi | Confidence, Armor Pierce, Double Shot |
| Warrior Monk | 20% | 65–67 | 75–77 | Lajatang | Lightning Strike, Frenzied Whirlwind |
| Ninja Scout | 20% | 68–70 | 78–80 | Nunchaku | Surprise Attack, Block, Double Strike, smoke bomb |

The ninja scout can use a smoke bomb at half health or lower when its target is within three tiles. It vanishes for two seconds and can use the bomb again 15 seconds after the last one. The kyuudouka can fire from up to ten tiles away. [RoninLow spawn sheet](../RoninLow.md) · [Encounter code](../src/Sanctuary.Content/RoninLow.cs)

#### Lower ninja pool

| Creature | Chance | NinjaLow level | DojoLow level | Weapon | Abilities |
| --- | ---: | ---: | ---: | --- | --- |
| Ninja Spy | 20% | 65–67 | 75–77 | Nunchaku | Mirror Image, Concussion Blow |
| Ninja Scout | 20% | 67–69 | 77–79 | Sai | Focus Attack, Feint |
| Ninja Assaulter | 20% | 69–71 | 79–81 | Poisoned Kama | Lightning Strike, Infectious Strike |
| Ninja Ambusher | 20% | 71–73 | 81–83 | Tekagi, then shuriken | Death Strike, Armor Pierce, smoke bomb |
| Ninja Eiseihei | 20% | 70–72 | 80–82 | Dagger when cornered | Evasion, Mirror Image, Defense Mastery, healing, smoke bombs |

At half health, the ambusher uses smoke once, sneaks up to ten tiles away along a walkable route, then switches to shuriken. It throws from up to ten tiles away.

The eiseihei tries to keep out of melee. Every ten seconds it can restore one wounded ally from the pool within eight tiles to full health. It can use three smoke bombs per life. Each bomb moves it unseen to a random walkable tile within eight tiles and hides it for up to ten seconds. Healing immediately reveals it. [NinjaLow spawn sheet](../NinjaLow.md) · [Encounter code](../src/Sanctuary.Content/NinjaLow.cs)

#### Higher ninja pool

| Creature | Chance | NinjaHigh level | DojoHigh level | Weapon | Abilities |
| --- | ---: | ---: | ---: | --- | --- |
| Shinobi Machibuse | 20% | 76–78 | 86–88 | Shuriken | Armor Pierce, Double Shot, three-second root on landed throws, smoke bombs |
| Shinobi Kagaisha | 20% | 78–80 | 88–90 | Tekagi | Confidence, Evasion, Double Strike |
| Shinobi Kanshisha | 20% | 80–82 | 90–92 | Wakizashi | Momentum Strike, Focus Attack, Mirror Image, Paralyzing Blow, health link |
| Shinobi Aniki | 20% | 82–84 | 92–94 | Nunchaku | Evasion, Lightning Strike, Ki Attack, 20% chance to stun for two seconds on a landed melee hit |
| Shinobi Oyakata | 20% | 84–86 | 94–96 | Tekagi | Evasion, Momentum Strike, Death Strike, Mirror Image, Block, 20% life leech from melee damage dealt |

The machibuse throws from up to ten tiles away. It has three smoke bombs per life. When an enemy closes to melee, it can use a bomb and sneak up to eight steps toward the nearest allied ninja.

The kanshisha links with one allied ninja from either ninja pool within eight tiles and line of sight. Hits on either ninja divide their damage evenly across the pair. If one side runs low, the remaining damage draws from the other side of the shared health pool. A linked ninja that survives its share with one hit point breaks the link, uses smoke, restores itself to 25% health, and sneaks up to ten tiles away. That emergency escape is available once per creature. [NinjaHigh spawn sheet](../NinjaHigh.md) · [Encounter code](../src/Sanctuary.Content/NinjaHigh.cs)

#### Fan dancer pool

| Creature | Chance | Level | Appearance and abilities |
| --- | ---: | ---: | --- |
| Fan Dancer | 70% | 90–95 | Tessen, Evasion, Frenzied Whirlwind and Whirlwind Attack. A nonlethal hit has a 50% chance to trigger a two-tile teleport if she has room to land. |
| Hinoenma | 10% | 90–95 | Custom succubus, Mass Curse and red fire bolts. |
| Yuki Onna | 10% | 90–95 | Custom succubus, Mass Sleep and blue cold bolts. Immune to cold. |
| Ubume | 10% | 90–95 | Translucent ghost with Paralyze, Spell Plague and Wither. |

[Fan Dancer spawn sheet](../FanDancer.md) · [Encounter code](../src/Sanctuary.Content/DojoFanDancer.cs)

#### Yomotsu Mines pool

| Creature | Chance | Level | Abilities |
| --- | ---: | ---: | --- |
| Yomotsu Warrior | 20% | 65–70 | Evasion, Block, Crushing Blow |
| Yomotsu Priest | 15% | 68–73 | Arch Protection, Greater Heal for nearby allies, and ten seconds of Invisibility when targeted |
| Yomotsu Elder | 15% | 70–75 | Flamestrike, Lightning, Mass Curse |
| Yomotsu Miner | 40% | 65–70 | Armor Pierce and Bleed Attack. Uses a custom pickaxe sprite. |
| Fire Beetle | 10% | 65–70 | Fire melee. Defends itself and joins fights when a Yomotsu within five tiles is attacked. Also immune to fire. |

All five roles are immune to lightning. [Yomotsu spawn sheet](../Yomotsu.md) · [Encounter code](../src/Sanctuary.Content/Yomotsu.cs)

#### Higher ronin pool

| Creature | Chance | RoninHigh level | CitadelHigh level | Weapon | Abilities |
| --- | ---: | ---: | ---: | --- | --- |
| Nodachi Kenshi | 20% | 76–78 | 86–88 | No-Dachi | Evasion, Momentum Strike, Nerve Strike |
| Naginata Ashigaru | 20% | 78–80 | 88–90 | Bladed staff | Confidence, Honorable Execution, Block, Mortal Strike |
| Dokyuu Ashigaru | 20% | 80–82 | 90–92 | Heavy crossbow | Evasion, Armor Pierce, Dismount |
| Kogashira | 5% | 82–84 | 92–94 | Daisho | Confidence, Honorable Execution, Block, Double Strike |
| Kumigashira | 5% | 83–85 | 93–95 | Katana | Confidence, Lightning Strike, Bleed Attack, Block |
| Tetsubo Oni | 30% | 80–82 | 90–92 | Tetsubo | Curse, Pain Spike, Concussion Blow, Crushing Blow |

The dokyuu ashigaru can fire bolts, pierce armour and dismount a target from up to ten tiles away. The Oni uses two melee attack rolls and a custom body that shows its Tetsubo in each pose. The matching ClassicUO build supplies the animation. [RoninHigh spawn sheet](../RoninHigh.md) · [Encounter code](../src/Sanctuary.Content/RoninHigh.cs) · [Oni art](../art/monster-roles/oni-tetsubo.png)

#### Tsuki pool

| Creature | Chance | Level | Appearance and abilities |
| --- | ---: | ---: | --- |
| Okami Otoko | 80% | 70–72 | Tsuki Wolf body. Momentum Strike, Blood Oath, Whirlwind Attack. |
| Kappa | 20% | 70–72 | Kappa body. Poison, Poison Strike, Infectious Strike. Its melee strike delivers innate venom. |

[Tsuki spawn sheet](../tsuki.md) · [Encounter code](../src/Sanctuary.Content/Tsuki.cs)

#### Hiryu pool

| Creature | Chance | Level | Appearance and abilities |
| --- | ---: | ---: | --- |
| Hiryu | 45% | 80–82 | Momentum Strike, Bleed Attack and Crushing Blow. |
| Lesser Hiryu | 35% | 75–77 | Evasion and Bleed Attack. |
| Hiryu Fledgeling | 10% | 70–72 | A neutral mount that requires 110 Animal Taming. |
| Bake Kitsune | 10% | 75–77 | Appears as “an unassuming traveler,” a friendly woman with a fox mask. In fox form she uses Curse, Flamestrike, Lightning and Nerve Strike. |

The traveler draws a name from a pool each time dialogue opens and uses it throughout that conversation. She answers questions about Homare-Jima’s werewolves, ronin, undead and Yomotsu. Each question has a 50% chance to make her warn the player to back off. Ending the conversation clears the warning. Asking another question after the warning makes her turn into a fox and attack.

If Red Moon is accompanying the player, she and the traveler exchange a brief glance without addressing each other. The traveler answers the player’s questions without warning or attacking them. [Hiryu spawn sheet](../Hiryu.md) · [Spawner code](../src/Sanctuary.Content/HiryuSpawner.cs) · [Traveler dialogue](../src/Sanctuary.Content/HiryuKitsune.cs) · [Dialogue portrait](../art/player-ui/portrait-npc-bakekitsune.png)

#### Tokuno spider pool

| Creature | Chance | Level | Abilities |
| --- | ---: | ---: | --- |
| Dread Spider | 50% | 72–74 | Poison, Poison Strike and Infectious Strike. |
| Giant Black Widow | 30% | 74–76 | Mana Vampire, Mass Curse, Poison and Mind Rot. |
| Rune Beetle | 20% | 76–78 | Flamestrike, Lightning, Death Strike and Bleed Attack. |

[Spider spawn sheet](../tokunospider.md) · [Spawner code](../src/Sanctuary.Content/TokunoOutdoorSpawners.cs)

#### Tokuno undead pool

| Creature | Chance | Level | Abilities |
| --- | ---: | ---: | --- |
| Flesh Beast | 20% | 60–62 | Corpse Skin and Crushing Blow. |
| Bone Knight | 20% | 62–64 | Block, Defense Mastery and Paralyzing Blow. |
| Bone Magi | 20% | 64–66 | Energy Bolt, Explosion, Mana Drain and Paralyze. |
| Risen Victim | 20% | 63–65 | Double Strike. |
| Poisonous Corpse | 20% | 66–68 | Evasion, Block and Defense Mastery. Every landed melee hit applies Greater Poison to the attacker, subject to the usual poison defenses. |

[Undead spawn sheet](../TokunoUndead.md) · [Spawner code](../src/Sanctuary.Content/TokunoOutdoorSpawners.cs)

#### Tokuno swamp pool

| Creature | Chance | Level | Abilities |
| --- | ---: | ---: | --- |
| Swamp Tentacle | 20% | 65–67 | Concussion Blow and Crushing Blow. |
| Venomous Frog | 20% | 67–69 | Poison Strike and Double Strike. |
| Slime | 20% | 71–73 | Bleed Attack, Infectious Strike and Paralyzing Blow. |
| Blighted Slime | 20% | 71–73 | Curse, Harm, Pain Spike and Feint. |
| Bog Thing | 20% | 73–75 | Confidence. A hit it survives has a 10% chance to spawn a Bogling nearby. |

Each Bog Thing can spawn up to 10 Boglings in its lifetime and keep up to five alive at once. Boglings are level 60, use Nightmare Players 3 scaling and have only normal attacks. [Swamp spawn sheet](../TokunoSwamp.md) · [Spawner code](../src/Sanctuary.Content/TokunoOutdoorSpawners.cs)

### Hythloth spawners

Target the center of a clear area. Each ordinary Hythloth spawner maintains one creature at a time. Each respawn draws a role using the listed odds and rolls that creature’s level. Ordinary respawn checks run every 75–120 seconds. The named court bosses use individual spawners with 5–7 minute respawn checks.

| Placement | Creature | Level | Chance | Appearance and abilities |
| --- | --- | ---: | ---: | --- |
| `[Add HythLow` | Acolyte | 30–32 | 34% | Bald human in a black robe. Dagger melee. |
| | Royal Soldier | 31–33 | 33% | Skeletal knight model. Melee. |
| | Undead Servant | 32–34 | 33% | Skeleton. Ice Blast and single-target healing for other undead. |
| `[Add HythMed` | Temple Guard | 33–35 | 25% | Human in Shadow Iron chain and ringmail with a chaos shield. Melee and one Paladin aura rolled at spawn. |
| | Royal Arbalest | 33–35 | 25% | Skeletal crossbowman. Fires bolts. |
| | Apprentice | 34–36 | 25% | Robed human. Lightning and staff melee. |
| | Undead Cleric | 35–37 | 25% | Skeleton in a black robe. Fireball, nearby undead healing, and raises fallen human Hythloth allies as skeletal knights. |
| `[Add HythHigh` | Royal Knight | 36–38 | 50% | Human in Shadow Iron plate with a halberd. Whirlwind and Battle Orders for the nearby court. |
| | Skeletal Mage | 37–39 | 50% | Skeleton in a black robe. Fire Bolt. |
| `[Add HythBoss Herald` | The Herald | 32 | — | Skeletal bowman with 9,504–9,900 HP and 144–145 defense in Hythloth. Announces the Avatar as an unwelcome guest and calls four Royal Soldiers once per life. |
| `[Add HythBoss Jester` | The Jester | 35 | — | Skeleton with a jester’s hat. Teleport and Frozen Orb. One combat bark at most every 30 seconds. |
| `[Add HythBoss Chamberlain` | The Chamberlain | 36 | — | Skeleton with a mace. Landed hits have a 25% chance to stun for three seconds, followed by five seconds of immunity to that stun. Scolds servants at most every 30 seconds. |
| `[Add HythBoss Executioner` | The Executioner | 38 | — | Oversized skeleton with an executioner’s axe. Landed hits have 10% Crushing Blow and apply Open Wounds. |
| `[Go Leoric` | King Leoric | 40 | — | The existing arena manages his spawn and awards campaign victory. |

The Undead Servant and Cleric heal 25% of maximum life within eight tiles on an eight-second cooldown. The Cleric’s raised knights give no kill rewards. Individual roles can also be placed with `[Add HythlothEncounter <Role>` using the role name without spaces. The custom skeleton outfits and Executioner scale use the matching ClassicUO build. [Spawner definitions](../src/Sanctuary.Content/HythlothSpawners.cs) · [Role behavior and bark text](../src/Sanctuary.Content/HythlothEncounter.cs) · [Leoric arena](campaign.md#progression-and-arena-access)

Each miniboss drops two pieces of equipment from its own pool and four healing or mana potions. The Herald rolls bows, crossbows, chain armour, and amulets. The Jester rolls staffs, wands, and jewellery. The Chamberlain rolls maces, mauls, and shields. The Executioner rolls axes and plate. Gear rolls use the miniboss’s level and the credited player’s Magic Find.

### Deceit spawners

Each Nightmare spawner draws **one creature**, with a 25% chance per row in its pool and a 75–120 second respawn interval. Slave and follower ancestry is rolled separately, with equal chances for human, elf, and gargoyle. Use `[Add DeceitEncounter <Role>` to place a specific role, using its name without spaces.

| Placement | Creature | Level | Appearance and combat |
| --- | --- | ---: | --- |
| `[Add DecLow` | Slave | 35–37 | Human, elf, or gargoyle in worn cloth. Melee. At quarter health, becomes neutral, calls out in confusion, and flees before despawning. |
| | Demonic Taskmaster | 37–39 | Monster gargoyle. Melee and Might. |
| | Watchful Overseer | 39–41 | Gazer. Decrepify and Bone Spear. |
| | Devout Follower | 39–41 | Human, elf, or gargoyle in black. Resurrects a fallen Deceit ally within eight tiles. Nearby followers share one resurrection per fight, even if the revived ally dies. A living revived ally also blocks new resurrections nearby. Revived followers cannot resurrect allies. Resurrected allies yield no kill rewards and their corpses cannot be raised again. |
| `[Add DecMed` | Familiar | 41 | Horde Minion with half normal life. Landed melee hits have a 25% chance to stun for three seconds, with no immunity or diminishing returns. |
| | Necromancer Apprentice | 41–43 | Bald human in a black robe. Bone Spear. |
| | Cultist Enslaver | 43–45 | Human in medium armour. Melee and Vigor. |
| | Demonic Torturer | 45–47 | Horrific Beast. Melee and Sigil: Lethargy. |
| `[Add DecHigh` | Necromancer | 47–49 | Lich. Weaken, Life Tap, and Bone Armor. Summons a level-25 skeleton every 30 seconds in combat, up to five living skeletons. |
| | Seductress | 49–51 | Custom succubus. Lower Resist and blue cold bolts. |
| | Infernal Mistress | 51–53 | Custom succubus. Amplify Damage and red fire bolts. |
| | Bishop | 53–54 | Bald human in a black robe with a black staff. Heals nearby wounded Deceit allies and casts Lightning and Miasma Bolt. |

### Destard spawners

The bottom red moongate leads to the [Diablo cave and boss arena](campaign.md#destard-and-the-dragons). GMs can enter directly with `[go Diablo`.

Each spawner draws one creature and checks for a respawn after 75–120 seconds. Destard uses the campaign’s Hell resistance rules, with an 85% ceiling and no dual immunities.

| Placement | Creature | Level | Chance | Combat |
| --- | --- | ---: | ---: | --- |
| `[Add DestLow` | Wyvern | 55–57 | 34% | Poison melee and poison bolt. 75% poison resistance. |
| | Enslaved Drake | 56–58 | 33% | Melee and Inferno. 75% fire resistance. |
| | Lesser Daemon | 57–59 | 33% | Imp model. Lightning and Fireball. |
| `[Add DestMed` | Daemon | 59–60 | 50% | Melee and Fire Wall. |
| | Enslaved Dragon | 60–62 | 50% | Melee, Fireball, and Meteor. 75% fire resistance. |
| `[Add DestHigh` | Wyrm | 61–63 | 50% | Black wyrm. Melee, Blizzard, and Frozen Orb. 75% cold resistance. |
| | Archdaemon | 62–64 | 50% | Black daemon with Conviction. Casts Hydra on a 6.5-second cooldown. The three heads share four shots, 0.9 seconds apart. Each bolt rolls one third of ordinary caster damage at the daemon’s level, including on paragons. |
| `[Add DestSpawn` | Corrupted Hatchling | 20 | 50% | Miniature dragon. Melee and Conviction. |
| | Daemon Spawn | 20 | 50% | Horde Minion model. Melee and Lower Resist. |

Use `[Add DestardEncounter <Role>` to place an individual creature. Write the role without spaces. Enslaved drakes and dragons speak their last words on death. Identical Conviction auras and repeated curses use the shared strongest aura and curse rules. For Destard’s Lower Resist and Conviction, the stronger overlapping resistance penalty applies. [Spawn pools](../src/Sanctuary.Content/DestardSpawners.cs) · [Creature behaviors](../src/Sanctuary.Content/DestardEncounter.cs)

Place **Vaelith, the dragon queen** with `[Add DestardQueen` and **Rhazek, the queen’s consort** with `[Add DestardConsort`. Put them within talking range of a shared spot near the entrance so both appear in the queen’s dialogue. Vaelith pays for daemon horns. Rhazek explains who betrayed them and who was enslaved. The hatchling scale and both portraits use the matching ClassicUO build. [Destard court](../src/Sanctuary.Content/DestardCourt.cs) · [Bounty and campaign aid](campaign.md#destard-and-the-dragons)

### Shame

Shame is an optional level 20–40 dungeon on Trammel. Players 5 scaling applies throughout, including the pirate expedition. The first level has the excavations and the dead miner’s note. The second has pirates and the shipboy’s cargo manifest. Both mage houses on the third level have clues, and the western house has the unstable mineral. On the fourth level, the main pirate ship lies at **5749, 57 (-5)**. The shore elemental guards the boarding point at **5752, 57 (0)**. When the elemental dies, the crew rushes ashore. Defeat the crew, then step onto the sparkles by the gangplank or double-click them within two tiles.

Double-click the entrance or exit sparkles within two tiles. Step into the black moongates between levels or double-click them within two tiles. On the second level, the pirate ships connect the eastern shore at **5596, 87 (0)** with the isolated western bank at **5553, 80 (0)**. Step onto either ship’s shore-side gangplank or double-click it from up to two tiles away. You arrive on land beside the other ship.

Place Shame’s ordinary enemies manually with the following GM spawners. Each spawner keeps one creature active and rolls uniformly among its roles. Every spawn has an independent 5% chance to be a Paragon within the same level band. Respawn checks run every 75–120 seconds.

| Placement | Level | Roster |
| --- | ---: | --- |
| `[Add ShameOne` | 20–25 | Silicon, chrysoberyl, corundum, and tungsten elementals |
| `[Add ShameTwo` | 24–29 | Titanium and moissanite elementals, pirate, and tidesinger |
| `[Add ShameThree` | 28–33 | Stishovite and diamond elementals, stormcaller, and corsair |
| `[Add ShameFour` | 38–40 | Wind, fire, water, and earth elementals |
| `[Add ShameMage` | 33, 35 | Crazed researcher (Twister, Tornado) or fanatic experimenter (Hurricane, Firestorm) |

Double-click the ship’s wheel at **5749, 60 (-2)** to sail to the first pirate islet. It admits the first Avatar and then their original party members for five minutes. The ship has one shared expedition at a time. The route begins with Keelbone, then Brine and his daemon, then Cutwater and Cinders. The castaway captain points out two shields. Order leads to shore. Chaos leads to the level-38 fleet captain and the plunder chest. The normal run lasts 30 minutes from the first crossing. A final victory sets the end ten minutes from the kill. Taking Order sets it to ten minutes once the last admitted player leaves. Death sends the player’s ghost to the Shame entrance and their corpse to the fourth-level shore at **5748, 89 (0)**.

### Wrong

Wrong is a former prison taken over by ogres who raise drakes and hire human manhunters to bring them captives. On Trammel, open the entrance doors and follow the hall to the sparkles. Double-click the sparkles within two tiles to use the entrance, exit, and stair passages.

GM placement supplies the ordinary encounters. The current saved world has 41 running Wrong posts. Each spawner maintains one creature, draws each role with equal probability, and has an independent 5% chance to spawn it as a Paragon at the same level. The respawn interval is 75–120 seconds. [Placed spots](spawn-coverage.md#britannia-spots)

| Placement | Level | Roster |
| --- | ---: | --- |
| `[Add WrongOne` | 50–56 | Ogre thug (50–52), ogre ruffian (51–53), manhunter (53–54), and slave merchant (54–56) |
| `[Add WrongDrake1` | 52–56 | Drake hatchling (52–54), drake juvenile (53–55), and adult drake (54–56) |
| `[Add WrongTwo` | 55–58 | Ogre rowdy (55–57) and ogre brute (56–58) |
| `[Add WrongDrake2` | 56–59 | Battle drake (56–58) and assault drake (57–59) |

Two named encounters install automatically on Trammel and respawn together 5–7 minutes after a group is defeated.

- **Kitchen.** Wonk **5675, 529 (0)**, Uruk **5691, 528 (0)**, and Glokurg **5707, 524 (0)** are level 58 and join the same fight.
- **Drake court.** Goegork **5703, 639 (0)** is level 60. Xoldred **5700, 639 (0)** and Suldri **5706, 639 (0)** are level 59, with Stone Skin, 75% resistance in every damage channel, and twice their normal life. Goegork watches until both drakes are slain. His dialogue uses the visitor’s race and level. He identifies their class after seeing two distinct learned skills from it.

[Wrong spawners](../src/Sanctuary.Content/WrongSpawners.cs) · [Combat and rosters](../src/Sanctuary.Content/WrongEncounter.cs) · [Boss encounters](../src/Sanctuary.Content/WrongBossSite.cs)

### Single creatures and encounter packs

Ordinary wild monster spawns across the facets have a 5% chance to be Paragon. Paragons award triple base XP before the usual level and equipment adjustments.

Unique and SuperUnique creatures use the model’s own palette or natural skin hues. Use equipment, body models, and animations to distinguish them. The full-body grade tint is reserved for Paragons.

| GM command or spawn entry | Use |
| --- | --- |
| `[SpawnEncounter <profile-or-name> <difficulty> <grade>` | Target clear ground within 12 tiles. Difficulty is Normal, Nightmare, or Hell. Grades include Ordinary, Paragon, Unique, and SuperUnique. Profiles and named encounters are data-driven. [Encounter profiles](../data/Sanctuary/Balance/encounters.json) |
| `[SpawnVariant <difficulty> <CreatureType>` | Target a position for a supported ordinary creature with the chosen difficulty. [Variant code](../src/Sanctuary.Content/MonsterVariants.cs) |
| `HavenEncounter <id> <level>` or `<id> <minimum> <maximum>` | Specific New Haven species. [Species IDs](../src/Sanctuary.Content/HavenEncounter.cs) |
| `FrontierEncounter <id> <level> [modifierCount]` | Frontier and Despise species. [Species IDs](../src/Sanctuary.Content/FrontierEncounter.cs) |
| `CoveEncounter <id> <level>` · `CovetousEncounter <species> <level>` | Cove and Covetous species. [Cove](../src/Sanctuary.Content/CoveEncounter.cs) · [Covetous](../src/Sanctuary.Content/CovetousEncounter.cs) |
| `OrcFortEncounter <role>` · `BrigandEncounter` | Orc fort roles and randomized brigands. [Fort](../src/Sanctuary.Content/OrcFortEncounter.cs) · [Brigands](../src/Sanctuary.Content/BrigandEncounter.cs) |
| `YewEncounter [id]` · `HedgeEncounter [id]` | A rolled cultist or maze monster, or a supported named entry. Consult the constructors for valid IDs. [Yew](../src/Sanctuary.Content/YewEncounter.cs) · [Hedge](../src/Sanctuary.Content/HedgeEncounter.cs) |
| `GraveyardSkeleton` · `GraveyardZombie` · `GraveyardLich` | Custom cemetery creature types. `[Graveyard` takes a GM to the Britain cemetery test site in Felucca. [Creature types](../src/Sanctuary.Content/GraveyardUndead.cs) · [Command](../src/Sanctuary.Content/GraveyardPopulation.cs) |

## Placeable templates

For camps and the hoard, target the center after entering the command, or pass `x y [z]` on the current facet. Omitting Z uses the surface height. Check the footprint before placing against walls, roads, low ceilings, or another encounter.

| Command or fixture | Places |
| --- | --- |
| `[OrcCamp` | Scenery with six Cove orc spawners (four warriors, a scout, a shaman, all level 18–20). The template clearing is outside Cove at `(2337, 1222, 0)`. Each ordinary orc has a 50% chance to drop one bounty ear. Ghurk the Siege-Chief guarantees one ear on an eligible kill. [Implementation](../src/Sanctuary.Content/OrcCamp.cs) |
| `[OrcCampDeco` | The same grouped scenery without spawners. [Implementation](../src/Sanctuary.Content/OrcCamp.cs) |
| `[EttinCamp` | Animated bonfire, skinned deer, hides, four level 15–20 ettins, and one level 18 boulder thrower. [Implementation](../src/Sanctuary.Content/EttinCamp.cs) · [Bonfire art](../art/world/ettin-camp/README.md) |
| `[OgreCamp` | The hunting-camp scenery with four to six level 24–28 ogres. [Implementation](../src/Sanctuary.Content/EttinCamp.cs) |
| `[DragonHoard` | Grouped nest and ground scatter. [Placement](../src/Sanctuary.Content/DragonHoard.cs) · [Template](../data/Sanctuary/dragon-hoard-template.json) |
| `[Add DragonHoardChest` | Standalone hoard reward chest. Stocks immediately and refills 10–30 minutes after emptying. One roll of gold, a potion, or equipment. [Chest](../src/Sanctuary.Content/DragonHoardChest.cs) |
| `[MarkHouse` | GM survey gump for authoring a town housing footprint and its placement data. [Housing](../src/Sanctuary.Content/Housing.cs) |
| Sanctuary travel fixtures | Double-click stairs, route sparkles, ferry points, and story gates. Use the relevant installer for quest access and arrival Z. See the campaign routes, Covetous stairs, and Britain sewer ladder. [Campaign stairs](../src/Sanctuary.Content/CampaignDungeonRoutes.cs) · [Covetous](../src/Sanctuary.Content/CovetousPassages.cs) · [Sewers](../src/Sanctuary.Content/BritainSewerLadder.cs) |
| Public facilities and resurrection refuges | Authored civic/vendor placements and public workshop or shrine locations. [Town authoring data](../data/Sanctuary/Balance/town-markets.json) · [Ankh refuges](../src/Sanctuary.Content/AnkhRefuges.cs) |

Deleting a grouped camp removes its props, owned spawners, and their creatures. Treat associated standalone loot and unguided GM spawners as separate placements.

## Bundled populations and scenery

| Area | Placement files |
| --- | --- |
| New Haven | [Encounters](../data/Sanctuary/new-haven-encounters.json) · [Decor](../data/Sanctuary/haven-decor.cfg) · [Doors](../data/Sanctuary/haven-doors.cfg) |
| Britain | [Cemetery](../data/Sanctuary/graveyard.json) · [Britain decor](../data/Sanctuary/britain.cfg) · [Vendors](../data/Sanctuary/vendors.json) |
| Frontiers and southern Britannia | [Frontier spawns](../data/Sanctuary/britannia-frontier-spawns.json) · [Frontier decor](../data/Sanctuary/britannia-frontier-decor.cfg) · [Compassion frontier](../data/Sanctuary/compassion-frontier-spawns.json) · [Southern Britannia](../data/Sanctuary/southern-britannia-spawns.json) |
| Cove and the orc forts | [Cove](../data/Sanctuary/cove-spawns.json) · [Cove fort](../data/Sanctuary/cove-fort-spawns.json) · [West orc fort](../data/Sanctuary/west-orc-fort-spawns.json) |
| Vesper | [Coast](../data/Sanctuary/vesper-coast-spawns.json) · [Graveyard](../data/Sanctuary/vesper-graveyard-spawns.json) |
| Dungeons and maze | [Despise](../data/Sanctuary/despise-spawns.json) · [Covetous](../data/Sanctuary/covetous-spawns.json) · [Hedge Maze](../data/Sanctuary/hedge-maze-spawns.json) |

Use stable GUIDs for bundled spawners. For existing saves, check whether the installer updates an existing GUID’s position or counts and handles removed GUIDs. Test both initial installation and reload when changing a population. [Spawner installer](../src/Sanctuary.Content/GraveyardPopulation.cs) · [Data layout](../data/Sanctuary/README.md)

### Heartwood

The Yew passage opens directly for elves and via the mayor’s permission for others. Heartwood has shopkeepers, a banker, a healer, named residents, and Nightwind’s authored role. Its services and characters have separate placements. [Residents](../src/Sanctuary.Content/HeartwoodTown.cs) · [Passage](../src/Sanctuary.Content/YewStory.cs) · [Nightwind](../src/Sanctuary.Content/Nightwind.cs)

## Tokuno endgame

| Area | Difficulty | Encounter scaling |
| --- | --- | --- |
| Tokuno outdoors | Nightmare | Players 3 |
| Yomotsu Mines | Hell | Players 5 |
| Fan Dancer’s Dojo | Hell | Players 5 |
| The Citadel | Hell | Players 5 |

Each credited wild ninja or ronin kill drops one stackable `TokunoFinger`, outdoors and in dungeons. Fan dancers have a 50% chance to drop one on the Tokuno surface, in Yomotsu Mines, and in Fan Dancer’s Dojo. Town trainers and the scripted young ronin and ninja from Haochi’s Trials are outside the bounty.

Shigemori works at (688, 1226, 25) in Zento. At 100 lifetime fingers he offers a letter introducing Fujimoto on Isamu-Jima. His exchange gambles level 60–99 gear for fingers or gold after 50 lifetime finger turn-ins. He pays 200 gold per finger, and each offer converts its Diablo II gold gamble price at that same 200-gold-per-finger rate, rounding up to a whole finger; the gold option costs the equivalent. Playtesting can inform separate adjustments to the drop rate, finger prices, and gold prices. [Shigemori](../src/Sanctuary.Content/Shigemori.cs) · [Exchange rules](../src/Sanctuary.Content/RegionalGambling.cs)

## Malas

Malas stays at twilight throughout the day. Luna is an unguarded ruin with a deeper darkness that reaches the outer walls, including the gatehouses and corner towers. Inside that boundary, darkness overrides Night Sight and deals 1–3 damage at random intervals of 1–2 seconds to living players. The client draws a single vignette over the world view. Leaving Luna restores Malas twilight. The stock vendor posts are retired, and Luna’s silent ghosts are hand-placed. [Luna region effect](../src/Sanctuary.Content/LunaDarkness.cs)

For the outdoor spawn pass, use Players 1 and place large packs of individually weaker undead, such as skeletons and zombies. Mark their camps with glowing mushroom rings that travelers can spot in the twilight, and leave gaps for players to slip between packs. The packs give players, especially those with strong area damage or modest gear, a place to level and farm upgrades before taking on tougher monsters.

## Dungeons

Dungeon encounters use players 5 for life, experience, and treasure-table NoDrop odds. Sanctuary applies the same scaling to native dungeon creatures through their existing stat and reward profiles.

Give monsters their spells by name. Spell damage comes from the encounter’s level-based damage roll, with per-hit tuning for attacks such as Hydra bolts and Firestorm patches. Monster spell damage has no skill-tree synergy requirements. The monster’s level also supplies effect formulas for properties such as curse radius and duration. Auras use their own level curves. Specify an individual effect only when the encounter calls for an exception.

- **New Haven crypts.** Four saved Hythloth-art layouts, drawn randomly by Jens Won’s shovels. Each has a small empty arrival room and return rope, three differently themed combat rooms, and four-wide corridors. Each combat room draws two Haven ghost encounters, each corridor one. Eligible rooms roll a 50% chest chance, with 50–100 gold. Visits remain cleared until a fresh visit refills a vacant crypt. [Layouts](../data/Sanctuary/HavenCrypts) · [Layout builder](../tools/build_haven_crypts.py)
- **Static layout trials.** Use the seedable Hythloth layout tool to draft standalone treasure or utility maps. Review the floor plan and the complete props in game before installing the fixed decoration file. [Local workflow](local-development.md#dungeon-layout-trials)
- **Treasure expeditions.** Deciphered maps open owner-specific timed expeditions from authored room masks with randomized connections. Their monsters, layout and treasure persist through leaving and reloading. [Treasure rules](items-and-crafting.md#treasure-expeditions)
- **Campaign arenas.** Use the named GM destinations to inspect the three arenas. Author access from the last floor, verify red gate eligibility and return routes, and keep ordinary populations separate from campaign boss state. [Campaign](campaign.md#progression-and-arena-access)

## Dialogue and journal

Give a speaking NPC their own portrait with eyes meeting the player’s gaze. Reuse the art when they return unless an authored change of age or mood calls for a variant. Trainers also get their own artwork. Chain different speakers into separate dialogue pages with each speaker’s portrait. Write durable discoveries and permissions to the character’s journal when the interaction grants them. Keep shared world facts distinct from personal story and companion state. [Portrait asset guide](../art/player-ui/npc-portrait-prompts.md) · [Dialogue and journal protocol](../shared/PortraitProtocol.cs)

Use first-person journal entries that reflect what this particular Avatar learned. Let books, people, places, and choices unlock lore in any order. Reveal a connection when the player has found both sides. An NPC can refer to what they saw, what the Avatar told them, or what they heard as rumour. Preserve those sources when branching dialogue.

Scripted dialogue is the established path. Optional model-assisted conversations, personal NPC variants, and voiced localization are planned work. Keep authored discoveries and transactions server-controlled so both conversation paths can use the same state. [Roadmap](roadmap.md#local-play)
