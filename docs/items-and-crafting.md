# Items, crafting, and economy

## Profession progression

Characters choose one active craft and keep Mining, Lumberjacking, and Fishing available in parallel. The first craft is confirmed before committing production or paid training. Trained values, caps, locks, and learned recipes persist when switching at an unlocked wardrobe. Public workshops are free to use. Bring the matching tool and come within two tiles of the needed public facility.

Use a crafting tool or a public station with its matching tool in your backpack to open the recipe list. Choose **Practice** for training or **Workshop actions** for the services that tool supports. Trainers teach through 30.0 at 1 gold per 0.1. Practice consumes ingredients and gives a chance to gain without producing an item, from 0.0 to 70.0 at the matching station. Beginners use the lowest material cost through 39.9. The production and gain paths run through 120. Each profession starts with a cap of 100 and uses tradable, skill-specific boss Power Scrolls to unlock 105, 110, 115, and 120 in order. Scrolls raise the cap. Train the points separately. [Profession practice](../data/Sanctuary/Balance/profession-practice.json) · [Full profession and recipe coverage](../tools/reference/reports/profession-coverage.md)

| Profession | Common work |
| --- | --- |
| Alchemy | Mortar and pestle at the workshop. Restorative and combat potions, chitin processing. |
| Blacksmithing | Smithing hammer at forge and anvil. Metal weapons and armour. |
| Bowcraft / Fletching | Fletching tools at workshop. Bows, crossbows, other wooden weapons and shields. |
| Carpentry | Carpentry tools at workshop. Furniture, storage, station furniture, and manual kegs. |
| Cartography | Mapmaking pen. Surveys and deciphering treasure charts. |
| Cooking | Skillet and hearth or kitchen. Meals and timed food effects. Basic meat and fish can also be cooked at a campfire. |
| Imbuing | Town imbuing workshop. Turn suitable white bases and essence into Magic or Rare equipment. |
| Inscription | Scribe’s pen. Identify/Portal scrolls, charged tomes, and socket runes. |
| Tailoring | Tailoring kit. Cloth, leather, studded, and heavy bone gear. |
| Tinkering | Tinker’s tools. Tools, keys, white jewellery, gem upgrades, and sockets. |

At **100.0 Alchemy**, the mortar and pestle offers **Dye pots** at the public alchemy workshop. Each reusable pot takes one set of dyes, one empty bottle and one matching ingredient (leather, an iron ingot or a board). Use ordinary dyes on the finished pot to choose its colour. Then double-click the pot and target an unequipped item in your backpack. The wood pot also colours leaf armour and furniture, including furniture locked down or secured in a house you own or co-own.

The Carpentry **Household** page offers banner deeds at 40.0, wall banners at 55.0, decorative wall shields at 60.0, braziers at 65.0, hanging skeletons at 70.0, Malas Mountain Pass miniatures at 75.0, and minotaur statues at 90.0. The **Storage** page offers a commodity deed box at 80.0.

At **75.0 Tinkering**, the **Tools** page offers a weapon engraving tool for 4 iron ingots and 1 blue diamond. It starts with 10 charges. Put the tool and weapon in your backpack, double-click the tool, choose the weapon, and enter up to 64 characters. Clearing a previous inscription costs no charge. An empty tool takes one blue diamond to recharge, with a 75% chance at 75 Tinkering and guaranteed success at 100. Blue diamonds can turn up while mining at 100 Mining.

The sewing kit offers leather leggings, skirts and shorts, studded and bone leggings, and racial legwear. Crafted legwear uses the same defence ranges as a corresponding helmet. Under **Containers**, a pouch costs 2 leather at 0 Tailoring, a bag costs 4 at 10, and a backpack costs 6 at 20.

Potion body sashes use cloth and your choice of regular, spined, horned or barbed leather. Equip one in the same slot as a potion tabard. Each starts white, can be imbued, and has no sockets. The strength requirements below follow the matching Diablo II belt bases.

