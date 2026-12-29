# A3 balance data

[Interpretation and reproduction](PLAYTEST.md) · [Final round log](trials.csv) · [Building and item guide](CATALOGUE.md)

## Experiments

Every match reached five wins or five losses. A draw costs the settling player one loss. Each reverse control reruns a frozen pair with cities exchanged, using the same round seed. Only the original battle settles. The pilot omitted controls. A second league followed the first two balance passes. The last run tests a fallback for crowded cities. Historical logs reflect earlier tuning.

| CSV | Matches | Rounds | Reverse controls | Timeouts | Outcome changes | Zero spend with ≥70g |
|---|---:|---:|---:|---:|---:|---:|
| [pilot.csv](pilot.csv) | 81 | 512 | 0 | 20 | 0 | 21 |
| [first-league.csv](first-league.csv) | 243 | 1542 | 1542 | 67 | 1 | 21 |
| [second-league.csv](second-league.csv) | 243 | 1645 | 1645 | 82 | 1 | 20 |
| [trials.csv](trials.csv) | 243 | 1646 | 1646 | 82 | 0 | 0 |

Total across four passes was **810 full matches**, 5,345 settled battles and 4,833 reverse controls. All tables below use only the last run.

## Match win rates

For each pair of different races, pool both assignments of settling player and ghost over three seeds and nine commander combinations, 54 matches. A race mirror has 27 matches. Mirror cells show the settling side’s record. Each commander pair plays six games across the two assignments. The commander diagonal shows the settling side’s record across its three exact mirrors. Every aggregate includes both roles and counts a mirror once on each side.

| Race | Humans | Orks | Dwarves | All |
|---|---:|---:|---:|---:|
| Humans | 20/27 (74%) | 40/54 (74%) | 19/54 (35%) | 86/162 (53.1%) |
| Orks | 14/54 (26%) | 25/27 (93%) | 24/54 (44%) | 65/162 (40.1%) |
| Dwarves | 35/54 (65%) | 30/54 (56%) | 23/27 (85%) | 92/162 (56.8%) |

Column numbers follow the row order. Matchup cells show the row commander’s result. Player and ghost columns each give wins in 27 appearances.

| Commander | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | Player | Ghost | All |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 · Marshal | 3/3 (100%) | 2/6 (33%) | 4/6 (67%) | 5/6 (83%) | 4/6 (67%) | 5/6 (83%) | 2/6 (33%) | 3/6 (50%) | 4/6 (67%) | 23 | 9 | 32/54 (59.3%) |
| 2 · Merchant Prince | 4/6 (67%) | 3/3 (100%) | 3/6 (50%) | 4/6 (67%) | 4/6 (67%) | 5/6 (83%) | 1/6 (17%) | 2/6 (33%) | 4/6 (67%) | 20 | 10 | 30/54 (55.6%) |
| 3 · Castellan | 2/6 (33%) | 3/6 (50%) | 2/3 (67%) | 5/6 (83%) | 4/6 (67%) | 4/6 (67%) | 0/6 (0%) | 1/6 (17%) | 2/6 (33%) | 14 | 10 | 24/54 (44.4%) |
| 4 · Beastmaster | 1/6 (17%) | 2/6 (33%) | 1/6 (17%) | 3/3 (100%) | 3/6 (50%) | 4/6 (67%) | 3/6 (50%) | 4/6 (67%) | 4/6 (67%) | 19 | 6 | 25/54 (46.3%) |
| 5 · Iron Warlord | 2/6 (33%) | 2/6 (33%) | 2/6 (33%) | 3/6 (50%) | 3/3 (100%) | 4/6 (67%) | 1/6 (17%) | 2/6 (33%) | 5/6 (83%) | 18 | 6 | 24/54 (44.4%) |
| 6 · Horde Lord | 1/6 (17%) | 1/6 (17%) | 2/6 (33%) | 2/6 (33%) | 2/6 (33%) | 3/3 (100%) | 2/6 (33%) | 1/6 (17%) | 2/6 (33%) | 16 | 0 | 16/54 (29.6%) |
| 7 · Forge King | 4/6 (67%) | 5/6 (83%) | 6/6 (100%) | 3/6 (50%) | 5/6 (83%) | 4/6 (67%) | 2/3 (67%) | 4/6 (67%) | 5/6 (83%) | 25 | 14 | 39/54 (72.2%) |
| 8 · Master Engineer | 3/6 (50%) | 4/6 (67%) | 5/6 (83%) | 2/6 (33%) | 4/6 (67%) | 5/6 (83%) | 2/6 (33%) | 3/3 (100%) | 3/6 (50%) | 23 | 8 | 31/54 (57.4%) |
| 9 · Mountain Lord | 2/6 (33%) | 2/6 (33%) | 4/6 (67%) | 2/6 (33%) | 1/6 (17%) | 4/6 (67%) | 1/6 (17%) | 3/6 (50%) | 3/3 (100%) | 18 | 4 | 22/54 (40.7%) |

