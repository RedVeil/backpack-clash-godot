# A6.2 · Custom City Layouts and Shop Rework

[Catalogue](CATALOGUE.md) · [Rendered playtest and balance](PLAYTEST.md) · [Earlier A5](../prototype-a5/README.md)

**You own the blue city on the left.** Fit buildings onto its raised plots. Hover over the red city to see what the opponent will send. Take two enemy bastions or lead on points when the 90-second clock expires.

![The opening shop and both cities](screenshots/opening.png)

## Launch offline

Use the full branch checkout, .NET 8 SDK and **Godot 4.6 .NET**. Keep the [starter library](starters-v62.pack) in this directory. Open `backpack-clash/project.godot` and press **F5**, or run these commands from the repository root with the .NET editor on PATH as `godot`.

```sh
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash
```

Dependency restore needs package access the first time. After restore the game runs locally. The default scene is `res://scenes/CityDefense.tscn`. A fresh profile starts at seed 42. A saved game opens directly at its preparation, paused battle or report.

## First preparation

1. **Scout the opponent.** Hover over either city's buildings, gates, bastions and roads. Blue and red numbers by the bridges forecast recruits per minute from army buildings. Each bastion also supplies a guard.
2. **Choose a layout.** Keep the suggested start or drag any unoccupied blue **+** plot. Press **R** to rotate all 35 plots around the point you grabbed. **Move land** works even with no vacant plots. Buildings rotate in place on their plots and retain their slots. [See a moved city](screenshots/carried.png).
3. **Shape the roads.** Drag each bastion or its gate. Keep North above Center above South. The gate follows one step toward the river. Leave space for three independent approaches. The strip below the map shows new distances to the bridge and signed changes. Blue arrows show deployment, mint shading marks a tower's reach and gold shading marks overlapping coverage.
4. **Shop with 60 gold.** Drag a card onto your city or into reserve. On seed 42, try Stables beside a Banner and put the Ballista near two roads. Open **Upgrades** and hover over the Engineer to see eligible towers outlined in gold. Drop it on the Ballista to extend its range. You can spend all, some or none of the budget.
5. **Commit with Fight.** This fixes the land and forts for the run. The city still accepts building, worker and equipment edits in every preparation. Watch the progress bars fill and the fronts shift. Replay repeats the encounter without spending another life.
6. **Expand.** In each continuing preparation, attach one of three free shapes by an edge. A legal detour changes the road preview. Red marks an invalid drop and the hint below the map explains it. Switch tabs any time to buy more items. An unused expansion expires on Fight.

[Rotate the land](screenshots/rotate.png) · [Cover two bastions](screenshots/coverage.png) · [Bend a road](screenshots/expansion.png) · [Blocked approach](screenshots/blocked.png)

## Controls

| Action | Input |
|---|---|
| Pick up and place | Drag and drop, or click once to pick up and again to place |
| Rotate a building, starting land or expansion | R or Rotate |
| Cancel without paying | Right click or Esc |
| Restore the suggested layout with purchases intact | Reset layout during first preparation |
| Undo a preparation edit | Ctrl+Z or Undo |
| Store a selection or sell an owned item | S or Store, Delete or Sell |
| Move equipment | Drag its filled slot to a compatible building or reserve |
| Inspect or move the camera | Hover, wheel to zoom, middle drag to pan, F to fit |
| Fight or continue | Enter or the top right action |
| Pause or cycle 1×, 2× and 4× | Space or Right arrow |

## Purchases and income

- **Buildings** has six paid offers drawn from 22 designs. The opening includes an independent army producer, a tower, an economic producer and a physical support. A Siege Workshop still requires an adjacent Mine. The Mill supports Farms. Neither fills an independent opening guarantee.
- **Upgrades** has four paid offers from the eight existing workers and equipment. Each army building, tower or producer holds one. Replacing an occupant sends it to reserve. Stored buildings retain their equipment but contribute nothing. Support needs edge contact. Training Grounds face along the arrow. Up to two copies of a support type count per target.
- **Both shops spend the same coins.** Dropping a valid purchase pays the price, including purchases for reserve. Red prices exceed your balance. Sell for half the paid price, rounded down, returning any equipment to reserve. No ordinary item or upgrade is free.
- **Reroll** costs 3g for the displayed category. The pin at a card's top right keeps that exact offer, slot and price through rerolls and new rounds. Other offers refresh. Sold spaces stay empty until refresh. Both random streams and offer IDs are independent. Changing a layout never draws an offer or a rival.
- Unspent coins carry over. Continuing adds **14g** plus one per 20 gold produced by Markets during combat, up to 4 extra. Purchases, sales, starting funds and stipends never score. Losses give no extra gold. A draw costs a life. Reach five victories before three defeats.

![Selecting an Engineer highlights the Ballista and Mortar](screenshots/upgrades.png)

## Roads and combat

Each bank is 14 × 13 including its river column. The C-shaped landmass has 35 connected plots. Only raised plots hold buildings. A new 3–6 plot piece must touch existing land, leave forts and gates clear and preserve all roads. A building or tower can never occupy a road.

