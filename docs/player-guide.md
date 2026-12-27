# Player guide

## New Haven and leaving the island

Follow the harbour guard to Iolo at the Bountiful Harvest Inn. At level 6, speak to Iolo again to unlock New Haven’s moongate. You can take him as a companion or travel alone. Surface encounters include farm bandits, slow early undead, and level 1–3 boglings. The mines introduce elementals and the named ogre Krulg. Healers mend nearby wounded players automatically. The [worldbuilding catalog](worldbuilding.md#spawners) lists the encounter tables.

Find Elara the Scholar in the north mage tower for identification (50 gold), Identify scrolls, and Town Portal scrolls. Trade trainers charge 1 gold per 0.1 skill up to 30.0. [Items and crafting](items-and-crafting.md)

Linnet’s Hair Studio is in eastern Britain on Trammel, east of the Bay Side Road sign. Enter the thatched house through the south double doors at `(1683, 1575)`. Human and elf characters share the same cuts. You can try cuts and colours in her mirror for free. Applying a cut or a dye costs 10,000 gold each, or 20,000 for both. Bring Wolfgang, Merydwen, Nightwind, Celeste, or Grind to the chair as your active companion to change their look too.

### Graveyard crypts

Jens Won sells shovels at `(3555, 2456, 15)`. After each sale he takes 10 minutes to restock. A shovel costs 300 gold for the first two minutes after restocking, then returns to 100 gold. A purchase at either price starts a fresh restock.

Carry the shovel in your backpack and double-click it within eight tiles of `(3599, 2452)` to spend it on a random one of four fixed crypts. The arrival room is quiet and holds **a rope back to the graveyard**. The other rooms and corridors contain Haven ghosts. Look for optional chests and left-click their gold once to take it. A cleared room remains cleared throughout the visit. A new visit to a vacant crypt gets fresh encounters and treasure rolls. A defeat inside sends you and your corpse back to the graveyard. [Crypt implementation](../src/Sanctuary.Content/HavenCrypts.cs)

## Progression and controls

Level 99 is the class cap. Cumulative XP requirements are half the previous curve, rounded up to whole XP. Existing characters keep their earned XP and gain any levels it now qualifies them for when the world loads. Each level grants five spendable stat points and one talent point. The old New Haven starting XP multiplier was removed. [Experience curve](../src/Sanctuary.Content/ExperienceLevels.cs)

The **Points available** notice appears while you have unspent stat or talent points, or a fresh level-up. Drag its frame to move it anywhere; **Stats** and **Talents** open the character sheet or talent screen without dismissing it. Right-click the notice to dismiss it early; it returns when you earn more points or another level.

| Control | Action |
| --- | --- |
| Left-click or hold ground / enemy | Move or approach and use the left action |
| Alt + left-click | Force Move straight toward the clicked tile, stopping at obstacles. Change the key in Options → Hotkeys. |
| Shift + left-click or hold | Use the left action in place |
| Shift + drag on the ground | Open health bars for every mobile inside the dragged area. Toggle under Options → Gameplay → Area drag. |
| Right-click or hold | Use the right action |
| S / F1–F12 | Hover a skill and press a function key to bind it. Animal Taming appears after Nightwind teaches it. Its key opens the targeting cursor. |
| B / C / T / K | Backpack / character / talents / trade skills |
| J / M | Journal / map |
| 1–4 | Drink from one of the four belt columns |
| F | Gargoyle fly or land |
| Tab | Run or walk |
| Esc / Enter | Options / chat |

Change shortcuts under **Options → Hotkeys**. Running trades defence for speed. Bows, crossbows, and gargoyle throwing weapons use ranged attacks without ammunition management. The throwing weapons behave like bows and retain their race requirement. Restricted gear shows the required race in the tooltip. [Classes and talents](classes.md) · [Gargoyle weapons](../src/Sanctuary.Content/GargoyleBows.cs)

The starter belt holds one row. A dose removed by its hotkey frees that position. Multi-row belts hold more doses per column, and manual potion kegs provide storage between fights. The loot window saves its position between logins. Carried weight appears at the lower-right of the hotkey bar and turns red at your carrying limit. The nearby loot grid opens on its own while a lootable body is within five tiles; monster bodies are click-through, and only your own body still answers a click for recovery. Revive, Grim Ward and Find Potion reach a valid body up to eight tiles from the tile you click.

### Amazon Valkyrie

Summon her again after investing points to give her the new abilities. She gains **Extra Fast** at 5 points, a three-thrust **Jab** at 10, **Impale** after Jab at 15, and **Stone Skin** at 20. Her attacks use her summon rank and gain no Amazon skill synergies.

Each cast rolls one metal for her plate and lance. Check pet stats to see the bonuses. Gold gives you magic find and gold find while she’s within 18 tiles. Verite restores her life and your mana at the same range. The other metals give her resistances and extra weapon damage. She keeps the roll across logins.

## Travel and recovery

At **100.0 Animal Taming**, you can tame a wild polar bear on Dagger Isle, near **(3963, 508)** on Trammel. Double-click your bear to ride it. When you dismount, the same bear stands beside you. It uses the usual active mount slot, stabling, and bonding rules.

You can open and ride through outdoor gates such as Cove’s town gates. Dismount at doors that lead indoors.

Double-click a teleporter or moongate to use it. The public moongate chart opens on your current facet. You can browse every destination, and defeating Diablo unlocks travel beyond Britannia for that character. Tokuno has gates on Isamu-Jima, Makoto-Jima, and Homare-Jima. Ter Mur has the Royal City and the Valley of Eodon. The Lost Lands tab leads to Papua and Delucia on Trammel. Each destination has a return gate. After the shared audience with Lord British, visit Iolo at Britain’s bard college for a runebook with the college rune. Use **Travel** on an unlocked rune to go there with eligible allies, without charges, mana, or reagents. Some destinations require dismounting. Elves can use the Yew route to Heartwood without requesting the mayor’s permission. Arena gates and island voyages follow [campaign progression](campaign.md#progression-and-arena-access).

Normal defeats use corpse recovery, equipment insurance, and carried-gold death rules. Bank-held gold is protected. Unclaimed corpses can reach banker escrow under the recovery rules. The graveyard crypts and solo story boss encounters have their own defeat destinations. [Equipment, insurance, and recovery](items-and-crafting.md#rewards-insurance-and-recovery)

## Companions

One active story companion fights alongside the Avatar and matches the active class level. Companions have their own equipment and healing supplies. The small companion vitals window shows their portrait, health, mana, and stamina and can dock to the player vitals. Retreat far enough and the companion leaves combat to catch up.

| Companion | Role and where to look |
| --- | --- |
| Iolo | New Haven’s inn, ranged crossbow support. Retires to Britain’s bard college after his introductory story. |
| Wolfgang | Geoffrey’s young recruit in Britain, sword-and-shield tank. Uses Stun to pin down enemies and Concentrate to raise his defense while he strikes. Starts with medium armour and can wear heavy armour. |
| Celeste | Paladin found in Covetous. Once she recovers her kit, she fights with a mace and shield. Fanaticism speeds up attacks and Natural Resistance protects her from fire, cold, lightning, and poison. |
| Merydwen | A bow-using freebooter who hires out for 5,000 gold. [Recruitment](../src/Sanctuary.Content/Merydwen.cs) |
| Nightwind | A ranger from Heartwood. After three levels together, or a week at the level cap, she asks to visit the place where you met her father. Critical Strike can double the physical damage of each arrow, including arrows from Multiple Shot. |
| Grind | A barbarian who wields a two-handed sword in each hand, whose Frenzy speeds up his attacks. |
| Fujimoto | A ronin on Isamu-Jima. Earn Shigemori’s introduction by turning in 100 fingers in Zento. He starts with a no-dachi and can also equip a daisho. Fujimoto can parry melee hits with a two-handed sword, riposte with Counter Attack, and recover life with Confidence. Lightning Strike improves his accuracy. Momentum Strike can catch a second enemy fighting him. Honorable Execution finishes an enemy below 10% life, granting +25% attack speed and restoring 2% of maximum life per second for six seconds. His personal story starts on the road with you. |
| Red Moon | On Homare-Jima at (371, 336, 29), beside a fallen Iron Reed ronin. She fights with paired kama, sai, tessen, or Assassin claws such as tekagi. Each landed hit has a 1% chance to reveal her bake kitsune form for the rest of the fight. Her opening Backstab exposes an enemy for three seconds. She can open a fight from up to twelve tiles away with a smoke bomb and a shadow step beside her target. Below half life she vanishes, drinks a carried healing potion if she has one, and reappears beside the Avatar. She throws shuriken from there until she recovers. After three levels together, speak to her about the clans of Isamu-Jima. At level 99 she can also confide after a week. |
| Zevior | A gargoyle mystic exploring Ice Dungeon on Trammel. Accept his request and he joins with a broken wing that halves his maximum life. Refusal is permanent for that Avatar. He remembers a healer called Merryn from Ter Mur and believes she now practises in Britannia. His journal records the lead. Zevior grows like a Druid. He uses Nether Bolt, Bombard, Cleansing Winds and Hail Storm, with permanent Frozen Armour and an unsynergised Thunder Storm that stuns on impact for one second. |

With **In-game conversations** enabled in the launcher, open any companion’s dialogue in a quiet moment and choose **Let’s talk**. They can discuss what your Avatar has learned with them so far. Use the written dialogue choices to move their story forward.

Ayila at the East Britain inn manages the recruited roster. Lodging the active companion is free. Calling a companion back costs 500 gold, paid from carried gold and then the bank. Gear, supplies, and story state travel with the companion. Town care can heal active companions and raise fallen ones. Check the healer’s service for the fee or eligible free recovery. [Companion care](../src/Sanctuary.Content/MercenaryCare.cs) New Haven becomes a meeting point during the [ghost-town chapter](campaign.md#ghost-towns).

Jaana speaks more openly to a Druid. Relevant conversations can mention Lord British’s quest, Iolo’s reports, and Krulg’s defeat when the Avatar has learned about them. Jaana warns Druid Avatars about Covetous and can give them a two-row magic belt after they help her and unlock the boat rides tied to the orc chief. [Journal and dialogue protocol](../shared/PortraitProtocol.cs)
