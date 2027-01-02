# Prototype A · Backpack Clash

> This report covers the original Prototype A. The game now opens [Prototype A2](../prototype-a2/README.md). See the [A2 catalogue](../prototype-a2/CATALOGUE.md) and [new playtest results](../prototype-a2/PLAYTEST.md).

Fit an army on an irregular island, supply its exits and break the enemy Keep. Planning lasts as long as you want. Win three battles before losing three.

[Five-minute route](#five-minute-route) · [Playtest evidence and tuning](PLAYTEST.md) · [Seeded results](trials.csv) · [All screenshots](screenshots/)

![Two Smiths supply one Barracks](screenshots/planning.png)

## Launch

Use the repository checkout, .NET SDK 8 and **Godot 4.6 .NET**. Open `backpack-clash/project.godot`, let the editor import, build the C# project and press **F5**. The default scene opens Prototype A. From the repository root the equivalent commands are

```sh
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash
```

Here `godot` means the .NET executable. Keep the repository fixtures beside the project. Matches run offline. The previous main scene and fixture files remain available.

Choose **Quick** for a supplied Barracks, a Farm and 44 gold, **Keep only** for a blank layout with 86 gold, or **Midgame** for a larger editable city and a rival two stages ahead. Seed 17, 42 or 91 fixes terrain and battle streams. Vanguard rushes with guards and cavalry. Citadel builds around ranged pressure and towers. Relaxed delays purchases, Standard reinforces early and Veteran specializes early.

## Five-minute route

1. **Start on 42, Citadel, Standard, Midgame.** Click the Barracks. Find the two Smiths giving 24 armor each. Hover Sell on either Smith to see exactly what comes off. A preview costs nothing.
2. **Trade targets.** Use the coordinates above the map, which indicate the cell under the mouse. Select the Mill, press **M**, then point at **9,6**. [Food drops from 10 to 6](screenshots/mill.png) and both sites get 3 of 4. Click to move. Select the upper Smith, press **M**, then **R** once and point at **2,11**. [The Barracks goes from 48 to 24 armor and the Range from 24 to 48](screenshots/smith-trade.png). Click. Try High priority on the Range and check how the other wave slows. Undo the priority and both moves.
3. **Build a different cluster.** Sell the Mill. Put a [Drill yard at 2,11](screenshots/drill-yard.png) with its default facing. Both military footprints cross the strip. Upgrade the Farm to Plantation, the Barracks to Guardhouse, the upper Smith to Armoury, the lower one to Weaponsmith and the Range to Longbowmen. [Check the Guardhouse](screenshots/upgrades.png). With full food it now produces a guard every 1.70 seconds on average.
4. **Fight.** Watch a first wave at 1×. Pause over the front line, zoom in and hover a guard to see its hit and damage reduction. **F** refits the field. Increase to 4× or 8× and watch what happens to production as sites fall. Review the report and watch the replay or advance. Try holding the layout unchanged once, then expand.
5. **Try the comeback.** Use Menu to start **42, Vanguard, Standard, Quick**. Starting again replaces the current Prototype A slot after confirmation. Fight immediately, leaving the 44 gold in reserve. After the defeat, follow the route below. At 8× there is time to finish a match and try another seed.

### Reproduce the Quick recovery

These are mouse coordinates on the **tile grid** in the default orientation, even after zooming. Keep the existing Barracks and Farm in place. After round one you have 99 gold and ten land credits.

| Round | Purchases |
| --- | --- |
| 2 | Place an Archery Range at **7,12**, specialize into Crossbowmen. Upgrade the original Farm to Plantation. Add a Farm at **2,10**. Rotate a Smith once and place it at **7,6**. |
| 3 | Upgrade the second Farm to Plantation, Barracks to Pikemen Camp and Smith to Weaponsmith. |
| 4 | Put a Workshop at **2,12** and choose Catapult. The [placement quote](screenshots/expansion.png) includes one extra land tile. |

## Controls

| Action | Input |
| --- | --- |
| Inspect or place | Left click a building footprint or choose a shop card and point at land. Hover actions to preview their effect. Click to commit the quoted edit. |
| Reposition | Select a building, press **M** or Move. **R** rotates in quarter turns, including exits. Right click cancels. |
| Land | The quote includes reachable new tiles and forest clearing. For a gap, buy a connecting path with Land. Clear works separately on owned forests. |
| Food | Click a military site, then High, Normal or Low. **Tab** pages long previews. Scroll over the inspector to read details. |
| Undo | **Ctrl+Z** or Undo, within the current planning session. |
| Camera | Wheel over the map to zoom at the cursor. Middle drag pans. **F** fits the city or field. |
| Fight | **Enter** or Fight. Confirm a shortage a second time to accept slower waves. Clear any blocked or sealed exit before committing. |
| Playback | **Space** pauses. **Right arrow** steps one tick while paused. Use **−** and **+** or onscreen buttons for 0.25× through 8×. |
| Continue | **Enter** advances from the report. Watch replay repeats that battle without changing rewards. Replay seed resets the match with the same setup. |
| Leave or return | **Esc** cancels the current tool or replay, then goes to the menu. Save & exit checkpoints combat. Resume restores an interrupted battle paused. |

## Read the board

Gold outlines owned land. The target area lights up in gold, connected buildings in mint. The enemy is down and right. Green arrows mark the exact exit. A red notice explains why a placement or commitment fails. A shared exit may delay deployment. A ready wave waits for a vacant cell.

Farms have six food within four tiles. Footprint distance matters. Fertile coverage adds up to 50%. Markets trade food capacity for income. Each point of food can serve only one consumer. A half-supplied military site takes twice as long per cycle. Unused food elsewhere cannot cross a gap. The right panel shows affected sites, supply changes and seconds per unit.

Smiths give armor to all edge-adjacent military sites. Drill yards project a 3×4 strip. Mills boost all nearby Farms. Each source applies once per target, even on a long shared edge. Use a second source to stack. Hover upgrades to compare faster waves, heavier hits, range or survivability.

![A shared battle with both Keeps visible](screenshots/battle.png)

On the field, mint troops advance against coral troops. Gold bars track production. Pause and hover to inspect an individual unit or producer. Pikes counter cavalry. Mounted melee units pressure bows and siege. Siege hits structures twice as hard. A front line buys time for ranged troops and siege to work. A lost Mill can slow several sites at once. [See the close-up](screenshots/close-up.png) and [the Keep assault](screenshots/siege.png).

## Side-by-side playtest sheet

Use 1 for poor and 5 for excellent. Play the same seed and rival twice with different spending plans. Write down what caused each rating, especially anything you could not predict.

| Question | Dense | Expansion | Other experiment | Note |
| --- | --- | --- | --- | --- |
| Could I see a useful first move immediately? | | | | |
| Did changing the layout force meaningful choices? | | | | |
| Could I tell why my army won or lost? | | | | |
| Could I see a way back after a defeat? | | | | |
| How well did the game avoid repetitive work? | | | | |
| Did I want another round? | | | | |
