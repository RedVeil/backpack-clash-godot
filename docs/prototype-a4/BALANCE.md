# A4 balance observations

[Playtest and reproduction](PLAYTEST.md) · [Baseline CSV](trials.csv) · [Growing libraries CSV](mixed.csv) · [Starter records](MATCHMAKING.md)

**57 of 306 runs reached five wins (18.6%).** The automated players won 789 of 1,610 individual battles (49.0%). The most concerning outcome was the finish from 0–2. Just one of 70 cities won its remaining five battles. The shorter run still left time to specialize. In 261 runs (85.3%) the city committed at least one level III building.

## Progression

The baseline uses 34 independent runs per commander on different seeds from generation. Each starts Keep only with an empty recording store and the same starter pack. The five spending styles and six seed variants vary the planner. Commanders, styles, seeds and variant are partially correlated. These are measurements of automated builds against a fixed population. They cannot establish a human player's odds.

| Final record | Runs |
|---|---:|
| 5–0 | 12 |
| 5–1 | 16 |
| 5–2 | 29 |
| 4–3 | 53 |
| 3–3 | 44 |
| 2–3 | 51 |
| 1–3 | 58 |
| 0–3 | 43 |

The average run lasted **5.26 battles**. Three defeats eliminated 249 runs (81.4%). Round seven drew 82 cities (26.8%) to 4–2 and 29 of those won. There were 792 outright battle losses and 29 draws.

| Opening | Successful runs | Rate |
|---|---:|---:|
| Won first | 36 / 148 | 24.3% |
| Lost first outright | 19 / 152 | 12.5% |
| Drew first | 2 / 6 | 33.3% |
| Lost a life first, including draws | 21 / 158 | 13.3% |
| Started 0–2 | 1 / 70 | 1.4% |
| Started 2–0 | 28 / 80 | 35.0% |

For independent fair battles the chance of winning at least five of seven is (21 + 7 + 1) / 128 = **22.66%**. From 0–2 the same model gives 1 / 32 = 3.125%. One recovery is a small sample. The lower observed conversion warrants more study with different build policies before changing the rules.

## Matchmaking

| Measure | Fresh installs | Growing libraries |
|---|---:|---:|
| Complete runs | 306 | 72 |
| Battles | 1,610 | 372 |
| Exact stage | 100% | 100% |
| Same-round fallback / cross-round | 0 / 0 | 0 / 0 |
| Generated / recorded | 1,610 / 0 | 230 / 142 |
| Mean distinct rival runs per run | 5.26 | 5.17 |
| Repeated source / content within run | 0 / 0 | 0 / 0 |
| Commander already seen within run | 349 | 75 |
| Invalid candidates logged | 0 | 0 |

The baseline sampled all 252 generated sources and 916 different city contents. There were 144 consecutive commander repeats in 1,304 transitions, 534 same-race battles and 209 exact commander mirrors. Repeated commanders are legal. In the separate test four isolated installations each recorded 18 automated runs through the player recording path. The recorded share was 38.2% overall and 44.7% (88/197) over the last nine runs of each series. The 50% preference only applies when fresh candidates of both origins compete at equal stage. These recordings model local play. No human data was collected.

Baseline index loading took **287 ms** for a 1,572,263-byte pack. An explicit validation sweep over all 1,317 bodies took 11.8 seconds including startup. This sweep runs in the evaluation tool only. Selection through command completion, including validation, battlefield creation and session construction, measured 35.6 ms median, 47.3 ms mean, 117.0 ms p95 and 489.4 ms maximum. This upper bound on selection time excludes autosave and rendering. Four workers shared a Cloud computer with other checks. Timing varies with workload.

## Race and commander

| Player | Battle victories | Battle rate | Successful runs | Run rate |
|---|---:|---:|---:|---:|
| Humans | 272 / 543 | 50.1% | 20 / 102 | 19.6% |
| Orks | 280 / 564 | 49.6% | 14 / 102 | 13.7% |
| Dwarves | 237 / 503 | 47.1% | 23 / 102 | 22.5% |
| Marshal | 117 / 199 | 58.8% | 10 / 34 | 29.4% |
| Merchant Prince | 74 / 165 | 44.8% | 8 / 34 | 23.5% |
| Castellan | 81 / 179 | 45.3% | 2 / 34 | 5.9% |
| Beastmaster | 102 / 192 | 53.1% | 8 / 34 | 23.5% |
| Iron Warlord | 86 / 188 | 45.7% | 0 / 34 | 0.0% |
| Horde Lord | 92 / 184 | 50.0% | 6 / 34 | 17.6% |
| Forge King | 107 / 183 | 58.5% | 14 / 34 | 41.2% |
| Master Engineer | 66 / 157 | 42.0% | 6 / 34 | 17.6% |
| Mountain Lord | 64 / 163 | 39.3% | 3 / 34 | 8.8% |

**The Forge King still converts well.** The [A3 league](../prototype-a3/PLAYTEST.md) also favored compact Dwarven investment. The old league combined two roles and used a five-loss goal and projected ghost income, so direct percentage changes would be misleading. A4 Dwarves won the fewest individual battles proportionally, yet completed the most runs. The Forge King accounted for 14 of their 23 completions.

**Iron Warlord reached four wins in 12 runs and lost all 16 attempts at the fifth.** Every one ended by Keep destruction. Only one of those 16 cities fielded Throwers. They started those rounds with 77.6g on average compared with 97.8g for Forge King and 91.4g for Marshal, and met Marshal six times. The 12 Warlord cities reaching round seven averaged 3.5 level III sites and 7.5 equipped items. The logs show investment and deployment, with little ranged variety. Compare a Thrower opening and earlier Scrap economy against the same late pool before changing armor or recruitment. No baseline preparation spent zero with at least 70g available.

