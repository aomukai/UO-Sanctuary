# The Sunken Cathedral

**Design proposal · working title · no gameplay changes yet**

Two characters arrive at the Cathedral in Phase VII. One faces Spectral Hit undead and a Neira who raises skeletons to detonate their corpses. The other faces Cursed undead and a Neira who teleports behind bone prisons. Both know the floor plan. They need different tactics even before they reach Leoric.

After the campaign, descend through **twenty new floors in five blocks**, each ending in a dedicated boss arena. Keep the original campaign fights, victories and rewards intact. The expedition gets separate copies of the three campaign arenas. The map trials run in CentrED# only.

[Progression](#personal-progression) · [Route](#building-the-descent) · [Rolls](#what-changes-on-entry) · [Affixes](#block-affixes) · [Bosses](#boss-playbook) · [Authoring](#authoring-a-floor) · [Delivery](#first-playable-slice)

## Personal progression

One **phase** lasts until the character defeats dungeon Diablo. A **block** is one themed stretch of one or more connected floors with a gate at its entrance. A **visit** begins when the character zones into a block from outside it. A **population set** supplies a coherent selection of spawners across its floors.

1. Finish the campaign. The proposed unlock quest sends the Avatar to restore dormant leyline anchors. Their convergence opens a permanent passage at the ruined cathedral. Quest sites and number of anchors are open.
2. Enter the Cathedral at Phase I. Inspect the current threats at a safe landing and use the wardrobe before pulling the first pack.
3. Explore the four floors of each block. Defeat mandatory guardians to open onward passages. Discovering the next block's gate adds it to the character's travel menu immediately.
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
Demon Crypt Entrance                   Locked
Hell Entrance                          Locked
```

Generate one entrance row per block in descent order. Never require revisiting the furthest gate first. Validate destinations on the server, including stale menus, recall and alternate entrances. A previously discovered gate remains usable even if an earlier boss has respawned.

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

### Five blocks, four floors each

Each row gets four new floors and a separate arena allocation. The order and three returning bosses are settled. The other two blocks get dedicated bosses using UO champion artwork. Their identities, mechanics and arena designs are open. Population and lighting are starting points. Only the Catacombs' poison immunity is settled.

| Floors | Block and tileset | Population and light | Immunity | Finale after floor IV |
|---|---|---|---|---|
| 1–4 | Cathedral · Church Dungeon | Undead, fallen knights and necromancers in violet light | Magic proposed | **Leoric** in the ruined throne room |
| 5–8 | Catacombs | Spiders, serpents and plague creatures in sickly green | Poison | Champion candidate · Mephitis |
| 9–12 | Caves · Cave | Ratmen, elementals and beasts in deep red | Lightning proposed | Champion candidate · Rikktor |
| 13–16 | Demon Crypt | Cultists, blood knights and lesser demons in amber | Open | **Lazarus** in the mausoleum |
| 17–20 | Hell | Daemons and balrons in burnt orange | Fire proposed | **Diablo** in the ritual chamber |

Try ratman warriors, archers, shamans and chieftains in the roles imagined for goatmen. Neira, Barracoon and Semidar could be optional hunts in Cathedral, Caves and Hell respectively.

Keep existing dungeons available for their own stories. **Ice is reserved for a separate story dungeon.** Leave Fire out of the regular Nightmare population plan for now. Its eventual use and the treatment of overworld entrances remain open.

### Facet budget

Target a dedicated black 2048 × 2048 facet. A five-by-five grid of 384 × 384 allocations spans 1920 tiles on each axis. Give each block one row, with floors I–IV followed by arena space. This leaves 128 tiles per axis to distribute between margins and gaps. Reserve black borders inside allocations too. Check the longest view at maximum zoom out and prevent movement, summons and travel spells crossing between areas.

Treat 384 × 384 as a ceiling. Start with a 192 × 192 Cathedral trial and measure traversal time, sight lines, room variety and space for companions before sizing the other floors. Connect stairs explicitly and keep safe landings at each block entrance.

### What the editor trials established

The five supplied PNG sheets are local authoring inputs. Only Church Dungeon has been sampled. Converting its ground diamonds to **44 × 44 pixels** closed the gaps visible at 44 × 22. CentrED# displayed ten imported pieces and three small generated layouts with five-tile corridors. The generator used predefined room connections with seeded dimensions and floor variants. Each layout passed a connectivity check with a three-tile-wide route between opposite rooms.

| Church Maps trial | Centre | Seed | Design question |
|---|---|---|---|
| Branching nave | 128, 128 | 37 | Are the side rooms worth exploring? |
| Cloister loop | 200, 128 | 83 | Does either direction offer a useful choice? |
| Great hall | 272, 128 | 129 | Can the party regroup around pillars? |

These trials establish editor rendering and static export. Sanctuary still needs a client and server facet test. Catalogue the Church sheet first, including clean floor variants, contextual shadows, wall ends, joins, doors, stairs and multi-tile features. Check which wall pieces include floor art and assign collision separately. Verify artwork permissions before distributing any assets.

### Choosing how floors load

Start with offline generation so Andi can select layouts and refine them in CentrED#. Compare three options before committing to a delivery model.

- **Fixed statics** give each floor a stable layout and hand-placed encounters.
- **A pool of authored maps** lets a phase select among approved layouts. Budget extra space for each alternative and persist the selected route.
- **Generation on entry** needs a way to deliver identical geometry to client and server. Decide when a layout may change, how to preserve it through reconnects and how to isolate concurrent expeditions.

Keep the first playable layout fixed while testing combat. Geometry changes must preserve gate destinations, corpse recovery and safe returns independently of population rolls.

### Atmospheric lighting and elven Night Sight

Suppress the **permanent elven Night Sight passive** inside every expedition floor and boss arena. Restore it immediately on leaving, including death relocation. Keep normal racial lighting at the surface hub and outside the expedition. In the server's PlayerMobile light calculation, gate only the racialNightSight contribution on expedition membership. Leave equipment, spells and potions unchanged.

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

Reuse champion bodies, movement, sounds and effects from the local [champion roster](../upstream/ModernUO/Projects/UOContent/Engines/CannedEvil/ChampionSpawnInfo.cs). Author Sanctuary behaviour and rewards separately from UO champion waves. Design dedicated arenas for new fights. Copy the campaign arena definitions into independent expedition encounters with their own exits, scaling and defeat handlers. [CampaignArenas](../src/Sanctuary.Content/CampaignArenas.cs) currently routes victories into campaign credit and uses Trammel. Keep that path isolated.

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

1. For each layout, mark floor bounds, height, safe arrival, return route, boss home, leash and spawnable pockets. Record each connection in both directions.
2. Andi uses `./dev mob-creator` to export Markdown plans at Hell, level 70, Players 5. Preserve deliberate offsets, roles, probabilities and placement notes. Group plans by block, set and floor. Reuse a shared plan where sets differ in only one room.
3. Implement the plans as versioned spawner definitions. Keep block rules, boss kits and phase scaling outside the baked creature stats. Never bake ten duplicate phase populations.
4. Validate every set covers every floor, mandatory encounters are reachable, weights are positive, affixes are compatible and spawn points cannot aggro the landing. Compare live inspection against the plan.

Example handoff for one placement:

| Block / set / floor | Site | Plan | Notes |
|---|---|---|---|
| Cathedral / Royal Guard / 2 | West gallery | Two archer positions and a bone knight at the stair bend | Shared across phases. Keep entry out of sight. Neira uses a separate encounter slot. |

### Persistence and shared space

Store phase, lifetime dungeon kills, mastery and unlocked block IDs **per character**. Persist active visit selections, encounter ownership, reward eligibility and reset state separately. Use stable IDs across content revisions. Reconcile world objects with saved state on load. Commit victory credit and gate changes once per encounter, even across a restart.

A shared room cannot safely host two different populations at the same coordinates. For the first solo prototype, reserve occupied spaces for one expedition and reject conflicting entries without changing either character's progress. Before party support, decide between separate spaces and an explicit expedition owner with compatible party admission. Define who earns phase credit and what happens on disconnect. Never rescale a live room around a new arrival.

## First playable slice

| Stage | Deliverable | Exit test |
|---|---|---|
| Map prototype | One new Cathedral floor on an isolated test facet | Walk the route both ways in Sanctuary. Check character scale, collision, sight lines, companion navigation, lighting and void edges. |
| Encounter prototype | Two linked Cathedral floors, two sets, two Neiras, representative affixes | Force each combination. Check safe entry, internal stairs, retreat, death, cleanup and reward ownership. |
| Progression prototype | Two gates, copied Leoric arena and isolated simulated finale | Save and reload mid-fight, after unlocking a gate and after victory. Check phases I, VI, VII, X and mastery. Campaign state must remain unchanged. |
| Content pass | All twenty floors and five finales, all 13 affixes and actual Diablo finale | Run a complete ascent in difficulty. Verify alternative builds, immunity display, level cap, drops and permanent travel after the tenth victory. |
| Expansion | Alternate boss kits, extra sets and optional hunts | Add encounters without invalidating existing gate IDs or saved characters. |

Before release, compare two Phase VII characters with different rolls. Test simultaneous entry, a stale gate after phase advance, rapid zone changes, server restart during corpse recovery and a repeated Diablo death callback. Verify the final build against isolated saves.

**Decisions still open** include layout selection and persistence, floor sizes, champion choices, final immunity mapping, boss reset and reroll timers, party credit, reward weights and HP/damage extrapolation. Resolve the route and safe landings before commissioning full spawn plans.

Related reading includes the [worldbuilding guide](worldbuilding.md), [regional Hell proposals](post-diablo-dungeon-spawners.md) and [NPC ability catalogue](npc-uo-abilities.md).
