# Architecture contracts

Three load-bearing invariants in the content assembly are easy to break silently, because the C#
compiler cannot see across the reflection-based load lifecycle or the persistence ordering. Each
is now guarded by a static check under `tools/architecture_contracts.py`, exercised by the
`tests/test_*.py` files named below. The checks are textual (no C# parser), so this document also
records what is *verified* in source versus what is a *hypothesis*.

Run them with the rest of the suite:

```sh
python3 -m pytest -p no:cacheprovider -q tests
```

## 1. Configure wires; it does not read the world

`AssemblyHandler.Invoke` collects every `public static` parameterless `Configure` and runs them
sorted by `[CallPriority]` (`CallPriorityComparer`; default **50**) during `Main.Configure`
(`upstream/ModernUO/Projects/Server/Main.cs`). The lifecycle order is:

```
ConfigurePrompts -> Configure -> TileMatrixLoader / LoadRegions / World.Load -> Initialize -> EventSink.ServerStarted
```

So at `Configure` time the world does not exist and no save has been read. A world read there
silently sees an empty world; the same read works by accident later and hides the mistake.

**Contract.** A `Configure` method may assign hooks and create stores, but must not read
`World.Mobiles` / `World.Items` / `World.FindMobile` / `World.FindItem` / `World.Load`, must not
dereference another store's `Profiles`, and must not invoke a hook directly. World work belongs in
an `Initialize` or `ServerStarted` handler.

**Verified.** A scan of all 290 `Configure` methods in `src/Sanctuary.Content` finds **zero**
top-level occurrences. The recurring pattern is a one-line wiring method that defers to a named
handler:

```csharp
public static void Configure() => EventSink.ServerStarted += Install;
internal static void Install() { var residents = World.Mobiles.Values; ... }
```

**Chosen over the alternative.** The task is not to relocate code but to keep it from regressing,
so the guard is a test (`tests/test_configure_wiring.py`), not a rewrite. The extractor understands
both `{ ... }` and `=> expr;` bodies and strips nested blocks and lambda bodies, so a world read
inside a `ServerStarted` lambda is correctly treated as deferred. The earlier worry that
expression-bodied `Configure` methods hid world reads was a bug in a naive extractor, not in the
source: the brace matcher had grabbed the *next* method's body.

## 2. Stores do not read each other during Deserialize

There are **134** `GenericPersistence` stores in the content assembly, not 53. They deserialize in
priority order (`PersistenceComparer.Compare`), and equal priorities are broken by
`GetHashCode()`, which is runtime-identity dependent — the comment says "alphabetically" but the
code does not sort by name. `Deserialize` therefore cannot rely on another store being loaded, but
`PostDeserialize` can: `World.PostDeserializeAll` runs after every `Deserialize` has returned.

**Contract.** No store may read another store's `Profiles` (directly or through a same-file helper)
while deserializing. Cross-store reads are only valid from `PostDeserialize`.

**Verified.**

- **Zero** cross-store reads are reachable from any `Deserialize` (`tests/test_persistence_contract.py`).
- Cross-store reads appear only in `PostDeserialize`, and every reader has a *higher* priority than
  its target — except one, below. The heavy readers are the stores that fix up character state:
  `SkillBindings` (101), `WardrobeEquipment` (130), `EarnedTitleProfiles` (132), `AssassinBuffProfiles`
  (150), `CloakProfiles` (151), `VenomProfiles` (152), `DruidFormProfiles` (176), and the other hex /
  form effect stores, all reading `CharacterProfiles` (100).

**Legitimate exception.** `CharacterProfiles.PostDeserialize` (100) calls
`ClassGear.Profiles.Prune()` (`GearProfiles`, 110), which runs *before* `GearProfiles.PostDeserialize`.
This is safe: `PostDeserializeAll` runs after all deserialization, `Prune` is idempotent, and
`GearProfiles.PostDeserialize` prunes again. It is recorded in
`POSTDESERIALIZE_REVERSE_ALLOWLIST` so an intentional exception must carry a reason.

**Chosen over the alternative.** The premise that priorities needed reassigning was checked first
and disproved: because every cross-store read happens after all `Deserialize` calls, load order is
not load-critical, and reassigning 134 priorities could not change a self-contained `Deserialize`.
Ties are safe for the same reason, and the test asserts directly that no two stores sharing a
priority depend on each other, so a tie can never become order-sensitive by accident.

**Hazard left as-is (worth knowing).** Save publishing is atomic — `World.WriteFiles` stages a
snapshot and `PublishSnapshot` renames `Saves.next` -> `Saves`, setting the old set aside — so there
is no torn save. But a single corrupt `.bin` is recovered by an **interactive** `ConsoleInputHandler`
prompt ("Skip this file and continue? (y/n): "); a non-interactive run throws `Deserialization failed.`
A headless server should supply a policy for that prompt; the guard cannot assert it today.

## 3. The discovery mask is full; new entries use the ordered axis

`StoryDiscoveries : ulong` (`shared/PortraitProtocol.cs`) uses the **64 bits exactly** — bit 63 is
`ZeviorDeparted`. The next discovery cannot be a new flag. The ordered axis already exists:
`StoryJournal.CompanionEntry : byte` (`shared/StoryJournal.cs`) starts at `Letter = 64`,
`DiscoveryCount = (int)CompanionEntry.VaelAtRest + 1` (104), and `CharacterProfiles.DiscoveryOrder`
has been persisted since save **v17**. The id space is deliberately partitioned: `0..63` are mask
bits, `64..255` are ordered companion events.

**Contract.** The ordered list is canonical; the 64-bit mask is a projection of it. A new discovery
is the next `CompanionEntry` id, not a new bit.

**Verified.**

- The mask occupies bits `0..63` with no gap; `CompanionEntry` ids are contiguous from `64`
  (`tests/test_story_discoveries.py`).
- The mask is still required: `CharacterProfiles.Serialize` writes `(ulong)BritainDiscoveries`, the
  `PortraitProtocol.BritainDiscoveries` wire kind (packet kind 6) is read by
  `patches/ClassicUO/0137-...patch` as a legacy one-byte value, and pre-v17 saves reconstruct the
  order via `StoryJournal.LegacyOrder(mask)`.

**Disproved hypothesis (recorded).** "Making `DiscoveryOrder` canonical needs a new save field, a
protocol change, or retirement of the 64-bit mask." None of that is true — the order is already
persisted and already canonical in practice. Retiring the mask would break the client patch's
legacy path and `LegacyOrder`, so the mask is kept as a derived projection. Escalation is purely a
width bump: when ids exceed 255, widen `CompanionEntry` from `byte` to `ushort` and bump the save
version — one migration, no second mask, no protocol change. The test fails at that threshold with
that instruction.

**Bug fixed.** `CharacterProfiles.ForgetDiscovery` cleared the mask bit but left the id in
`DiscoveryOrder`, so a forgotten discovery could resurface through `DiscoveryOrder` and `Rank`
(affecting `MercenaryCare` `CelesteWaiting` and `MerydwenQuestChecks`). It now removes the id too.
`StoryJournal.MaskFromOrder` / `ReconcileOrder` were added so the mask is derived from the order and
a legacy or partially migrated save is repaired on load; neither changes the serialized layout.

## Evidence freshness: stale is not failed

The evidence corpus under `tools/reference/` (1772 `*evidence*.json`) records the sources and
snapshots available when it was generated. `tools/reference/README.md` and `docs/roadmap.md` already
treat source digests from a previous qualification as expected history, so drift is a signal to
surface, not a failure to raise.

`tools/architecture_contracts.classify_evidence` reports one of:

| Status | Meaning |
| --- | --- |
| `failed` | the evidence self-reports `verified: false` |
| `stale` | a file it names has changed or vanished since qualification |
| `ok` | every in-repo reference verified |
| `unverifiable` | only external (D2R) references, snapshot counters, or no hashes |

Only files the evidence explicitly names are consulted, so an unrelated change cannot invalidate it.
`tests/test_evidence_freshness.py` pins the classifier with synthetic fixtures and asserts that no
corpus evidence self-reports failure; `stale` counts are informational.

## Verification limits

The C# cannot be compiled here — `.tools/dotnet/dotnet` points at a missing cache path and there is
no system `dotnet` — so the C# changes in `shared/StoryJournal.cs` and
`src/Sanctuary.Content/CharacterProfiles.cs` were reviewed statically, not built. The Python guards
and the full `pytest` suite run.
