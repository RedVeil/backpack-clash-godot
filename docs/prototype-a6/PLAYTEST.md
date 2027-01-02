# A6 playtest

[Launch and controls](README.md) · [Catalogue](CATALOGUE.md) · [Rendered route](../../backpack-clash/Scripts/CityDefense/CityGame.Tour.cs) · [Headless tests](../../tests/BackpackClash.Simulation.Tests/CityDefenseTests.cs)

## What ran

.NET SDK 8.0.428, Godot 4.6 stable .NET, Linux, Compatibility renderer, Mesa llvmpipe on a virtual X display. The release solution build passed with the same 13 warnings as the baseline, including the test project's Godot generator warning. The Debug game build had zero warnings. Editor import passed. The full suite passed **645 of 645**, including all 624 previous tests and 21 A6 cases. The virtual display reported unsupported V-Sync. Two ordinary launches used the default scene and disk-backed profile.

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash -- --a6-tour
```

The last command needs a display. It uses isolated memory stores, scripted input on the main scene and rendered viewport captures in `user://a6-tour`. It steps or finishes battles directly to keep the check short. A failed assertion exits with an error. No human enjoyment or planning-time measurements were collected.

## Rendered scenarios

| What to inspect | Evidence |
|---|---|
| Initial city and six paid offers | [1280 × 720](screenshots/opening.png) |
| Banner changes neighboring infantry from 36 to 46 HP | [Before and after](screenshots/synergy.png) |
| Engineer increases tower reach from 3.3 to 4.8 tiles | [1920 × 1080](screenshots/engineer.png) |
| Archery Range rotates behind the center bastion | [Assignment](screenshots/army.png) |
| Heavy Armor adds 3 armor, then transfers to archers | [Equipment preview](screenshots/equipment.png) |
| Live resizing in preparation | [2560 × 1440](screenshots/large.png) · [2560 × 1080](screenshots/wide.png) · [1024 × 768](screenshots/narrow.png) |
| Live resizing in combat | 1280 × 720 → 1920 × 1080 → [1024 × 768](screenshots/combat-narrow.png) → 1280 × 720 |
| Terrain blocks the north road, then fits and reroutes it | [Rejected](screenshots/blocked.png) · [Legal bend](screenshots/expansion.png) |
| Multiple production cycles, bent roads and fighting | [Round three](screenshots/fronts.png) |

**Seed 42, 0–3.** Scripted drags covered buying, storing, retrieving, attaching, removal, moving a tower, rejecting overlap and rotating the Archery Range and Market. The route pinned and rerolled, undid the edit, restored the frozen rival, pressed Fight, restored tick 310, changed speed, paused, finished, replayed and pressed Continue. It drew a valid bend after rejecting a blocked lane. The economic planner handled later shopping. The three opponents were Goldleaf 11, 27 and 35. [Developed city](screenshots/developed.png) · [Run end](screenshots/final.png)

The initial rendered check exposed a stale reserve control on Continue. Rebuilding the controls before resetting the camera fixed the crash. Moving inspection text away from the pointer uncovered adjacent targets. The final rerun included both transitions and a new campaign. A separate seed 1 check attached and transferred Heavy Armor against a local recording.

**Seed 173, two 5–0 runs.** These are selected planner-driven examples using the same sequence of opponents, Highwater 12, Redvale 1, Highwater 52, Redvale 149 and Highwater 84. Each run starts with a fresh library. Both routes run in the actual game scene.

- [Military finish](screenshots/conquest.png). In round three, the offensive build destroyed a second bastion at 46.9s. The opponent produced 63 gold, 56 stone and 90 food. The capture ended the fight immediately.
- [Economic recovery](screenshots/comeback.png). In round four, the economic build held two bastions and produced 90 gold, 105 stone and 576 food. At 90s its 2,000 + 450 + 315 + 1,152 beat the opponent's 3,000 + 225 + 0 + 288. Final score **3,917 to 3,513**.

![Combat across the three lanes](screenshots/fronts.png)

## Offline pool and strategy check

Run `dotnet run -c Release --project tools/CityTrials` from the repository root to regenerate the pack and print the comparison. The generator starts 192 campaigns on seeds 80000–80191. It uses the same purchase, attachment, placement, expansion, combat and settlement rules as the player. It samples up to three cities per style and record. The compressed pack contains **168 cities from 61 sources**, covering all 15 possible pre-fight records with at least six sources each. Regeneration produced a byte-identical pack.

The comparison uses seeds 170–181 for each strategy with the shipped library and no local recordings. Each row represents 12 runs. Styles bias choices in a shared greedy planner. They can still buy other kinds of buildings. Conquests and wins from behind are subsets of wins. Timeouts include draws.

| Style | Battles | Wins | Conquests | Won a bastion down | Timeouts | Draws | Mean seconds | Runs won |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Offensive | 67 | 37 | 11 | 0 | 55 | 2 | 85.3 | 4 |
| Defensive | 66 | 32 | 1 | 0 | 65 | 0 | 89.5 | 2 |
| Economic | 66 | 42 | 1 | 8 | 61 | 2 | 88.1 | 6 |
| Mixed | 71 | 36 | 4 | 1 | 66 | 2 | 88.5 | 1 |

The first offensive pass won by conquest just once in 57 fights. Lower fort durability and firepower, moderate tower reductions and an alternate central opening raised that to 11 in 67. Several variables changed together, so this sample cannot isolate a single cause.

## Limitations and next playtest

- **247 of 270 fights reached timeout.** Economic builds had the most wins. Heavy defense rarely achieved conquest. Try the same shop with more forward pressure and compare the value of losing a lane to fund production.
- Roads have separate routing bands and three marching files. Tight bends and large reinforcements can obscure individual sprites. Tower circles show range from each occupied plot. Piercing and splash use distance along a lane.
- Desktop mouse and keyboard only. The full checkout is required. A hard interruption may lose up to three seconds of combat since the last checkpoint. The two A6 save copies are separate from older prototypes.
- The planner does limited rearrangement. The small comparison uses related strategies for both library generation and evaluation. It cannot predict human win rates.

For a human playtest, note planning time per round, the first purchase that changed a lane, whether the winning score was clear, which action felt repetitive and whether you wanted another run.
