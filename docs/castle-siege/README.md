# Castle Siege B2 · Living Kingdoms

Found a kingdom, choose which resources to protect and split one army between two sieges. The top battlefield follows your invasion. The lower one shows your home defense. Cyan troops are always yours.

[Founding](screens/b2-founding.png) · [Farmland](screens/b2-farmland.png) · [Mountain fort](screens/b2-mountains.png) · [River realm](screens/b2-river.png) · [Grand siege](screens/b2-grand.png) · [720p battle](screens/b2-sieges-720.png) · [Earlier B1 notes](B1.md)

![Two active sieges in Godot at 1920×1080](screens/b2-sieges-1080.png)

## Launch

Use the **.NET edition of Godot 4.6** and the **.NET 8 SDK**. The first restore needs NuGet access. Run from the repository root with the Godot .NET executable on your PATH as `godot`.

```sh
git switch prototype/b-castle-siege
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --path backpack-clash
```

You can also import `backpack-clash/project.godot`, build C# and press F5. The default scene is `res://scenes/CastleSiege.tscn`. The migration build remains available at `res://scenes/Main.tscn`.

The game resumes the last B2 session. **New match** replaces that save. B2 uses its own `user://prototype-b/living-kingdoms-v2` directory and replay version. Original and B1 saves stay separate. Planning edits save on completed strokes. Battles save every five simulated seconds and on normal window close. A resumed battle reconstructs both fields to the saved tick and starts paused. Undo history and cameras are session-only.

## Five-minute playtest

1. **Start empty** on seed 17 against Normal Raiders. Find 4×4 open grass behind the lake or near a pass and place your free Keep. Hover a collector over matching terrain to preview yield. A farm on four gold tiles and a woodcutter on four forest tiles give 24 food and 24 wood.
2. **Raise an army.** Build a barracks on grass. Slide Militia to 20. This opening costs 19 of 60 points and consumes 20 food and 10 wood. Try a quarry and a pair of archer towers. Drag palisades between natural obstacles. Leave a friendly gate. Spend the rest on a second production line or troops.
3. **Divide the army.** Choose Deploy and 60% attack. Check the home and away counts. Select a row, erase a few posts with right drag and paint them near a collector. Tab to inspect your attack. Try Box on the striped shore. Ctrl+Z reverses one edit.
4. **Commit both.** At 4× or 8×, watch where the two armies cross. Pause with Space. Zoom either view, click an incident or [expand a front](screens/b2-expand.png). Both or Esc returns to your independent cameras. [A settled field stays visible](screens/b2-finished.png) until the other finishes.
5. **Adapt.** Compare [both damage lists](screens/b2-report.png). Next round retains [orders and positions](screens/b2-next.png). Click a red item to trace inputs, move a collector or adjust sliders. Withdraw only marked posts, or try Trim and undo it. Protect a damaged site for one round to restore its full capacity.
6. **Compare.** Replay with the same seed and an aggressive split. Swap maps reverses the two kingdoms. For an immediate stress test, use **Grand siege · 42 · Engineers · Normal** and commit unchanged.

### Editable starting points

| New match option | What to try |
| --- | --- |
| Empty kingdom | Choose the Keep and build everything. |
| Quick opening | Start with one season of construction and editable deployment. |
| Exposed iron | Try seed 17 against Raiders. Commit unchanged, trace the iron deficit and lower the Smith orders. |
| Open farmland | On 17, protect the farm near the landing or leave the defenders at the Keep. |
| Mountain fort | Constrained passes and stone defenses. Inspect tower coverage and sally ports. |
| River realm | Three wider crossings. Place barricades on a bridge and watch the detour. |
| Grand siege | Four seasons of construction, large armies and siege equipment. |

Prepared positions spend actual grants through the same construction, ordering and deployment rules. Each side has the same number of setup seasons. You can edit the last season's remaining grant, relocate non-Keep sites, rebuild defenses, change production and repaint either layout. Quick opening and Exposed iron are rebalanced versions of the original scenarios on the new geography.

