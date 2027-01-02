# A6.1 · Inventory City and Three-Lane Tower Defense

[Catalogue](CATALOGUE.md) · [Rendered playtest and balance](PLAYTEST.md) · [Earlier A5](../prototype-a5/README.md)

**You own the blue city on the left.** Fit buildings onto its raised plots. Hover over the red city to see what the opponent will send. Take two enemy bastions or lead on points when the 90-second clock expires.

![The opening shop and both cities](screenshots/opening.png)

## Launch offline

Use the full branch checkout, .NET 8 SDK and **Godot 4.6 .NET**. Keep the [starter library](starters-v6.pack) in this directory. Open `backpack-clash/project.godot` and press **F5**, or run these commands from the repository root with the .NET editor on PATH as `godot`.

```sh
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash
```

Dependency restore needs package access the first time. After restore the game runs locally. The default scene is `res://scenes/CityDefense.tscn`. A fresh profile starts at seed 42. A saved game opens directly at its preparation, paused battle or report.

## A first round in five minutes

1. **Scout.** Hover over the opponent's towers to see the yellow road segments they cover. Check the blue and red numbers at each bridge. They predict recruits per minute from army buildings. Each lane also has a standing guard.
2. **Try a bonus.** Drag the free Banner onto a vacant + plot touching your Barracks. Compare 36 and 46 health. Store the Banner and undo. You can try another free choice by undoing its purchase.
3. **Move an army.** Pick up the Archery Range by its left end. Press R and drop it on the three vertical plots behind the center bastion. The two-way split becomes a center assignment. The next archers emerge at that lane's gate.
4. **Cover a road.** Drag an Engineer onto the Watchtower. Its range rises from 3.3 to 4.8 tiles. Drag the tiny filled slot to reserve to remove it. Compare a tower near a forward corner with one covering two roads farther back.
5. **Fight.** The colored bars under buildings show their progress. Watch the percentages over the bridges. Push two troops across a bridge to start earning points. Change speed or finish instantly. Replay repeats the same battle without spending another life.
6. **Expand.** Continue, then pick one of three shapes. Hover over a road and rotate to find a bend. A red footprint gives the rejection reason below the map. A legal preview redraws the routes and updates recruitment. Claim the free item too.

![A preview that bends the northern road](screenshots/expansion.png)

## Controls

| Action | Mouse or key |
|---|---|
| Inspect either side | Hover over a building, slot, gate, bastion or card |
| Buy, move, fit an upgrade | Drag and drop, or click to pick up and click again to place |
| Rotate around the held plot | R or Rotate |
| Cancel without spending | Right click or Esc |
| Store, sell, undo | Drop in Reserve, press S or use Store. Select then Delete or Sell. Ctrl+Z or Undo reverses an edit |
| Pin or refresh | Click the pin on a paid card. Reroll costs 3 gold |
| Switch between unclaimed rewards | Free picks / Expand beside Reserve |
| Move the camera | Wheel to zoom, middle drag to pan, F or Fit to reset |
| Commit or continue | Fight / Continue or Enter |
| Inspect scoring | Hover a road, marker or bridge label for control, current income, points earned and troops sent. Hover a score for production and lane totals |
| During battle | Space toggles pause. Right arrow or speed cycles 1×, 2× and 4×. Finish resolves the rest |
| After battle | Replay, Continue or New run after the campaign ends |

## Rules

- Both sides get 35 connected plots, a Barracks, Archery Range, Watchtower, Farm, Market and 18 gold. Of the 22 empty plots, 15 form a [3 × 5 area behind the center bastion](screenshots/rear.png). You can expand it toward either outer lane.
- The six paid cards and one free pick from three use the same catalogue. Pins persist through rerolls and rounds. Dropping a purchase in reserve pays for it. Cancellation before the drop costs nothing. Stored sites and their attached upgrades are inactive. Selling returns half the paid price, rounded down, and sends any gear to reserve.
- One worker or piece of equipment fits each military, tower or resource producer slot. Fitting a replacement returns the old item to reserve. Supports touch along edges. Training Grounds face along the arrow. Up to two copies of a support type count per target. Recruitment takes at least 3 seconds and tower cooldowns at least 0.4 seconds.
- Each continuing round offers one free 3–6 plot expansion. Join an existing edge, avoid the forts and river entrances, and leave all three routes open. Unclaimed picks expire when you fight. Only raised plots hold buildings. Neither side can damage them.
- Each half is 14 × 13. The north, center and south roads find shortest orthogonal routes inside separate bands with banks between them. The mirrored endpoints meet at fixed crossings. Three files can march on each road tile. Detours slow reinforcements in both directions.
- Recruitment uses the minimum Manhattan distance from any occupied plot to any local road cell. Equal distances rotate individual recruits. A captured lane closes. Its troops leave and future recruits use the nearest open road. Towers measure circular range in map tiles from their footprint and can cover multiple roads.
- A bastion starts with a guard and sends another every 5.5 seconds. The 105 HP gate protects the 190 HP bastion. Destroying two bastions ends combat immediately. Otherwise score at 90 seconds is **1,000 per surviving bastion + 5 per gold + 3 per stone + 2 per food + control points**. Exact ties are draws. If both armies reach conquest on the same tick, the side with more surviving bastions wins. Equal counts draw. Only completed production during this battle counts.
- Banked gold carries over. Each continuing round adds 14 gold plus 1 per 20 gold produced, capped at 4 extra. The score counts the full production. Purchases, sales, starting funds and stipends never score. Draws cost a life. Reach five wins before three losses. There are no scars or loss bonuses.

