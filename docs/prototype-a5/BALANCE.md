# Balance experiments

**Space mattered early.** The bots used 80.0% of their cells by the second commitment. Across 1,491 shopping phases they found 2,288 initially affordable physical offers with no direct placement. **The same start supported different armies.** Each of the 18 faction/commander combinations produced 18 different final troop multisets in 18 runs. **Defenses held individual lanes, but offense still won more full battles.** Garrison held off Stables in all 24 controlled seeds. A pair of Garrisons won only 19 of 96 full matchups, compared with 51 for pure offense.

## Reproduce

Run from the root with the shipped pack. The first command writes [trials.csv](trials.csv). The second writes [controls.csv](controls.csv) and [holds.csv](holds.csv). The [runner](../../tools/BuildcraftTrials/KingdomTrials.cs) also accepts `--generate` for the starter pack and `--tables` for the catalogue, roll table and recipes.

```sh
dotnet run --project tools/BuildcraftTrials -c Release -- --a5
dotnet run --project tools/BuildcraftTrials -c Release -- --a5 --controls
```

The evaluation used 324 complete runs, 18 per pairing. Seeds start at 80000 and advance by 97, disjoint from generation. Every run used the same bundled index and its own history. No evaluation run entered the pack. The picker selected 437 distinct source runs, always at the exact record. One rerun after adding more telemetry reproduced all earlier fields. It is the same sample.

## Progression

The bots won 566 battles (38.0%), lost 655 and drew 270 (18.1%). Draws cost a life. Only 33 runs (10.2%) reached five wins. Runs averaged 4.60 battles. Five of 196 runs recovered from an opening loss, including just one of 121 that started 0–2. There is no loss payment. This is a difficult progression curve for these planners.

| Faction or leader | Battles | Battle wins, % | Completed with five wins | Runs |
|---|---:|---:|---:|---:|
| Humans | 486 | 37.2 | 12 | 108 |
| Orks | 534 | 41.9 | 11 | 108 |
| Dwarves | 471 | 34.2 | 10 | 108 |
| General | 304 | 53.9 | 14 | 54 |
| Architect | 267 | 41.9 | 6 | 54 |
| Merchant | 242 | 36.0 | 4 | 54 |
| Castellan | 213 | 24.9 | 2 | 54 |
| Alchemist | 244 | 36.1 | 5 | 54 |
| Perfectionist | 221 | 28.1 | 2 | 54 |

The General looks strong. The Castellan and Perfectionist need a closer look with human players who deliberately stack defenses or keywords. These subgroups differ in opponent mix and automated shopping preferences. Late records disproportionately sample successful builds.

## Space and economy

| Round | Boards | Cells | Used | Mean use, % | Opening gold | Bank | Picks | Attached | Moves |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 324 | 24.33 | 18.73 | 77.1 | 54.67 | 4.70 | 4.46 | 0.86 | 1.52 |
| 2 | 324 | 29.28 | 23.40 | 80.0 | 49.68 | 4.98 | 4.27 | 1.82 | 0.82 |
| 3 | 324 | 34.37 | 28.17 | 82.1 | 51.27 | 5.13 | 4.40 | 2.80 | 0.73 |
| 4 | 243 | 39.57 | 32.90 | 83.3 | 52.71 | 4.86 | 4.46 | 3.85 | 0.74 |
| 5 | 140 | 44.90 | 37.68 | 84.1 | 53.63 | 5.15 | 4.54 | 4.74 | 0.76 |
| 6 | 90 | 49.70 | 41.86 | 84.3 | 55.81 | 5.04 | 4.82 | 5.89 | 0.74 |
| 7 | 46 | 55.35 | 47.20 | 85.4 | 55.72 | 5.54 | 4.76 | 7.20 | 0.74 |

The planner made 5,141 paid purchases and 1,485 free claims, sold 141 items and rerolled 77 times. No individual paid offer exceeded available funds at the initial scan after expansion and reserve cleanup. At the end of shopping 7,423 remaining paid offers were unaffordable. The initial fit count excludes crafting, displacing owned sites and Commander choices. It counts separate offers including duplicates. Moves count edits to previously active items. Reserve counts are snapshots at commitment, totaling 641 item appearances. They do not measure drag gestures. The five-cell fork was the favorite expansion (386 picks), followed by the five-cell stair (244).

There were 1,383 moves, 4,234 attached gear appearances, 409 fusions and 209 sacrifices. 94 commitments exceeded food capacity. Of 15,538 active physical item appearances, 10,751 (69.2%) had a positive spatial keyword. There were 3,307 directed support links. The planner completed 1,112 recipes across all 20 results. Steam Foundry led with 180, followed by Pikemen Camp at 134 and Warband at 120.

## Variety and orientation

The 1,491 boards comprised 1,024 distinct troop multisets. There were 321 across 324 terminal boards. This counts site identities with multiplicity and ignores rotation, gear and power. The most common pair was War Hut with Slingers (204 boards). Slingers accounted for 333 of 6,626 new items, Barracks 306 and Ram Yard 291. Only Treasury, Monument and Blueprints received no picks among 87 eligible ordinary definitions. Their rarity and the planner's scoring both affect this. All 23 keyword patterns appeared on purchases or gifts. Crafted led with 251 picks, Boundary 244 and Corner 242. The CSV lists each pick, keyword, recipe and active family.

Across all commitments, 76,725g and 20,983 cells went to military sites, 53,611g and 7,898 cells to defenses. These are repeated investments on persistent boards, with gifts valued at zero and crafted sites carrying paid ingredients. 1,051 boards sent regular production down all three lanes, 407 down two, 32 down one and one down none. These counts use positive average lane rates.

