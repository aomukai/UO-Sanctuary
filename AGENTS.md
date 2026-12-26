# Agent instructions — UO-Sanctuary

## Fixes and features: push → merge → deploy locally in one task

**A request to fix or implement something includes merging and deploying that change.** This applies to Ninereeds, Hermes and other agents. Do not stop at an open PR, wait for a separate merge/deploy request, or call a branch build done. Respect explicit instructions to investigate only, hold deployment, or leave a PR for review.

1. **Start from current GitHub `main`.** One task, one branch, one PR. Declare any dependency; do not silently stack changes. Keep unrelated edits, engine submodule changes and player saves untouched.
2. **Verify the fix.** Build the affected components with zero warnings/errors and test the actual effect on fresh artifacts in an isolated environment. For persistence fixes, save and reload. Commit the task files only; push the branch to GitHub and open the PR against `main`.
3. **Merge that PR yourself** once the effect test and required checks pass. Use a merge commit (`gh pr merge <number> --merge --match-head-commit <tested-head-sha>`). Verify GitHub reports it merged. Never bypass checks or approvals, or merge unrelated PRs.
4. **Update the actual play checkout**, not just a temporary worktree. Return it to `main`, fetch and fast-forward only. Verify local `HEAD` equals GitHub `main` and includes the merge. Never reset or discard other work to make this succeed.
5. **Deploy from that updated local `main`.** With the affected game processes stopped, run `./dev build server`, `./dev build client`, or `./dev build all` as appropriate. Verify the launcher will use the new artifacts and repeat the effect check against the final build. Distinguish staged for next launch from already running. Do not interrupt a running game or launch a play session unasked. Documentation-only changes need a verified local sync, not a game rebuild.
6. **Report done only after verification.** Include the PR, merged/local revision, affected files or mobs, build and probe results, and what Andi can test. If blocked by permissions, checks, conflicts, an active game or a failed build, report the exact unfinished step and what is actually installed. Preserve unfinished work on a WIP branch or draft PR. Never report a pending deployment as complete.

## NPC dialogue portraits

When adding an NPC who speaks in the dialogue gump, generate a new portrait for that character. Their eyes should meet the player's gaze, even when their head is turned. Reuse the artwork when the same character returns later in their story. Give newly added trainers their own paintings too. See the [portrait asset guide](art/player-ui/npc-portrait-prompts.md) for paths and assignments.

## Frozen engine forks

`upstream/ModernUO` and `upstream/ClassicUO` are frozen Sanctuary forks (frozen 2026-12-26). The checked-in state of each submodule's `sanctuary-local` branch is the version the game runs; do not pull, merge or rebase upstream updates into them. Treat github.com/modernuo/ModernUO and github.com/ClassicUO/ClassicUO as archaeological reference only. Their commits — and the gitlinks `main` records — exist only in this checkout; no remote hosts them yet.
