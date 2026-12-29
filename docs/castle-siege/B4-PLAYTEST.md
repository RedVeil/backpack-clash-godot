# Castle Siege B4 playtest

[Launch and complete rules](README.md) · [Raw observations](trials/b4/) · [B3 comparison](B3-PLAYTEST.md)

**Play Persistent first for the economic decisions, then try Budget for the military comparison.** In Persistent, actual replacements absorbed 34% of the next round's income on average. A severe loss raised that to 46%. The choice between rebuilding an army and extending the town mattered even when the roster recovered. Budget was easier to read and allowed more ambitious construction. Keep Budget as the default during testing.

## Matchmaking update

**All 568 tests passed** in the Release suite. The Debug game and Release trial runner built cleanly. The Release solution still has 13 existing warnings in the test project. The new tests cover per-installation profiles, repeated players across seeds, save and replay history, both economies, legal late survivors and rejected incompatible recordings.

The full campaign balance tables below use the original B4 baseline at `0d5e613`. They used one continuing generated rival. The current build chooses a fresh player or independently progressed AI each round. The original single-round comparisons still use the same opening when **AI only** is selected. Multi-round outcomes and spending should be measured again with the new rotation before drawing further balance conclusions.

For the Godot check I used [two test profiles](screens/b4-match-library.png) with legal Persistent recordings. [Round one](screens/b4-match-first.png) matched `beef91` on seed 91. [Round two](screens/b4-match-next.png) matched `a17a42` on seed 42. The active kingdom kept five survivors and proposed fifteen replacements. Crown totals stayed at 147 and 121. I then tested the next transition with both players' round-three recordings available. The game skipped both previous opponents and matched [AI Settlers in round three](screens/b4-match-third.png). The six latest survivors and 115–113 Crown score carried over. A save from the previous B4 build and its anonymous replay both reached the same tick-1200 result.

I also tested the round-nine fallback in isolation with eight earlier AI styles excluded. With Normal Raiders as the opening setting, the Compact Persistent and Standard Budget checks on seed 17 and Large Persistent check on seed 42 all returned legal survivors. They took 1.4, 16.7 and 7.2 seconds respectively in Release on this worker. These are individual checks of the offline simulation. They exclude loading the library and drawing the game. A group can contain up to eight pairs of candidates. A group with no survivors returns to results for another try.

The updated trial runner finished eight Compact campaigns on seed 17. Four active styles played [25 Budget rounds](trials/b4/rotation-budget.csv) and [25 Persistent rounds](trials/b4/rotation-persistent.csv). No campaign repeated an opponent seed or AI personality. Run the trial tool with `--48 --paired --short` and either `--budget` or `--persistent` to repeat the check.

The trial runner logs the current opponent and its home seed on every row. Only the active player's rows (the *snapshot* invasion) have consecutive replacement spending. A different opponent's recruitment cannot be attributed to losses inflicted on the preceding opponent.

## Repeatable comparisons

Use Normal, AI only and the original map assignment. **New match** starts over, so finish the round or note its result before changing modes. Repeat with only the economy toggle changed. Map and combat rules stay fixed. Presets grow their towns through legal purchases in their own economy, so their layouts and army sizes can differ.

| Seed | Map and rival | Experiment |
|---|---|---|
| 17 | Standard, Quick opening, Raiders | Pick North and send 80%. Check both Keeps, raid losses and available troops next round. Repeat at 60%. |
| 42 | Compact, Empty kingdom, Vanguard | Secure food and an Outpost before filling a second housing district. Raise a garrison and compare the food bill after taking losses. |
| 91 | Large, Grand siege, Pincers | Commit the supplied deployments unchanged. In Budget both Keeps should last 120 seconds. Check who carries the next round's penalty. |
| 17 | Standard, Empty kingdom, Raiders | Place the Keep near (34,38). Try wood at (29,42), food at (42,33) and an Outpost at (43,31). Check how much new land a second hub would actually secure. |

