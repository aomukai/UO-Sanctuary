# Sanctuary roadmap

Check an item when its described behavior is in the project and the relevant verification is recorded. Use the existing catalogues for per-item or per-class detail, and update this page when scope or delivery status changes.

## Campaign and world

- [x] Move the three main chapters to the shared Britannia map, with named GM destinations for Leoric, Lazarus, and Diablo.
- [x] Connect Geoffrey’s summons, Fire Island and Dagger Isle travel, personal ghost towns, the Haven refugee dialogues, the boss gates, the solo wake-up rule, and the homecoming proclamation.
- [x] Add the Haven crypts with a safe arrival, varied rooms, one-visit encounters, recoverable corpses, and a fresh draw on the next visit.
- [x] Add Heartwood residents and local services, and give elves direct access.
- [x] Build Leoric’s ruined throne hall and verify the Hythloth gate, GM destination, and walk up the royal aisle. [Throne room](campaign.md#the-ruined-throne-room-below-hythloth)
- [x] Build the Lazarus mausoleum, the bodyguard phase and the five-circle fight. [Encounter and playtest views](campaign.md#the-cathedral-below-deceit)
- [ ] Review all three boss arenas in game via the named GM destinations. Walk each approach and last-floor gate from the preceding dungeon level. Check collision and sightlines, travel back by runebook, party re-entry, and defeat destinations.
- [x] Add the Hythloth spawn pools and court boss spawner templates. [GM catalog](worldbuilding.md#hythloth-spawners)
- [x] Add the Destard spawn pools, dragon court, daemon horn bounty, and Diablo assistance. [GM catalog](worldbuilding.md#destard-spawners)
- [x] Complete the three campaign dungeons, Hythloth, Deceit, and Destard.
- [x] Complete Covetous.
- [x] Add Shame’s level 20–40 GM spawners, mining clues, and pirate expedition. [Shame spawners and route](worldbuilding.md#shame)
- [x] Populate Wrong as an optional level 50–60 dungeon. The saved world has 41 ordinary spawners and both named encounters. [Wrong](worldbuilding.md#wrong)
- [x] Populate the Solen Hive with level 40–49 encounters, a lower-level spiderling pocket, and two level-50 boss chambers. [Spawn coverage](spawn-coverage.md#britannia-spots)
- [ ] Add ordinary post-Diablo routes from level 65 onward and a level 60–64 alternative to Destard. Give the late 40s and early 50s a less punishing alternative to the current dungeon routes, and reinforce the level 11–14 handoff out of Haven. [Spawn coverage](spawn-coverage.md#coverage-by-level)
- [ ] Verify sustained solo and small-party XP pacing across the populated routes. Record clear times, respawn waits, and travel between pulls at the current population density.
- [ ] Decide which static closed rooms in Old Haven need interaction teleporters. Survey the room pairs in game and establish a usable return route for each.
- [ ] Continue optional regional and virtue stories. The archived notes cover the graveyard cult correspondence, Hythloth captives, and an expedition in Wrong. Tie each authored discovery to the journal.
- [x] Group earned journal entries by story, with companion chapters and their recorded discoveries. [Journal implementation](../shared/StoryJournal.cs)
- [ ] Extend the journal for linked discoveries and the illustrated principle and virtue index. Verify that cards and connections appear only when their source discoveries are earned.
- [ ] Decide the scope of authored regional events and any shared-dungeon party or reservation rules before writing their mechanics.

[Campaign details](campaign.md) · [Placement and authoring](worldbuilding.md)

## Combat, classes, and companions

- [x] Mechanically implement all eight player classes and their 240 talents in the supported learned PvE contexts.
- [x] Provide talent icons, active-skill audiovisuals, and pet counters for the Necromancer, Druid, and Warlock.
- [x] Add Druid summon behavior and mine path recovery, a dockable companion vitals window, retreat catch-up, and Wolfgang’s starter armour.
- [ ] Finish the UO monster spell conversion in bounded creature cohorts. Check charge-up, projectile lifetime, valid targets, visible effects, and dismissal or cleanup through reload. Verify wild and revived forms together, retaining explicitly authored ally-healer roles.
- [ ] Run the full Human, Elf, and Gargoyle racial play pass. Record any unavailable racial or unsupported interaction, including flight speed, detection, mana, resistances, Imbuing caps, and ranged wounds.
- [x] Deliver Wolfgang’s Justice story, Merydwen’s search for Derane, and Nightwind’s farewell to Vael. [Companion stories](companion-stories.md)
- [ ] Write and build Celeste’s audience in Trinsic and the recovery of Zevior’s expedition book. [Celeste](companion-stories.md#celeste) · [Zevior](companion-stories.md#zevior)
- [ ] Re-qualify the class release evidence when the testing scope is agreed. The current class roadmap still carries source digests from the previous qualification.

[Class rules](classes.md) · [Historical decisions and evidence](README.md#historical-records)

## Equipment, professions, and tuning

- [x] Add ten crafting and three gathering progression paths through 120, the profession and class wardrobe flows, public facilities, and the equipment lifecycle.
- [x] Add treasure-expedition rewards, Power Scrolls, insurance, escrow, and housing eligibility.
- [ ] **T49.** Complete remaining Set/Unique effects and availability. Work through the live readiness and delivery reports. Close each item only after appearance, acquisition, identification, equipment effects, trade/storage, upkeep, death/recovery, and save/reload are covered or explicitly scoped out.
- [ ] Decide the deferred exotic recipes, private workshop access, and remaining charged or crafted skill delivery before widening those systems.
- [ ] **T48.** Once the relevant progression and equipment paths are ready, run 30-minute outings across class, gear, and level bands. Record gold earned from kills, resale, and gathering, and spending on repair, consumables, crafting, defeat, gambling, and companions. Include vendor cloth resale loops and movement, recovery, and reload checks.

[Item rules](items-and-crafting.md) · [Readiness and effect reports](../tools/reference/README.md#items-and-professions)

## Local play

- [x] Provide a local launcher with save-and-shutdown, a terminal workflow, and separate installed/test runtimes.
- [ ] Decide package sources, supported platforms, and first-run account and setup steps for the distributable launcher. Cover local play and saved community server addresses.
- [x] Provide optional OpenRouter and Ollama conversations, with private continuity scoped to character, world, and speaker. Authored dialogue advances quests and changes companion arrangements. [Launcher AI settings](local-development.md#launcher-configuration-and-ai-practice)
- [x] Add authored text IDs, localized reading windows, launcher language selection, and speech controls. [Authoring guide](local-development.md#authored-dialogue-and-reading)
- [ ] Revise the first-pass dialogue and write short second-person narrator observations. Localize the approved scripts in English, German, and Japanese and record the matching audio.

[Local workflow](local-development.md)