| Body sash | Extra slots | Total slots | Normal STR | Exceptional STR | Elite STR |
| --- | ---: | ---: | ---: | ---: | ---: |
| Light | 4 | 8 | 0 | 20 | 50 |
| Reinforced | 8 | 12 | 25 | 58 | 106 |
| Heavy | 12 | 16 | 60 | 110 | 185 |

The woodland belt is a potion belt too, and its rows scale with tier: Normal holds two rows of four potions, Exceptional three and Elite four — one, two and three rows beyond the single default row every character carries without a potion belt. It shares the tabard slot, starts white, can be imbued, and has no sockets. Body sashes and full aprons are crafted for the same belt slot too, each carrying the single default row. When several belt-type items are worn at once — potion sashes, woodland belts, body sashes or full aprons — the item with the most rows sets the capacity, and a tie keeps the one on the torso.

For a first stack of plain leather, skin a wild cow’s corpse. Open **S**, hover over **Skinning**, and press **F1–F12** to bind it. Press the bound key and select a corpse within two tiles. Skinning checks your hands first, then your backpack and bags for a blade. A cow yields 12 regular hides before harvesting bonuses. Move the hides to your backpack and cut them with scissors. Each hide makes one piece of plain leather.

Basic resource processing can be performed without choosing its associated crafting job. Native equipment requirements still apply, such as a forge for smelting and a loom for cloth. Many gathering yields can be used in crafting or sold. Town vendors supply tools, reagents, bottles and selected consumables. [Stations](../src/Sanctuary.Content/CraftFacilities.cs) · [Town markets](../data/Sanctuary/Balance/town-markets.json)

## Armour and jewellery rolls

Ordinary monster drops and Imbuing use the same slot-specific affix pools. Equipment professions make white bases in three tiers, and tinkers make white earrings in all five jewellery grades. For ordinary glove, helmet and amulet bases with matching new pieces, one in three drops uses a new appearance and its associated stat pool. This selection happens after the named item check.

| Equipment | Ordinary rolls and base defence |
| --- | --- |
| Sleeves | Glove defence for the matching tier and weight. Flat and percentage Attack Rating, Strength, Dexterity, Energy and Magic Find. |
| Legwear | Helmet defence. Life, maximum stamina, Vitality, faster hit recovery, elemental resistances, Magic Find, physical damage returned on a landed hit, or Frost Nova when struck. When several leg garments fit together, only the innermost usable piece contributes. |
| Gorgets and mempos | Three quarters of the matching glove defence, rounded down. Enhanced defence, life regeneration, elemental resistances, Magic Find, returned physical damage or Charged Bolt when struck. A gorget occupies the necklace layer. |
| Earrings | Elemental resistances, Magic Find and bonuses to a class or one skill tree. |
| Amulets and rings | New ordinary rolls omit resistance affixes. Amulets can roll mana regeneration and class or tree bonuses. Previously rolled items and authored Set/Unique properties retain their bonuses. |

For amulets and earrings, one prefix can grant **+1 or +2 to one class** or **+1 or +2 to one tree**. Magic items can reach **+3 to one tree**. All eight classes and all 24 trees participate. A bonus raises skills the character has learned or otherwise gained. On all four new gear types, a single Magic Find affix gives **3–8%, 9–15% or 16–22%**, at affix levels 1, 25 and 55. All four are socketless. [Wearable affixes](../data/Sanctuary/Balance/wearable-affixes.json) · [Base defence references and crafting materials](../data/Sanctuary/Balance/wearable-bases.json)

## Imbuing recipes

At a town Imbuing cauldron, use the cauldron or your ladle, choose a family from **Imbuing recipes**, and target eligible white equipment in your backpack. The confirmation shows the guaranteed rolls, gem, essence, gold, and required skill. A recipe uses one matching graded socket gem as an ingredient. The base needs no socket. Imbue before paying a socket maker or punching a socket yourself.

