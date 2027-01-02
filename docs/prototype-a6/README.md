# A6 · Inventory City and Three-Lane Tower Defense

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
5. **Fight.** The colored bars under buildings show their progress. Watch the score strip and gate health. Change speed or finish instantly. Replay repeats the same battle without spending another life.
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
| During battle | Space toggles pause. Right arrow or speed cycles 1×, 2× and 4×. Finish resolves the rest |
| After battle | Replay, Continue or New run after the campaign ends |

## Rules

- Both sides get 35 connected plots, a Barracks, Archery Range, Watchtower, Farm, Market and 18 gold. Of the 22 empty plots, 15 form a [3 × 5 area behind the center bastion](screenshots/rear.png). You can expand it toward either outer lane.
- The six paid cards and one free pick from three use the same catalogue. Pins persist through rerolls and rounds. Dropping a purchase in reserve pays for it. Cancellation before the drop costs nothing. Stored sites and their attached upgrades are inactive. Selling returns half the paid price, rounded down, and sends any gear to reserve.
- One worker or piece of equipment fits each military, tower or resource producer slot. Fitting a replacement returns the old item to reserve. Supports touch along edges. Training Grounds face along the arrow. Up to two copies of a support type count per target. Recruitment takes at least 3 seconds and tower cooldowns at least 0.4 seconds.
- Each continuing round offers one free 3–6 plot expansion. Join an existing edge, avoid the forts and river entrances, and leave all three routes open. Unclaimed picks expire when you fight. Only raised plots hold buildings. Neither side can damage them.
- Each half is 14 × 13. The north, center and south roads find shortest orthogonal routes inside separate bands with banks between them. The mirrored endpoints meet at fixed crossings. Three files can march on each road tile. Detours slow reinforcements in both directions.
- Recruitment uses the minimum Manhattan distance from any occupied plot to any local road cell. Equal distances rotate individual recruits. A captured lane closes. Its troops leave and future recruits use the nearest open road. Towers measure circular range in map tiles from their footprint and can cover multiple roads.
- A bastion starts with a guard and sends another every 5.5 seconds. The 105 HP gate protects the 190 HP bastion. Destroying two bastions ends combat immediately. Otherwise score at 90 seconds is **1,000 per surviving bastion + 5 per gold + 3 per stone + 2 per food**. Only completed production during this battle counts.
- Banked gold carries over. Each continuing round adds 14 gold plus 1 per 20 gold produced, capped at 4 extra. The score counts the full production. Purchases, sales, starting funds and stipends never score. Draws cost a life. Reach five wins before three losses. There are no scars or loss bonuses.

## Saves and opponents

A6 uses `user://prototype-a/v6` for the active run, backup and local recordings. Earlier A6 saves and recordings gain ten rear plots per side on load. Buildings, expansions and roads stay in place. A4 and A5 data stay separate. A match freezes the complete opponent at the start of preparation. The library prefers an exact record, then the closest same-round record. Within a record it favors unused sources and samples both local and shipped cities. The player's finalized layout is published at Fight. Reloading a battle reconstructs it from both frozen halves at 10 ticks per second. Planning edits autosave, combat checkpoints every three simulated seconds, and normal close saves the current tick. Undo history and camera settings are session-local.

The [headless rules](../../src/BackpackClash.Simulation/CityDefense) reuse the existing rotation helpers, RNG and storage interfaces. [Godot controls](../../backpack-clash/Scripts/CityDefense) render the same layout and command previews. See [playtest notes](PLAYTEST.md) for reproduction steps, balance and limitations.