For a less biased comparison, leave F9 off and alternate which economy you try first across seeds. Record the first Outpost, first working mine, pre-battle headcount, percent sent, losses and the project delayed next round. In Persistent, first accept automatic replacements and then try lowering a target. Compare the next two rounds of spending.

## Actual Godot play

I used Godot 4.6 stable .NET, the Compatibility renderer and X11 on a virtual display. Scripted mouse and keyboard actions drove the game UI. I inspected the captures at both window sizes. This was an internal playthrough with no outside player ratings.

- **1280×720, B4b, Standard 17.** Founded from scratch, built a farm, woodcutter, house and barracks, aimed for 20 militia, extended an Outpost and ran a palisade over rock. Sent 16 north and kept four at home. At 80.9 seconds the enemy Keep fell. Ten militia returned. The next plan proposed ten replacements. Shifted to 60% away for round two and held the target at 20. The second win left a 143–89 Crown lead. In round three the farm, house and Keep fell. Continuing with the small roster lost the campaign in round seven, 0–40. This was a calibration run before the last rival planning adjustments. Reopening its result at 1080p reproduced the terminal battle.
- **1920×1080, B4a, Large 91.** Opened New match from that result and switched to Grand siege against Pincers. Inspected full-map reveal, fit, Keep focus, the construction catalog and the supplied 71-unit deployment. Used the prepared formation so the result could be compared with the [scenario sweep](trials/b4/scenarios96.csv).

### Captures

| Check | Godot screen |
|---|---|
| Configuration | [Persistent](screens/b4-setup.png) · [Budget](screens/b4-setup-budget.png) |
| Geography with developer reveal | [Standard 17](screens/b4-debug17.png) · [Large 91](screens/b4-debug91.png) |
| Organic founding area | [Fog and legal Keep sites](screens/b4-founding.png) |
| Early settlement and military target | [Persistent Army](screens/b4-army.png) · [Home and away](screens/b4-deployment.png) |
| Opening up the frontier | [Preview](screens/b4-preview.png) · [Discovery after placement](screens/b4-expansion.png) |
| Sacrificing a resource | [Wall over stone](screens/b4-wall.png) |
| Developed kingdom and natural defenses | [Fit view](screens/b4-large.png) · [Keep between ridge and water](screens/b4-keep.png) · [Budget build view](screens/b4-budget.png) |
| Simultaneous combat | [Standard](screens/b4-both.png) · [Large](screens/b4-both96.png) |
| Termination and recovery | [Immediate stop](screens/b4-fall.png) · [Replacement orders](screens/b4-recovery.png) · [Loss and raids](screens/b4-loss.png) · [Campaign end](screens/b4-end.png) · [Timeout](screens/b4-timeout.png) |

## Starting geography

The terrain sweep uses seeds 0–39 in each of Empty kingdom, River realm and Mountain fort at each size, 360 boards in total. Measurements use the generator's suggested center. Shifting the Keep, even within the permitted region, changes actual yields. Buildable counts are unoccupied individual tiles suitable for ordinary construction, before fitting multi-tile shapes. Open land is the passable share of all interior cells.

| Side | Mean buildable | Mean controlled | Open land range | Mean visible resource directions | Fewest legal ram anchors on weakest edge |
|---|---:|---:|---:|---:|---:|
| [48](trials/b4/terrain48.csv) | 397 | 440 | 59–81% | 3.00 | 48 |
| [72](trials/b4/terrain72.csv) | 434 | 469 | 59–79% | 2.95 | 76 |
| [96](trials/b4/terrain96.csv) | 456 | 487 | 59–78% | 2.98 | 104 |

Standard controlled about 9% of the square and 13% of its passable area. All 360 central starts fit two full woodcutters, one quarry and one or two farms. None had a full iron site. The generator excludes iron from the control flood of even the most favorable legal founding footprint. Partial collectors can use leftover tiles. The consistency makes openings reliable but makes the first build order predictable.

| Side | Extra wood | Extra fertile | Extra stone | First iron |
|---|---:|---:|---:|---:|
| 48 | 13.8 | 15.3 | 14.7 | 14.6 |
| 72 | 15.0 | 15.9 | 15.7 | 15.1 |
| 96 | 15.5 | 16.4 | 16.4 | 16.1 |

