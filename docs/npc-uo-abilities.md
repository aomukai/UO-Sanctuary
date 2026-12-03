# UO abilities for Sanctuary monsters and NPCs

Write the mob entry as usual. Include its spawn weight, level or level range, melee or ranged behavior, and the names of the spells or moves it can use. Each weighted spawner still chooses one mob. An ability chance is a separate combat roll and does not change spawn odds.

> Sol, 20% of this spawner's choices, level 99, melee, 10% knockback on hit with a three-second stun, casts Mass Curse, buffs itself with Bless.

Mass Curse centers on the enemy and affects hostiles in range. Bless targets the caster. The knockback remains a separate authored attack effect. A spell or move uses the mob's rolled level for its power, so the same ability can be assigned to more than one species or facet without separate versions. Hostile abilities respect the encounter's target, line-of-sight, protected-area, and leash rules.

## Setting up a mob

For a Sanctuary encounter, add the loadout to its species' DungeonProfile. For a native UO creature, add the same property to its entry in `data/Sanctuary/Balance/uo-creatures.json`. The ability bank is opt-in. For a named encounter, an authored add phase stays in that encounter's script.

```json
"uoAbilities": [
  { "ability": "Mass Curse" },
  { "ability": "Bless" },
  { "ability": "Bleed Attack", "chance": 15, "cooldownMs": 12000 }
]
```

The order is the priority for abilities that share a trigger. Put a situational effect higher when that mob should try it first. Give a spell no override to use its default targeting, windup, chance, and cooldown. Weapon specials use landed hits unless they specifically modify the attack roll. Bushido stances can react to a parry. NPCs, monsters, and companions use UO spells and moves at zero mana cost. Windups can still be interrupted. Players spend mana on their Diablo class abilities, and hostile spells such as Mana Drain and Mind Rot still affect that resource.

For a landed-hit special, `strikeRange` can set the maximum distance in tiles. The swamp lizardman's slingshot uses `strikeRange: 10` to let Dismount trigger on a ranged hit.

Backstab, Surprise Attack, and Shadow Jump automatically opt the mob into a hidden approach. Hidden steps, line of sight, interrupted casts, and a brief delay before re-entering stealth still matter. Shadow Jump keeps the caster hidden if it finds a valid landing. Animal Form and Polymorph use an authored wolf form. Mirror Image is a short-lived visual decoy, capped at one per caster. It can absorb an attack on the caster and cannot attack or drop rewards.

## Available abilities

Use these names when writing a spawn list. The [ability catalogue](../data/Sanctuary/Balance/npc-uo-abilities.json) holds the actual numeric defaults.

| School | Abilities |
| --- | --- |
| Magery | Clumsy, Feeblemind, Heal, Magic Arrow, Reactive Armor, Weaken, Agility, Cunning, Cure, Harm, Protection, Strength, Bless, Fireball, Poison, Teleport, Arch Cure, Arch Protection, Curse, Fire Field, Greater Heal, Lightning, Mana Drain, Dispel Field, Magic Reflection, Mind Blast, Paralyze, Poison Field, Dispel, Energy Bolt, Explosion, Invisibility, Mass Curse, Paralyze Field, Reveal, Chain Lightning, Flamestrike, Mana Vampire, Mass Dispel, Meteor Swarm, Polymorph, Earthquake |
| Mysticism | Nether Bolt, Purge Magic, Enchant, Sleep, Eagle Strike, Stone Form, Mass Sleep, Cleansing Winds, Bombard, Spell Plague, Hail Storm, Nether Cyclone |
| Spellweaving | Gift of Renewal, Immolating Weapon, Attunement, Thunderstorm, Reaper Form, Wildfire, Essence of Wind, Word of Death, Arcane Empowerment |
| Necromancy | Blood Oath, Corpse Skin, Curse Weapon, Evil Omen, Horrific Beast, Lich Form, Mind Rot, Pain Spike, Poison Strike, Strangle, Vampiric Embrace, Wither, Wraith Form |
| Ninjitsu | Focus Attack, Death Strike, Animal Form, Ki Attack, Surprise Attack, Backstab, Shadow Jump, Mirror Image |
| Bushido | Honorable Execution, Confidence, Evasion, Counter Attack, Lightning Strike, Momentum Strike |
| Weapon specials | Armor Pierce, Bleed Attack, Block, Concussion Blow, Crushing Blow, Defense Mastery, Dismount, Double Shot, Double Strike, Feint, Frenzied Whirlwind, Infectious Strike, Mortal Strike, Nerve Strike, Paralyzing Blow, Psychic Attack, Talon Strike, Whirlwind Attack |

## Sanctuary behavior

- Fireball flies toward the tile the opponent occupied at release. The first eligible enemy in its path takes the single-target fire hit. A wall stops the shot, and a sidestep can let it pass. A revived creature with Fireball in its authored loadout can cast it at its owner's enemies while active. Its owner and allies can stand in the flight path safely.