## Frontline control

![Blue earns points on two lanes while red pushes north](screenshots/split.png)

The white markers start at the bridges. The arrows move with the front, and the colored road between a bridge and its marker shows how far an army has pushed. Blue and red percentages on a lane always add to 100%. [Hover the lane](screenshots/lane-detail.png) to inspect both armies or [hover the score](screenshots/score-detail.png) to compare production and lane totals.

Each completed second, each lane pays **max(0, (control − 0.5) × 2) × 5** points, where control ranges from 0 to 1. Only the side above 50% earns anything. Holding 80% for a minute earns 180 points. Two lanes at 70% for 40 seconds earn 160. A retreat leaves all earned points intact. Even perfect control of three lanes for all 90 seconds would yield at most 1,350 points. Control never adds gold, resources or shop rewards.

### Where the marker goes

1. After movement, damage, deaths and fort resolution, find each side's second most advanced living soldier. Guards count. Towers and forts cannot advance the front. A lone rider, an empty lane or a second soldier still short of the bridge contributes zero.
2. Count the road segments from each bastion to its river endpoint, plus half the connecting segment. A path with N cells therefore spans N − 0.5 segments to the bridge. Subtract the attacking army's own span from its second soldier's travel distance, divide the excess by the opposing span and clamp to 0–1. A detour affects only its own half. With 20 and 40 segment spans, advancing 20 into the longer side or 10 into the shorter side gives the attacker 75% control.
3. Round those fractions to four decimal places and subtract red's fraction from blue's. The shared front moves toward this signed target by at most 0.08 per tick, equivalent to four percentage points of control. Blue owns half of one plus the signed front. Red owns the rest. With no support the marker slides back to neutral in at most 1.3 seconds. A fading advance can still earn points at a sample during that brief retreat.
4. Capturing a bastion immediately locks its lane at 100% for the victor, even after troops clear. If both bastions on that road fall together, neither earns points. Other lanes continue normally until conquest or timeout.
5. The [battle](../../src/BackpackClash.Simulation/CityDefense/Battle.cs) credits [each lane](../../src/BackpackClash.Simulation/CityDefense/Frontline.cs) at ticks 10, 20 and so on through the last completed second, including tick 900. A conquest on a whole second includes that sample. No partial second is paid. Decimal balances retain fractions. The HUD rounds for space and the score tooltip shows the full values. The simulation rate cap is `Battle.MaxLanePointsPerSecond`.

## Saves and opponents

A6 uses `user://prototype-a/v6` for the active run, backup and local recordings. Saves from before the wider base gain ten rear plots per side on load. Buildings, expansions and roads stay in place. A4 and A5 data stay separate. A match freezes the complete opponent at the start of preparation. The library prefers an exact record, then the closest same-round record. Within a record it favors unused sources and samples both local and shipped cities. The player's finalized layout is published at Fight. Reloading a battle reconstructs it from both frozen halves at 10 ticks per second. Planning edits autosave, combat checkpoints every three simulated seconds, and normal close saves the current tick. Undo history and camera settings are session-local.

A6.1 writes rules version v6.3 and reads both previous A6 fingerprints. The shipped opponent pack and local recordings remain usable. Completed A6 reports are labeled as legacy scores and replay under their original rules, preserving the recorded outcomes. An unfinished fight reconstructs control from tick zero through its saved tick under the new rules. Earlier history entries keep their outcomes. Continuing starts the next fight under A6.1.

The [headless rules](../../src/BackpackClash.Simulation/CityDefense) reuse the existing rotation helpers, RNG and storage interfaces. [Godot controls](../../backpack-clash/Scripts/CityDefense) render the same layout and command previews. See [playtest notes](PLAYTEST.md) for reproduction steps, balance and limitations.
