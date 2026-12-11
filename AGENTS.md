# Agent instructions — UO-Sanctuary

## Workflow: every task is landable the moment it reports done

The failure mode (seen 2026-12-11): tasks pile up as branches + loose uncommitted WIP + a stale play shard, so nothing is deployable until a manual merge/build tangle — and an uncommitted fix (the monk gear null-guard) nearly got lost.

1. **One task = one branch off `main` = one PR.** Branch from `main`; never stack on an unmerged branch unless it is a *declared* dependency (say so in the report and the PR). Push the branch and open the PR **before** reporting done.
2. **"Done" = committed + PR open + `./dev build server` clean + effect probe green.** No task is done on a self-report alone: (a) everything committed — no loose WIP; (b) branch pushed + PR opened; (c) `./dev build server` = 0 warnings / 0 errors; (d) the task's effect probe passes; (e) the report names the **PR link + probe command/output + the exact affected file/mob set**. A build-clean commit that leaves the working tree dirty is *not* done.
3. **Never end a turn/task with a dirty working tree.** Half-finished work goes to a `wip/` branch or a draft PR — on-disk-only edits are one fault from gone. Commit as reflex; a WIP branch is fine, a dirty tree is not.
4. **Leave `main` deployable.** The play shard builds from `main`; return the repo to `main` after a task instead of camping on a WIP branch, and don't disturb the tree the shard is built from.
5. **Land in one action.** When PRs are green, a single step merges → `main` → builds → installs (server content installs on the next `./dev server` launch). Prefer that over manual branch juggling at playtest time.

## NPC dialogue portraits

When adding an NPC who speaks in the dialogue gump, generate a new portrait for that character. Their eyes should meet the player's gaze, even when their head is turned. Reuse the artwork when the same character returns later in their story. Give newly added trainers their own paintings too. See the [portrait asset guide](art/player-ui/npc-portrait-prompts.md) for paths and assignments.
