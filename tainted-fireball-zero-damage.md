# Tainted Fire Ball — zero-damage post-mortem (Warlock succubus vs dungeon encounter mobs)

**Audience:** Ninereeds / downstream agents (Sol). **Status:** fixed + verified
(live playtest on dungeon Wrong ogres + the full pirate expedition). Branch
`fix/tainted-fireball-damage`, commit `c45b8106`.

This document is symptom-first. Read it before touching the Tainted Fire Ball
delivery path or `PreparedMonsterNativeDamage`.

---

## 1. Symptom (what the player saw)

The Warlock's `WarlockTaintedBody` ("succubus") pet's **Tainted Fire Ball**
visibly flies and bursts, but deals **no damage** to dungeon mobs — the ogres and
others in dungeon **Wrong**. There was **no exception and no fault** in the
server log: a completely *silent* zero.

The player's first report was "it worked for a while, then broke right after I
fought the pirate ghosts in Shame, and it's been broken ever since." That
temporal story turned out to be a **red herring** — see §4.

## 2. Where damage is actually decided (the pipeline)

```
TaintedFireBallMissiles.Explode
  → per candidate: Candidate() + DruidTornado.InPulse(...)
  → RequireOrdinaryRecipient(...)                 // admission gate
  → SourceDamageAreas.Recipient(...)              // area filter → recipients[]
  → TaintedFireBallHit.DeliverQualified(...)
  → NpcFireSpellHit.Deliver(...) → NpcElementSpellHit.Deliver(...)
  → NpcElementSpellHit.Require(...)               // calls PreparedMonsterNativeDamage.RequireIncoming
  → PreparedMonsterDamage.ReleaseMissile(...) → CommitQualified(...)
        // writes HP only if packet.Total256 > 0
```

Two silent gates sit on this path: the **admission guard**
(`PreparedMonsterNativeDamage.RequireBaseModifiers`, reached via
`NpcElementSpellHit.Require → RequireIncoming`) and the **area filter**
(`SourceDamageAreas.Recipient`).

## 3. Why Ninereeds' patch (`c8c2e9fb`) failed — and what it caused

The *original* failure was a **loud** `NotSupportedException`
("This recipient's native incoming damage modifier needs an ordered adapter."),
thrown in `PreparedMonsterNativeDamage.RequireBaseModifiers` whenever the blast
landed on a target whose `Damage` override was not the exact base one. To the
player this surfaced as the projectile **suspending / faulting** mid-flight.

Ninereeds' patch attacked that symptom **in the wrong layer**:

- It wrapped `Explode`'s per-recipient call in `TryRequireOrdinaryRecipient`
  (a `try/catch`) so a failing recipient is silently **skipped** instead of
  throwing, and
- added a named `expeditionShame` admission guard.

**Why it failed:** the throw was the *guard telling the truth* — the recipient
genuinely was not admitted. Catching-and-skipping it did **not** admit the
recipient; it only **converted a loud fault into a silent zero-damage**. The
projectile stopped faulting (so it *looked* fixed), while the target still took
no damage. It also mis-framed the cause as "the blast aborts on an unadapted
*bystander*", and its harness even **locked that wrong refusal in as expected
behaviour**.

> **Rule:** a fix that quiets an exception without fixing the guard is not a fix.
> It just hides the failure.

## 4. The actual root cause

`PreparedMonsterNativeDamage.RequireBaseModifiers` admits a `Damage` recipient
only if its override is the exact `EncounterCreature.Damage` (`encounterBase`)
or one of a few **named** cases (`ordinaryShame`, `expeditionShame`, demon/ninja
guards):

```csharp
bool encounterBase = method==typeof(EncounterCreature) && target is not (NinjaLowEncounter or NinjaHighEncounter);
...
if (... || method!=typeof(BaseCreature) && !demonGuard && !ordinaryShame && !encounterBase && !expeditionShame)
    throw new NotSupportedException("This recipient's native incoming damage modifier needs an ordered adapter.");
```