## Controls

| Intent | Action |
| --- | --- |
| Navigate | Wheel zooms at the pointer. Middle drag or WASD pans. F fits. Tab switches planning maps. |
| Build | Select a site, rotate with R, left-click to place. Click a placed building to inspect it. Move is free and retains damage and orders. Esc cancels. |
| Fortify | Drag with a defense tool. Right-drag with a defense tool to dismantle. Current purchases refund their cost. Older defenses give no refund. |
| Set production | Click a building or use Orders. Drag an integer slider or use +/−. Scroll the list. Click any good to inspect each source and use. |
| Recruit | Deploy → + requests one recruit and missing components. Shift-click requests up to five. Existing surplus is used first. |
| Paint posts | Select a troop and [drag](screens/b2-paint.png) with 1×1, 3×3 or 5×5. Box fills a rectangle on release. Right-drag erases. Clear one type or one front. |
| Replace formations | Attack 35/60/80/100% rounds by troop type. Rams lead. Excess troops guard the Keep if the landing is full. Check totals before committing. |
| Fix a plan | Red orders block commitment. Adjust them yourself or use Trim to fit supply and shared capacity, favoring earlier buildings within a type. Trim also withdraws invalid posts. Resolve stone shortages by moving a quarry or removing new defenses. |
| Watch | Shared Space and 1×/2×/4×/8×. Both cameras have pan, zoom, Fit and Expand. Tab toggles the view under the pointer. A report entry focuses the site. |

## Economy and geography

Each kingdom occupies 54×21 cells including an eight-column landing strip. Rivers divide the banks. Lakes and ridges close off flanks. Mountains block fire. Forest slows all footprints. The generator reserves three distinct through routes and floods the 2×2 movement grid before growing clusters around rich cores. Each map has several rear clearings for the Keep. The two sides use separate deterministic seeds. The three standard seeds are 17, 42 and 91. Roll map offers more.

Construction grants are **60 initially and 25 each later round**. Goods travel globally and production is immediate. The ledger recomputes from current terrain coverage and requested recipes. Surplus goods, unassigned troops, points and free sections expire. Buildings, production requests and troop positions persist. A round never accumulates troops or inventory.

| Site | Footprint | Points | Full output or shared capacity per round |
| --- | --- | ---: | --- |
| Keep | 4×4 | 0 | One per kingdom, 850 HP, range 5 |
| Farm / woodcutter | 2×2 | 6 | 6 food / wood per matching cell |
| Iron mine / quarry | 2×2 | 7 / 5 | 4 iron / stone per matching cell |
| Smith | 2×3 | 7 | 32 weapons and armor combined, each costs 1 iron |
| Bowyer | 2×3 | 6 | 30 bows, each costs 1 wood |
| Barracks | 3×3 | 7 | 20 militia and guards combined |
| Archery range | 3×3 less one corner | 7 | 15 archers |
| Stables / siege works | 4×2 | 8 | 10 knights / 6 rams |

Each recruit uses one food except knights, which use two. Each barracks needs one wood per pair of militia, rounding up. A guard also needs one weapon and one armor, an archer one bow, a knight one weapon and a ram three wood. Cavalry take two horizontal cells. Rams need a 2×2 square. All other troops take one tile.

**Fortifications.** Each round grants 15 shared palisade, gate or barricade sections, then one stone each. A stronger stone wall always costs one stone and preserves the grant. These defenses cost zero build points. Only barricades can cover bridge cells. Gates pass friendly units. Archer and bolt towers take 2×2, cost two points and three stone, and reach seven tiles. Bolts prioritize heavy troops and rams. Each kingdom can maintain 60 sections and eight towers. These limits bound wall mazes while allowing several defended pockets.

