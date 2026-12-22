# G11 — Local opponent library

> [G12](G12_SAVE_RECOVERY.md) moves recording into the coordinator after the commitment is durable. This page describes the original G11 milestone.

Press **Fight** in the builder. The result card identifies a **Recorded opponent**, **Scripted opponent** or **Mirror fallback**. The build, battle, results and continuation controls follow [G10](G10_RUN_PROGRESSION.md). Opponents persist across launches. Runs remain in memory.

## Commitment and capture

`RunBootstrap` creates a new run instance even when the player starts again with the same seed. The instance GUID is separate from the seed, G10 run key and battle seed. It filters recordings and never feeds the simulation RNG.

1. `RunCoordinator` supplies the opponent provider and recorder to `CommitCityCommand`. Evaluation locks a copy of the buildings, asks for a match and runs G07 preparation. No capture occurs during evaluation.
2. Successful execution binds the prepared cities, opponent metadata and one G09 session to `BattleCommitment`. The run remembers the opponent content ID. The recorder takes the player side of that exact preparation before `BeginBattle`, including for tick-zero results.
3. The run instance and round identify a single recording. The index rejects a repeated request from a retained build. G10's existing phase and session checks continue to guard playback and settlement. Neither the frame callback nor settlement writes snapshots.
4. Debug matches use `BattlefieldPreviewSession` and sandbox playback directly. They cannot settle a round or create an occurrence.

## Local schema and compatibility

The frozen TypeScript reference at `390d77e1672c2d4428c1c20a97e3fd40e81a805d` informs the full-map data, content deduplication, separate occurrences and bounded preparation retries. This is a Godot-local schema, version 1. Browser archives have a different format.

| Record | Contents |
| --- | --- |
| `CitySnapshot` | Schema, canonical configuration fingerprint, simulation version `prototype-0.3:godot-g10-v1`, combat rules, full-map generation version, gold, next building ID, starting tile count, immutable full map and ordered buildings. |
| `FullMap` | Seed, version, width, height, neutral width, complete row-major terrain including cleared cells, ownership codes for locked, starting and purchased tiles, and acquired count. Full-map cities have no parcels. |
| `SnapshotBuilding` | Stable ID, current kind including specialization, origin, rotation, scar and lock flags. The ordered array preserves G09 pulse order. `PlacedBuilding.Make` derives occupied cells, bounds and rigid output geometry from the current compatible catalogue. |
| `SnapshotOccurrence` | Source run instance or recipe name, player or scripted origin, source round, wins, losses, content ID, layout ID and a small summary of rules, building count and gold. |
| `OpponentInfo` | Source, selected content ID when available and fallback diagnostic. This belongs to the live commitment and stays outside city identity. |

The content ID is SHA-256 over the canonical JSON city. Multiple occurrences may reference one body. The browser's layout count groups by map dimensions, terrain, ownership and sorted building kinds, positions and rotations. Matchmaking deduplicates by complete city content.

The index checks storage version, occurrence checksum, IDs and key on open. Compatibility requires an exact rules and configuration match. Candidate reads verify canonical encoding, content ID and summary, then reconstruct a fresh city. Validation covers resource and record bounds, full-map dimensions and encoding, ownership connectivity, construction, unique IDs, overlap, rotations, scars, headquarters and military outputs. G07 checks the combined field, including permanent routes. Incompatible entries stay on disk without conversion. A corrupt body can be discovered on first use because the index opens without reading the bodies.

## Storage and recovery

Godot resolves `user://opponents/v1/` through `ProjectSettings.GlobalizePath`. The simulation depends on .NET only. `ISnapshotStore` has memory and directory implementations. The directory uses two append-only file types.

- `city-<content ID>.json` stores the shared body.
- `record-<hash of run instance and round>.json` stores the checksummed occurrence and publishes it for selection.

Each write flushes a unique temporary file before renaming it in the same directory. Existing files must match exactly. Interrupted writes leave temporary files or unreferenced bodies invisible to selection. Retrying can reuse a complete body. One corrupt record is skipped independently. A failed write emits a Godot warning and appears in the browser. The battle continues even if that recording is lost.

Opening the library reads the small occurrence files once. Each successful commit adds only its own records. There is no live cross-process refresh, retention policy or automatic orphan cleanup. Checksums detect corruption and provide no authentication.

## Selection and provider boundary

