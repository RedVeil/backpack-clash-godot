# A6.2 playtest

[Launch and controls](README.md) · [Catalogue](CATALOGUE.md) · [CityTrials](../../tools/CityTrials/Program.cs) · [Baseline output](baseline.txt) · [Shipping settings output](trials.txt)

**Keep 60g to open, 14g plus trade thereafter, and 3g per shop reroll. Raise direct tower hits to 115% and keep the A6.1 frontline.** The most useful improvement was local defense. With similar gold invested in towers and army buildings, 52 of 81 defenders kept all three forts, up from 34. Dedicated defense still struggled to turn survival into campaign wins. Human tests should focus on when to switch from holding roads to producing goods or recruits.

## Rendered walkthrough

Godot 4.6 stable .NET, Linux, Compatibility renderer, Mesa llvmpipe on a virtual X display. The opt-in tour drives the default scene with scripted pointer input, actual buttons, in-memory saves and the shipped library. Captures are from the live viewport. The window changed size in one session.

| What to inspect | Evidence |
|---|---|
| Empty city, both sides visible, six paid offers | [1280 × 720](screenshots/opening.png) |
| Move and rotate the 35 plots, then carry five buildings with two upgrades | [Rotation](screenshots/rotate.png) · [Carried inventory](screenshots/carried.png) |
| Three separate fort moves and automatic gates, two bastions protected by two towers | [Roads, destinations and coverage](screenshots/coverage.png) |
| Rejected short road, blocked expansion and a longer legal road | [Too short](screenshots/short.png) · [Blocked](screenshots/blocked.png) · [Longer](screenshots/expansion.png) |
| Pin and reroll each category, hover Engineer, buy and move gear | [Buildings](screenshots/pinned.png) · [Upgrades](screenshots/upgrades.png) |
| Shop and map during live resize | [1920 × 1080](screenshots/purchases.png) · [2560 × 1440](screenshots/large.png) · [2560 × 1080](screenshots/wide.png) · [1024 × 768](screenshots/narrow.png) |
| Four legal openings from the same seed | [Compact economy](screenshots/economic.png) · [Forward army](screenshots/offensive.png) · [Rear defense](screenshots/defensive.png) · [Concentrated defense and economy](screenshots/turtle.png) |
| Tick 310 resume, frontline and score inspection, replay | [Battle](screenshots/battle.png) · [Narrow battle](screenshots/combat-narrow.png) · [Lane](screenshots/lane-detail.png) · [Totals](screenshots/score-detail.png) |
| Continued preparation and campaign end | [Expansion choices](screenshots/round2.png) · [Round three](screenshots/developed.png) · [Final report](screenshots/final.png) |

Seed 42 spent 38g on Stables, Banner, Ballista, Mortar and Mine, 8g on Engineer and Heavy Armor, and 6g on two rerolls. The remaining 8g carried over. The tour also bought an Engineer into reserve before a tower existed, undid the edit, switched shelves with a selection, moved a Banner through reserve, removed and restored equipment, then reset and rotated the occupied city. It verified that the rival remained frozen, resumed at tick 310 and checked the replay against the original result. Mixed planning took over after the first fight and manual expansion. The run finished 2–3 against Highwater 9, Redvale 51, Goldleaf 13, Ironwood 2 and Redvale 71.

Three separate same-record examples use cities from the generated library.

- **[Defensive economy](screenshots/hold-front.png)** kept all three bastions. Stonebank 15 produced 585 points against Redvale 6's 221.728 control. [It won 3,585 to 3,221.728](screenshots/hold.png).
- **[Military pressure](screenshots/conquest-front.png)** broke Ironwood 52's second bastion at 80.7 seconds. [Redvale 26 won by conquest](screenshots/conquest.png).
- **[Control decided a timeout](screenshots/territory-win.png)** when Ironwood 7's 105.194 control outweighed a 45-point production deficit against Ironwood 2.

## Campaign results

The first comparison used the empty city, two shops and configurable starts with **unchanged combat**. The second regenerated the pool and played fresh campaigns at 115% direct tower damage. Each used seeds 170–189 per strategy, recorded opponents, legal purchases, normal settlement and the five-win or three-loss stopping rule. The classic column fixes the player's opening to A6.1 coordinates under baseline combat while opponents still vary. Campaigns can diverge after one different result, so the denominators differ.

