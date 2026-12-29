# B3 playtest and balance report

[Launch and controls](README.md) · [Trial data](trials/b3/) · [Headless runner](../../tools/CastleSiegeTrials/Program.cs)

**Recommended first game** · Empty kingdom, seed 17, 48×48, Easy Raiders. For immediate two-front action, choose Grand siege against Pincers. The most useful economic lesson was how quickly healthy food production became irrelevant once woodcutters and siege works were raided. In one round we had 42 spare food and no free wood. Moving the front line to cover an extra forest would have paid for more recruits than another barracks.

## Playing the Godot build

These runs used the actual C# project in Godot 4.6 stable .NET, Compatibility renderer, Linux X11, Xvfb and Mesa llvmpipe. Mouse and keyboard input was scripted through XTest, including placing buildings, dragging, inspecting, editing, confirming commitments, speeding up battles and continuing from results. The automation read local save state for phase changes and used the home map for repeatable placement in the growth run. It did not write outcomes or edit saves. This is interface coverage and a small set of play styles. Independent human playtests are still needed.

| Completed run | Observations |
|---|---|
| Early empty-map trial, 5 rounds | Built the first economy and tested recovery through the interface. Lost 0–15. Editing deficits was easier with direct resource and workforce inspection. |
| Grand siege, 64, seed 42, Normal Pincers, 5 rounds | Lost 0–19. The first 71 posts fell to 65 after the suggested cuts and eventually to 51. The second round included a wood deficit of six. Switching cameras helped follow the separate approaches. |
| Grand siege, 48, seed 17, Easy Wardens, 6 rounds, 1080p | Sent 80% south and left the town largely unchanged. Repeated cuts brought the force from 71 to 47. Lost 0–37. |
| Same Wardens plan after tuning, 720p | Led 101–82 after three rounds. The exposed approach collapsed later. Retained 52 troops in round six and [lost 0–23](screens/b3-defeat.png). |
| Empty kingdom, 48, seed 17, Easy Raiders, 5 rounds | Chose Basin 3 and bought two scouting levels. Attacked from the north at 80% with a growing economy, towers and rams. Fielded 40, 46, 47, 71 and 81 units. [Won 48–0](screens/b3-victory.png). The last enemy Keep fell at 64.9 seconds. Defense continued to 113.5 seconds and the Keep survived on 172 HP. |

### The same kingdom over five rounds

| [Opening · 16 residents, 40 troops](screens/b3-opening.png) | [Round five · 42 residents, 81 troops](screens/b3-round5.png) |
|---|---|
| ![Opening](screens/b3-opening.png) | ![Later settlement](screens/b3-round5.png) |

The second woodcutter and siege works enabled six rams. A damaged village then needed attention. On round three the army broke six sections and took the rival Keep while four local sites were raided. By round five, available space for another 3×3 building had become scarce despite spare food and wood. That made geographic expansion relevant even with a strong starting basin.

Checks outside the full campaigns included starting different presets and seeds, scouting before founding, revealing and inspecting defenses, rotating and moving buildings, tracing supply, adjusting sliders and painting posts, buying upgrades, switching overlays, changing playback layout, zooming fronts independently, resuming, replaying saved pairs and matching a local 64×64 recording on a 48×48 home board. [Previewing a relay removal](screens/b3-relay.png) on the Outpost chain marked two sites. Confirming removed a farm's 24 food and left its building standing. Undo returned service. The [four-edge plan](screens/b3-invasion.png) hid the attack when Landings was switched off. Reversing an intel purchase was blocked after the final change.

**Visual comparison.** The [side-by-side view](screens/b3-round3.png) leaves space for separate incident feeds and gives each square map greater vertical depth. The [stacked view](screens/b3-stack.png) makes horizontal routes easy to follow but compresses heights. It is selectable with L. At 720p, full map view is useful for geography and perimeter threats. Zoom, Keep, labels and event jumps are better for inspecting individual formations. At 1080p the settlement and active breaches are easier to distinguish. Screenshots are actual frames from this iteration. Some earlier 1080p and archive captures predate the final ford art and overlay switches.