Distances are mean Chebyshev tiles from the recommended Keep origin to the closest uncontrolled tile of each type. A ridge can make an apparently close seam expensive to reach. Directions count compass sectors with a visible resource beyond control. They approximate choices and can include a single low-value tile. The generator validates connected 2×2 routes to the settlement from all four sides before planting. Entry counts include different legal depths and overlapping origins.

## Split the same army three ways

On Standard I reloaded each frozen match three times, changed only the northbound split, then committed. Each economy has 18 matches from the three pinned seeds, Quick opening and Grand siege, and Raiders, Wardens and Pincers. The 40% row is a trial setting. Paint that allocation manually in the UI or use the nearby 35% preset. Rams always attack if any invasion is ordered. Other types round independently.

| Mode | Sent | Wins / losses / mutual | Mean dead | Home HP | Enemy HP | Full replacement gold |
|---|---:|---|---:|---:|---:|---:|
| [Budget](trials/b4/splits-budget.csv) | 40% | 10 / 7 / 1 | 33.2 | 588 | 517 | — |
| Budget | 60% | 10 / 8 / 0 | 28.3 | 473 | 382 | — |
| Budget | 80% | 4 / 14 / 0 | 20.6 | 210 | 590 | — |
| [Persistent](trials/b4/splits-persistent.csv) | 40% | 12 / 6 / 0 | 16.7 | 704 | 388 | 13.2 |
| Persistent | 60% | 9 / 9 / 0 | 16.9 | 456 | 358 | 13.7 |
| Persistent | 80% | 7 / 11 / 0 | 14.1 | 283 | 446 | 10.3 |

Sending 80% left the home Keep exposed in both economies. Fewer deaths at that split can be misleading. A fast defeat stops both fronts, sometimes saving a nearly intact expedition. The best split also depends on the map. In Budget Quick opening on 17 against Raiders, all three splits won. Going from 40% to 80% cut the clock from 85.6 to 71.1 seconds and deaths from 17 to five, at a cost of 80 home Keep HP. These results cover one edge and two developed presets. They give a reason to test defensive play further.

## Campaign method

The paired sample starts with empty kingdoms on 17, 42 and 91. For each size and mode, four active policies (Raiders, Wardens, Engineers, Settlers) play the same deterministic rotation of generated opponents on Normal. That gives 36 matched pairs, 72 complete campaigns. Neither side gets a resource stipend for testing. Both planners see only discovered opportunities on their own map. AI behavior is a proxy for repeated economic pressure. It cannot measure enjoyment.

| | Compact | Standard | Large |
|---|---|---|---|
| B4a | [Budget 48](trials/b4/budget48.csv) | [Budget 72](trials/b4/budget72.csv) | [Budget 96](trials/b4/budget96.csv) |
| B4b | [Persistent 48](trials/b4/persistent48.csv) | [Persistent 72](trials/b4/persistent72.csv) | [Persistent 96](trials/b4/persistent96.csv) |

Each round has two rows. The *active* invasion faces the opponent's economy. The *snapshot* invasion faces the active player's economy. Army, composition, stock, losses and control describe the defender's whole kingdom across both fronts. Verdict, campaign outcome, Keep pair and global clock are always from the active player's perspective. Count those once per pair. Local ticks can stop early. Zero contact or Keep-hit times mean no such event was recorded. All clocks are in tenths of a second.

The eight stock slots are gold, food, wood, iron, stone, weapons, armor and bows. Only Persistent carries them forward. The five troop slots are militia, guards, archers, knights and rams. Budget's build column is points on new sites. Budget income is the recurring grant forecast. Its replacement quote has no gameplay cost. In Persistent, the replacement quote prices all losses at once. The next plan's refill column counts gold spent on new soldiers of each lost type up to that type's previous losses. Replacement pairs of militia are charged before growth. Implicit spending on producing equipment is separate.

### Growth and spending

