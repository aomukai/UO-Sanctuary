# Spawn coverage by level

Snapshot of the local world saved on **December 4, 2026 at 23:45 JST**, loaded on a disposable copy with the installed server. The [spot list CSV](spawn-spots.csv) gives map and XYZ coordinates for **2,054 entries**, including running combat posts, named encounters, and the staged New Haven crypt posts. Each spawner row includes its pool, capacity, respawn interval, and the levels seen on that copy of the world. The observed levels are one roll of each pool. The roster ranges below also use the configured encounter bands.

## Coverage by level

The count is the number of running **Trammel** posts that held a reward-eligible hostile in that monster-level band, after excluding mobs flagged as bosses. A mixed post can appear in more than one band. Coverage ratings reflect available routes and alternatives. Sustained XP per hour still needs a play pass. Enemies six or more levels below the character give reduced XP, and the global level penalty begins at 70. [XP rules](../src/Sanctuary.Content/MonsterExperience.cs)

| Monster levels | Posts observed | Coverage | Where to go and what needs work |
| --- | ---: | --- | --- |
| 1–5 | 74 | Good | Haven boglings, farm bandits, and the surface undead. |
| 6–10 | 70 | Good | Haven mines and the instanced crypts, with Krulg at level 10. |
| 11–14 | 32 | Thin handoff | Britain and Vesper graveyards, early Despise, and the low end of Covetous. A second short route near the Haven-to-Britain handoff would give more room here. |
| 15–24 | 845 | Strong | Ettin camps, Britain and North Territory mines, Fens, Compassion, Cove, the Wind approach, plus the lower levels of Despise, Covetous, and Shame. |
| 25–34 | 433 | Strong | Deep Despise, Covetous and Shame, the western ogre and brigand camps, Yew ruins, Hedge Maze, and early Hythloth. |
| 35–44 | 292 | Strong | Hythloth, upper Shame, Hedge Maze, early Deceit, and the Solen Hive. Leoric is the level-40 campaign milestone. |
| 45–54 | 120 | Concentrated | Solen Hive and Deceit cover the late 40s, then Wrong joins at 50. An outdoor or shorter repeatable route would add an alternative here. |
| 55–59 | 91 | Good | Wrong’s later pools, the Destard surface swamp, and lower Destard. Lazarus is the level-55 campaign milestone. |
| 60–64 | 14 | Thin | The recurring on-level posts are all in Destard’s middle and high pools. Nearby 55–59 monsters help bridge into this band. |
| 65–74 | 0 | Gap | Diablo is a level-65 campaign encounter. Add a repeatable post-Diablo route that starts near 65. |
| 75–89 | 0 | Gap | The saved world needs ordinary encounters across this band. |
| 90–98 | 0 | Bosses only | The Citadel, the Fan Dancer’s Dojo, and Blood have story bosses, with a large gap in repeatable fights between them. Level 99 is the cap. |

## Britannia spots

All coordinates in this table are on Trammel. Coordinates point to a surface entrance or an example post for the area. The running post counts include named spawner posts where present.