Battles averaged 90.25 seconds. **767 reached 108 seconds (51.4%).** The first fall averaged 46.0 seconds in 1,399 battles. Among 947 with two falls, the next followed 26.6 seconds later on average, including captures by opposite sides. Players who took the first uncontested bastion won 81.8% of 648 battles. A total of 17,342 of 95,617 deployed troops including guards were redirected, across 1,201 battles. Those battles yielded 497 victories. This is descriptive because earlier captures change both the outcome and the opportunity to redirect. Peak simultaneous actors reached 109 including structures. No unit triggered the three-second stationary movement counter. Slow forward progress or a protracted fight can still produce timeouts.

Player defenses including local guards dealt 996,138 of 6,917,982 total damage (14.4%). Mean credited damage per active source was 296 for Watchtower (1,379 appearances), 925 for Flame Tower (176) and 889 for Siege Tower (171). Small samples, multiple copies and uncontested lanes complicate comparisons. Barriers and slowing effects also contribute without direct damage.

## Controlled swaps

Each scenario used a fixed 6×6 test inventory, Human Alchemist, Granary, two Barracks and two variable slots. All units were supplied. Prices use the ordinary list. These intentionally constructed fixtures are separate from legal evaluation runs and never enter the archive. For each of 24 seeds, all eight builds fought pure, two-lane, heavy and siege rivals with independently rolled keywords. Reversing each fixture produced the same normalized result and duration. The table counts one orientation per pair, 768 comparisons or 1,536 battles.

| Plan | Cost | Wins / 96 | Draws | Mean defense damage | Mean own HP |
|---|---:|---:|---:|---:|---:|
| Pure, two Archery Ranges | 89 | 51 | 22 | 0 | 1,159 |
| Moderate, swap one range for Archer Tower | 87 | 33 | 29 | 572 | 1,069 |
| Heavy, Archer Tower and Cannon Tower | 88 | 19 | 19 | 1,015 | 1,093 |
| Three lanes, double the second lane | 89 | 50 | 41 | 0 | 1,089 |
| Two lanes, two producers each | 89 | 46 | 41 | 0 | 1,103 |
| One lane, all four sites | 89 | 11 | 33 | 0 | 671 |
| Siege Workshop replaces one range | 94 | 32 | 8 | 0 | 973 |
| Two Garrisons | 89 | 19 | 21 | 719 | 1,004 |

Pure spreads 2/1/1. The three-lane variant changes the doubled lane. The moderate swap leaves the remaining troop assignments and other item rolls intact. Winning a lane with a tower can still mean losing the battle if the army cannot capture. The high number of timeouts in these small, near-symmetric formations limits conclusions about developed boards.

In the same [pilot fixtures](pilot-controls.csv), Garrison averaged 87 defensive damage and won nine times. Guards could be outranged too easily. The final pass extended their leash, increased guard speed and HP, raised the defense hit factor from 0.8 to 1.12 and added a 1.3 defense HP factor. Heavy builds went from 11 wins to 19. The changes affected both sides. They improved local survival but left the all-offense advantage. Earlier pacing trials also shortened the 600 HP objective to 460, increased march speed by 16% and changed the interval from 12 to 14 seconds. A provisional 1,528-battle sample had 285 draws. The final defensive pass brought draws back near that rate. Opponent packs changed between iterations.

## Can one defense hold a more expensive attack?

The [single-lane experiment](holds.csv) placed a single post at distance 12, or a single military producer, against one enemy producer. The table counts surviving bastions after 108 seconds in 24 seeds. All 360 comparisons were repeated in reverse, giving another 720 battles. No reversed pair changed survival.

| Investment | Free Company 23g | Stables 22g | Siege Workshop 24g |
|---|---:|---:|---:|
| Empty | 0 | 0 | 0 |
| Archery Range 19g | 4 | 4 | 24 |
| Archer Tower 17g | 21 | 4 | 0 |
| Garrison 19g | 23 | 24 | 17 |
| Ballista 21g | 21 | 21 | 0 |

Against riders a Garrison was a meaningful replacement for a similarly priced range. A Ballista beat melee pressure and failed against siege. The Archery Range could reach the opposing end first against slow siege. Survival here includes a lane already captured by the defender's offense. Empty lanes elsewhere do not decide this measurement.

## Planner limits

The [planner](../../src/BackpackClash.Simulation/Kingdoms/Planner.cs) uses the same legal edits as the UI. It samples up to six placements per item, eighteen for Spatial, and tries moving two or five existing sites. Its shop scoring favors affordable early troop sites and responds to food, commander, gear fit and accessible recipes. It uses no opponent information. It can leave good sites in reserve, miss multi-step rearrangements, and spend gold on gear before a better host appears. It does not plan future pins. The ten profiles share a deployment heuristic. Two focuses pressure, while Three uses normal distribution and can overlap Balanced. Fortress won 31.9% of 141 battles. Two won 48.6% of 175. These observational differences alone cannot establish the value of a particular tower.

All time columns in the CSV files use tenths of a second. Zero means no observed fall or no bastion damage for arrival. Outcome +1 is a win, −1 a loss and 0 a draw. The control side column gives the tested army's physical orientation. The final comparison set includes 1,491 matched battles, 1,536 full controls and 720 single-lane battles. Generation, pilots, mirrored repetitions and deterministic reruns are excluded from the count of independent campaigns.