The first relay appeared in round one for 42 of 72 kingdoms in each economy. The remaining 30 expanded in round two. A working iron mine appeared in round one for 39 and round two for 33. Early expansion was valuable, but the AI made it almost automatic. Only 14 of the 360 surveyed central starts showed opportunities in fewer than two directions.

| Per kingdom | Budget opening | Budget final | Persistent opening | Persistent final |
|---|---:|---:|---:|---:|
| Productive collectors | 4.3 | 12.0 | 5.2 | 9.3 |
| Supported residents | 10.5 | 50.8 | 10.5 | 39.6 |
| Hubs including Keep | 1.9 | 10.0 | 1.9 | 8.4 |
| Total soldiers | 23.8 | 50.3 | 20.2 | 45.4 |
| Survivors brought in | — | — | 0 | 21.7 |
| New soldiers | 23.8 | 50.3 | 20.2 | 23.7 |
| Construction points or gold on sites | 54.3 | 33.0 | 49.3 | 13.8 |
| Recruitment gold | — | — | 12.5 | 17.1 |

The average final Budget army comprised 36.8 militia, 1.5 guards, 7.0 archers, 1.7 knights and 3.4 rams. Persistent fielded 27.3, 4.3, 8.2, 3.8 and 1.8 respectively. The smallest army in any plan was six in Budget and 20 in Persistent. No paired campaign stopped on an illegal plan. The Compact 42 Wardens planner explicitly released three soldiers in round six. It was the only reduction beyond combat deaths over 356 Persistent transitions.

Budget discarded 2.8 construction points per plan on average. Its last plans had 65 unused food, 40 wood, 11 iron and 12 stone per kingdom. Persistent final balances averaged 14.8 gold, 209 food, 136 wood, 65 iron and 79 stone. The three finished equipment balances together averaged under one item because rivals mostly process on demand. Gold is the binding trade-off more often than raw materials. Once mines and farms are running, the incentive to secure distant resource clusters fades.

| Last-round controlled fraction of full interior | Compact | Standard | Large |
|---|---:|---:|---:|
| Budget | 46.0% | 25.8% | 17.1% |
| Persistent | 42.6% | 21.3% | 14.2% |

Compact reaches the 40–60% goal. Standard and Large fall short even with frequent new hubs. More land sits outside the economy than the campaign really needs. My next experiment would compare the value of more distant production against cheaper second and third relays, keeping the opening fixed.

### Casualties and recovery

For each kingdom with a next round, recovery means fielding at least the previous headcount. A severe loss means losing the round and at least 60% of the committed roster. Mutual losses count against both sides.

| Outcome | Budget | Persistent |
|---|---:|---:|
| Recovered headcount after losing | 137 / 184 | 170 / 180 |
| Won the next round after losing | 71 / 184 | 56 / 180 |
| Recovered headcount after a severe loss | 82 / 105 | 72 / 79 |
| Won the next round after a severe loss | 45 / 105 | 21 / 79 |
| First-round winner also won campaign | 25 / 34 | 22 / 35 |

Persistent spent 9.54 gold on same-type replacements on average across the 356 subsequent plans. That is a mean of 34.2% of their income. After a severe loss it spent 12.53 gold, or 45.6%. The full replacement quote after severe losses averaged 13.80 gold, or 50.3% of the next income. A player can postpone replacements or change troop types. On 151 of the 356 subsequent plans, building and training costs together exceeded that round's income. Banking gold made that spending possible. At least one target fell short in 56 of 428 Persistent kingdom plans.

A Persistent loser brought 13.8 soldiers into the next round compared with 15.9 for a winner. Preserving soldiers did not guarantee victory. Persistent often restored headcount quickly thanks to full building restoration. It struggled to turn those replacements into a reversal. Gold spent replacing units could have funded a new production site. The initial advantage did not predict the eventual winner more often than in Budget in this sample. The rival rotation and repeated map pairings limit causal interpretation.

### Pacing and pathfinding

Times are seconds. Contact and first Keep hit average only fronts recording that event. Duration measures the global stop, including timeouts. Mutual losses are a subset of the reason columns.