| Family | Gem | White bases | Guaranteed properties |
| --- | --- | --- | --- |
| Hit Power | Sapphire | Weapons, gloves, sleeves, rings, amulets | Attack Rating and maximum physical damage. The first grade gives +41–60 AR and +1–2 maximum damage. |
| Blood | Ruby | Weapons, gloves, rings, amulets | Life stolen per hit and maximum life. The first grade gives 1–3% life steal and +5–10 life. Standard grade and above also give mana steal. |
| Caster | Amethyst | Staves, wands, orbs, helms, belts, rings, amulets | Maximum mana and mana regeneration. Flawless adds 5% faster casting, Perfect adds 10%. |
| Safety | Emerald | Body armour, helms, shields, belts, legwear, gorgets, rings, amulets | Flat physical and magic damage reduction. The first grade reduces each by 1. |

Shoddy, Plain, Solid, Elegant, and Fancy jewellery take Chipped, Flawed, Standard, Flawless, and Perfect gems respectively. Normal equipment takes Chipped, Exceptional takes Standard, and Elite takes Perfect. On crafted jewellery the existing skill ladder starts at 30 Imbuing, with 5 Magic Essence and 100 gold for a Shoddy base. A recipe uses the ordinary fee and rarity chances. The family properties occupy one prefix, and any remaining affixes roll normally without duplicating the guaranteed property codes. The ordinary **Imbue white base** option still costs only gold and essence. [Recipe ranges](../data/Sanctuary/Balance/imbuing-recipes.json) · [Jewellery progression](../data/Sanctuary/Balance/jewellery-grades.json)

## Equipment lifecycle