**Late pools narrow unevenly.** All nine commanders appear at 4–2, with 14 Marshals, 10 Merchant Princes, nine Forge Kings, seven each of Beastmaster and Horde Lord, five Mountain Lords, three Master Engineers, two Iron Warlords and one Castellan. The 4–0 pool has six commanders, including six Marshals in 16 entries. No commander has a majority. The 82 sampled deciders drew Marshal 28 times and never drew Castellan. A rare surviving build can be absent in an evaluation even with full pack coverage. Every source starts with the same budget and commander counts. Record survival and predictable planning preferences both shape this mix.

## Economy per preparation and battle

Values are means for cities still playing that round. Bank is unspent gold at commitment. Production and loot come from that fight. Round-to-round averages change as cities leave the sample.

| R | Cities | Available | Spent | Bank | Production | Loot | Sites built | Upgrades | Paid gear | Equipped | Sectors bought |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 306 | 102.00 | 96.08 | 5.92 | 7.82 | 3.05 | 3.53 | 0.52 | 0.37 | 1.33 | 0.15 |
| 2 | 306 | 58.78 | 46.37 | 12.42 | 18.66 | 4.29 | 0.91 | 1.37 | 0.06 | 2.23 | 0.16 |
| 3 | 306 | 77.37 | 70.05 | 7.31 | 22.05 | 5.16 | 1.48 | 1.22 | 0.12 | 3.41 | 0.75 |
| 4 | 263 | 76.02 | 67.80 | 8.22 | 24.68 | 6.45 | 1.28 | 1.29 | 0.17 | 4.65 | 0.75 |
| 5 | 205 | 83.51 | 76.29 | 7.22 | 26.75 | 7.91 | 1.09 | 1.85 | 0.17 | 5.86 | 0.82 |
| 6 | 142 | 87.53 | 74.06 | 13.46 | 30.74 | 7.69 | 0.97 | 1.86 | 0.20 | 7.08 | 0.65 |
| 7 | 82 | 94.37 | 76.45 | 17.91 | 36.20 | 7.56 | 0.83 | 2.12 | 0.20 | 8.18 | 0.68 |

| R | Supply | Allocated | Shortage | Level II | Level III | Cities with III |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 8.95 | 7.60 | 0.62 | 0.52 | 0.00 | 0 |
| 2 | 10.53 | 9.05 | 0.31 | 1.73 | 0.08 | 23 |
| 3 | 15.16 | 11.89 | 0.80 | 2.04 | 0.53 | 163 |
| 4 | 19.76 | 15.67 | 0.56 | 2.38 | 1.03 | 242 |
| 5 | 23.84 | 19.35 | 0.75 | 2.79 | 1.76 | 205 |
| 6 | 28.30 | 22.36 | 0.41 | 3.27 | 2.48 | 142 |
| 7 | 32.19 | 25.44 | 0.35 | 3.50 | 3.45 | 82 |

**Winning has economic consequences.** Winners averaged 23.32g in production and 10.54g loot. Other cities averaged 19.19g and 0.65g. Opening winners entered round two with 61.73g versus 56.02g after a lost life. At round three, 2–0 cities had 81.34g versus 76.50g at 0–2. This suggests an early advantage, with no evidence of a runaway opening treasury in these means. Outcomes also reflect the strength and spending decisions of the cities that produced them.

A lost life cost 6.68 buildings on average during battle versus 0.32 for winners. Full restoration therefore removes more future production penalties for losing cities. The experiment changes both restoration and compensation together and cannot isolate how much one offsets the other. The economy-first Guild plan earned 12.89g in round one, roughly twice other plans, and finished 15/61 runs. Citadel finished 15/61, Vanguard 11/62, Legion 9/61 and Siege 7/61. Early income is viable here. Paid items remain relatively uncommon compared with the free pick.

## Combat and army mix

Mean fight duration was **69.3 seconds**. Of 1,610 fights, 84 reached timeout (5.2%), including all 29 draws. Mean peak living troops was 41.4, maximum 180. Damage measures enemy HP removed, capped at each site's initial HP.

| R | Seconds | Mean peak troops | Other building damage | Keep damage |
|---|---:|---:|---:|---:|
| 1 | 63.8 | 26.4 | 345.3 | 782.3 |
| 2 | 70.3 | 28.0 | 502.4 | 872.6 |
| 3 | 70.7 | 36.0 | 625.0 | 739.6 |
| 4 | 70.6 | 46.6 | 768.5 | 787.2 |
| 5 | 71.0 | 56.9 | 931.5 | 796.3 |
| 6 | 69.9 | 64.3 | 879.6 | 738.6 |
| 7 | 71.7 | 73.4 | 834.4 | 613.0 |

Counting distinct troop-site families per committed board gives 410 single-family armies, 937 with two and 263 with three. Barracks appeared on 543 boards, War Huts 488, Clan Halls 425, Pens 335, Archery 332, Engineering 243, Rifles 218, Stables 161, Throwers 152, Siege Yards 104 and Workshops 72. These overlapping counts describe presence. The CSV preserves duplicate sites for concentration analysis.

## Numerical changes

A4 lowers the defeat cap from five to three, drops the extra 20g and loss-triggered sector credit, and removes the 85% yield penalty. Continuing rounds keep the 42g stipend and even-round sector credit. Terminal rounds pay neither. No changes were made to unit or building prices, commander stats, damage, HP, targeting, battle duration, map dimensions, terrain bonuses, food or equipment balance.