| Mode | Side | Rounds | Contact | First hit | Duration | Keep fell | Attackers gone | Timeout | Mutual |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Budget | 48 | 72 | 9.8 | 46.0 | 71.8 | 48 | 24 | 0 | 2 |
| Budget | 72 | 69 | 21.4 | 51.1 | 82.6 | 46 | 16 | 7 | 4 |
| Budget | 96 | 72 | 24.0 | 55.5 | 80.4 | 48 | 22 | 2 | 2 |
| Persistent | 48 | 74 | 12.1 | 41.0 | 69.5 | 48 | 25 | 1 | 1 |
| Persistent | 72 | 70 | 24.0 | 51.6 | 80.8 | 46 | 18 | 6 | 0 |
| Persistent | 96 | 70 | 26.7 | 50.8 | 78.2 | 48 | 22 | 0 | 2 |

A Keep fell in 142 of 213 Budget rounds and 142 of 214 Persistent rounds. Sixteen of the 427 rounds timed out. No timed-out front ended with a live attacker flagged for over 20 seconds without progress. Seven living wide attackers had never engaged at a Budget timeout. There were none in Persistent. Some of these units may have been queuing behind other attackers. This measure alone cannot identify a broken path. Shorter fights can also cut off distant attackers before they reach a target. Full-footprint connectivity and forced breaches have separate regression tests.

Wardens won 7/9 Persistent campaigns as the active style. Engineers won 8/9 in Budget. Settlers won 0/9 and 1/9 respectively. Expansion-heavy plans appear too easy to punish. Different opposing personalities are paired with each style, so these counts do not rank styles independently.

## Original B4 verification

The .NET 8.0.419 Release solution build succeeded with 13 existing test-project warnings about nullable references and the Godot source generator. **562 tests passed, zero failed, zero skipped.** The Godot Debug build and standalone Release trial tool built cleanly. After the suite ran, a display-only change split the terrain and building drawing. The solution and Debug game were rebuilt, then the actual game resumed from a combat checkpoint.

Coverage includes exact settlement, staffing, survivor food, reserve units, refill ceilings, pinned orders, repair after losing stone supply, hidden previews, paid scouting, alternate founding positions, economy-specific recording matching, remapped landings, both-front casualties and result replay. The 2×2 flood and resource regression independently checks 128 seeds × three terrain profiles × three sizes. A symmetric invasion forces both Keeps to fall on the same tick.