## Reproduce the checks

From the repository root with .NET 8 and Godot 4.6 .NET on PATH, run

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --editor --path backpack-clash --import
SIEGE_PROFILE=1 godot --path backpack-clash --resolution 1280x720 --max-fps 45
```

The final Release build succeeded with 0 errors and 0 warnings on the incremental run. **537 passed, 0 failed, 0 skipped** in 36 seconds with SDK 8.0.428. The starting B2 suite passed 516. The total includes 481 original tests and 56 Siege cases. The Debug game build succeeded with 0 warnings and 0 errors. The project was imported and launched. A full recompilation also showed 13 existing test-project warnings (CS8785 Godot source generator and CS8600/CS8602 nullability). VSTest reported a fallback for its temporary artifacts directory. The software renderer reported unsupported V-Sync changes.

Coverage includes viable starts, wide routes from all sides, rigid rotations, workforce and food errors, delayed tax, relay moves, removal, redundant routes, non-stacking disruptions, grants and refunds, repair and recovery, order recall, gates, breaches, congestion, footprint collisions, edge and corner legality, redacted reports, purchase finality, immutable locks, transfers including forced cross-edge fallback, corrupt records, playback, save reconstruction, simultaneous defeats, overkill, draw and full match completion.

```sh
dotnet run -c Release --project tools/CastleSiegeTrials
dotnet run -c Release --project tools/CastleSiegeTrials -- --64
dotnet run -c Release --project tools/CastleSiegeTrials -- --compare
dotnet run -c Release --project tools/CastleSiegeTrials -- --late
dotnet run -c Release --project tools/CastleSiegeTrials -- --presets
for mode in --terrain --basins --bench
do
  dotnet run -c Release --project tools/CastleSiegeTrials -- "$mode"
  dotnet run -c Release --project tools/CastleSiegeTrials -- "$mode" --64
