# A6.1 playtest

[Launch and controls](README.md) · [Catalogue](CATALOGUE.md) · [Rendered route](../../backpack-clash/Scripts/CityDefense/CityGame.Tour.cs) · [Frontline tests](../../tests/BackpackClash.Simulation.Tests/FrontlineTests.cs) · [City tests](../../tests/BackpackClash.Simulation.Tests/CityDefenseTests.cs)

## What ran

.NET SDK 8.0.428, Godot 4.6 stable .NET, Linux, Compatibility renderer, Mesa llvmpipe on a virtual X display. The release solution build passed with the same 13 warnings as the baseline, including the test project's Godot generator warning. The Debug game build had zero warnings. Editor import passed and regenerated missing UIDs for older scripts from cache. The full suite passed **662 of 662**, including 624 earlier cases, 23 city cases and 15 frontline cases. The virtual display reported unsupported V-Sync. Two ordinary launches used the default scene and disk saves. A completed v6.2 save written by the preceding build replayed at its original 3,405 to 3,810. Automated cases cover migration from v6.1, frozen opponents, active tick recovery, old report replay, local recording reuse, settlement history, Finish and 1×, 2× and 4× stepping.

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash -- --a6-tour
```

The last command needs a display. It uses isolated memory stores, scripted input on the main scene and rendered viewport captures in `user://a6-tour`. It steps or finishes battles directly to keep the check short. A failed assertion exits with an error. No human enjoyment or planning-time measurements were collected.

## Frontline examples

![Different lanes pay each side at the same time](screenshots/split.png)

The rendered route pairs existing round-three starters at 0–2 for the first four checks. The final conquest example uses a deliberately extreme test layout. All scoring, paths, attacks and captures come from the game simulation.

| Situation | What to look for |
|---|---|
| [Neutral start](screenshots/neutral.png) and [two advances](screenshots/advance.png) | Redvale 1 against Goldleaf 3. All three lanes begin at 50%. At 21 seconds blue controls most of center and south. |
| [Split control](screenshots/split.png) and [lane hover](screenshots/lane-detail.png) | At 33 seconds red earns points in the north while blue earns them on both other roads. The tooltip keeps both players' lane totals. |
| [Curved lane](screenshots/curve.png) | Redvale 1 against Goldleaf 27. The center marker follows the turn up from the river at 18 seconds. |
| [Captured north](screenshots/captured.png), [timeout](screenshots/territory-win.png) and [score hover](screenshots/score-detail.png) | Redvale 17 trails Goldleaf 27 by 3,405 to 3,557 before control. The captured lane keeps paying after the troops disappear. Control adds 324.3755 vs 15.6825, reversing the result to **3,729.3755 vs 3,572.6825**. |
| [Conquest from behind](screenshots/override.png) | A Barracks faces six Markets with Merchants and two Workshops. At 70.5 seconds the attacker wins by taking a second bastion despite trailing **3,354.3075 to 3,420**. This isolates victory priority and does not model an opening shop. |

## Rendered scenarios

| What to inspect | Evidence |
|---|---|
| Initial city and six paid offers | [1280 × 720](screenshots/opening.png) |
| Moving the Barracks and Market to the far edge leaves both buildings behind the center bastion | [Rear plots](screenshots/rear.png) |
| Banner changes neighboring infantry from 36 to 46 HP | [Before and after](screenshots/synergy.png) |
| Engineer increases tower reach from 3.3 to 4.8 tiles | [1920 × 1080](screenshots/engineer.png) |
| Archery Range rotates behind the center bastion | [Assignment](screenshots/army.png) |
| Heavy Armor adds 3 armor, then transfers to archers | [Equipment preview](screenshots/equipment.png) |
| Live resizing in preparation | [2560 × 1440](screenshots/large.png) · [2560 × 1080](screenshots/wide.png) · [1024 × 768](screenshots/narrow.png) |
| Live resizing in combat | 1280 × 720 → 1920 × 1080 → [1024 × 768](screenshots/combat-narrow.png) → 1280 × 720 |
| Terrain blocks the north road, then fits and reroutes it | [Rejected](screenshots/blocked.png) · [Legal bend](screenshots/expansion.png) |
| Multiple production cycles, bent roads and fighting | [Round three](screenshots/fronts.png) |

**Seed 42, 0–3.** Scripted drags covered buying, storing, retrieving, attaching, removal, moving a tower, rejecting overlap and rotating the Archery Range and Market. The route pinned and rerolled, undid the edit, restored the frozen rival, pressed Fight, restored tick 310, changed speed, paused, finished, replayed and pressed Continue. It drew a valid bend after rejecting a blocked lane. The economic planner handled later shopping. The three opponents were Goldleaf 11, Ironwood 14 and Highwater 136. [Developed city](screenshots/developed.png) · [Run end](screenshots/final.png)