`IOpponentProvider.SelectOpponent` takes the locked player city, instance ID, round, record, battle seed, configuration, prepared territory, rules and encountered content IDs. A future remote provider can supply a validated city to `MatchmakingContext.Prepare` and return an `OpponentMatch`. The commitment owns the resulting field and combat session. Combat and settlement have no dependency on the store or provider.

The local provider excludes current-run occurrences, incompatible rules and out-of-range rounds. It tries the following pools in order.

1. Player recordings from this round.
2. Scripted opponents from this round.
3. Player recordings from the immediately preceding round.
4. Mirror fallback.

Previously encountered content and exact self copies are deferred until all three fresh pools have been tried. Within each pool, unique content IDs are ordered ordinally. A partial Fisher–Yates shuffle uses the battle seed's dedicated `opponent-selection:v1` Mulberry32 stream. Neither insertion order nor repeated captures add weight. Wins and losses validate the source round and have no scoring role.

Each pass tries at most eight unique candidates per pool. Unreadable cities and incompatible battlefields produce separate diagnostics. A player footprint or output error returns directly to the builder. The final mirror also passes through G07. A tight retry limit can skip an otherwise usable candidate in a heavily damaged pool.

## Starter generation

`StarterOpponents` expands six fixed traces into 72 in-memory snapshots at startup for the shipped configuration. Each starts on generated land with 80 gold. No extra land or resources are granted. A different configuration fingerprint disables these traces until they are regenerated and tested.

| Profile | Run seed | Military and economy on round 1 | Additional building |
| --- | ---: | --- | --- |
| Mixed | 11 | Barracks and farm | Archery on round 2 |
| Infantry | 18 | Barracks and farm | Barracks on round 2 |
| Cavalry | 37 | Stables and farm | Stables on round 2 |
| Ranged | 20 | Archery and farm | Archery on round 2 |
| Defensive | 69 | Barracks and farm | Tower on round 1 |
| Economy | 16 | Archery and farm | Market on round 1 |

All placements and upgrades use G06 commands. Recipes specialize buildings on rounds 3, 5 and 9 and add walls on rounds 7 and 11. The first two fights are mirrors, each counting as a loss. The next nine are wins against the seed 1 keep. That reaches the last playable round with nine wins and two losses.

The traces store net combat gold per round (production minus paid upkeep plus loot) and the buildings scarred in the opening fights. The next build adds the configured stipend once. `StarterReplayTests` plays those 66 transitions through real G09 sessions and G10 settlement and compares every committed city ID and record. This verifies the precomputed traces without running combat at application startup.

## Debugging and verification

Open **Debug → Opponent Library**. Filter by round, origin or compatibility. Select a row, choose **Preview selected**, then use **Start battle** and **City** in the existing sandbox. **Force Mirror**, **Force Scripted** and **Force Recorded** open sandbox previews for the current round. An unavailable source reports why. The browser shows the last normal selection diagnostic and any storage warning.

Run the following from the repository root with .NET 8 and Godot 4.6 .NET. The Linux smoke check uses an isolated data directory across two Godot processes.

```bash
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet test BackpackClash.sln -c Release --no-build --filter 'FullyQualifiedName~SnapshotPersistenceTests|FullyQualifiedName~OpponentLibraryTests|FullyQualifiedName~StarterReplayTests' --logger 'console;verbosity=detailed'
dotnet build backpack-clash/BackpackClash.csproj -c Release
dotnet build backpack-clash/BackpackClash.csproj -c Debug
export XDG_DATA_HOME="$(mktemp -d)"
godot --headless --path backpack-clash --fixed-fps 30 res://scenes/OpponentLibraryCheck.tscn
godot --headless --path backpack-clash --fixed-fps 30 res://scenes/OpponentLibraryCheck.tscn -- reload
```

The first process builds a farm, records three rounds against starters, starts another run and fights a recording. The second verifies four persisted records, filters and previews a recorded farm, completes sandbox playback, checks all source overrides, verifies the unchanged run and count, then commits another recorded fight.

A standalone Release measurement on Linux x64 with .NET 8 used 1,000 distinct round-one layouts with two legally placed walls on the same generated map. After reopening the directory and one warm-up, 30 selections took **4.36 ms median and 11.74 ms p95** including body read, reconstruction, validation and G07 preparation. Opening read zero city bodies. Each selection read one. These timings exclude index startup, capture, combat and rendering and vary with hardware and filesystem cache.
