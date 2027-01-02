# A3 playtest report

[Play A3](README.md) · [Buildings, units and gear](CATALOGUE.md) · [Matchup tables and telemetry](BALANCE.md) · [Final round log](trials.csv)

## Rendered game

Ran the Godot 4.6 stable .NET main scene on Linux with the Compatibility renderer, Mesa llvmpipe and an X11 virtual display. The opt-in [input tour](../../backpack-clash/Scripts/Clash/ClashGame.Playtest.cs) sends motion, press and release events through the game's normal input handler, then reads the actual rendered viewport. It uses an in-memory autosave and the regular save and recovery code. I inspected the captures at both requested window sizes. This is scripted UI coverage. Physical mouse handling, other operating systems and hardware GPU frame rates remain untested.

With the Debug build available, run each command with a display attached. Captures go to `user://a3-tour` and the process exits with the test status. Copy them out between runs to keep both resolutions.

```sh
godot --path backpack-clash --resolution 1280x720 -- --a3-tour
godot --path backpack-clash --resolution 1920x1080 -- --a3-tour
```

| Scenario on seed 42 | Evidence and observations |
|---|---|
| Setup | [720p](screenshots/setup.png) and [1080p](screenshots/setup-1080.png). The tour starts a match for each of the nine commanders and checks the active catalogue. |
| Marshal combined arms | The [House](screenshots/settlement.png) supports the Barracks and Market. The adjacent Archery Range contributes another 9 percentage points of rate. |
| Branch and item transfer | [Royal Guard preview](screenshots/branches.png) shows 29g for II and 32g for III. Demand increases from 4 to 5. [Drag Elite Training](screenshots/transfer.png) off the Archery Range into the [second slot](screenshots/advanced.png) alongside Conscription. The pair trades cadence for durability and damage. Menu and Resume preserved the transfer. |
| Other Marshal armies | [Volley](screenshots/volley.png) starts with Blast Arrows and elite infantry. [Economy](screenshots/marshal-cavalry.png) uses Heavy Cavalry with Elite Training, Barracks, two food sites and an upgraded Market. Same commander and seed, different units and investments. |
| Commercial district | The Merchant Prince’s [Guild Hall](screenshots/commerce.png) pays 4g plus 2g from a House every eight seconds. |
| Hunter economy | [Trappers](screenshots/wilderness.png) show the affected land and a four-food wilderness bonus. [Clearing one tree](screenshots/clearing.png) at (12,16) previews 12 → 11 food. Applied the change and undid it. |
| Beastmaster | [Tuskgard](screenshots/boars.png) gain recruitment from Trappers and War Drums. [Inspect the fight](screenshots/cavalry.png) against a Human Castellan. |
| Iron Warlord | [Ironclads](screenshots/ironclads.png) fight [Horde Lord in an Ork mirror](screenshots/mirror.png). Team labels, pennants, facing and ground markers distinguish owners. |
| Forge King | [Industrial district](screenshots/industry.png) and [1080p inspection](screenshots/industry-1080.png). A Mine boosts the Foundry. The Clan Hall receives 37 armor and 12% recruitment. |
| Master Engineer | Preview the [Cannon Tower branches](screenshots/artillery.png), purchase a [Howitzer](screenshots/howitzer.png), undo, then upgrade Rifle Range to Marksmen for the [mixed battle](screenshots/rifles.png). |
| Combat and replay | [Humans versus Orks](screenshots/battle.png), [commander inspection](screenshots/traits.png) and [1080p combat](screenshots/battle-1080.png). Paused, inspected, accelerated, finished, opened and exited replay, continued to round two. |
| Whole match | [Round five](screenshots/late.png) and [final report](screenshots/results.png). The Engineer beat the Horde Lord 5–4 on Standard. After the opening, the legal Siege planner handled player purchases and the tour used Fight and Finish each round. |

![A Royal Guard and Archery Range fighting an Ork army](screenshots/battle.png)

The round transition initially reset the shop to the full shared catalogue. The restored round-two roster now has a regression test. The playtest also prompted changes to preview affordability, level III support descriptions, combat commander inspection and consistent strategy names. The checked layouts kept the branch list, priority controls, second slot, full catalogue and fight button in view. Site labels can bunch together in dense formations. Toggle **L** or zoom in. Longer stat lists use **Tab**.

## Automated checks