| Spot | Levels | Running posts | Where to look |
| --- | --- | ---: | --- |
| New Haven surface | 1–6 | 100 | Boglings near `(3370, 2668, 23)`, undead near `(3660, 2531, 0)`, bandits near `(3707, 2587, 20)`. |
| Old Haven ruins and Haven crypts | 6–11 | 1 surface | Ghost post at `(3692, 2475, 2)`. The 36 crypt posts use visit-based spawning. |
| New Haven mines | 6–9, Krulg 10 | 44 | Mine floor near `(5997, 321, 0)` and Krulg at `(5954, 307, 0)`. |
| Britain and Vesper graveyards | 12–16, Vesper special posts 18 | 31 | Britain mausoleum `(1388, 1480, 10)` and Vesper west wall `(2744, 875, 0)`. |
| Despise | 12–30 | 144 | Entrance `(1298, 1080, 0)`. Early ratmen and ettins, then trolls, harpies, and ogres. The ettin warlord is level 22. |
| Covetous | 14–30 | 90 | Entrance `(2499, 919, 0)`. |
| Ettin camps and road posts | 14–20 | 184 | Camp near `(1629, 1057, 0)` and eastern road near `(2640, 969, 0)`. |
| Britain and North Territory mines | 15–20 | 50 | Four separate mine floors. Filter the CSV by the mine names for exact coordinates. |
| Fens of the Dead and Compassion swamp | 14–25 | 93 | Fens west pools near `(1809, 2308, 0)` and the Compassion swamp near `(1977, 1055, 0)`. |
| Wind approach and cavern drakes | 16–20 approach, 22–28 cavern | 47 | Approach near `(1350, 947, 0)` and cavern near `(5176, 184, 25)`. |
| Cove orc camps, roads and fort | 18–25 | 176 | Camp near `(2503, 1119, 0)` and fort chief at `(2203, 1362, 0)`. |
| Cove graveyard and pentagram | 20–25 | 15 | Graveyard lich lord at `(2443, 1090, 28)` and pentagram imp at `(2582, 1119, 0)`. |
| Compassion desert | 20–25 | 68 | Harpies, elementals, scorpions, and snakes around `(1912, 921, -1)`. |
| Western orc fort | 23–25 | 33 | Scouts and fort posts near the entrance trapper at `(633, 1502, 0)`. |
| Western ogre camps | 24–28 | 40 | Camps around `(371, 1463, 2)` west of Shame. |
| Vesper coast | 15–30 | 11 | Sea serpents and krakens near the Vesper channels, including `(3067, 779, -5)`. |
| Shame | 20–40 | 162 | Surface landing `(512, 1564, 0)`. The level-38 pirate expedition is a separate visit. |
| Yew ruins | 25–34, Marbas 36 | 28 | Cultist posts below the ruins, with Marbas at `(957, 701, 0)`. |
| Brigand camp | 28–32 | 12 | Fire pit at `(854, 1690, 0)` and eastern gate road. |
| Hedge Maze | 30–42 ordinary | 165 | Larvae, imps, gazers and gargoyles around `(1149, 2285, 0)`. Named posts are included in the CSV. |
| Hythloth | 30–39, Leoric 40 | 89 | Entrance `(4721, 3822, 0)`. Includes four court miniboss posts. |
| Deceit | 35–54, Lazarus 55 | 103 | Entrance `(4111, 432, 5)`, with Low, Medium and High pools. |
| Solen Hive | 40–49 ordinary, queens or widow 50 | 140 | Hole entrances near Minoc `(2608, 763)`, Yew `(730, 1451)`, Trinsic `(1690, 2789)` and north of Britain `(1724, 814)`. |
| Solen spiderlings and Destard nursery | 20 | 34 | Two lower-level pockets inside higher-level dungeons. The CSV marks each separately. |
| Wrong | 50–59 ordinary, Goegork 60 | 41 | Entrance `(2043, 238, 10)`. Eighteen `WrongOne`, twelve `WrongDrake1`, eight `WrongTwo`, and three `WrongDrake2` posts. The separate kitchen trio and drake court had six named actors. |
| Swamp south of Destard | 55–57 | 47 | Lizardmen around `(1157, 2781, 0)`. These use Players 1 and offer a lighter route at those levels. |
| Destard | 55–64, Diablo 65 | 42 | Entrance `(1176, 2637, 0)`. Twenty-eight low, seven medium, and seven high posts, with the nursery counted above. |

The CSV also includes individual road encounters. The [GM catalog](worldbuilding.md#spawners) lists the configurable pools and scaling, and the [campaign guide](campaign.md#progression-and-arena-access) covers the boss gates. [Dungeon entrances](../src/Sanctuary.Content/DungeonEntranceRunes.cs) · [Solen passages](../src/Sanctuary.Content/SolenHivePassages.cs)

## Beyond Britannia

| Spot | Map | Level | Coordinates |
| --- | --- | ---: | --- |
| Citadel, Iron Reed daimyo | Malas, Tokuno interior | 90 | `(86, 1955, 0)` |
| Fan Dancer’s Dojo, Last Lantern | Malas, Tokuno interior | 90 | `(110, 649, -1)` |
| Fan Dancer’s Dojo, Folded Fan lookout | Malas, Tokuno interior | 28 | `(110, 540, -1)` |
| Blood Dungeon, Vareth | Ilshenar | 95 | `(2113, 1017, -30)` |
| Britain graveyard GM test site | Felucca | 1–2 | `(1386, 1494, 10)` and `(1386, 1488, 10)` |

The active Tokuno surface posts in this save are town services. A repeatable ronin, ninja, or fan dancer route would serve both early post-Diablo leveling and Shigemori’s finger exchange. The level-90 and level-95 story fights can serve as endpoints for two longer routes. The existing placement proposals give candidate spots for those routes. [Post-Diablo placement proposals](post-diablo-dungeon-spawners.md) · [Tokuno and Blood story spawns](../src/Sanctuary.Content/FoxPactEncounter.cs)
