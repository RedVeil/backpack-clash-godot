# G12 — Persistent run saves and interrupted battle recovery

The main scene opens on **Continue Run**, **New Run** and **Quit**. Continue shows the saved round and record. A completed run reopens its final results. New Run uses a fresh procedural seed and instance ID. It asks for confirmation before replacing unfinished or unreadable progress.

**Escape** pauses normal play. Resume preserves the previous pause state. Save and return to menu and Quit to desktop attempt a flush first. When that flush fails, a dialog offers **Retry Save**, **Proceed Without Saving**, or **Cancel**. Proceeding discards in-memory changes since the last durable checkpoint; cancel restores the pause or start menu. A recovered fight opens paused. Use **Resume**, Space, Step or Finish Battle. Inspecting results and reopening the card have no economic effect.

## Schema 1

The simulation's `Saves/` directory owns the format. `RunSaveJson` uses G11 canonical JSON, with a SHA-256 checksum over the complete `Run` payload. Each file has a 4 MiB limit and uses UTF-8. Re-encoding must match exactly, including field names and order. The checksum detects accidental damage.

| Record | Stored values |
| --- | --- |
| `RunSave` | Schema, original G11 instance GUID, key, canonical Mulberry32 seed, G10 phase, round, wins, losses, completion flag and end reason, player city, free land credits, ordered shop catalogue and sorted unique encountered content IDs |
| `CitySnapshot` | G11 rules including configuration fingerprint, simulation, combat and map versions. Gold, next ID, starting tile count, seed, dimensions, neutral width, complete terrain, ownership and purchased count. Ordered building IDs, current specialized kinds, origins, rotation, scar and lock flags |
| `SavedEncounter` | Commitment ID, instance, pre-settlement round and record, derived battle seed, both locked cities, opponent source, content ID when available, diagnostic, G11 occurrence key and completed tick count |
| `RoundSettlement` and `SavedResult` | Settled round, stipend, next gold, changed scars, recovered IDs, owned tiles, outcome, remaining gold, loot and digest of the complete G09 result. Replay reconstructs the statistics and final inspection field |

Build accepts unlocked purchases and temporarily blocked outputs. Validation reconstructs occupied cells and rigid outputs from the catalogue. It checks building order and IDs, specialization, construction, ownership, overlap, resources, phase and counters. Regenerating the initial map checks that the keep and starting land match the seed. Only purchases and legal clearings may change that terrain. Committed cities also pass deployment checks and G07 preparation.

## Files and publication

Godot resolves `user://saves/` once. The .NET store has memory and directory implementations. The G11 library remains in `user://opponents/v1/`. Reading a run needs no snapshot lookup or library repair.

| File | Role |
| --- | --- |
| `active-run.json` | Authoritative publication point. A valid active file wins even if a newer backup was staged. |
| `active-run.backup.json` | Previous validated state within a phase. At each change of run, round or phase, stage the new state here first so fallback cannot reopen a committed build or replay a published settlement. |
| `active-run.previous.json` | Prior known-good file archived at a boundary for diagnosis. Automatic recovery never reads this file. |
| `*.damaged`, `*.tmp` | Original data retained on repair or confirmed replacement where possible, and unique staging files. Loading ignores both. |

There is one synchronous writer. Each changed payload is decoded and validated before replacement. The writer rejects backward phase or tick transitions and changed encounters. It uses cached validated bytes for the backup, never unchecked active bytes. Each file is written to a unique sibling, flushed to disk, closed and atomically renamed. The active rename comes last. If interrupted earlier, the old active remains authoritative. If active is missing or damaged, the menu reports recovery from the verified backup. A temporarily unreadable active file is not treated as damaged: loading keeps the primary intact, does not fall back to backup, and offers **Retry** on the start menu. Before rotating that sole good copy, the next flush repairs active. Identical saves skip replacement.

## Autosave and interruption points

| Point of interruption | Recovery behavior |
| --- | --- |
| Creation or editing | New runs save before entering the builder. Successful placement, movement, upgrade, purchase or clearing triggers an immediate save. Invalid commands, previews, selection, hovering and camera input do not trigger saves. |
| Selection or preparation | G10 evaluates the locked candidate and G07 prepares both sides. The previous build is still valid until the commitment is published. No occurrence has been written. |
| After commitment, before or during recording | Continue restores the exact locked pair and retries the same player occurrence keyed by instance and round. The append-only G11 store can reuse a body left by an interrupted write. |
| After recording, before Battle | The same occurrence is already indexed. The coordinator can call the idempotent recorder and proceed directly to BeginBattle. Recovery never issues CommitCity or selects again. |
| Playback | Battle saves at start, every 1.5 seconds of active playback, on pause, return and normal close. A crash can lose time since the last checkpoint. The embedded opponent remains available if the library changes or disappears. |
| During settlement | A durable Battle or Committed file replays from the original resources. The exact G09 result can settle once. A durable Settled file already includes the award. |
| Viewing results or a final summary | Replay verifies the result digest and compares G10's calculation on the original city with the saved ledger. Restore publishes the saved counters, gold, buildings and settlement unchanged. Draws count as losses. |
| Continue or restart | The coordinator persists the next build before switching screens. A failed transition leaves the results available to retry. A completed run starts a fresh instance. G11 occurrences remain available. |