From the repository root with .NET SDK 8.0.428 and Godot 4.6 stable .NET on PATH, run the following.

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
```

Both builds and the import succeeded. Release reported 13 warnings in the existing test project, including nullable diagnostics and a Godot source generator warning. Debug reported zero warnings. All **563 tests passed**, with zero skipped, including 28 A3 cases. The test runner also reported using its temporary artifacts directory. The Linux software display could not set V-Sync.

[Army tests](../../tests/BackpackClash.Simulation.Tests/ArmyTests.cs) cover every opening on all three seeds for each commander, all upgrade paths, illegal branches, price and refund checks, local economies, equipment movement, deterministic offers, deployed counters, large batches, save validation and battle reproduction. The combat probes exercise 46 troop production definitions and 19 firing defenses, including commander branches. Building-only siege gets a stationary city target. Duelists have to move and strike in a mirror. The tests retain the A2 35-item loop and separately check the expanded enum. No migration fixtures were edited.

## Offline league

```sh
dotnet build tools/BuildcraftTrials -c Release
dotnet run --project tools/BuildcraftTrials -c Release --no-build -- --a3 > a3-results.csv
```

The [runner](../../tools/BuildcraftTrials/ArmyTrials.cs) emits CSV on stdout and progress on stderr. Add `--pilot` for one seed without orientation controls using the current rules. Each full pass pairs all nine commanders in both orders, including exact mirrors, across 17 / Swarm, 42 / Ranged and 91 / Siege. Both sides use the same style, Standard difficulty and Keep only. One seed per style keeps this tractable but confounds terrain and strategy. Pure economy and elite rival plans, other difficulties and human play need separate comparisons.

The player city settles actual income, loot, scars and comeback resources. The opponent is the game's offline ghost with a 54-second intact income projection, no loot, no loss grant and no scars. The reverse control reruns each frozen battle in isolation and maps the resulting side back. This distinguishes geometric effects from differing budgets. The second battle contributes no additional match win. Timings use four concurrent workers on a shared cloud machine, sometimes alongside tests and rendering. Wall time varies with contention.

### Changes during testing

1. [Pilot](pilot.csv) covered 81 matches and 512 rounds. Merchant Prince won 2 of 18 appearances. All nine settling Merchant cities finished short of food. Forge King won 15 of 18. Adjusted food placement toward the hungriest troop site, placed commercial support closer to Markets and reduced early elite durability, including Kingsguard from 132 HP and 17 damage to 117 HP and 16 damage.
2. [First full league](first-league.csv) covered 243 matches and 1,542 rounds. The Merchant recovered to 26/54 and no settling Merchant ended short. Beastmaster won 45/54 and Iron Warlord 42/54. Castellan won 6/54. Reduced Tuskgard, Ironclad and Iron Boar durability and damage, lowered rider and armor bonuses, slowed the two elite Ork recruitment rates and improved the Castellan's defensive formation. Walls and towers now contribute 14 armor each up to three sources.
3. [Second full league](second-league.csv) covered 243 matches and 1,645 rounds. Beastmaster fell to 25/54, Iron Warlord to 24/54 and Castellan rose to 24/54. In 20 preparations the player planner spent nothing despite holding at least 70g. Added a fallback for crowded cities from turn four onward. Try improving an existing military site, then try another edge of town, a tower or support, and reassess food. Seed 17 Merchant versus Beastmaster is the regression case.
4. [Final run](trials.csv) covered 243 matches and 1,646 rounds plus 1,646 reverse controls in 425.4 seconds of elapsed runner time. Zero preparations met the same idle criterion. The regression city spent 56g on turn seven and added a site. Three match winners changed in favor of the settling player, Merchant versus Forge on 17, Engineer versus Engineer on 42 and Mountain versus Forge on 91.

### Final findings

**The results favor compact Dwarven investment.** Forge King won 39/54 appearances, including 25/27 with settlement and 14/27 as a ghost. He produced only 40.95 units per battle as the settling player, yet averaged 1,202 Keep damage. His discounted III, early Kingsguard and Foundry stack deserve a direct comparison with Hammerers and mixed ranged openings. Beastmaster split the six meetings with Forge King. Humans won 40/54 against Orks, Dwarves won 35/54 against Humans and Dwarves won 30/54 against Orks. Race records pooled across all appearances were 56.8% Dwarves, 53.1% Humans and 40.1% Orks, including mirrors.

**The two planning budgets matter.** The player side won 176/243 matches, including 25/27 exact commander mirrors. Final player boards had 924 level III sites to the ghosts' 629. The Horde Lord won 16/27 as player and 0/27 as a ghost, despite winning 24/27 first rounds as player. The fixed plans have little ability to pivot against armor or replace gear. Changing the budget, giving both sides the same settlement and crossing every style with every seed would better separate these effects. The three seed/style groups had 60, 58 and 58 player wins out of 81. No map blocked an opening.

**Comebacks were frequent.** Of 106 first-round defeats, the player recovered to win 79 matches. Of 106 first-round wins, the player held on to win 69. The Merchant Prince won only one opening fight as the player yet finished 20/27, averaging 53.82g of battle income. He lost five of six meetings with the Forge King across both roles. The extra 20g and sector award after defeat may make early economy too forgiving against these opponents. The data cannot isolate their effect from differences in army composition.

**Combat generally reached a city.** Mean match length was 6.77 rounds. Mean battle duration was 64.40 seconds. Keeps fell in 1,564 battles. Of 82 timeouts (5.0%), 51 were draws and 38 timeouts involved identical commanders. In 60 battles neither Keep took damage. Every commander's settling policy averaged over 800 Keep damage. Building-only siege can still queue behind packed infantry. Exact mirrors can spend the whole fight contesting the middle. Reversing the field agreed on all 1,646 outcomes in the final run. Earlier full passes each had a single loss versus draw discrepancy in a seed 42 Engineer mirror. That layout changed with the fallback. The general movement tie-break behavior remains a risk.

**Space and equipment affected investment.** Player cities allocated 78.9% of available food by volume. There was a local shortage in 306 preparations and 31 final commitments. Final player cities averaged 10.95 sites including the Keep, 4.62 purchased sectors and 8.29 equipped items. All 43 items appeared across both sides' final boards. Rapid Muster was the most frequent. The fixed upgrade order strongly favors Trappers, Plantations, Deep Cellars and the commander's signature branch. Their frequency alone cannot establish superiority over untried branches. Armor, additive haste and power have separate caps. Wave multipliers can still queue 18 recruits from a single Warband cycle. The large-batch test ran this pairing through a saved mirror to completion.

**Scale was manageable in this sample.** The two sides produced 100,261 and 87,182 troops in the forward battles. Mean peak was 41.28 simultaneous units. A Horde Lord versus Iron Warlord fight reached 161 alive on seed 42 in round nine, with 346 Horde troops produced. Forward combat alone averaged 369 ms, or 561 ms when the settling commander was Horde Lord. The slowest sample was a 4.58-second Marshal mirror. Fast-forwarding a dense battle can pause the UI while it computes. These timings exclude planning, rendering and orientation controls. See the [complete tables](BALANCE.md) for all nine matchups, food, damage, branch counts and equipment.