**Combat.** Both plans freeze together. The clock advances at 10 ticks per second. Each field maintains its own occupancy, damage, path costs and finish state. A reverse cost field per footprint weighs walking around obstacles against breaching. Destruction opens cells and invalidates routes. Rams favor breaches. Other invaders may divert to raid a nearby site. Defenders intercept locally within eight tiles of their posts. Hits due together resolve together. A field ends on Keep destruction, the last invader falling or 120 seconds. Unfinished sieges use actual damage at timeout.

**Recovery and victory.** A destroyed collector, producer or defense returns at 75% of normal output, capacity or strength for one round, rounded down. Repeat destruction renews that penalty. Moving a building retains the penalty. A safe round clears it. Keeps rebuild fully. Each crown starts at 100 and loses up to 22 for Keep damage, two per economic or military site lost up to 14, and the round number when invaded. Sending no attack costs another eight. Total loss caps at 42 per round. After either crown reaches zero or round seven ends, the higher remaining health wins. Unclamped health breaks simultaneous defeats by overkill. Exact ties draw.

## Verification and tuning

Build and regression commands from the repository root

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --editor --path backpack-clash --import
dotnet build tools/CastleSiegeTrials -c Release
dotnet tools/CastleSiegeTrials/bin/Release/net8.0/CastleSiegeTrials.dll
```

Append one switch from the table to the last command to reproduce an individual dataset. The runs use .NET 8 on Linux. Simulation timings include commitment and both fronts through settlement, excluding planning, Godot drawing, player input and file I/O. Timings vary. A second run reproduced all gameplay columns of the 75 default matches exactly.

| Dataset | Procedure |
| --- | --- |
| [Normal](trials/normal.csv) | All 25 ordered strategy pairs on each standard seed from empty kingdoms |
| [Swapped](trials/swapped.csv) | `--reverse` repeats the same 75 matches with the maps exchanged |
| [Allocations](trials/splits.csv) | `--split` uses identical Raiders construction and recruitment priorities with four attack targets against every opponent |
| [Local defense](trials/pockets.csv) | `--pockets` moves the same defenders between the front farm and Keep for 15 paired openings |
| [Large armies](trials/large.csv) | `--bench` runs Grand siege against each Hard opponent on all three seeds |
| [Terrain](trials/terrain.txt) | `--terrain` measures 1,000 seeds each for the standard, river and mountain generators |

The Release suite passed **516 tests** with no skips. The new checks include full-size movement and terrain coverage, grants and removal, preserved orders, rotation and cutouts, both siege clocks, tower priority, economic repair, map swapping and save reconstruction. The baseline fixtures and migration simulation remain untouched. Existing nullability and Godot source-generator warnings can appear on a clean test build. The headless import regenerated unrelated editor UID files locally.

### What changed after playtesting

- The first economy produced about 23 troops initially but only 34 in round three. Cheaper farms, barracks and woodcutters and earlier AI expansion brought that to **23.8 initially, 53.9 in round three and 82.3 in round five** in the paired trials. Surviving round-seven games averaged 119.1. Later averages reflect the matches that lasted that long.
- To reduce the number of manual repairs after a large breach, B2 uses a **one-round 25% loss** and a player-initiated, undoable Trim. Penalties do not compound. The raid score stops increasing after seven sites, while each additional destroyed producer still loses output next round.
- Shorter movement and strike intervals reduced late congestion. The paired run took **90.9 simulated seconds per round** on average, ranging from 50.4 to 120. Of 1,344 fronts, 898 repelled the invaders, 398 Keeps fell and 48 reached timeout. All timed-out fields recorded a hit within the final second. There were no first-round eliminations. Matches lasted three to seven rounds.
- The first paired strategy pass gave Wardens 22 wins in 30. Slower tower growth, earlier bolt towers for Rangers and a larger Raiders attack share narrowed the spread. The default map orientation finished 38 wins, 34 losses and three draws. The swapped maps reversed those win/loss counts. Each matchup has few seeds, and exchanging sides repeats the same deterministic situation.
- Heavy allocation to defense struggled with a Raiders economy. The 35%, 65%, 85% and 100% attack targets won **1, 3, 5 and 8 of 15** respectively. The all-in version also lost seven. Changing the split changes damage and therefore later supply. These results describe that build policy only.
- Posting defenders by the exposed farm preserved it in **9 of 15** cases versus **0 of 15** by the Keep. Mean raids fell from 5.6 to 3.6. Mean Keep damage rose from 311 to 423 HP. The crown score alone can conceal that economic tradeoff.

| Normal strategy | Wins | Losses | Draws | Approach |
| --- | ---: | ---: | ---: | --- |
| Raiders | 11 | 18 | 1 | Cavalry and a large early invasion |
| Wardens | 16 | 14 | 0 | Farms, stone walls and tower coverage |
| Legion | 12 | 16 | 2 | Iron, smiths and heavy guards |
| Rangers | 15 | 13 | 2 | Archers and defensive bolt towers |
| Engineers | 18 | 11 | 1 | Rams with infantry escorts |

**Scale.** Across 3,000 measured maps, every resource occupied 40–63 tiles. Tests independently flooded the ram grid on 768 layouts and checked at least three through lanes plus multiple Keep sites. In 15 large-army matches, 58 rounds reached up to **334 simultaneous troops across both fronts**. Simulating a whole round took 72 ms at the median and 238 ms at the 95th percentile on this cloud host. The stress cases averaged 110.2 simulated seconds. Thirty of 116 fronts reached timeout, with the last hit at most 1.3 seconds before the limit.

### Actual Godot playtests

These captures came from the running .NET game through X11 mouse and keyboard events on a virtual display with the Compatibility renderer and Mesa software rendering.

- At 1280×720 I founded a kingdom, built collectors and barracks, trained 20 militia and used a box to post eight defenders and twelve invaders. I erased part of a palisade, paused, panned and zoomed one front, then repaired a 20 → 15 barracks shortfall. After a planning reload I expanded to 35 soldiers and lost the match in round three. This early pass motivated clearer placement previews and hiding labels under tools.
- I also started [Grand siege](screens/b2-grand.png) on 42 against Engineers at 1920×1080. I saved during combat, reopened at 1280×720 at 53 seconds and resumed both fronts. Home fell at 75.7 and the enemy at 94.4. The crowns tied at 63. After reallocating toward attack I left the enemy Keep on 76 HP at the second timeout. A defensive final round held the Keep into timeout but lost the match on crown health.
- In the final [Exposed iron opening](screens/b2-iron.png) on 17 against Normal Raiders, the mine near the central crossing fell. [Iron dropped to 28 against demand of 32](screens/b2-shortage.png) and food was short by seven. I set weapons and armor to 12 each, trimmed the remaining orders and extended a palisade. The 5×5 brush, attack clear, map switching and fresh restart also worked.
- Planning was interleaved with scripting and screenshot inspection. Human planning time was not measured.

### Remaining limitations

Dense groups can queue behind a bridge or building. Very large battles time out more often, even while fighting continues. The five opponents use scripted priorities and local pathfinding. They do not learn from a human strategy. Resources and passes vary within a common three-crossing structure. Multi-tile units can leave unused gaps when filling formations. Zoom or inspect Orders for a crowded pocket. Only one B2 match is saved at a time. Hardware GPU performance, exports, controller input and other operating systems were not tested.

## Comparison sheet

Rate each item 1–5 after a match. A high repetitive-work score means more repetition.

| Variant, seed, rival | First-turn clarity | Meaningful decisions | Combat readability | Comeback potential | Repetitive work | Want another round | Notes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| B2 · founding | | | | | | | |
| B2 · Grand siege | | | | | | | |
| A2 | | | | | | | |