| Planner | Classic geometry, 100% | Custom, 100% | Custom, 115% | Campaigns won / 20 at 115% | Conquest wins / fights | Timeout wins / fights |
|---|---:|---:|---:|---:|---:|---:|
| Offensive | 75/123 | 90/128 | 79/124 | 9 | 41/45 | 38/79 |
| Defensive | 36/95 | 36/95 | 37/97 | 0 | 14/15 | 23/82 |
| Economic | 19/79 | 15/75 | 19/79 | 0 | 0/49 | 19/30 |
| Mixed | 78/117 | 81/118 | 89/132 | 14 | 30/45 | 59/87 |
| Turtle | 32/92 | 32/89 | 41/99 | 1 | 0/10 | 41/89 |

The final sample contained 531 battles, 164 conquests, 367 timeouts, no draws and 84 distinct openings. These are player-side results against a record-matched pool. Each policy starts with identical shop seeds. Offensive prioritizes army and military support. Defensive prioritizes towers and allows one army building and one producer. Economic takes producers and their bonuses. Mixed buys army and producers. Turtle buys towers and producers with no purchased troops. All retain militia.

**Why A6.1's economic record was misleading.** That player started with two recruiting sites, a Watchtower and two producers. It could also take a free item and buy off-strategy. In A6.2, pure producers won 19 of 30 timeouts but lost all 49 conquests. They averaged 668 economic points at first capture in those fights. A large score still cannot stop the second capture. The turtle planner won 35 of 62 timeouts while behind on control and 1 of 12 while behind on bastions. Mixed armies recovered 5 of 18 such bastion deficits. Keeping the original coefficients preserves a difficult but achievable comeback.

### Geometry and investment

Roads measure mean distance from a bastion to the fixed mid-bridge, including half the bridge, averaged over three lanes in each run's first and final fight. First fall measures seconds to either side's first destroyed bastion among battles with a fall. The adjacent column is the player's production score then. Other means use all fights, including early finishes.

| Style | Roads, first → last | First fall (fights) | Economy then | Final economy | Control earned / conceded | Layouts / 20 |
|---|---:|---:|---:|---:|---:|---:|
| Offensive | 6.00 → 6.00 | 42.3 (103) | 0 | 0 | 371 / 99 | 19 |
| Defensive | 12.17 → 14.90 | 44.4 (35) | 134 | 278 | 102 / 148 | 19 |
| Economic | 7.22 → 7.22 | 31.4 (49) | 668 | 1,603 | 1 / 153 | 12 |
| Mixed | 8.65 → 8.92 | 38.5 (91) | 450 | 1,010 | 235 / 149 | 20 |
| Turtle | 11.75 → 14.15 | 50.4 (22) | 512 | 1,031 | 0 / 161 | 14 |

| Style | Tower gold | Army building gold | Tower damage | Lanes with overlapping coverage |
|---|---:|---:|---:|---:|
| Offensive | 0 | 51.7 | 0 | 0 |
| Defensive | 43.5 | 9.4 | 1,551 | 2.71 |
| Economic | 0 | 0 | 0 | 0 |
| Mixed | 0 | 39.2 | 0 | 0 |
| Turtle | 41.6 | 0 | 1,413 | 2.75 |

Investment is paid cost on the board, excluding gear and support. Tower damage counts direct HP removed after armor, capped at remaining HP and excluding status ticks. Overlap means at least two towers cover one common cell of a local lane. The original starts already supported 2.75 and 2.73 overlapping lanes for defense and turtle at baseline. Custom starts alone did little for either policy. Offensive players benefited more. The 4–20 opening limit leaves the old ten-step distance inside the range and lets rear openings more than double the travel of typical forward openings. Retain the current ranges and Engineer.

## Controlled comparisons

Replaying the **same 531 pairs** isolates combat effects from draft and matchmaking changes. The multiplier applies to both sides, before armor, with integer rounding. Only the shipping row set the campaigns' progression.

| Direct hits | Tower contest | Offensive wins | Defensive | Economic | Mixed | Turtle | Conquests | Mean defense / turtle damage |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| 100% | Off | 91 | 35 | 19 | 95 | 37 | 180 | 1,348 |
| **115%** | **Off** | **79** | **37** | **19** | **89** | **41** | **164** | **1,481** |
| 130% | Off | 75 | 40 | 19 | 88 | 43 | 154 | 1,620 |
| 100% | On | 86 | 36 | 19 | 94 | 37 | 180 | 1,348 |
| 115% | On | 78 | 37 | 19 | 88 | 41 | 164 | 1,481 |

**Comparable purchases.** From 150 same-seed defensive versus offensive openings (400–549), 81 had direct tower and army costs within 6g, averaging 25.3g versus 27.8g. Both used the same starting funds. Support, geometry and upgrades could differ between sides. Each pair stayed fixed across multipliers.