## Map and mirror checks

| Subset | Matches | Player wins | Rounds / match | Battles | Seconds / battle | Timeouts | Draws |
|---|---:|---:|---:|---:|---:|---:|---:|
| 17 · Swarm | 81 | 60 | 6.52 | 528 | 60.78 | 25 | 18 |
| 42 · Ranged | 81 | 58 | 7.05 | 571 | 65.83 | 28 | 17 |
| 91 · Siege | 81 | 58 | 6.75 | 547 | 66.39 | 29 | 16 |
| Same race | 81 | 68 | 6.84 | 554 | 67.65 | 52 | 42 |
| Same commander | 27 | 25 | 6.85 | 185 | 72.83 | 38 | 36 |
| All | 243 | 176 | 6.77 | 1646 | 64.40 | 82 | 51 |

## Per-round economics and combat

All metrics below describe the settling player at commitment or during the resulting battle. Peak and wall time cover both armies. Gold income excludes loot and settlement grants. Spending includes land, clearing, sites, upgrades and market purchases. Short counts planning rounds with more than 0.01 unmet food. Site counts include the Keep. Land counts additional sectors.

| Commander | Battles | Income | Spent | Bank | Sites | Land | Food | Allocated | Unmet | Short |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Marshal | 170 | 16.54 | 73.30 | 9.39 | 7.84 | 2.09 | 20.02 | 15.60 | 0.22 | 15 |
| Merchant Prince | 187 | 53.82 | 95.30 | 31.52 | 9.07 | 2.57 | 18.74 | 15.44 | 0.06 | 5 |
| Castellan | 179 | 15.38 | 74.35 | 7.71 | 9.75 | 3.14 | 16.62 | 13.94 | 0.42 | 26 |
| Beastmaster | 181 | 7.45 | 66.40 | 12.36 | 7.38 | 2.03 | 19.92 | 16.15 | 0.33 | 39 |
| Iron Warlord | 187 | 8.89 | 68.61 | 7.63 | 6.89 | 1.64 | 20.18 | 16.51 | 0.86 | 61 |
| Horde Lord | 198 | 9.20 | 69.78 | 12.35 | 7.86 | 2.44 | 21.67 | 17.68 | 0.63 | 46 |
| Forge King | 169 | 23.89 | 78.79 | 10.25 | 7.69 | 2.43 | 21.38 | 15.38 | 0.95 | 39 |
| Master Engineer | 194 | 23.27 | 76.04 | 18.73 | 7.52 | 2.54 | 20.51 | 15.57 | 0.81 | 56 |
| Mountain Lord | 181 | 27.49 | 82.21 | 12.45 | 8.58 | 2.86 | 21.41 | 15.96 | 0.26 | 19 |
| Overall | 1646 | 20.65 | 76.07 | 13.73 | 8.06 | 2.42 | 20.06 | 15.83 | 0.51 | 306 |

Damage is lost structure HP capped at each target’s maximum. Keep is the subset dealt to the enemy Keep. Peak counts living units sampled after production and before strikes on each tick. The last column times forward combat only.

| Commander | Seconds | Deployed | Opponent | Damage | Keep | Taken | Own Keep | Avg peak | Max peak | Mean ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Marshal | 64.63 | 68.61 | 48.98 | 2155.40 | 1187.50 | 672.12 | 343.38 | 45.92 | 150 | 454.54 |
| Merchant Prince | 60.65 | 63.32 | 50.17 | 1845.73 | 934.67 | 1086.76 | 626.71 | 43.64 | 114 | 375.44 |
| Castellan | 72.38 | 63.40 | 63.30 | 1502.23 | 804.47 | 1610.97 | 678.59 | 42.69 | 126 | 504.15 |
| Beastmaster | 55.70 | 54.33 | 43.90 | 1787.98 | 991.88 | 1065.03 | 574.59 | 38.96 | 105 | 315.07 |
| Iron Warlord | 68.37 | 45.00 | 56.34 | 1745.16 | 948.58 | 1046.33 | 579.70 | 37.09 | 98 | 284.68 |
| Horde Lord | 64.58 | 129.23 | 54.54 | 1550.18 | 819.94 | 1369.71 | 731.20 | 62.39 | 161 | 561.23 |
| Forge King | 63.97 | 40.95 | 49.83 | 2221.64 | 1202.17 | 618.30 | 353.85 | 33.69 | 73 | 245.47 |
| Master Engineer | 63.42 | 38.87 | 53.30 | 1875.17 | 943.05 | 968.24 | 571.69 | 33.54 | 81 | 262.43 |
| Mountain Lord | 65.98 | 39.30 | 55.82 | 1766.08 | 928.41 | 1258.04 | 593.92 | 32.04 | 68 | 306.91 |
| Overall | 64.40 | 60.91 | 52.97 | 1820.34 | 968.46 | 1084.76 | 566.48 | 41.28 | 161 | 368.81 |

