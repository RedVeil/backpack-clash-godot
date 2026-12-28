# Prototype A2 · Playtest and balance report

[Launch and five-minute route](README.md) · [Complete catalogue](CATALOGUE.md) · [Raw trials](trials.csv) · [All captures](screenshots/)

**The most interesting decision was where to put the second Pikemen Camp.** At 22,17 it would have cost 63 gold after clearing the forest. Moving the first camp to 24,14 cost one credit and 28 gold. That left enough for another camp and a Plantation. A rotated Signal post later fit between their exits. The two camps shared reinforcements while their equipment made them fight differently.

![The second Signal post will reach both Crossbowmen and the elite Pikemen Camp.](screenshots/signal.png)

## Rendered playtests

I used mouse and keyboard input against the running Godot 4.6 stable .NET game on Linux, using the Compatibility renderer, Mesa llvmpipe and a virtual X display. I tested 1280×720 and 1920×1080. The screenshots are captures of that game during testing. Some show earlier wording before the last interface fixes. I used regular playback, pause, step, faster playback and Finish. Finish simulates the remaining ticks. Times below are simulation seconds from the report. Planning time includes inspection and waiting for input, and resets on resume.

### Orchard · 91 · Standard vs Elite

| Round | Plan | Battle | Deployed, own / rival | Keep damage taken / dealt | Result and choice |
|---|---:|---:|---:|---:|---|
| 1 | 23 s | 64.0 s | 24 / 37 | 1,600 / 0 | [Loss](screenshots/opening-loss.png). Heavy Cavalry with Breach Hammer and an income-heavy Farm. |
| 2 | 58 s | 44.0 s | 38 / 23 | 0 / 1,600 | [Win](screenshots/comeback.png). Pikemen, extra food, Stoneworks, Rapid Muster and Reserves. Four scars cleared. |
| 3 | 25 s | 38.0 s | 41 / 22 | 0 / 1,600 | Win. Rapid Muster on Battering Ram, Tower Shields on pikes and an Infirmary. [Full battlefield](screenshots/field.png) |
| 4 | 59 s | 39.8 s | 53 / 32 | 0 / 1,600 | Win. Ranged reinforcements with Piercing Bolts and Rear Guard. |
| 5 | 8 s | 66.6 s | 62 / 95 | 1,600 / 0 | [Loss](screenshots/bank.png). Banked 107 gold, took Poisoned Steel into the bag and kept the prior layout. Eleven buildings fell. |
| 6 | 84 s | 52.1 s | 87 / 67 | 0 / 1,600 | [Win](screenshots/recovery.png). Two new Pikemen Camps and a third Farm specialized into a Plantation. Seven scars cleared. |
| 7 | 38 s | 34.1 s | 74 / 50 | 0 / 1,600 | [Won 5–2](screenshots/orchard-win.png). Military District and Berserker Axe on the elite pikes. Two rotated Signal posts. |