| Direct hits | Defense wins / 81 | All three held | Defense conquered | Tower damage |
|---|---:|---:|---:|---:|
| 100% | 18 | 34 | 8 | 2,172 |
| 115% | 27 | 52 | 6 | 2,381 |
| 130% | 36 | 56 | 3 | 2,554 |

**Adopt 115%.** It recovered 18 intact defenses over the original damage. The next increase recovered four more and halved the remaining conquests in that comparison. Keeping the smaller increase preserves more opportunities for a breakthrough. The 130% setting merits another look if human defenders still cannot hold two lanes.

**Keep contest experimental.** With `BattleRules.Contest` enabled, a defending tower covering the opposing second soldier halves the invading pressure unless a third living invader is at most one tile behind that second soldier. Coverage is binary. Empty roads yield no new pressure, and towers never claim the other bank. Captures still lock control. Against the 115% campaign results it flipped four outcomes, left both defensive win totals unchanged and made scoring harder to explain. The default still measures supported advances only.

## Continuing purchases

Players spent 57.38g of 60g in round one, including rerolls. Every sampled continuing round produced a purchase at 14g, even after losing the free item. Keep 14g. The 18g and 22g alternatives increased throughput without resolving an observed affordability block. The comparison changes only the player's continuing grant against the shipped opponent pack. Different results change later matchups and sample sizes.

| Round | 14g fights | Items at 14g | Total spent | Upgrades per fight (% buying) | Building / upgrade rolls | Items at 18g | Items at 22g |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | 100 | 8.45 | 57.38g | 2.17 (90%) | 1.64 / 0.06 | 8.45 | 8.45 |
| 2 | 100 | 2.53 | 15.72g | 0.65 (61%) | 0.06 / 0.05 | 3.04 | 3.67 |
| 3 | 100 | 2.45 | 15.52g | 0.67 (55%) | 0.06 / 0.04 | 3.16 | 3.83 |
| 4 | 87 | 2.48 | 15.84g | 0.69 (59%) | 0.09 / 0.02 | 3.10 | 3.73 |
| 5 | 65 | 2.35 | 15.37g | 0.68 (63%) | 0.02 / 0.02 | 3.09 | 3.94 |
| 6 | 50 | 2.42 | 15.46g | 0.72 (54%) | 0.02 / 0.02 | 3.09 | 3.88 |
| 7 | 29 | 2.38 | 15.34g | 0.86 (72%) | 0.03 / 0.00 | 3.29 | 4.04 |

## Verification and limits

- CityTrials exercised 1,274 single edits from the suggested opening, sweeping every cell for each fort and all four island rotations. It accepted 200 and rejected 1,074, including 25 blocked approaches. The sweep deliberately includes out-of-bounds footprints, occupied cells, incorrect ordering and length violations. No accepted road was disconnected, overlapped another or entered construction land. The regression suite also exercises every piece, rotation and anchor on the classic layout, a bottleneck requiring a different routing order, and mirrored custom expansions.
- The router tries all six lane orders but does not enumerate every non-shortest path. It can conservatively reject a tight layout. A rejected edit leaves the previous city untouched. Move a fort out of the way, then try the land again.
- The planner samples plausible openings and greedily scores placements. It does not counterbuild against the visible rival, save for a pinned combo or globally repack after expansion. Pure economic and turtle policies intentionally exclude army purchases. Repeated seeds, record matching and the same planner family on both sides limit generalization. These are automated playtests. Human strategy viability remains open.
- Shipped recordings are sampled from 200 legal seeded runs (80000–80199), with up to three examples per strategy and record. All 15 legal records appear. Earlier data remains in its separate directory.
- All 670 regression tests passed with no skips. The project was built with .NET 8.0.428 and imported with Godot 4.6 .NET. The Godot Debug build was clean. The Release solution build reported existing nullable warnings and a Godot source-generator warning in the test project. The software display did not support changing V-Sync.

## Reproduce from the repository root

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash -- --a6-tour
dotnet run --project tools/CityTrials -c Release -- --baseline
dotnet run --project tools/CityTrials -c Release
```

The tour writes PNGs to `user://a6-tour`. The baseline builds its own 100% league in memory. To regenerate the shipping pack explicitly, run `dotnet run --project tools/CityTrials -c Release -- --generate --only`. Change `Book` for starting gold, stipend and reroll prices, `Terrain` for opening bounds and `BattleRules.Default` for direct damage or contest. Regenerate after changing fingerprinted rules.