- Momentum Strike follows a melee hit with one blow against another nearby opponent fighting the attacker. With no such opponent, the move stays ready. Whirlwind Attack hits the other enemies around the attacker once. Frenzied Whirlwind spreads its damage to each of them across twelve quarter-second pulses.

- Damage and healing use Sanctuary's caster damage curve for the mob's level and a weight for each ability. A field or periodic effect budgets damage across its ticks. Stat changes, poison tiers, control, and defensive effects use the mob's level with bounded durations. Timed effects can be inspected alongside Diablo effects in the Buffs gump.
- Equipment still matters when it gives the move its meaning. Immolating Weapon and Enchant need a melee weapon. Infectious Strike consumes poison from the weapon. Double Shot needs ranged contact. Evasion, Confidence, and Counter Attack require a shield or a melee weapon. Ki Attack needs a melee hit after a run-up.
- Nerve Strike and Paralyzing Blow apply paralysis after their weapon damage. A subsequent damaging hit breaks it. During the target’s control immunity, the attacker can select another eligible move. Cleansing Winds releases allies from active bank paralysis and removes Mortal Strike. A mortally wounded ally can receive healing again on a later cast.
- Block and Defense Mastery apply to the attacker. While the defense is active, subsequent hits can select another eligible move. Purge Magic can remove these buffs.
- Honorable Execution looks for a near-death target and can penalize a failed execution. Word of Death deals extra damage against low life instead of dropping a player outright. Mortal Strike blocks Sanctuary life recovery during its short duration. Magic Reflection sends bank spell damage back to the attacker and ends when its capacity is spent. Gift of Renewal finishes its current healing cycle before another caster can renew it. Protection and Arch Protection protect NPC windups against damage interruption.
- The magic fields in this bank apply an area effect. They do not place obstacles. Reveals, movement, and teleports go through world checks. Mid-cast actions, timed effects, and temporary images end on a restart.

## Excluded abilities

| Abilities | Why |
| --- | --- |
| Blade Spirits, Summon Creature, Energy Vortex, Air Elemental, Summon Daemon, Earth Elemental, Fire Elemental, Water Elemental, Animate Dead, Summon Familiar, Vengeful Spirit, Animated Weapon, Rising Colossus, Nature's Fury, Summon Fey, Summon Fiend, Dryad Allure | These create or convert combatants. Encounter scripts own any adds and their limits. |
| Resurrection, Gift of Life | Automatic extra lives can extend fights or feed a revival loop. Use an authored encounter or quest event for resurrection. |
| Mark, Recall, Gate Travel | These would bypass Sanctuary's awarded rune and scripted travel routes. Combat Teleport and Shadow Jump use local landings. |
| Create Food, Magic Trap, Remove Trap, Magic Lock, Unlock, Telekinesis, Healing Stone, Spell Trigger | These act on inventory or world objects and need an authored object interaction or item UI. |
| Night Sight, Incognito | These change player presentation or identity with little value as an NPC combat action. |
| Wall of Stone, Energy Field | Physical barriers can seal confined maps and interfere with routes. Use scripted terrain changes when an encounter is built around a barrier. |
| Arcane Circle, Ethereal Voyage | The ritual needs authored participants. Ethereal Voyage can make the caster temporarily untargetable across combat systems. |
| Exorcism | This relocates player ghosts and can interfere with Sanctuary's resurrection and corpse recovery. |
| Armor Ignore, Disarm | Unrestricted mitigation bypass and removal of active player equipment need their own encounter design. Armor Pierce is available as a bounded alternative. |
| Moving Shot, Riding Swipe, Force Arrow, Lightning Arrow, Serpent Arrow, Force of Nature, Infused Throw, Mystic Arc | Their specialized weapon, projectile, mount, or control rules need dedicated adapters. Double Shot and Dismount cover simpler ranged and mounted cases. |
| Shadow Strike, Dual Wield, Bladeweave | Shadow Strike would give the ordinary hit pipeline a separate hide-and-reopen loop. Dual Wield overlaps Sanctuary's weapon ownership rules. Bladeweave can roll moves that are outside the bank. Use the explicit stealth openers or an individual weapon special. |
| Skill masteries, extra weapon passives, and Chivalry | This catalogue covers the four requested spell schools, the two books of combat abilities, and weapon specials. Passive training and other schools have separate progression and prerequisites. |

The spell and move descriptions are based on [Magery](https://uo.com/wiki/ultima-online-wiki/skills/magery/magery-spells/), [Mysticism](https://uo.com/wiki/ultima-online-wiki/skills/mysticism/), [Spellweaving](https://uo.com/wiki/ultima-online-wiki/skills/spellweaving/), [Necromancy](https://uo.com/wiki/ultima-online-wiki/skills/necromancy/), [Ninjitsu](https://uo.com/wiki/ultima-online-wiki/skills/ninjitsu/), [Bushido](https://uo.com/wiki/ultima-online-wiki/skills/bushido/), and [weapon specials](https://uo.com/wiki/ultima-online-wiki/combat/special-moves/).