- **Turning money into survival.** The [fertile Farm](screenshots/orchard.png) delivered 10.5 food over seven tiles and earned 4 gold every 12 s. The first loss left 113 gold. I took [four sectors](screenshots/expansion.png) with three credits and 10 gold, spent 49 on a Pikemen Camp, 14 each on a Farm and Stoneworks, 12 on level two, and 14 on Reserves. Rapid Muster was free. The [new line](screenshots/pikemen.png) spent the last gold and stayed supplied. I reopened the saved report after relaunch and inspected [Black Powder's health trade](screenshots/unequip.png) in round three.
- **The bottleneck was local.** At 20,10 the Archery Range [sealed an exit](screenshots/blocked.png). Moving one tile to 21,10 opened a path, but the new range and old pikes each received only 3 of 4 food despite unused capacity across town. Upgrading the nearby Farm solved both shortages. [Rear Guard and the Stoneworks](screenshots/crossbows.png) gave the crossbows 38 armor.
- **Late changes mattered.** Banking a whole round nearly lost the lead. The loss put 225 gold at my disposal. One new camp took Elite Training. The other took Poisoned Steel and Heavy Plating. I transferred Forest Training to cavalry, replacing Shock Lance. In round seven both Signal posts covered the elite camp, while the other two sites each got one post. [Sixteen buildings, six military exits and 26/26 supplied](screenshots/expanded-city.png) fit after nine sectors. The final attack cost 13 troops and broke the Keep in 34.1 s.

![Orchard final report after losing rounds one and five](screenshots/orchard-win.png)

### Other runs and interface checks

| Start and opponent | Observed outcome | What changed |
|---|---|---|
| **Twins**, 42, Standard vs Swarm | [5–0](screenshots/results.png). Final battle 53.3 s, 78 vs 79 deployed, 33 vs 65 lost. | The twin infantry lines held while Heavy Cavalry and a Catapult reached the city. I pinned Elite Training through a reroll and later rounds, then bought it for the siege crew. |
| **Quick**, 17, Standard vs Siege | [0–5](screenshots/defeat.png) in the earlier tower balance pass. Final battle 58.1 s. | Efficient Rations and Blast Arrows failed to stop the rams. I tried a Cannon and an Armoury, then sold both to fund faster cavalry with poison. Round four dealt 842 Keep damage, still short. This prompted the tower counter below. |
| **Volley**, 91, Standard vs Economy | [Opening win](screenshots/volley-win.png) in 73.0 s with 47 vs 58 deployed. | I added the Stoneworks, specialized both sites and slotted Last Stand. In combat I inspected a crossbow at 13 reach with a 1.8 s attack interval and 19% mitigation. I paused, stepped the replay and returned through the menu. |

In Twins I dragged gear, undid changes, specialized both Barracks and fitted an Industrial Furnace to the Smith. I left mid-fight at 5.8 s and resumed paused. Rotating a Guardhouse opened room for Stables adjacent to both sites. Military District changed its interval from 3.40 to 2.74 s. After round three I closed the game, relaunched and resumed at 3–0. A [Catapult, Efficient Rations and Plantation](screenshots/twins.png) brought the city to 18/18 supplied. The cavalry carried Military District, Vampiric Blade and Shock Lance in the [field](screenshots/battlefield.png).

I adjusted the interface after inspecting the rendered game. The camera fits owned territory or the shared field. Gear uses the sidebars, with a compact hover readout during combat. Gold dots identify equipped sites. The inspector separates troop hits from structure hits, reports idle production and identifies equipped items. Returning an item previews lost and restored stats. Sites with only one legal item stop offering extra paid levels.

![A paused crossbow inspection on the shared field](screenshots/combat.png)

## Balance trials

The [runner](../../tools/BuildcraftTrials/Program.cs) starts **Keep only** on Standard. Each of five strategies plays each of the other four on 17, 42 and 91. The left strategy receives real post-battle income, loot, scars and comeback rewards. The opposing strategy uses the same fixed projection as the in-game rival. Every battle is also fought with cities reversed and the outcome converted back to the original perspective. Only the original fight settles the match.

**Final run** — 60 complete matches, 401 rounds, 401 side-swapped controls, zero outcome disagreements. A second run reproduced all 401 CSV records exactly. Each strategy appeared in 12 matches in each role. Drawn battles count toward the player's loss cap and give neither strategy a battle win in the table.

| Strategy | Match wins as player / 12 | Match wins as rival / 12 | Total match wins / 24 | Battle wins / appearances |
|---|---:|---:|---:|---:|
| Legion · Elite | 10 | 5 | 15 | 97 / 164 |
| Vanguard · Swarm | 10 | 4 | 14 | 96 / 165 |
| Guild · Economy | 9 | 4 | 13 | 70 / 161 |
| Siege | 6 | 4 | 10 | 70 / 154 |
| Citadel · Ranged | 4 | 4 | 8 | 62 / 158 |

- **Pace.** Mean battle length was 65.84 s. Openers averaged 65.15 s and the fastest took 36.6 s. Keep destruction ended 387 battles. Fourteen reached the 112 s limit. The player's record was 231 wins, 164 losses and six draws.
- **Progression.** Fourteen matches lasted five rounds, 15 lasted six, 12 lasted seven, 14 lasted eight and five went all nine. The average final city had 14.9 buildings including the Keep, 9.42 equipped items and 7.22 additional sectors, about 65 extra tiles. Guild vs Vanguard on 42 reached 25 buildings, 14 items and 19 sectors.
- **Recovery.** The player won 17 of 29 matches that started with a loss. Guild vs Vanguard on 17 recovered from 0–4 to 5–4. Vanguard vs Citadel on the same seed lost a 4–0 lead. The player won 39/60 matches overall. The reward and ghost economy asymmetry matters even though the side reversal controls all agreed.
- **Pressure points.** The left planner ended 20/60 matches with unmet demand. It favors bodies even when extra food would improve an existing line. The final CSV contains 28 different equipped item kinds on the settling side. Rapid Muster appears frequently and large groups can overwhelm a thin screen. Repeated appearances of the same item on successive rounds are correlated. These runs cannot establish individual item win rates.

### Changes during testing

1. **More room and time.** I chose 135 initial tiles, a connected 3×3 purchase and credits every other round or after a setback. The Keep has 1,600 HP. Five wins allow time for a second or third equipped producer. The 42 gold stipend competes with the 12/20 cost of opening two slots and an 8–18 gold item. The extra 20 after a loss can pay for a Farm and a reroll.
2. **Siege and swarm.** In an initial 30-match sample, Siege won 7/67 battles and no matches. Vanguard won 53/77 battles. I cut Workshop cost from 36 to 30 and its interval from 6 to 5 s, increased ram HP from 145 to 182, shortened Battering Ram production from 4.5 to 3.9 s and paired rams with infantry. I slowed Guardhouse production from 2.25 to 2.65 s and raised projected rival income time from 45 to 54 s. In the next 30-match sample Siege won 35/78 battles and Vanguard 49/91. Several variables changed together.
3. **Ranged and defense.** Trying faster Archery Range and Crossbowmen cycles gave Citadel 29/76 battle wins in a third 30-match sample, down from 32/78. I restored 3.5 and 3.6 s. After the Quick loss I gave towers +80% against siege. A direct combat regression checks a Repeater against a shielded ram. The league plans do not buy towers, so that change still needs more player matches.
4. **Limits on stacking.** One-copy rules, a frozen armor transfer pass, capped area effects, serialized exits and direct-hit-only triggers keep repeated support and bonus waves bounded. See [stacking and event order](CATALOGUE.md#stacking-and-event-order).

## Reproduce

From the repository root with .NET 8 and Godot 4.6 .NET installed, build the game as in the [launch guide](README.md#launch). Run the following separately so build logs stay out of the CSV.

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build tools/BuildcraftTrials -c Release
dotnet run --project tools/BuildcraftTrials -c Release --no-build > trials-local.csv
```

The [CSV](trials.csv) has one row per original battle. The columns `lost` and `killed` count buildings. `sites` includes the Keep, `sectors` excludes opening land, `gold` is unspent planning gold, `unmet` is local food shortfall, and `city` and `gear` use internal IDs. The last row of each seed, strategy and rival group determines the match result.

**Verified here** with SDK 8.0.428, restored dependencies and the final builds using `--no-restore`. The Release solution built with zero errors and 13 warnings in the existing test project, including nullable warnings and the Godot source generator. The Debug Godot project built cleanly. All **535 tests passed**, with zero skipped. This includes 502 previous cases and [33 A2 cases](../../tests/BackpackClash.Simulation.Tests/BuildcraftTests.cs) covering sector topology, prices, eligibility, reservations, item identity, transfers, specialization, sales, effect resolution, support destruction, queues, opponents, saves, settlement and replay. The editor import and game ran under Godot .NET. The virtual display logged an unsupported V-Sync warning.

## Limits

- These are scripted offline rivals. They use legal commands and never inspect your city. Their projected economy assumes intact sites earning for 54 seconds plus the stipend, with no loot or loss reward. The player gets actual results. Legion and Vanguard were stronger than Citadel in this sample. Harder difficulties, tower-heavy layouts and rare item combinations have less coverage.
- Three map seeds and fixed opening courts keep comparisons repeatable. Some fights resolve quickly once a breach opens. At full zoom-out, overlap makes a large melee difficult to inspect. Pause and zoom to check a unit. The inspector reports intact-city estimates before combat. Door congestion can delay actual deployments.
- Military sites and Farms offer the widest combinations. Support buildings, Markets and towers have fewer compatible items. A pinned offer can outlive its target. The last paid slot sometimes suggests a site you have yet to build.
- One local A2 save, with no conversion of earlier saves. The project requires the checkout and Godot .NET. Testing used Linux software rendering. Other desktop platforms and standalone exports remain unverified.

## Comparison sheet

Use 1 for poor and 5 for excellent. For repetitive work, 5 means very little repetition. Try two openings against the same seed and rival.

| Measure | First build | Second build | One change worth keeping |
|---|---|---|---|
| Opening clarity | | | |
| Meaningful placement and gear choices | | | |
| Combat readability | | | |
| Comeback potential | | | |
| Freedom from repetitive work | | | |
| Desire to play again | | | |