- **Base equipment.** Ordinary crafting produces white bases. Normal, Exceptional, and Elite crafted gear use item levels 35, 70, and 99 respectively, with base equip levels 0, 60, and 80. At skill 100 and above, eligible crafted bases receive a durability bonus and maker’s mark. High and Superior quality can add starting sockets. Material stats roll when the item is made and remain with it. [Equipment crafting](../src/Sanctuary.Content/EquipmentCrafting.cs)
- **Identification, Imbuing, and salvage.** Reveal unidentified properties through a scroll, tome, or NPC. Valid Imbuing creates magical gear. Salvage eligible equipment for essence. Town vendors repair damaged equipment for gold: the fee follows the item's value and the share of durability missing, restoring it to its remaining maximum; recharge and refill work costs materials plus a tier service fee on top. Fortification raises maximum durability by 1 through its chitin route. [Imbuing](../src/Sanctuary.Content/TieredImbuing.cs) · [Salvage](../src/Sanctuary.Content/EquipmentSalvage.cs) · [Repair](../src/Sanctuary.Content/RepairGump.cs) · [Fortification](../src/Sanctuary.Content/FortificationCrafting.cs)
- **Sockets.** One-handed weapons and wands support three sockets; two-handed weapons — heavy crossbows, bows, staves and polearms — support six. Shields support two, helmets three, and body armour five. Quivers are socketless, though a quiver that already holds sockets keeps them. Crafted and built-in sockets count toward these totals. Older helmets keep any fourth or fifth socket. Tinkering adds empty sockets, with skill gates and falling success odds for later sockets; the sixth socket needs Tinkering 120. A failure can destroy the equipment. Filled sockets are permanent. Inscription uses moulds that select the rune’s stat plus Runebark for crafting. Mining and expedition rewards supply socket gems. Gems and runes apply their implemented bonuses through equipment stats. [Socket gump](../src/Sanctuary.Content/SocketGump.cs) · [Tinkering](../src/Sanctuary.Content/TinkeringSockets.cs) · [Rune recipes](../src/Sanctuary.Content/RuneCrafting.cs) · [Gem bonuses](../src/Sanctuary.Content/GemSockets.cs)
- **Town socket makers.** The socket maker at a Trammel tinkering workshop charges 2,500 gold for a guaranteed first socket on eligible identified drops or crafted gear of any tier. Bring the item in your backpack. Any existing socket counts, including a built-in socket. Socketing a white base prevents later Imbuing. The shop clerk sells tools, and the trainer teaches Tinkering for players who want to add more sockets. In New Haven, speak to Mina Sen at (3458, 2527, 53). [Town socket service](../src/Sanctuary.Content/SocketArtisan.cs)
- **Named equipment.** Set and Unique definitions are catalogued. Only eligible definitions enter affected acquisition paths, and Set readiness includes its pieces and bonuses. The generated readiness and skill-delivery reports give the exact holds and reasons. Charms and runewords are outside the current design. [Named gear code](../src/Sanctuary.Content/NamedGear.cs) · [Catalog and readiness reports](../tools/reference/README.md#items-and-professions)

## Rewards, insurance, and recovery

Eligible monsters award XP and can drop gold or equipment for one reward life. Gold Find scales eligible gold. Magic Find affects eligible equipment quality. Click corpse loot or supported chest gold to take it. Towns offer merchants, banking, and tavern gambling. Tavern gambling draws from every wearable family, including sleeves, legwear, gorgets and earrings, at the source-derived Diablo II gamble prices. [Loot distribution](../src/Sanctuary.Content/ClassLoot.cs)

After 50 lifetime trophy turn-ins at a regional exchange, each equipment draw is priced from the same Diablo II gold price converted into that shop’s trophies — Jaana at 50 gold per ear, Vaelith at 100 per horn and Shigemori’s Tokuno exchange at 200 per finger. Trophies round up to the next whole trophy, and the gold option charges the same converted value. Local hunters can spend trophies and keep their ordinary gold drops. At the Cove orc camp and the middle and high Destard spawners, an untargeted clear yields about one trophy per two ordinary kills on average; credited wild ninja and ronin each carry one finger. Actual time depends on the route and kill speed. [Regional exchange rules](../src/Sanctuary.Content/RegionalGambling.cs)

A normal class-character death charges 20% of carried backpack gold, rounded down across the total. Bank gold, XP and allocations stay with the character. Insure eligible identified equipment through **[Insurance** with an upfront bank premium. Covered items go to the backpack, and renewals are optional. An unclaimed player corpse reaches escrow after 24 real hours. Ask a banker about recovery or open **[Recover**. Fees follow the held item valuation and retrieval rules. Class summons and companions follow their own recovery rules. [Insurance](../src/Sanctuary.Content/EquipmentInsurance.cs) · [Banker escrow](../src/Sanctuary.Content/CorpseEscrow.cs)

After resurrecting, click the **insurance clerk** at a bank to summon a corpse that still holds your belongings. The clerk brings it to your feet for **10,000 gold**, using carried gold first and the bank for the remainder. You can then loot it as usual. [Corpse summoning](../src/Sanctuary.Content/CorpseSummonGump.cs)

Earn wardrobe access through Lord British’s campaign proclamation or crafting recognition at skill 100. Wardrobes preserve each class’s own level, stats, talents, bindings, and equipment state. Craft switching preserves the careers themselves. Recognition also connects to housing eligibility. Check the architect or relevant civic service for plot access. [Recognition](../src/Sanctuary.Content/TownRecognition.cs) · [Housing](../src/Sanctuary.Content/Housing.cs)

## Treasure expeditions

Treasure charts can drop separately from ordinary gear. Their source level determines the chart tier. Active Cartography is used to decipher the chart. Read it for the exact defences before using a digging tool to search for the entrance.

| Chart | Cartography | Expedition monster levels | Defence profile |
| --- | ---: | --- | --- |
| Stash | 27 | 15–20 | Normal |
| Supply | 70 | 30–40 | Nightmare |
| Cache | 90 | 50–60 | Nightmare |
| Hoard | 100 | 70–80 | Hell, one immunity and another high elemental resistance |
| Trove | 100 | 85–99 | Hell, two immunities |

The public campaign uses its own resistance rules. An expedition is private to its owner and pets. The saved dungeon has an empty arrival, encounters, and a final guarded chest. Double-click the entrance and exit. Bring the matching Tinkering key, which is spent on a successful unlock after the guards die. Gold, gear, a gem, resources, and a possible rare recipe vary by tier. A learned recipe persists through class and craft changes. Expeditions last two real hours, with recovery handling for the owner’s property when they expire. [Treasure tiers and rewards](../data/Sanctuary/Balance/treasure-hunts.json) · [Expedition code](../src/Sanctuary.Content/TreasureExpeditions.cs)