## Investment at the final commitment

Each final board counts once. The level distribution excludes Keeps. Equipment counts assigned instances. The CSV also records the full loadout and branches on every earlier round.

| Side | I | II | III | Equipped | Different items |
|---|---:|---:|---:|---:|---:|
| Player | 840 | 654 | 924 | 2015 | 41 |
| Ghost | 893 | 670 | 629 | 1856 | 41 |

| Branch | Player sites | Ghost sites |
|---|---:|---:|
| Plantation | 165 | 176 |
| Trappers | 172 | 139 |
| Deep Cellar | 143 | 125 |
| Crossbowmen | 148 | 73 |
| Warband | 96 | 80 |
| Pikemen Camp | 71 | 76 |
| Marksmen | 99 | 46 |
| Axeguards | 76 | 55 |
| Iron Boars | 56 | 53 |
| Steam Tanks | 50 | 55 |
| Royal Guard | 34 | 54 |
| Tuskgard | 43 | 39 |
| Blast Furnace | 36 | 46 |
| Ironclads | 40 | 28 |
| Kingsguard | 28 | 31 |
| Boar Hooks | 30 | 28 |
| Raiders | 41 | 16 |
| Guild Hall | 27 | 27 |
| Bastion | 27 | 27 |
| Mountain Fort | 27 | 27 |
| Armoury | 22 | 26 |
| Deep Shaft | 36 | 8 |
| Siege Battery | 27 | 12 |
| Heavy Cavalry | 18 | 18 |
| Marching Band | 19 | 16 |
| Catapult | 26 | 9 |
| Skull Crusher | 20 | 9 |
| Wild Riders | 1 | 0 |

| Equipment | Player copies | Ghost copies |
|---|---:|---:|
| Heavy Plating | 8 | 2 |
| Berserker Axe | 57 | 54 |
| Poisoned Steel | 147 | 122 |
| Blast Arrows | 23 | 9 |
| Vampiric Blade | 98 | 77 |
| Tower Shields | 56 | 23 |
| Phoenix Banner | 73 | 49 |
| Piercing Bolts | 14 | 11 |
| Breach Hammer | 0 | 5 |
| Long Sight | 0 | 2 |
| Courier Boots | 43 | 17 |
| Conscription | 46 | 25 |
| Elite Training | 145 | 145 |
| War Drums | 37 | 41 |
| Rapid Muster | 267 | 221 |
| Reserves | 32 | 34 |
| Alarm Bell | 49 | 45 |
| Last Stand | 71 | 68 |
| Shared Armory | 131 | 130 |
| Forest Training | 35 | 27 |
| Military District | 45 | 38 |
| Lone Watch | 45 | 66 |
| Extended Reach | 2 | 0 |
| Cross Training | 40 | 42 |
| Rear Guard | 26 | 17 |
| Fertilizer | 7 | 11 |
| Irrigation | 10 | 9 |
| Industrial Furnace | 24 | 38 |
| Local Bazaar | 35 | 36 |
| Efficient Rations | 73 | 85 |
| Caravan | 20 | 46 |
| Tax Office | 1 | 23 |
| Repeater | 18 | 15 |
| Black Powder | 10 | 9 |
| Shock Lance | 7 | 9 |
| Recruitment Office | 41 | 81 |
| Field Kitchen | 22 | 36 |
| Master Plans | 78 | 61 |
| Overtime | 2 | 9 |
| Rider Spurs | 6 | 0 |
| Survey Lens | 8 | 9 |
| Marching Orders | 17 | 1 |
| Frontier Pay | 146 | 108 |
