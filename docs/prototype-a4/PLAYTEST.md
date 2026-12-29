# A4 playtest report

[Launch guide](README.md) · [Library and generation](MATCHMAKING.md) · [Detailed results](BALANCE.md) · [All captures](screenshots/)

## Rendered game

Launched the Godot 4.6 stable .NET main scene on Linux, using Xorg, the Compatibility renderer and Mesa llvmpipe. Ran the [input tour](../../backpack-clash/Scripts/Clash/ClashGame.Playtest.cs) at 1280×720 and 1920×1080. The game receives input events and captures its actual viewport after rendering. The tour isolates both the autosave and the recording store in memory, loads the shipped pack and uses the ordinary coordinator. It starts with zero player recordings.

| Check | Evidence |
|---|---|
| Setup | [720p](screenshots/setup.png) and [1080p](screenshots/setup-1080.png) show the standard race, commander, seed and starting city controls. |
| First city | [Forge King](screenshots/dwarves.png) uses Keep only and the evaluation planner on 50222. It spends 100g and fields supplied Kingsguard. |
| First battle and recovery | [Round one](screenshots/battle-1.png) reveals Fort 32D40, a 0–0 Human Merchant Prince. Paused, [saved and exited](screenshots/resume.png), resumed the same fight, finished, opened [replay](screenshots/replay.png) and continued. |
| New opponent | [Round two](screenshots/battle-2.png) and [1080p field](screenshots/battle-2-1080.png) show Fort 983C0, a 1–0 Ork Horde Lord. The two sides retain different terrain, army production and exits. |
| Settlement | [Round two report](screenshots/credit.png) shows 30g held, 12g production, 6g loot, 42g stipend and one scheduled sector credit. |
| Decider | [History](screenshots/history.png) lists six encounters. [Round seven](screenshots/decider.png) and [1080p inspection](screenshots/decider-1080.png) show 4–2 and a supplied level III site with two items. |
| Success | [5–2 result](screenshots/victory.png) and [1080p summary](screenshots/victory-1080.png) list all seven opponents, the final city and a zero stipend. The run saw three rival races and seven distinct sources. |
| Developer inspection | Filtered to the [local fourth-round city](screenshots/library.png), [1080p](screenshots/library-1080.png). The index counted 1,317 generated and seven recorded snapshots. Ran a non-settling comparison against Quick start. |
| Prior player city | [Marshal on seed 1](screenshots/humans.png) committed Quick without more purchases and [fought the previous Forge King](screenshots/local.png). Its Local alias matches the inspected source in the same tour. Local IDs change on each new installation. |
| Loss and rebuilding | [Defeat](screenshots/loss.png) and [1080p report](screenshots/loss-1080.png) show 60g held, 3g earned, zero loot, 42g stipend, no extra credit. Keep, Farm and Barracks fell. [Round two](screenshots/restored.png) shows 105g, the same Barracks at 220 HP, 4/4 supply and a three-second wave, matching its opening. |
| Elimination and new run | [0–3](screenshots/eliminated.png) ended immediately. Started a [Beastmaster city](screenshots/orks.png) and checked its first battle settled independently. |

Visual review caught an old five-defeat inspector hint, singular labels and a map preview that extended beyond its panel. Corrected those and repeated the tour. Dense site labels can still crowd one another. Zoom or press **L**. The tour uses a fixed planner for purchases during the seven-round sequence. It exercises mouse input through the game handler. It does not measure human play quality or hardware GPU performance.

## Build and recovery checks

The Release solution build succeeded with .NET SDK 8.0.428. **579 tests passed, 0 failed and 0 skipped.** The test project reported 12 nullable warnings in existing tests and one Godot source generator warning about an unset `GodotProjectDir`. The Debug game build had zero warnings. Godot 4.6 .NET completed the headless editor import.

A separate disk test used three launches of the ordinary game in one isolated user directory. The first process paused a committed fight at tick 20. The second resumed, finished against the same saved opponent and exited from the report. The third resumed the report and entered round two at 0–1 with one history entry and exactly one player recording. The run ID stayed constant. Marker files in the v2 and v3 save locations were unchanged. All three processes exited normally using the engine’s frame limit. A separate forced termination test also recovered the commitment, though Godot logged shutdown errors on termination.

## Reproduce

Run from the root with .NET SDK 8 and Godot 4.6 .NET. Run the last two commands with a display attached. Copy the contents of `user://a4-tour/` between runs to keep both image sizes.

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash --resolution 1280x720 -- --a4-tour
godot --path backpack-clash --resolution 1920x1080 -- --a4-tour
```

[Standalone A4 tests](../../tests/BackpackClash.Simulation.Tests/SnapshotRunTests.cs) cover legal records, terminal transitions, draws, stipend and credit cadence, active destruction, next-round output, replay, equipment, recovery, corruption, selection order, sandbox exclusion, retention and full runs. Existing migration, A2, A3, snapshot, playback and regression tests remain in the solution.

## Headless experiments

The normal game needs none of these commands. To regenerate the built-in population, follow [the generator instructions](MATCHMAKING.md). To evaluate the shipped data independently, run the following.

```sh
dotnet build tools/BuildcraftTrials -c Release
dotnet run --project tools/BuildcraftTrials -c Release --no-build -- --a4 > trials.csv
dotnet run --project tools/BuildcraftTrials -c Release --no-build -- --a4 --mixed > mixed.csv
```

The [runner](../../tools/BuildcraftTrials/SnapshotTrials.cs) checks each starter before play and reports pack size, index time, validation and run progress to stderr. CSV goes to stdout in job order. Timing is machine dependent. The [306-run baseline](trials.csv) uses independent empty recording stores and evaluation seeds starting at 50000. The [72-run follow-up](mixed.csv) starts at 90000 and uses four independent series of 18 runs with accumulating player-path recordings. Starter seeds begin at 10000. No evaluation run supplies a bundled opponent.

Each row represents one fight. Wins and losses are pre-battle. The enemy's losses equal round minus one minus enemy wins. Source and content give the full rival run and city identifiers. Gold is measured before shopping, bank after shopping. Built, upgrades, paid items and sectors are changes during preparation. Equipped, food, II and III are totals at commitment. Forces lists troop-site families with duplicates. Damage measures HP taken from enemy structures. Commit time includes opponent lookup, loading, validation and preparation. The [analysis](BALANCE.md) separates individual battles from run completion.