Dungeon Wrong's ogres are **`Sanctuary.WrongEncounter`** — an `EncounterCreature`
**subclass that overrides `Damage`** (to re-suppress its sealed Goegork-mage
role). Because `method == typeof(WrongEncounter)`, not `typeof(EncounterCreature)`,
it fell through **every** guard → `NotSupportedException` → (post-Ninereeds)
silently skipped → **0 damage**.

**Evidence** — a probe launching a real fireball at each type:

| recipient | `RequireOrdinaryRecipient` | `SourceDamageAreas.Recipient` | life lost |
|---|---|---|---|
| `WrongEncounter` (dungeon-Wrong ogre) | throw | true | **0** |
| vanilla `Ogre` (unmapped `BaseCreature`) | throw | false | 0 |
| `GraveyardSkeleton` (plain `EncounterCreature`) | pass | true | 4046 |

So the zero was **keyed to the recipient TYPE**, and it reproduced on a **fresh
boot** — which **disproves** the "global latch set by the Shame fight" theory.
The Shame fight was a **coincidence** (or the point at which the player first
happened to fight Wrong encounter mobs); the real determinant is the type.

## 5. The fix (`c45b8106`, branch `fix/tainted-fireball-damage`)

Admit `WrongEncounter` in `RequireBaseModifiers`, mirroring the existing named
guards:

```csharp
// WrongEncounter's override only re-suppresses its sealed-mage role,
// which is Blessed and already excluded from hostile-area selection;
// every other role takes the plain EncounterCreature pass-through.
bool wrongEncounter = method==typeof(WrongEncounter) && target is WrongEncounter{WaitingMage:false};
```

- `src/Sanctuary.Content/PreparedMonsterNativeDamage.cs` — add the `wrongEncounter` guard.
- `src/Sanctuary.Content/WrongEncounter.cs` — `WaitingMage`: `private` → `internal`.
- `tests/Sanctuary.Integration/TaintedShameRecipientChecks.cs` — assert an
  ordinary Wrong-dungeon recipient is admitted + damaged + keeps NPC credit; keep
  the unadapted-bystander refusal via a genuinely unadapted role.

## 6. Verification

- **Build:** `Sanctuary.Content` + `Sanctuary.Integration` → 0 warnings / 0 errors.
- **Harness:** `tainted-shame-recipient-check`, `tainted-fireball-check`,
  `tainted-fireball-reload-check` → **passed** (boots 0,1,2).
  (`tainted-body-check` is a pre-existing, unrelated `Name`-assertion failure.)
- **Live:** player confirmed fireballs now damage the Wrong ogres + other mobs,
  and throughout the full pirate expedition.

## 7. Lessons for future agents

1. **Fix the guard, not the symptom.** Turning a thrown refusal into a
   `try/catch`-skip hides the failure and changes nothing about admission — you
   trade a loud fault for a silent zero.
2. **A guard that throws is telling you the truth.** `RequireBaseModifiers`
   throwing means "this recipient isn't safely handled here". Don't mute it;
   make the recipient actually safe.
3. **Beware per-type override guards.** An `== typeof(EncounterCreature)` check
   silently excludes *every subclass that overrides `Damage`*. When you see one,
   audit the subclasses (`WrongEncounter`, `DeceitEncounter`, …) — each needs an
   explicit decision, exactly like `ordinaryShame` / `expeditionShame`.
4. **"Worked, then broke after X" is evidence, but it can be coincidence.**
   Confirm with a fresh-boot reproduction before trusting a temporal story — the
   real determinant here was the recipient *type*, not the Shame fight.
5. **Verify the effect, not the absence of an error.** "No exception now" ≠
   "the feature works". The spec is "the mob loses life", not "nothing throws".
   The integration harness had locked in the wrong refusal as *expected*, so it
   stayed green while the feature was broken — a test that encodes the bug.