`BattleReconstruction` creates a fresh commitment bound to G07's player clone, configuration and prepared territory. It advances the usual single-use guard through BeginBattle and runs `BattleSession.AdvanceTick` to the bounded saved tick. Early completion rejects the file. Settled recovery consumes the settlement guard without submitting a second result. G09 reconstructs unit state, targeting memory, movement budgets, health, cooldowns, production, resources and navigation revisions. G09a attaches after replay, so historical cosmetic events never reach the renderer. The file contains no nodes, camera, resolver or navigation buffers, live sessions or frame history.

## Failures and compatibility

- Save errors appear on screen. Build edits remain in memory. The next edit, pause, return or exit can retry a flush. A failed commitment leaves the builder intact and writes no occurrence. A failed Battle write starts paused with the durable commitment available. Playback retries at the checkpoint interval.
- Failed settlement writes retain the exact in-memory result. Continue still requires a successful flush. Return, quit and window close prompt when a flush fails instead of discarding progress silently. G11 recording failures retain G11's warning and best-effort behavior. A storage failure confined to the opponent library can lose that recording without blocking run progression.
- Transient read or permission errors on the active file block automatic backup recovery and repair until the player explicitly replaces the slot or storage becomes readable again.
- Missing or corrupt files disable Continue when no safe copy exists. An unsupported schema or incompatible rules stop loading without falling back to an older configuration. The player can explicitly confirm a replacement. No files change merely by opening the start menu.
- Future incompatible changes require a schema or rules version bump. A migration must explicitly recognize its source, preserve the original, validate the converted data and prove deterministic replay and settlement parity before publication. Schema 1 performs no conversion or rebalancing.
- Debug previews, library overrides and sandbox fights use separate sessions. Debug map generation flushes the normal run first and opens a temporary map. Escape from that builder can discard it. Sandbox Escape retains its preview behavior.

## Verification

Run from the repository root with .NET 8 and Godot 4.6 .NET. The Linux smoke loop uses a fresh data directory per viewport. The G12 scene additionally isolates its files under `user://g12-check/`.

```bash
set -e
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet test BackpackClash.sln -c Release --no-build --filter FullyQualifiedName~RunRecoveryTests
dotnet build backpack-clash/BackpackClash.csproj -c Release
dotnet build backpack-clash/BackpackClash.csproj -c Debug
for size in 1280x720 1600x900 1920x1080; do
  export BC_LAYOUT_VIEWPORT="$size"
  export XDG_DATA_HOME="$(mktemp -d)"
  for scene in UiLayoutCheck BattlefieldPreviewLayoutCheck RunProgressionCheck OpponentLibraryCheck; do
    godot --headless --path backpack-clash --fixed-fps 30 "res://scenes/$scene.tscn"
  done
  godot --headless --path backpack-clash --fixed-fps 30 res://scenes/OpponentLibraryCheck.tscn -- reload
  for step in build battle results continue; do
    godot --headless --path backpack-clash --fixed-fps 30 res://scenes/RunRecoveryCheck.tscn -- "$step"
  done
  for step in close-build close-build-retry close-battle; do
    godot --headless --path backpack-clash --fixed-fps 30 res://scenes/RunSaveFailureCheck.tscn -- "$step"
  done
done
```

The four recovery processes compare a digest of the full in-memory save before and after each exit. They exercise city edits, pause, resume, real combat, results inspection, single payment, continuation, cancellation and confirmed replacement with a readable opponent recording. `RunSaveFailureCheck` drives failed window-close prompts during active city building and battle playback, covering retry, cancel, confirmed exit and a successful retry that publishes before quit. Standalone tests also compare remaining frame digests, navigation masks and a complete military run with repeated restarts against uninterrupted play.

## Limits

One local process owns the slot. There is no concurrent-writer coordination, authentication or cloud synchronization. File durability depends on the platform's rename and flush guarantees. A damaged active file can lose one additional same-phase change. Replay time grows with the saved tick and takes place during load. Camera, playback speed, selection and results-card visibility reset on reopening.