### Reproduce from the repository root

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
dotnet build tools/CastleSiegeTrials -c Release
trial=tools/CastleSiegeTrials/bin/Release/net8.0/CastleSiegeTrials.dll
dotnet "$trial" --72 --terrain
dotnet "$trial" --72 --budget --paired
dotnet "$trial" --72 --persistent --paired
dotnet "$trial" --72 --persistent --splits
dotnet "$trial" --96 --budget --scenarios
dotnet "$trial" --96 --persistent --bench
```

Substitute `--48`, `--72` or `--96` and either mode. The trial tool prints to standard output. The Persistent campaigns were run twice to add same-type spending attribution. All original non-timing columns matched exactly on the second pass. The timing columns in campaign CSVs include contention from builds and other tests. Use the separate benchmark files below for timings.

### Performance

Release, Linux x64, shared CPU, workloads run sequentially after tests and campaign runs. Every value below is milliseconds. Generation averages 40 boards after warmup. Territory includes exploration on a developed kingdom (100 samples). Ledger uses 300 recalculations. Save, planning load and replay average 10, five and three operations respectively. Replay reconstructs a finished battle from its frozen inputs. The tick column averages full two-front steps in four Grand siege matches. The final two columns are p95 for whole steps that performed local searches or rebuilt path fields, respectively. Field rebuild takes precedence if both occurred.

| Mode and side | Map | Territory | Ledger | Save | Load | Replay | Tick | Local p95 | Rebuild p95 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| [Budget 48](trials/b4/bench-budget48.txt) | 6.3 | 5.21 | 0.247 | 20.9 | 120.1 | 568 | 0.479 | 0.19 | 6.48 |
| [Persistent 48](trials/b4/bench-persistent48.txt) | 10.8 | 8.51 | 0.583 | 11.4 | 31.6 | 335 | 0.244 | 0.05 | 4.00 |
| [Budget 72](trials/b4/bench-budget72.txt) | 10.6 | 1.87 | 0.119 | 15.7 | 112.0 | 715 | 0.434 | 0.27 | 6.88 |
| [Persistent 72](trials/b4/bench-persistent72.txt) | 19.8 | 8.80 | 0.571 | 41.7 | 156.5 | 475 | 0.448 | 0.14 | 8.29 |
| [Budget 96](trials/b4/bench-budget96.txt) | 41.7 | 1.99 | 0.072 | 13.3 | 44.3 | 709 | 0.663 | 0.27 | 8.78 |
| [Persistent 96](trials/b4/bench-persistent96.txt) | 33.4 | 5.43 | 0.275 | 42.1 | 103.6 | 680 | 0.794 | 0.12 | 14.60 |

The biggest simulation spikes coincide with rebuilding path fields. Even the heaviest mean tick took under 1 ms in Release. The game budgets 100 ms per tick at normal speed and 12.5 ms at 8×. Some Large rebuilds alone exceeded that faster budget. Machine load and different cities affect these short samples. Map generation is shared by both modes.

**Rendering is the main technical concern.** The [1080p wall-clock samples](trials/b4/rendering.txt) use the actual Debug game on Mesa llvmpipe with two software-rendering threads and both maps visible. At 8× on Large, the median of 22 samples was 0.85 FPS (range 0.3–2.9). This was visibly slow even with cached terrain. The 720p calibration used engine delta, which can be clamped under load, so I excluded those values from wall-clock comparisons. Hardware GPU performance remains untested.

The virtual display had no window manager. Forcibly terminating the earlier Godot processes triggered native errors during engine shutdown. On the final build I verified a [paused reload at tick 500](screens/b4-resumed.png), resumed and reached [timeout at tick 1,200](screens/b4-timeout.png). Both Keep values matched the uninterrupted simulation exactly, 736/850 at home and 591/850 away. The home Crown finished the round at 141 versus 117. The normal window close saved and exited cleanly.

## Tuning notes

- The opening food and wood sites are small enough that covering one with a wall or house matters. A free Keep, a gold-only woodcutter, 22 gold and two wood per settlement keep the low-tech path open. Construction can never immediately spend the wood that a new woodcutter will produce. All of these rules apply to both sides in Persistent.
- Blindly ranking visible iron by straight-line distance could put a rival's relay on the wrong side of a cliff. The revised planner floods back from known deposits through discovered passable land. It also prioritizes specialist buildings sooner and saves grant space for food and timber on the Grand siege preset.
- A Compact 42 trial failed when Wardens filled housing and could no longer support their standing army against Vanguard. The planner now balances residents against food, reserves headcount for survivors and explicitly disbands as a last resort. Player orders never disband automatically. The failing campaign has a regression test.
- A survey boundary prevents a reveal followed by a free undo. Budget towers and fortresses keep the survey fee if a player scraps them to release stone. This also lets Trim fix a quarry shortage. Persistent construction already reserves its full price at purchase.
- The larger maps use faster uncontested approaches in both modes. Large still comes with extra travel time and higher pathfinding cost. The UI shows full-map and Keep focus views. The final render change separates cached terrain draw commands from static buildings so a breach only invalidates the settlement drawing.

## Recommendation

Keep both options for the next human playtest. I favor **Persistent** for the decision between investing in expansion and recovering from a risky attack. Gold savings changed which orders were affordable, and a damaged army often had a real recovery path. I would keep **Budget** as the default and use it to test the siege mechanics without a long-term casualty bill. For the next balance pass, focus on the payoff from outer deposits, the role of the Settlers style and whether sending a strong garrison is too safe. These are local generated-opponent and recording tests. No network service, independent player study or hardware graphics benchmark was involved.
