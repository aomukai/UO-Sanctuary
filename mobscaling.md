# Mob Scaling

_Status: campaign bosses pinned, difficulty slope flipped, and the mob creator exports Markdown. Open items in §7._
_Last touched: 2026-11-30_

## TL;DR

- Sanctuary had **two difficulty systems that disagreed on the *direction* of scaling**. The
  D2-sourced native system raised monster HP with difficulty (correct); the hand-authored
  encounter system *lowered* it — the formula was **inverted**, i.e. a bug.
- We **flipped the encounter formula** so life rises with difficulty, and **pinned the three
  mandatory campaign bosses** to fixed, hand-set hit points — Leoric **4,000**, Lazarus
  **10,000**, Diablo **25,000** — all on **Normal**.
- Standing design rule: **campaign + overworld = Normal**; the post-Diablo world (Lost Lands,
  Malas, Ilshenar, …) = **outdoor Nightmare, dungeon Hell**. Super-uniques are handcrafted, not
  formula-driven. The three bosses follow this rule today. Campaign rosters and post-Diablo
  difficulty still need a separate pass (see §2.3).
- Longer term: monsters are *baked* from a UO→D2 mapping evaluated as
  `MonStats[equivalent] × MonLvl[level][difficulty]` into **hardcoded, hand-editable stat
  blocks** — no runtime autoscaling.

---

## How this surfaced

The trigger was the **Lazarus encounter** — but not the way you'd first guess. At first it was the
*opposite* of a pushover: Lazarus teleported away faster than you could fight him, so you could
never stay on him long enough to win. We retuned the ritual timing (§4.4) — pure numbers — and the
fight came alive. Which is exactly when the real problem walked in: with the room finally playable,
Lazarus folded like a normal mob. "Look in his general direction and he faints." A mandatory story
boss dropping faster than a trash pull sent us into the difficulty code, and everything below fell
out of that investigation.

Two things surfaced:

1. The difficulty axis was running **backwards** — on the encounter side, Nightmare/Hell made
   monsters *lighter* than Normal, not heavier (§2.2). Lazarus was tagged **Nightmare**, so the
   supposedly-harder boss was the *easier* one. The same inversion sits under the general "do
   monsters get easier at higher difficulty?" question (§1).
2. The mandatory bosses were riding that difficulty axis at all. They shouldn't — they are
   handcrafted set pieces, not difficulty-scaled content (§3.4).

With the encounter-creation path corrected, encounters authored from here on land at roughly the
difficulty you'd expect — which is what makes the rest of this document worth writing down.

The encounter itself — pentagram order, the bone-spirit read, ward/daemon timing — is documented
in [`docs/campaign.md`](docs/campaign.md). The fix and the reasoning are §3–§4.

---

## 1. The problem

Difficulty (Normal / Nightmare / Hell) is meant to make the same kind of monster *harder*. In D2,
Nightmare and Hell multiply HP by a large factor and raise resists, leech resistance, CC frames,
etc. Sanctuary was supposed to inherit that, but the encounter side did the opposite: an
equal-level elite on Nightmare/Hell came out with **less** HP than on Normal.

Two symptoms made it visible:

- Campaign bosses felt wrong. Lazarus (was set to Nightmare) and Diablo (was set to Hell) died
  faster and lighter than Leoric (Normal) — the *final* boss was the *squishiest*.
- The old formula lowered HP for harder versions of champions, minions, uniques, and super-uniques.
  Ordinary encounters had flat HP by difficulty. Native D2-derived variants used a different table.

## 2. What we found

### 2.1 Two systems, opposite directions

There are **two** monster-difficulty paths in the codebase:

| Path | Entry point | Difficulty mechanism | Direction |
|---|---|---|---|
| **Encounter** | `EncounterCreature` / `EncounterProfiles` / `MonsterBalance` (`monsters.json`) | `LifePermille(grade, champion, difficulty)` multiplies the level-keyed base | was **inverted** (falls with difficulty) |
| **Native / variant** | `CreatureProfiles` / `MonsterVariants` / `creature-difficulties.json` | Per-difficulty stat block sourced from D2 (`lifePolicy: SourceMaximum`, `players: 1`) | **correct** (rises with difficulty) |

The **native** side already did the right thing. Its per-difficulty life blocks come straight off
the pinned D2 commit (`45112569…`) and climb hard, e.g.:

| creature | Nightmare | Hell |
|---|---|---|
| GraveyardSkeleton | 559 | 4,227 |
| GraveyardZombie | 787 | 6,168 |
| Mummy | 1,115 | 7,688 |
| RottingCorpse | 1,504 | 8,410 |

### 2.2 The inverted formula (the bug)

`EncounterProfiles.LifePermille` — **before**:

```csharp
EncounterGrade.Ordinary                                => 1000,
EncounterGrade.Minion                                  => 2000 - index * 250,   // 2000, 1750, 1500
EncounterGrade.Unique or EncounterGrade.SuperUnique    => new[] { 4000, 3000, 2000 }[index],
_ => champion switch { ChampionKind.Berserker => new[] { 750, 625, 500 }[index],
    ChampionKind.Possessed => 6000 - index * 1000, _ => 3000 - index * 500 }
```

Every elite grade **decreased** with difficulty. A SuperUnique was ×4 on Normal, ×3 on Nightmare,
and ×2 on Hell. An equal-level elite got lighter at higher difficulty. D2's native variants
combine different per-difficulty multipliers with different levels, so the ratio varies by creature.

### 2.3 Where difficulty applies today

The frontier roster is **hardcoded Normal**:

```csharp
// FrontierEncounter.cs:115
const MonsterDifficulty difficulty = MonsterDifficulty.Normal;
```

Hythloth uses Normal. Deceit still spawns its authored roster and Lazarus's guardians at
Nightmare. Destard still spawns its authored roster at Hell. The Trammel spawn hook also assigns
these difficulties to eligible native mobs in Deceit and Destard. In an arena it uses that arena's
setting. [Encounter rosters](docs/worldbuilding.md#spawners) · [Native spawn hook](src/Sanctuary.Content/BritanniaCampaign.cs)

Post-Diablo outdoor Nightmare and dungeon Hell are design targets. The facet difficulty catalogue
defaults to an empty list, and the regional monster spawn hook covers Trammel. GM placement can
still opt eligible monsters into a higher difficulty individually. [Facet catalogue](data/Sanctuary/Balance/facet-difficulties.json) · [Variant placement](src/Sanctuary.Content/MonsterVariants.cs)

### 2.4 Consequence

The old multipliers explain the relative boss HP. At the current fixed players-5 setting, the
old stat ranges imply about **11.9–12.5k Leoric**, **7.4–7.6k Lazarus**, and **6.4–6.7k Diablo**.
These are reconstructible ranges from the pre-fix formula and level rows. An individual playtest's
effective health also depends on damage type and, for Lazarus, the seal wards.

---

## 3. What we decided (and why)

1. **Difficulty should raise HP.** The encounter formula now raises life at each step.
   Encounter resistances come from the roster and its modifiers. Some champion damage and rating
   bonuses decrease with difficulty, so the HP fix alone doesn't standardise overall difficulty.
2. **Campaign + overworld = Normal.** The campaign is the only *mandatory / prescribed* content;
   it's tuned so a ~lvl-60 character beats the story and unlocks the rest of the world.
3. **Post-Diablo world = Nightmare outdoors, Hell in dungeons.** Lost Lands, Malas, Ilshenar, etc.
   Harder, but optional — a difficulty *step*, gated behind the story.
4. **Campaign bosses are pinned to fixed HP and Normal difficulty.** They are handcrafted set
   pieces, not difficulty-scaled content. Their *other* stats (damage, defense, resists, leech)
   stay on the Normal profile.
5. **Handcrafted placement, not autoscaling.** Mob identity is `base + level + difficulty`, but
   that is resolved by a **bake-time generator** (see §6) into concrete, **hand-editable** blocks.
   Runtime just reads the block. Feel is authored; numbers are generated.
6. **Super-uniques are handcrafted.** They step outside the generator and are set by hand (like
   the campaign bosses).

---

## 4. What we changed

### 4.1 Flipped `LifePermille`

`src/Sanctuary.Content/EncounterProfiles.cs` — **after**:

```csharp
// Higher difficulty = more life (D2-style; matches the native SourceMaximum side).
// Normal is the anchor; NM ~= x1.5, Hell ~= x2.
EncounterGrade.Ordinary                             => 1000 + index * 500,   // 1000, 1500, 2000
EncounterGrade.Minion                               => 2000 + index * 1000,  // 2000, 3000, 4000
EncounterGrade.Unique or EncounterGrade.SuperUnique  => 4000 + index * 2000,  // 4000, 6000, 8000
_ => champion switch { ChampionKind.Berserker => 750 + index * 375,           // 750, 1125, 1500
    ChampionKind.Possessed => 6000 + index * 3000, _ => 3000 + index * 1500 } // 6000,9000,12000 / 3000,4500,6000
```

Now every grade rises with difficulty. Normal is unchanged (the anchor); Nightmare ≈ ×1.5, Hell ≈
×2. (Deliberately moderate — the native side is steeper; easy to steepen later.)

At the same level and player setting, the new multipliers double Lazarus's Nightmare bodyguard
HP and raise his summoned guardians' HP by 50%. Ordinary authored encounters in Hell Destard
also have twice their old HP. The native variants already use their own HP table.

### 4.2 Pinned the campaign bosses

`src/Sanctuary.Content/CampaignArenas.cs`:

- The `Arena` record gained an optional `vitalLife` (default 0 = "use the computed profile life").
- Each of the three arenas sets it, and the difficulty was set to `Normal`:
  - Hythloth / **Leoric** — `vitalLife: 4000`
  - Deceit / **Lazarus** — `vitalLife: 10000`
  - Destard / **Diablo** — `vitalLife: 25000`
- A lookup `CampaignArenas.VitalLife(profileId)` exposes it.
- `CampaignBoss` overrides the life hook to use it:

```csharp
// The mandatory campaign bosses have fixed hit points; every other stat (damage, resists, leech) stays Normal.
protected override int AdjustEncounterLife(int life) =>
    CampaignArenas.VitalLife(Dungeon.Id) is var vital && vital > 0 ? vital : life;
```

`AdjustEncounterLife` (defined on `EncounterCreature`) feeds the whole life pipeline in both the
spawn and load paths, so the pin survives restarts. Non-campaign encounter creatures
(`VitalLife == 0`) are unaffected.

### 4.3 Campaign boss final numbers

| Boss | Archetype | Level | HP | Notes |
|---|---|---|---|---|
| Leoric | Tank | 40 | **4,000** | defense ~720, melee 12–36 |
| Lazarus | Caster | 55 | **10,000** | ritual summoner |
| Diablo | Caster | 65 | **25,000** | final boss (was the squishiest — now the chunkiest) |

Only hit points are pinned. The bosses use their authored per-level attack and defense stats and
their roster resistances. Switching difficulty to Normal can also affect systems that read the
target's difficulty, such as weapon leech and crowd control.

> Migration note: because Lazarus and Diablo changed difficulty (Nightmare/Hell → Normal), their
> stored bosses no longer match the arena. On load they are discarded and their replacements spawn
> on the next arena activation. Leoric's difficulty is unchanged. The restore path reapplies his
> 4,000 HP maximum and carries over his remaining health, up to the new maximum. An idle reset
> clears the encounter so the next attempt starts at full health.

---

### 4.4 The Lazarus teleport timing (numbers only)

Separately from the difficulty fix, the encounter's *rhythm* was retuned — pure number-tweaking,
no new mechanic. The ritual loop was:

> teleport to the next pentagram → summon a guardian **4 s** later → teleport again **18 s** from landing

In a mausoleum this size that left almost no window: by the time you crossed from the landing the
guardian was already up, and once it died you had a second or two on the boss before he vanished —
so a fight could turn into hours of chasing.

The first retune set both deadlines from the landing time, leaving 10 seconds after the summon.
[`ArchbishopLazarus.cs`](src/Sanctuary.Content/ArchbishopLazarus.cs) now starts the 30-second travel
countdown when the guardian actually appears, even if the summon is delayed.

So the loop becomes: teleport → summon **20 s** later → move on **30 s** after that. That's the
window to chase him down, land damage, kill the fresh guardian, and land *more* damage — before he
relocates. Still a long fight (he has the HP for it), but now doable.

### 4.5 Afterwards: the archbishop's surprising lightheadedness

The timing fix is what made the lightness *visible*. Before it, Lazarus never folded at all — he
teleported away before you could put damage on him, so the encounter was unplayable rather than
easy. Once he could actually be fought, he folded like a normal mob — "look in his general
direction and he faints." That wasn't a timing problem; it was the scaling problem underneath
(§2). The inverted formula, the bosses riding an axis they shouldn't, and the hand-pinned HP above
are what came out the other end.

---

## 5. D2 reference (Normal, 1 player)

The D2 act bosses, for calibration (from the pinned 1.13 tables):

| Boss | Level | Normal HP |
|---|---|---|
| Andariel | 12 | 1,024 |
| Duriel | 22 | 3,995 |
| Mephisto | 26 | 6,036 |
| Diablo | 40 | 13,818 |
| Baal | 60 | 26,484 |

Duriel has about 3.9 times Andariel's HP. The later steps range from about 1.5 to 2.3 times the
previous boss. Using the checked-in source pin and the expansion columns in `MonLvl`, Diablo's
Nightmare and Hell rows evaluate to **90,749 / 113,812 HP**, and Baal's to **117,596 / 493,701 HP**.
[Source pins](data/Sanctuary/Balance/sources.json)

Leoric is close to Duriel, Lazarus sits between Mephisto and Diablo, and Sanctuary's Diablo sits
near Baal. Sanctuary's figures are tuned for the mandatory campaign.

---

## 6. The mapping model (target state)

Mobs are **native UO creatures** (Ronin, Succubus, …). Each maps to a **D2 equivalent**, and the
actual stats are *retrieved* as:

```
stats = MonStats[equivalent] × MonLvl[level][difficulty]
```

- `MonStats[equivalent]` — the monster's **shape**: base HP, AC, resists, attack damage, attack
  rating, block, drain. Chosen by the UO→D2 mapping.
- `MonLvl[level]` — the per-level scalar row (HP / AC / AR / damage / XP).
- `[difficulty]` — which column (Normal / NM / Hell).

HP, defense, attack rating, damage, and XP use the matching level factor. Resistances, block, and
drain come directly from the difficulty-specific monster row. The editor uses maximum HP, matching
the native variant catalogue's `SourceMaximum` convention.

Examples already in `creature-difficulties.json`:

| UO mob | D2 equivalent | NM (level / HP) | Hell (level / HP) |
|---|---|---|---|
| `Server.Mobiles.Ronin` | `cr_lancer5` (FleshLancer) | 53 / 1,270 | 84 / 6,977 |
| `Server.Mobiles.Succubus` | `succubus3` (StygianHarlot) | 62 / 1,270 | 83 / 5,356 |

**Where the role axis lives.** The mob creator uses the reviewed family mapping. A lancer and
a succubus inherit different starting stats from their counterparts. Relative DPS still depends
on attack speed, targeting, and spells. The runtime encounter archetype catalogue is a separate
system, so a native creature and an authored encounter at the same level can have very different HP.

**The generator.** The retrieval is a **bake-time** step, not runtime. The flow:

```
request (mob + difficulty) → generator evaluates MonStats × MonLvl[level][difficulty]
    → emits a concrete stat block → lands in the spawner / catalog
    → hand-editable → runtime reads it dumb
```

Spawners today are `Spawner` subclasses (e.g. `SolenLow`/`SolenHigh` in `SolenHivePopulation.cs`)
plus `data/Sanctuary/*-spawns.json`; the stat catalogs live in `data/Sanctuary/Balance/` and are
produced by the Python generators in `tools/`. The original pinned inputs can be kept in the local
research cache. The editor uses the checked-in projections.

The generator can only supply D2's **shape**. Whether a given mob is *fun* — e.g. a level-20 stun
mob that turns out to be brutal despite being a lowbie — is an **encounter-design** judgement, so
the baked block is nudged by hand. Numbers generated, feel authored.

---

## 7. Open questions / TBD

- **Spawner schema** — the exact request format (mob id, role, level, difficulty, count, respawn)
  so spawner requests are unambiguous.
- **Difficulty steepness** — encounter HP is ×1.5 on Nightmare and ×2 on Hell relative to Normal
  at the same level. Native HP ratios vary with counterpart and level. Revisit after playtesting.
- **Regional difficulty** — decide how to retune existing Deceit and Destard rosters and how to
  populate optional facets at the proposed difficulty settings.
- **Per-boss escalation curve** — the trio is flat (~4k/10k/25k with only base differences). If we
  want D2-style act-to-act ramp, the bosses need a per-boss curve rather than Normal alone.

---

## 8. Tooling idea: the mob creator

Authoring mobs by hand is the wrong shape — one file per mob doesn't scale, and the values we just
made *retrievable* (§6) shouldn't be typed from memory. Proposal: a **mob creator** that turns the
generator into an interactive authoring step and emits a **mob sheet** (markdown).

Fields:

| Field | Input | Source |
|---|---|---|
| **Name** | free text | authored |
| **Base mob** | dropdown | UO→D2 catalogue (sets the "equivalent") |
| **Level** | number | authored |
| **Difficulty** | dropdown (Normal / Nightmare / Hell) | authored |
| **Skills / spells** | multi-select dropdown | the per-school spell lists |
| **Custom ability** | free text | authored (freeform) |

Two things make it worth building:

- **"Add monster"** — keep appending mobs to one document, so a whole **spawn plan** comes out as a
  *single* file instead of ten files for ten mobs.
- **Pulldowns where retrieval applies, free text where authorship applies.** Base mob / difficulty /
  skills come from the catalogue (consistent, generated); name and custom abilities are typed
  (handcrafted). That's the §6 split — generated numbers, authored feel — expressed as a UI.

Output: one markdown mob sheet per spawn plan (N mobs in one document), which then feeds the
spawner schema in §7.

Run `./dev mob-creator` to draft a spawn plan. The editor uses the reviewed family mapping and
exports editable Markdown with a JSON stat block per mob. The sheet can be handed off for spawner
implementation once the encounter is designed. [Usage](docs/worldbuilding.md#draft-a-spawn-plan)
