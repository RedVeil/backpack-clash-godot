# G14a — Food visualization and priority controls

## Reading the city

**Food 6/8 • Capacity 6** means buildings receive six of the eight food they need. The last number includes all production, even across gaps in coverage. Spare capacity and unmet demand can coexist. Hover the counter for totals and shortage counts. Click to toggle the network. **ON** means all producer areas, active lines and supply badges are visible.

| Map cue | Meaning |
| --- | --- |
| Amber percentage or red 0% | Partial or absent supply. Full and self-sufficient buildings need no warning. |
| Blue + allocated/capacity | Producer utilization after terrain bonuses |
| Translucent mint tiles | Producer reach from the rotated footprint using G13 Manhattan distance |
| Blue outline | In range of the inspected building, currently transferring zero |
| Mint outline and line | Active transfer. Numbers on focused lines show contributions. |
| Old → new percentage | Projected food speed. Mint indicates an increase, amber a decrease and red a stop. |

Select a producer to see its base, terrain bonus, utilization, unused capacity and range. Select a military building to see its suppliers and priority. The percentage controls cooldown progress. Scars, output blocks, batch modifiers and already earned queues still follow [G14](G14_FOOD_ECONOMY.md). Hover the selected consumer's name for the full supplier list. Repeated names use local numbers that also appear on badges. With the overlay on and no selection, hover a footprint to focus its links.

## Trying a change

[Shop cards](g14a/shop.png) show base supply and range or demand. During legal placement, movement and rotation, the lower row shows the candidate and projected city. The top counter and Fight warning retain the committed values until the edit succeeds. Moving replaces the original contribution. Invalid positions keep the placement rejection and clear all projections. Right-click to cancel.

Hover a legal upgrade or another priority to preview its effects. The map compares all existing consumers, including indirect changes outside the selected building's reach. Hover hints on these buttons list affected speeds. Choose **Low**, **Normal** or **High** during Build. High receives food first, then Normal and Low. Equal priorities share fairly. Changes are free, work on locked consumers and use the normal successful-command autosave. Shortages never disable Fight.

[Placement](g14a/placement.png) · [Selected farm](g14a/farm.png) · [High priority preview](g14a/priority.png)

## Combat inspection

Toggle Food and hover a friendly footprint during [playback](g14a/battle.png). The counter, badges and inspection follow the player's live combat allocation, including after destruction and replay recovery. Pause or step to inspect a change. After Finish Battle, choose **Inspect battlefield**. Priority editing is unavailable. The debug battlefield inspector can inspect either side of the sandbox and respects simulated destruction. The normal city view never queries an opponent.

## Manual playtest

1. Use seed 11, as in the isolated FoodCheck scene. Place Barracks at (7, 3) after two rotations and a Farm at (4, 4). Verify 0% before the farm and full supply after it. Hover Plantation before spending the remaining gold. Move and rotate the farm, try overlapping the barracks and cancel. Check the original links and gold.
2. Preview an Archery Range at (0, 3). Expect the barracks to drop from 100% to 75%. Place it and toggle Food. Both consumers should receive three each. Zoom, pan and resize. Check both doors, the farm's two lines and the Fight warning.
3. Select Barracks and hover High. Expect 100% and 50%. Move away to restore both 75% labels. Click High, reopen the run and check priority and gold. Fight with the shortage. Pause, step, change speed, reopen mid-battle, finish and inspect. Continue and edit the locked barracks again.
4. In a larger city, separate two supply clusters and put a farm partly on fertile terrain. Check that the bonus follows the footprint and distant surplus cannot satisfy unreachable demand. In a debug mirror, remove a farm and inspect surviving consumers on each side. Reset the preview and compare.
5. Try the G13 synergy demo and its range toggle. Check that cancel, map regeneration and returning to the normal run leave no projected labels. A legacy configuration without food hides the controls.

## Implementation and limits

FoodView reads FoodNetwork.ForCity and FoodNetwork.Preview. GameplayCommands validates edits and SetFoodPriorityCommand publishes through CityBuilderInteraction. Allocation identity invalidates the battle view. The sandbox caches each side until removal or reset. Two shared draw layers use the existing isometric projection. Panning moves the canvas and zoom redraws screen-sized badges without solving supply. Coverage tiles are drawn once, with G13 shading taking precedence where areas coincide.

Lines are straight, abstract links. The compact readout lists up to three suppliers. In dense areas labels shift or drop when they would collide with other labels or output arrows. Zoom in or inspect an individual building for detail. Food amounts round to two decimals, speeds to whole percentages. Selection, overlays and hover state are local to the UI.

## Verification

Use .NET 8 and Godot 4.6 Mono. Run the [G12 verification loop](G12_SAVE_RECOVERY.md#verification) with InfluenceCheck and FoodCheck added to the first scene list. Give each resolution a fresh data directory. The close-during-battle fixture places a farm because a mirror of two unsupplied barracks ends immediately. To recreate review images, run the following from the repository root with a working display.

```bash
export BC_LAYOUT_VIEWPORT=1280x720
export BC_FOOD_SCREENSHOTS="$(mktemp -d)"
godot --path backpack-clash --fixed-fps 30 res://scenes/FoodCheck.tscn
```

Validated on Linux with .NET SDK 8.0.428 and Godot 4.6 stable Mono against main `fe0d118`. The Release solution rebuild had 13 existing test-project warnings and zero errors. The Godot project built cleanly in Debug and Release. Headless import succeeded. All 439 xUnit tests passed with GODOT_BIN set, with zero skipped. All 42 separate headless runs passed, 14 each at 1280×720, 1600×900 and 1920×1080. The five 1280×720 screenshots use the Compatibility renderer under Xvfb with Mesa llvmpipe.