done
```

The runner writes CSV to standard output for matches and geographic surveys. Use `--short` for one seed in the match modes. Timing varies by machine. The checked-in files contain the measured runs. Replay compares the same simulation inputs and rules, independently of timing.

## Geography and balance

The connectivity tests regenerated 768 layouts across 128 seeds, two sizes and three terrain profiles. The [48](trials/b3/terrain48.csv) and [64](trials/b3/terrain64.csv) resource surveys covered 600 maps and 2,400 suggested starts. Each start could host a four-tile collector of **each** resource in its initial control. Initial service areas ranged from 163 to 396 cells on 48 and 205 to 434 on 64. Arbitrary Keep sites can be substantially worse.

A separate opening test held the Vanguard rival and seed fixed while trying each basin on 32 seeds per size. Mean damage taken by basins 1–4 was [765, 766, 728, 748](trials/b3/basins48.csv) on 48 and [781, 778, 797, 773](trials/b3/basins64.csv) on 64. This aggressive opening often traded Keeps. Basin 3's relative advantage reversed with size. Neither the quadrant alone nor this single build identifies a universal best start.

### Sixty full campaigns

Normal difficulty, seeds 17, 42 and 91, ten active strategies each against rotated rival strategies, 30 games per size. The AI played both roles through the common validators. All incoming attackers used 100% health. There were 338 paired rounds and 676 independent sieges. The median match lasted five rounds and the range was four to nine. The [48 batch](trials/b3/matches48.csv) ended in 14 wins, 14 losses and two draws for the active side. The [64 batch](trials/b3/matches64.csv) ended in 17 wins, 12 losses and one draw.

| Size and attacker | Enemy Keep fell | Mean HP removed of 850 | Sites raided | Collectors lost | Surviving attackers | Relocated |
|---|---:|---:|---:|---:|---:|---:|
| 48 active | 90/168 (53.6%) | 545 | 6.15 | 3.08 | 1,255 / 4,962 | Direct |
| 48 snapshot | 73/168 (43.5%) | 514 | 6.88 | 3.27 | 1,097 / 5,020 | 1,779 (35.4%) |
| 64 active | 80/170 (47.1%) | 513 | 6.37 | 2.96 | 1,202 / 5,382 | Direct |
| 64 snapshot | 80/170 (47.1%) | 529 | 6.19 | 2.91 | 1,181 / 5,273 | 915 (17.4%) |

The CSV groups each round as active then snapshot. The attacking strategy is `style` for the first row and `rival` for the second. Economic columns describe the defending city. `ticks` and `contact` are individual front times at 10 Hz. Paired duration is the longer of those two front durations. `pair_ms`, total units and final campaign outcome occur on both rows. An attacker succeeds here only by destroying the Keep. Raids can swing the crown score even if the Keep holds.

* **Transfers.** All displaced attackers stayed on their original edge in the full campaigns. The proportion moved on 48 warrants monitoring. Transfers reserve unobstructed positions before filling nearby slots. They cannot see target defenses. A changed landing can still spoil the timing of a push.
* **Flanks.** On 48, single-edge attacks took 47.7% of Keeps in 306 fronts and four-edge plans took 56.7% in 30. On 64 this reversed to 49.0% in 310 and 26.7% in 30. Four-edge attacks raided more sites on both sizes (7.80 vs 6.39 and 7.20 vs 6.19). Style, fortification and force size differ. These are associations. The [separate fortified scenario](trials/b3/grand.csv) was particularly harsh on incoming four-way attacks, which took 4/30 Keeps against 16/30 for the active force but still raided 13.43 sites on average. Test coordinated two-edge attacks before tuning distributed forces.
* **Growth.** At 48 the Settlers averaged 9.44 control hubs against the Raiders' 3.07 and collected 8.61 vs 6.64 tax per plan. Each won one of its three active matchups. A larger territory helped rebuild without guaranteeing victory. Tax hit its cap in 65/336 plans on 48 and 78/340 on 64. Keep the 12-point cap and independent 24-point grant while testing longer human games.
* **Defenses.** Wardens conceded roughly 157 Keep HP on 48 and 131 on 64 per defense, but did substantially less offensive damage than Raiders. Towers and layered walls need observation in experienced hands. Costly perimeters around every resource compete with scarce grass and frontage. The mobile relay check, dormant outlying sites and time-limited disruptions make deliberate relocation preferable to repeatedly selling links.

### Separating intelligence from army size

[Controlled scout comparison](trials/b3/intel.csv) repeats the same 30 openings at each observation level. The friendly troops and 70% invasion budget, rival, terrain and initial economic investment are held fixed within a case. Level 0 uses North at 20%. A simple adviser scores 12 anchors using only revealed Keep distance, fortifications, buildings, regions or defenders. It cannot change the enemy plan. For this test only, information is supplied without charging guild costs. This measures adaptation to the survey against one fixed baseline. Actual purchases displace other investments.

| Observation | 0 | 1 | 2 | 3 | 4 | 5 |
|---|---:|---:|---:|---:|---:|---:|
| Active Keep captures / 30 | 12 | 15 | 17 | 18 | 17 | 18 |
| Mean Keep damage | 464 | 608 | 577 | 629 | 594 | 622 |
| Mean first contact, seconds | 19.9 | 7.2 | 10.1 | 10.5 | 10.5 | 10.0 |

The first reveal shortened the approach. Exact placements added little over economic sites for this adviser. Keep the level 1 price under review, especially for openers with spare points. **No snapshot bonus** is justified by these samples. The full campaigns mix strategies and the controlled test is deliberately narrow.

## Timing, navigation and presentation

Measurements are from the cloud workspace. The microbenchmarks warm up each path, sample 200 generators, 500 territory rebuilds and 1,000 ledgers, then classify entire paired ticks across ten Grand siege cases by whether they rebuilt navigation fields, ran a local search or neither. They include other activity in those ticks. The full-round timing covers stepping both simulations, excluding planning, snapshot I/O and rendering.

| Measurement | [48×48](trials/b3/bench48.txt) | [64×64](trials/b3/bench64.txt) |
|---|---:|---:|
| Generate one board, mean | 2.362 ms | 5.349 ms |
| Recompute control / ledger, mean | 0.099 / 0.174 ms | 0.051 / 0.054 ms |
| Tick with local search, mean / p95 | 0.060 / 0.215 ms | 0.053 / 0.144 ms |
| Tick rebuilding fields, mean / p95 | 0.618 / 1.531 ms | 0.906 / 2.153 ms |
| Full paired round simulation, mean / p95 | 59.93 / 123.63 ms | 112.70 / 224.65 ms |
| Peak total troops on the two fields | 207 | 240 |
| First hit, active / snapshot means | 13.9 / 14.3 s | 21.7 / 19.8 s |
| Mean paired clock | 86.14 s | 92.78 s |
| Timed-out fronts | 3/336 | 9/340 |
| Alive with no progress for over 20 s at finish | 38/9,982 | 50/10,655 |
| Surviving attackers with no strike at timeout | 0 | 42 |

Field rebuilding is costlier than ordinary movement. Static checks use different city layouts, so the shorter ledger time on 64 should not be read as a scaling law. Congestion at coastal pockets originally contributed to 29 timeouts in 356 fronts on 48. Allowing wide units to detour around stalled columns and break away from failed pursuit brought that to 3 in 336. Changing outcomes also changed match lengths. The progress flag counts living invaders whose last advance toward their objective or strike was more than 200 ticks ago. It includes queues behind successful attackers. A unit that never strikes before another takes the Keep need not be stranded. Some large-map columns still time out before engaging.

**Rendering.** [In-engine samples](trials/b3/rendering.txt) use `SIEGE_PROFILE=1`, 45 FPS limit and the Debug build on a software renderer. At 8× the 720p growth run (`b3last`) averaged 27.4 FPS over 25 two-second samples. The denser 48 Wardens run (`b3tuned`) averaged 19.5 across 42 samples. The 64 run (`b3new`) averaged 20.3 across 31 side-by-side samples. The 1080p 48 run (`b3final`) averaged 16.9 over 47 and dipped to 8.9. Single stacked samples were 25.6 at 720p and 12.5 at 1080p. A single 1× 1080p sample was 12.7. These are observations under different loads, including concurrent test work. Hardware GPU performance remains unmeasured.

## Decisions and limits

* **Default to 48.** Faster contact, fewer idle attackers and easier formation inspection outweighed the extra space on 64. Keep 64 as a deliberate expansion option. Try limiting long queues at river mouths before widening every crossing.
* **Keep the nine-round ceiling.** The five-round growth run supported 81 troops and multiple districts. The cap allows slower fortress games to finish. A realm that banks on repeated cuts falls behind. Easy now targets 16 troops plus 9 per extra construction season, down from 12 extra. Normal targets 25 plus 19 and Hard 35 plus 19. These are ceilings subject to actual supply.
* **Prefer explicit recovery.** Trace the deficit before cutting, pin healthy orders and recall after repairs. Trimming favors early recipes over tactical value and can sacrifice new defenses. Recall requires the same kind at the original location. It does not reconstruct erased posts.
* **Keep both layouts.** At full-map zoom names can overlap or be suppressed. Event jumps, zoom and layer switches help. There is no separate minimap. Profile dense labels, effects and formation drawing on real GPUs before adding more always-visible overlays.
* **Local prototype only.** There is no live backend, ranked matchmaking or anti-cheat. The local archive grows without automatic pruning. A user with file access can inspect records. Replay validation verifies the recorded state and current grant but does not prove the entire build history. B3 uses its own format. Earlier saves are untouched.