[Terrain](../../src/BackpackClash.Simulation/CityDefense/Terrain.cs) reserves every fort and forward gate, then searches cardinal neighbors with a small turn cost. Each lane ends at its own fixed river entrance. The router tries all six routing orders when necessary and retains the shortest complete result it finds. No two paths share cells. Opening roads span 4–20 steps from bastion to entrance, plus half a bridge. The minimum leaves room beyond the gate. The maximum is twice the old straight approach, limiting opening detours without capping later expansion. The two cities mirror independently about the same three bridges.

A forward fort brings reinforcements to midfield sooner. A longer approach gives towers more time to fire but delays outgoing forces. The closest road uses minimum Manhattan distance from any occupied plot. Ties rotate individual recruits. A captured lane closes, its troops leave and future recruits use the nearest open road. Towers measure circular range in map tiles from their footprint and can cover multiple roads. All units use three marching files along the same bends.

Each bastion starts with a guard and sends another every 5.5 seconds. The 105 HP gate protects the 190 HP bastion. **Destroying two bastions ends combat immediately.** Simultaneous conquests compare surviving bastions and draw on equal counts. Otherwise the score at 90 seconds is **1,000 per surviving bastion + 5 per gold + 3 per stone + 2 per food + control points**. Only completed production during this battle counts.

## Frontline control

![A battle with three independently moving fronts](screenshots/battle.png)

The white markers start at the bridges. The arrows move with the front, and the colored road between a bridge and its marker shows how far an army has pushed. Blue and red percentages on a lane always add to 100%. [Hover the lane](screenshots/lane-detail.png) to inspect both armies or [hover the score](screenshots/score-detail.png) to compare production and lane totals.

Each completed second, each lane pays **max(0, (control − 0.5) × 2) × 5** points, where control ranges from 0 to 1. Only the side above 50% earns anything. Holding 80% for a minute earns 180 points. Two lanes at 70% for 40 seconds earn 160. A retreat leaves all earned points intact. Even perfect control of three lanes for all 90 seconds would yield at most 1,350 points. Control never adds gold, resources or shop rewards.

### Where the marker goes

1. After movement, damage, deaths and fort resolution, find each side's second most advanced living soldier. Guards count. Towers and forts cannot advance the front. A lone rider, an empty lane or a second soldier still short of the bridge contributes zero.
2. Count the road segments from each bastion to its river endpoint, plus half the connecting segment. A path with N cells therefore spans N − 0.5 segments to the bridge. Subtract the attacking army's own span from its second soldier's travel distance, divide the excess by the opposing span and clamp to 0–1. A detour affects only its own half. With 20 and 40 segment spans, advancing 20 into the longer side or 10 into the shorter side gives the attacker 75% control.
3. Round those fractions to four decimal places and subtract red's fraction from blue's. The shared front moves toward this signed target by at most 0.08 per tick, equivalent to four percentage points of control. Blue owns half of one plus the signed front. Red owns the rest. With no support the marker slides back to neutral in at most 1.3 seconds. A fading advance can still earn points at a sample during that brief retreat.
4. Capturing a bastion immediately locks its lane at 100% for the victor, even after troops clear. If both bastions on that road fall together, neither earns points. Other lanes continue normally until conquest or timeout.
5. The [battle](../../src/BackpackClash.Simulation/CityDefense/Battle.cs) credits [each lane](../../src/BackpackClash.Simulation/CityDefense/Frontline.cs) at ticks 10, 20 and so on through the last completed second, including tick 900. A conquest on a whole second includes that sample. No partial second is paid. Decimal balances retain fractions. The HUD rounds for space and the score tooltip shows the full values. The simulation rate cap is `Battle.MaxLanePointsPerSecond`.

## Saves and opponents

A6.2 uses `user://prototype-a/v62` for the active run, backup and local recordings. Earlier data under `v6` stays untouched. The new rules fingerprint rejects incompatible saves and recordings because the old fixed roads and free purchases cannot be recovered under these rules. Keep the previous checkout to finish those runs.

The [starter pack](starters-v62.pack) contains 209 legal snapshots from 200 runs covering all 15 records in seven rounds. Preparation freezes an opponent selected by round, closest win count, previous encounters and local or shipped source. Fight records the final city. Saves include the land's origin, rotation, three forts, expanded plots, inventory, both shops and draw counters. Gates and all roads are derived and checked on load. The campaign reconstructs the same battle from both frozen halves at 10 ticks per second. Planning edits autosave, combat checkpoints every three simulated seconds, and normal close saves the current tick. Undo history and camera settings are session-local.

The [headless rules](../../src/BackpackClash.Simulation/CityDefense) reuse the rotation helpers, RNG and storage interfaces. [Godot controls](../../backpack-clash/Scripts/CityDefense) render the same command previews used by the planner. See [playtest notes](PLAYTEST.md) for reproduction, comparisons and limitations.