The initial rendered check exposed a stale reserve control on Continue. Rebuilding the controls before resetting the camera fixed the crash. Moving inspection text away from the pointer uncovered adjacent targets. The final rerun included both transitions and a new campaign. A separate seed 1 check attached and transferred Heavy Armor against a local recording.

**Offensive seed 178, 5–1.** In [round three](screenshots/fronts.png), the army pushed across bent roads and [took a second bastion](screenshots/conquest.png) at 53.8 seconds against Goldleaf 75.

**Economic seed 170, 5–2.** In [round six](screenshots/comeback.png), the player finished one bastion down, with zero control points. Production worth 2,691 points brought the total to 4,691. Redvale 25 scored 3,000 from bastions, 891 from production and 698.539 from control, for 4,589.539.

## Same battles at four rates

Run `dotnet run -c Release --project tools/CityTrials` from the repository root. The [tool](../../tools/CityTrials/Program.cs) loads the unchanged A6 pack of 171 cities from 66 sources across all 15 records, with no local recordings. It uses seeds 170–181 for each strategy. The optional `--generate` flag replaces the pack using current campaign rules. Leave it off to reproduce these pairings.

The 48 campaigns used the default rate of 5. We recorded 256 battles, including 240 timeouts and 16 conquests. A separate save and reload check reproduced all 256 reports and their campaign histories. Across all 512 player results the mean was **181.39 territorial points** and **1,129.90 economic points**. For each completed battle we kept combat, production and bastions fixed, then scaled the same earned control totals by 0, 0.5, 1 or 2. A zero cap recovers the previous timeout formula. Conquest always takes priority. These comparisons hold later opponents fixed even if a different result would have changed the campaign.

| Cap per lane per second | Changed timeouts vs zero | Draws in 256 battles | Economy wins against pressure | First captor wins | First captor wins at timeout |
|---|---:|---:|---:|---:|---:|
| 0 | 0 / 240 | 7 (2.7%) | 99 / 147 | 102 / 132 | 86 / 116 |
| 2.5 | 13 (5.4%) | 0 | 93 / 147 | 106 / 132 | 90 / 116 |
| **5** | **23 (9.6%)** | **0** | **83 / 147** | **111 / 132** | **95 / 116** |
| 10 | 43 (17.9%) | 0 | 63 / 147 | 115 / 132 | 99 / 116 |

A change includes breaking a tie. The economy comparison selects timeouts where the side with more production points earned fewer control points. At 5, that side still won 56.5% of those fights. The first captor is the side ahead on surviving bastions on the tick of the first loss. Equal simultaneous losses and fights without a capture have no first captor. Among timeouts with a first captor, its win rate rose from 74.1% to 81.9%. Capturing first is correlated with army strength, so this is not a causal estimate.

### Strategy results

Each row counts the trial player's side only. Mean points, conquest wins and campaign wins use the default rate. The four win counts reprice the same fights.

| Strategy | Battles | Mean control | Mean economy | Wins at 0 | At 2.5 | At 5 | At 10 | Conquest wins | Runs won out of 12 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Offensive | 67 | 338.32 | 616.76 | 33 | 36 | 36 | 39 | 7 | 3 |
| Defensive | 55 | 145.73 | 709.20 | 17 | 18 | 19 | 20 | 0 | 0 |
| Economic | 65 | 131.41 | 1,841.88 | 43 | 43 | 40 | 39 | 1 | 6 |
| Mixed | 69 | 230.13 | 1,078.61 | 39 | 38 | 38 | 43 | 4 | 2 |

**Keep the cap at 5.** Offensive builds earned the most control. Pressure changed roughly one timeout in ten while economic builds retained the highest win rate. At 10 nearly one in five timeouts changed. Combat, production, shop prices and rewards were unchanged.

## Limitations and next playtest

- **240 of 256 fights reached timeout.** Economic builds had the most wins. The defensive planner never won by conquest. Try the same shop with more forward pressure and compare the value of losing a lane to fund production.
- Roads have separate routing bands and three marching files. Tight bends and large reinforcements can obscure individual sprites. Tower circles show range from each occupied plot. Piercing and splash use distance along a lane.
- Desktop mouse and keyboard only. The full checkout is required. A hard interruption may lose up to three seconds of combat since the last checkpoint. The two A6 save copies are separate from older prototypes.
- The planner does limited rearrangement. The small comparison uses related strategies for both library generation and evaluation. It cannot predict human win rates.

For a human playtest, note planning time per round, the first purchase that changed a lane, whether the winning score was clear, which action felt repetitive and whether you wanted another run.
