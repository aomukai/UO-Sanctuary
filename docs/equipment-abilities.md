# Equipment abilities

## Finding and making gear

Monster drops use the reward monster level as item level. For crafted armour, Normal, Exceptional and Elite start at 35, 70 and 99. Tinkering already offers silver earrings in the Jewellery menu. Shoddy, Plain, Solid, Elegant and Fancy jewellery start at 20, 40, 60, 80 and 99.

Crafting makes a white base. Imbuing preserves its item level and rolls ordinary affixes. A recipe reserves one affix, so it can leave less room for other effects. The four original jewellery recipes now also accept earrings. Magic and rare drops can roll the same ordinary abilities directly.

| Item level | 1–12 | 13–24 | 25–36 | 37–48 | 49–60 | 61–72 | 73–84 | 85–99 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Ability rank | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |

## Earrings and gorgets

One suffix can grant Warmth, Prayer, Cleansing, Meditation, Vigor, Thorns, Blessed Aim, Holy Freeze, Might or Conviction. Might and Conviction each have one third of the selection weight of the other effects. Two pieces with the same ability add their ranks on one wearer, up to 16. Skill bonuses do not raise those ranks.

Warmth improves personal mana regeneration. The other effects use the usual friendly or hostile aura rules. Matching sources from different wearers and learned skills compete by rank. A companion can supply an aura while wearing suitable gear. Existing companion armour restrictions still apply. Meditation and Cleansing use the player's learned Prayer synergy. Azurewrath keeps its own Sanctuary effect.

## Arms and belts

A charged suffix starts with 100 uses of Cyclone Armour, Oak Sage, Spirit of Barbs, Enchant, Lower Resist, Confuse or Poison Dagger. Double-click the equipped item to cast. Normal vendor repair also restores spell charges, even at full durability. The gold fee scales with the fraction of charges missing across the item. A completely empty item costs one full durability repair to recharge, plus any actual durability work. No Magic Essence is required. Poison Dagger needs a dagger and consumes a charge when the swing starts, including on a miss.

## Combat triggers

Sleeves can roll Enchant on striking. Leggings can roll Frost Nova when struck and gorgets can roll Charged Bolt when struck. These ordinary suffixes have a 5% chance at rank 3 or an 8% chance at rank 5.

| Imbuing recipe | Gem | White base | Guaranteed effect |
| --- | --- | --- | --- |
| Kindling | Citrine | Sleeves, gloves, weapons | Enchant on striking |
| Static | Diamond | Gorgets, belts, leggings | Charged Bolt when struck |

Chipped through Perfect gems grant 4% through 8% chance at ranks 1 through 5. The required gem grade follows the base's crafting tier.

## Verification checklist

- [x] Filled socket requirements of 30, 40, 50, 60, 70 and 90, paired sword and shield limits, and Grind's sword tooltips.
- [x] Earring grades, monster drops and imbuing.
- [x] Matching gear, learned and companion aura ranks, fallback, swaps, death, Prayer synergy and Azurewrath.
- [x] Seven zero-mana item casts, stale-use rejection, independent item copies and recharge.
- [x] Trigger recipes, live striking and incoming hits, tooltips and world reload.

Run the integration commands `socket-budget-check`, `wearable-slot-check` and `imbuing-check` in disposable worlds. After saving and restarting the latter two worlds, run `wearable-slot-reload-check` and `imbuing-reload-check` respectively.
