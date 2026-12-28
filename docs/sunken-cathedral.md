# The Sunken Cathedral

**Design proposal · working title · no gameplay changes yet**

Two characters arrive at the Cathedral in Phase VII. One faces Spectral Hit undead and a Neira who raises skeletons to detonate their corpses. The other faces Cursed undead and a Neira who teleports behind bone prisons. Both know the floor plan. They need different tactics even before they reach Leoric.

The goal is a personal, repeatable Hell expedition after the campaign. Keep the campaign intact, including its victories and rewards. Give the three existing boss fights permanent homes in a descent assembled from unused Felucca dungeon levels. Spend design effort on encounters, lighting and population choices. Use existing art, animations, sounds and effects throughout.

[Progression](#personal-progression) · [Route](#building-the-descent) · [Rolls](#what-changes-on-entry) · [Affixes](#block-affixes) · [Bosses](#boss-playbook) · [Authoring](#authoring-a-floor) · [Delivery](#first-playable-slice)

## Personal progression

One **phase** lasts until the character defeats dungeon Diablo. A **block** is one themed stretch of one or more connected floors with a gate at its entrance. A **visit** begins when the character zones into a block from outside it. A **population set** supplies a coherent selection of spawners across its floors.

1. Finish the campaign. The proposed unlock quest sends the Avatar to restore dormant leyline anchors. Their convergence opens a permanent passage at the ruined cathedral. Quest sites and number of anchors are open.
2. Enter the Cathedral at Phase I. Inspect the current threats at a safe landing and use the wardrobe before pulling the first pack.
3. Explore fixed floors. Defeat mandatory guardians to open onward passages. Discovering the next block's gate adds it to the character's travel menu immediately.
4. Travel between **any** unlocked entrances, farm a favourite stretch or return home. Death, logout and maintenance preserve phase and discovered gates.
5. A credited dungeon Diablo victory advances the phase and closes all deeper gates. Return to the surface and begin again at the Cathedral. The quest stays complete.
6. **Beating Phase X Diablo** grants permanent travel to every block entrance. Keep maximum difficulty, repeatable bosses and a lifetime dungeon kill counter. Further victories never reset travel.

### Gate menu

A moongate at the surface and at each block entrance presents the same choices. Show locked rows, the regional immunity and the active affix where known. A destination that will roll on arrival should say so. Keep the landing out of combat and show the actual roll there.

```text
Corruption — Phase III                 Hell · Level 80 · Players 5

Cathedral Grounds                      Return to surface
Cathedral Entrance                     Available
Catacombs Entrance                     Poison immune · Extra Fast · Here
Caves Entrance                         Locked
Hell Entrance                          Locked
```

This example uses the four core blocks. Generate rows from the selected route, including any single-floor blocks. Never require revisiting the furthest gate first. Validate destinations on the server, including stale menus, recall and alternate entrances. A previously discovered gate remains usable even if an earlier boss has respawned.

### Difficulty and rewards

The whole descent uses one phase baseline. Depth changes the encounters. Earlier blocks remain worth farming.

| Phase | Prior dungeon Diablo kills | Ordinary level | Boss level | Players | HP and damage targets, ordinary / boss |
|---|---:|---:|---:|---:|---|
| I | 0 | 70 | 73 | 5 | 70 / 73 |
| II | 1 | 75 | 78 | 5 | 75 / 78 |
| III | 2 | 80 | 83 | 5 | 80 / 83 |
| IV | 3 | 85 | 88 | 5 | 85 / 88 |
| V | 4 | 90 | 93 | 5 | 90 / 93 |
| VI | 5 | 95 | 98 | 5 | 95 / 98 |
| VII | 6 | 99 | 99 | 5 | 100 / 103 |
| VIII | 7 | 99 | 99 | 6 | 100 / 103 |
| IX | 8 | 99 | 99 | 7 | 100 / 103 |
| X | 9+ | 99 | 99 | 8 | 100 / 103 |

The proposed boss premium is three levels total. Apply authored offsets and grade bonuses once. Cap actual level at 99 for hit chance, defence calculations, inspection, XP and item eligibility. For targets above 99, extrapolate only base health and damage from the relevant creature curve. Tune those multipliers against level 99 test fights before committing numbers. Keep deliberately weak summons weak.

Apply Players scaling once. [DungeonPlayerScaling](../src/Sanctuary.Content/DungeonPlayerScaling.cs) scales amounts by (Players + 1) / 2, but its no-drop calculation groups 5 with 6 and 7 with 8. Give each phase a measurable reward improvement even at the level cap. A candidate is an increasing chance of an extra equipment roll from a defeated guardian. Measure loot per hour, XP and time to kill at each transition. No campaign items, quest credit or extra rolls from summoned fodder.

## Building the descent

Survey actual Felucca walkable space first. Pick entire levels or seal off branches. Floor count follows geography. Connect exits explicitly and audit existing stairs, teleporters, region rules, PvP, travel spells and overworld escapes. The order below is a scouting proposal. Only the four core themes and the Catacombs' poison immunity are settled here.

| Block | Candidate spaces and light | Population | Proposed immunity | Encounter sites |
|---|---|---|---|---|
| Cathedral | Hythloth and Deceit stone halls, indigo or violet | Undead, necromancers | Magic, pending combat review | Optional Neira, then Leoric's throne room |
| Catacombs | Deceit crypts and enclosed chambers, sickly green | Spiders, serpents, plague creatures | Poison | Mephitis in a webbed chamber |
| Frozen Expanse (optional inclusion) | Ice Dungeon, cyan over a starry edge | Frost mages, ice fiends, white wyrms | Cold | Existing ice creature as guardian |
| Caves | Shame, Covetous and Destard, deep red | Elementals and constructs | Lightning | Rikktor in lower Shame, then Lazarus' mausoleum |
| Shattered Sands (optional inclusion) | Desert ruins on a floating fragment, pale gold and violet | Mummies, animated guardians, sand creatures | Physical | Existing mummy or lich body in a temple |
| Hell | Fire and volcanic Hythloth interiors, burnt orange | Daemons and cultists | Fire | Semidar, then Diablo's ritual chamber |

Ice and desert can each be a single floor. Inspect the Chamber of Stars and Malas to learn how void edges render. Prototype one walkable edge with collision and visibility tests. If new terrain is expensive, keep Ice's native floor and defer floating islands. No requirement for four floors per block.

### Atmospheric lighting and elven Night Sight

Suppress the **permanent elven Night Sight passive** inside every expedition floor and boss arena. Restore it immediately on leaving, including death relocation. Keep normal racial lighting at the surface hub and elsewhere in Felucca. In the server's PlayerMobile light calculation, gate only the racialNightSight contribution on expedition membership. Leave equipment, spells and potions unchanged.

Use colour and contrast to set the mood. A player without Night Sight should be able to follow paths, see stairs and gates, spot ledges and read combat warnings without carrying a light. Check the darkest route with an elf and a human under identical settings and no other light bonuses. Both should see the same ambient lighting inside. Verify the elf regains the passive outside, then test reconnects on both sides of the boundary and an independent Night Sight source inside.

Use regional RGB ambient light in the world render pass, preserving local candle, spell and lava colours. Test standard and alternative lights, custom brightness, Night Sight, readable hazards and neutral UI. Recalculate the tint and personal light on every region change and reconnect. Keep client changes in Sanctuary's patch workflow. Leave frozen forks untouched during design.

## What changes on entry

Three separate choices let a single authored layout support many visits.

| Choice | Proposed roll point | Scope |
|---|---|---|
| Population set | On entering a block from outside | One compatible collection of floor plans for the visit |
| Block affix | Alongside the population set | One shared affix across all ordinary and elite hostile packs on every floor |
| Boss variant | On zoning into the boss arena, or entering its floor for an open arena | One authored kit per fresh encounter, fixed through the fight |

**Proposed reroll rule.** Crossing an internal stair keeps the set and affix. Leaving for another block or town and returning rolls a fresh visit, even within the same phase. Random repeats are valid. Choosing the current gate, reconnecting, dying or recovering a corpse resumes the encounter. Save the selections before spawning. A live boss keeps its kit, damage and adds through retreat and re-entry until a legitimate encounter reset. A fresh boss can roll a new kit even on the same phase.

For a live encounter, pin its local set and affix too. Resume that visit on return while combat or corpse recovery is outstanding. Once abandoned encounters have safely reset, replace old occupants before applying the next visit. Rerolling must never refill rewards, erase a kill lockout, duplicate corpses or spawn a second boss. Decide reset timers through playtesting. If repeated gate fishing dominates play, test a minimum visit lifetime before changing the rule.

Choose from compatible authored combinations with configurable weights. Start with equal weights. Record block, phase, set, affix, aura subtype, boss kit and rejection reasons for reproducible tests. Avoid a global daily roll or a seed derived solely from phase. Provide a validated fallback combination for each block.

### Cathedral example

| Set | Halls | Side rooms | Pressure |
|---|---|---|---|
| Royal Guard | Shield skeletons screen archers | Bone knights guard chokepoints | Break the formation |
| Funeral Procession | Necromancers behind weak undead | Corpse-rich burial rooms | Reach the casters early |
| Restless Choir | Wraiths and bone magi | Ranged crossfire around pillars | Use corners and interrupt casts |

Extra Fast changes how quickly the Royal Guard closes. Cursed makes the same archers dangerous after the front line connects. Neither choice dictates which Neira appears. A block with only one finished set can still ship with multiple boss kits and affixes.

## Block affixes

Use these 13 names in the gate and inspection UI. They map to [EliteModifier](../src/Sanctuary.Content/EncounterProfiles.cs), including Multi-Shot → Multishot and Teleporting → Teleport. The right column gives proposed rules for applying an elite effect to a whole population.

| Affix | Block-wide design check |
|---|---|
| Aura Enchanted | Roll one compatible aura for the visit. Overlapping copies must not multiply its effect. |
| Cold Enchanted | Bound repeated slows and leave room to disengage. |
| Cursed | Refresh the curse duration without stacking identical penalties. |
| Extra Fast | Check melee closing time from every arrival point and doorway. |
| Extra Strong | Test simultaneous opening hits from a full pack. |
| Fire Enchanted | Check overlapping death bursts in corridors and exclude disposable summons from chain detonations. |
| Lightning Enchanted | Limit simultaneous retaliations against rapid and area attacks. |
| Magic Resistant | Check final resistances against the regional immunity budget. |
| Mana Burn | Test mana loss per pack against a caster's ability to recover. |
| Multi-Shot | Require meaningful ranged coverage on every floor. Keep melee-only creatures in their authored roles. |
| Spectral Hit | Show the threat on inspection and test combined elemental burst. |
| Stone Skin | Check both physical resistance and doubled defence against physical builds. |
| Teleporting | Limit destinations to reachable combat space. Exclude gates, sealed rooms and ledges across the void. |

Roll the block affix once. Do not promote every creature to elite grade or grant elite loot. Apply it to eligible attacks across the population. Reroll duplicate personal modifiers. Boss kits explicitly opt into compatible block effects. Summons need their own inheritance policy, especially explosive, aura and teleport effects.

**Immunities are intentional.** A poison Necromancer or Amazon should expect to change builds in the Catacombs. Advertise the immunity before entry and the rolled affix before combat. Preserve existing resistance breaks. Proposed guardrail for ordinary enemies is one regional immunity, with at most one additional immunity for eligible elites. Check final resistances after species, affix and grade effects. Reject combinations that accidentally give every ordinary monster a second immunity. Verify Magic immunity against actual skill damage types before assigning it.

## Boss playbook

Reuse champion bodies, movement, sounds and effects from the local [champion roster](../upstream/ModernUO/Projects/UOContent/Engines/CannedEvil/ChampionSpawnInfo.cs). Author Sanctuary behaviour and rewards separately from UO champion waves. Use natural chambers for new fights. Copy the campaign arena definitions into independent Felucca encounters with their own exits, scaling and defeat handlers. [CampaignArenas](../src/Sanctuary.Content/CampaignArenas.cs) currently routes victories into campaign credit and uses Trammel. Keep that path isolated.

### Neira as the prototype

| | Grave Host | Bone Gaoler |
|---|---|---|
| Opening tell | Raises a wave of visibly weaker skeletons | Marks the prison perimeter before the walls rise |
| Main loop | Summon, mark a fallen skeleton, detonate its corpse after a warning | Bone Prison, telegraphed Bone Spear through a lane, teleport to a new angle |
| Counterplay | Draw the swarm away, leave marked corpses behind, pressure Neira between waves | Move during the warning, break a prison section or dodge the spear, follow the teleport tell |
| Safety | Cap living adds and pending blasts. Consume each marked summon corpse once. Never target player corpses or unrelated remains. | Guarantee a breakable exit and expiry. Validate landing tiles. Never trap a player on a gate. |
| Reset | Remove owned adds, marks and pending explosions | Remove walls, spear warnings and pending teleports |

Roll one complete kit. Do not give Bone Gaoler the corpse loop or stack a second Teleporting behaviour. Keep rewards comparable. Both variants need recognisable opening tells using existing effects. Test solo melee, ranged, caster and companion pathing in the actual room.

Other candidate pairs, subject to the arena survey:

- **Mephitis** can lay webs and hatch eggs, or chase players between expanding poison pools.
- **Rikktor** can fracture the floor with delayed quakes, or charge into pillars and stun himself.
- **Semidar** can drain summoned succubi, or shield herself behind interruptible cultists.

Start Leoric, Lazarus and Diablo with their existing mechanics. Add alternative kits later without changing the originals. Identify mandatory guardians and optional hunts on the route map. Never put a required key behind an optional random spawn.

## Authoring a floor

1. Survey the facet, mark floor bounds, height, safe arrival, return route, boss home, leash and spawnable pockets. Record each connection in both directions.
2. Andi uses `./dev mob-creator` to export Markdown plans at Hell, level 70, Players 5. Preserve deliberate offsets, roles, probabilities and placement notes. Group plans by block, set and floor. Reuse a shared plan where sets differ in only one room.
3. Implement the plans as versioned spawner definitions. Keep block rules, boss kits and phase scaling outside the baked creature stats. Never bake ten duplicate phase populations.
4. Validate every set covers every floor, mandatory encounters are reachable, weights are positive, affixes are compatible and spawn points cannot aggro the landing. Compare live inspection against the plan.

Example handoff for one placement:

| Block / set / floor | Site | Plan | Notes |
|---|---|---|---|
| Cathedral / Royal Guard / 2 | West gallery | Two archer positions and a bone knight at the stair bend | Shared across phases. Keep entry out of sight. Neira uses a separate encounter slot. |

### Persistence and shared space

Store phase, lifetime dungeon kills, mastery and unlocked block IDs **per character**. Persist active visit selections, encounter ownership, reward eligibility and reset state separately. Use stable IDs across content revisions. Reconcile world objects with saved state on load. Commit victory credit and gate changes once per encounter, even across a restart.

A shared Felucca room cannot safely host two different populations at the same coordinates. For the first solo prototype, reserve occupied spaces for one expedition and reject conflicting entries without changing either character's progress. Before party support, decide between separate spaces and an explicit expedition owner with compatible party admission. Define who earns phase credit and what happens on disconnect. Never rescale a live room around a new arrival.

## First playable slice

| Stage | Deliverable | Exit test |
|---|---|---|
| Survey | Felucca atlas, exits, candidate arenas and lighting samples | Walk both ways through a chosen route. Confirm no escape into unused Felucca. |
| Encounter prototype | Two linked Cathedral floors, two sets, two Neiras, representative affixes | Force each combination. Check safe entry, internal stairs, retreat, death, cleanup and reward ownership. |
| Progression prototype | Two gates, copied Leoric arena and isolated simulated finale | Save and reload mid-fight, after unlocking a gate and after victory. Check phases I, VI, VII, X and mastery. Campaign state must remain unchanged. |
| Content pass | Remaining core blocks, all 13 affixes and actual Diablo finale | Run a complete ascent in difficulty. Verify alternative builds, immunity display, level cap, drops and permanent travel after the tenth victory. |
| Expansion | Ice, desert, alternate boss kits and extra sets | Add a block without invalidating existing gate IDs or saved characters. |

Before release, compare two Phase VII characters with different rolls. Test simultaneous entry, a stale gate after phase advance, rapid zone changes, server restart during corpse recovery and a repeated Diablo death callback. Verify the final build against isolated saves.

**Decisions still open** include the actual floor sequence, floating terrain feasibility, final immunity mapping, boss reset and reroll timers, party credit, reward weights and HP/damage extrapolation. Resolve the route and safe landings before commissioning full spawn plans.

Related reading includes the [worldbuilding guide](worldbuilding.md), [regional Hell proposals](post-diablo-dungeon-spawners.md) and [NPC ability catalogue](npc-uo-abilities.md).
