# Castle Siege · Prototype B

Can you afford to guard a mine far from the Keep while your other army invades? Each crown starts at 100. Keep more health after seven rounds, or reduce the other crown to zero first. Both sieges count even if your Keep falls early.

[Planning](screens/planning.png) · [Landing strip](screens/staging.png) · [Tower preview at 1080p](screens/tower1080.png) · [Battle](screens/battle.png) · [Results](screens/results-final.png) · [Trials](trials.csv)

## Launch

Use the **.NET edition of Godot 4.6** and the **.NET 8 SDK**. The first restore needs the project's NuGet packages. From the repository root, with the Godot .NET executable on your PATH as `godot`, run

```sh
git switch prototype/b-castle-siege
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --path backpack-clash
```

Alternatively import `backpack-clash/project.godot`, build the C# project and press F5. The default scene is `res://scenes/CastleSiege.tscn`. The original game is still in `res://scenes/Main.tscn`. Play is offline.

On first launch the opening is already playable. **New match** selects Opening or Midgame, seed 17, 42 or 91, Raiders or Wardens, and Easy, Normal or Hard. Starting replaces the current match. Repeat the same settings to replay a seed. Planning has no timer.

## Five-minute test of economic recovery

1. Choose **New match → Exposed iron • midgame → 17 → Raiders → Normal**. The front mine at (10,5) supplies all eight iron. Open **Iron** in the ledger. The Smith uses five for weapons and three for armor. Try a slider and undo.
2. Select Militia. Erase a home post with right drag. Press **Tab**, paint a new post on the striped edge, then undo twice for the reproducible outcome. The starting split is four defenders and nine invaders.
3. **Commit both → Begin both sieges**. Follow the first raid at home. Try Space, Tab, and 4× or 8×. The mine, gate and Bowyer fall. Both Keeps survive. At 90.1 seconds the crowns are 81 and 78. Inspect the two damage lists.
4. **Next round** keeps the original plan. [Iron is short by four](screens/deficit.png), and the Bowyer can make only three bows. Click **Iron**, set Weapons to 3 and Armor to 1. Click **Armor** and set Guard to 1. Click **Bows** and set Bows and Archer to 3 each. Open **Deploy**. Choose which two guards and one archer to erase, or use [Withdraw 3 marked posts](screens/marked.png) to reproduce the tested route.
5. Click the iron mine label and **Move**. Fit with F if needed. Put it on the four matching tiles beginning at (43,3), near the Keep. Output stays at four. Save and relaunch to verify the plan. Commit without further changes. The mine survives and [returns to eight](screens/recovery.png) for round three. The new Smith limit is five. Try funding a second farm or woodcutter to field more troops.
6. Replay the seed and protect the exposed pocket from the start. Compare the cost of pulling troops off the invasion with the cost of losing the mine.

## Controls and tradeoffs

| Action | How it works |
| --- | --- |
| Inspect and build | Click a footprint or nameplate. Build shows costs. Hover previews legality. R rotates by 90°. Click to place, or drag for walls. Move is free and retains damage. The Keep is fixed. |
| Plan production | Orders lists recipes. Select a building for its total capacity. Click any good to trace sources and users, then click a building row to focus it. Scroll the list with the wheel or arrow buttons. Negative plans can be saved. |
| Muster | The + on a troop row orders one recruit and any missing intermediate goods if the plan fits. Use the individual sliders for manual changes. New troops need posts. |
| Paint | Select a troop row and left-drag. Home is defense. Tab or the top buttons switch to the enemy landing strip for attack. Right-drag erases posts. Clear by type or front. Red posts block commitment. Unused troops expire. |
| Navigate | Wheel zooms around the pointer. Middle drag or WASD pans. F fits. Esc cancels the tool or closes a panel. Ctrl+Z undoes a planning edit or a single stroke. |
| Watch | Red arrows warn of incoming sectors. Invaders advance from upper left toward lower right. Defenders guard locally. Click incident rows to locate threats or breaches. Follow, Fit and Tab control the view. Space and 1×, 2×, 4×, 8× buttons affect both fronts. |

## Provisional rules

- Each 54×21 map includes four landing columns. The original battlefield is two 21+6 halves by 21. Both sides receive the same terrain budget with 16 tiles of each resource. Terrain reserves construction sites. Unbuilt nodes remain walkable.
- Each round grants 10 construction points. Nothing carries except buildings, production orders, deployment intentions, crown health and the current damage penalties. Construction charges once. The first three wall or gate sections each cost one point. Further sections also cost one stone each. Towers cost five points plus five stone, up to four per side.
- A 2×2 collector needs one to four matching tiles. Each matching tile contributes 4 food, 4 wood, 2 iron or 2 stone according to site type. Only the current footprint contributes. A scar halves total output, rounded down.
- Each Smith weapon or armor costs one iron. Each bow costs two wood. Militia cost one food and one wood. Guards need one food, one weapon and one armor. Archers need one food and one bow. Knights need two food and one weapon. Rams need one food and four wood. The Barracks and Smith each share capacity between their two recipes.
- A commitment freezes two plans. Each post creates one unit. Knights occupy 2×1, rams 2×2, others 1×1. Defense uses local pursuit. Invaders may raid one nearby economic site en route. Weighted routing compares detours with breaching. Gates pass defenders. Towers and the Keep fire over walls. Rams deal 65 to ordinary structures and 34 to the Keep.
- Destruction halves next-round extraction, processing or recruitment capacity, or fortification HP. The penalty clears after one undamaged round. Keep HP resets to 460. A front ends on Keep destruction, elimination of invaders or 120 seconds. Timeouts use damage already done. No troops cross fronts.
- Crown damage is Keep damage × 22/460 rounded up, plus three per economic or recruitment site destroyed (up to 16), plus the round number if attacked. Sending nobody adds eight damage to your own crown. Total loss is capped at 42 per round. After both battles, compare remaining health including overkill for double knockouts. Exact ties draw.
- The prototype has one save slot in `user://prototype-b/castle-siege-v1/`. It writes after edits, phase changes and every five simulated seconds in combat. Save writes immediately. Reopening a battle rebuilds both fields from frozen plans and tick, then pauses. Undo history and camera settings are session-local. The versioned save embeds the offline opponent and never reads the original game's saves or snapshot library.

## Verification and observations

Tested code commit `5ad49a6` on Linux with .NET SDK 8.0.428, Godot 4.6 stable Mono, GL Compatibility and software OpenGL. From the root, run

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
dotnet run -c Release --project tools/CastleSiegeTrials
```

Release built with the same 13 test-project warnings as the baseline. All 503 tests passed, including 22 Castle Siege cases. The editor-compatible Debug build and headless editor import succeeded. Normal window close saved and exited cleanly. Forced process termination in the test harness produced Godot shutdown diagnostics. No such errors appeared during play or a normal close.

**Rendered playtests** used mouse and keyboard events in the running Godot game on a virtual X display at 1280×720 and 1920×1080. The screenshots are actual frames. Planning time was interleaved with inspection and scripting, so there is no useful measure of human planning speed.

- **Seed 17, Normal Raiders, opening.** A tower and one militia did not save the mine. I saved during combat at 30.3 seconds and reopened at 1080p. The 68.5-second opening left the crowns at 90 and 95. A second mine and more guards helped, but cutting militia after losing Barracks capacity weakened the home defense. The last Keep fell at 72 seconds in round four. This run preceded the final CPU growth adjustment.
- **Seed 17, Normal Raiders, midgame.** The five-minute route worked. In round two the home Keep fell while the away siege continued, leaving crowns at 48 and 64. Fresh food and wood let me order militia and archers despite damage to the Smith. Sending three rams in round four left the rival on nine health, but I lost my crown.
- **Seed 42, Easy Wardens, opening.** I built siege works first, sent two rams down the opposite flank and painted two guards near the mine. A second woodcutter funded a third ram and more archers. [Victory](screens/victory.png) came in round three, 94–0. The home siege finished in 11.7 seconds while the enemy Keep lasted 73.7. Easy can be very forgiving if early raids deny stone.

**Balance trials** used both scenarios, both Normal opponents, all three seeds and four attack targets. The 35%, 80% and 100% runs use the same Raiders build and recruitment policy with different allocations. Targets round per type and rams always invade. The 60% case uses the shipped starting orders and unspent grant in round one, then the same build policy. Later economies diverge with damage. [Round-by-round CSV](trials.csv) was byte-identical across two runs.

| Attack target | Matches won / lost / drawn | Rounds | Mean battle seconds | Mean home / enemy crown loss |
| --- | --- | ---: | ---: | ---: |
| 35% | 8 / 4 / 0 | 74 | 79.0 | 14.7 / 14.5 |
| Opening orders, then 60% | 4 / 8 / 0 | 53 | 83.0 | 25.2 / 22.5 |
| 80% | 5 / 6 / 1 | 47 | 81.5 | 28.0 / 27.3 |
| 100% | 5 / 5 / 2 | 44 | 73.8 | 31.5 / 30.4 |

Across 48 matches the scripted player won 22, lost 23 and drew 3. Matches lasted 3–7 rounds. The median simultaneous battle lasted 79.7 seconds, range 47.7–113.5. Eight of 218 rounds ended in under a minute. No timeouts, first-round knockouts or rejected commitments occurred. Home Keeps fell 86 times and enemy Keeps 71 times. Both fell in 62 rounds. The identical-force test checks side symmetry independently of the two opponent policies.

On the same seed 17 midgame economy against Raiders, committing 35% cost 12 home health and dealt 4 in round one. At 80% it cost 25 and dealt 31. Both Keeps fell at 100%. A defensive split won more often overall, especially in the longer games. The sample is small and the CPU uses scripted priorities. These results do not establish an optimal split.

The first balance run drew 27 of 48 matches. Clamping both defeated crowns to zero obscured differences in damage. I kept overkill for scoring, reduced ram damage against the Keep, strengthened defensive fire and slowed Normal recruitment growth after the opening. The interface gained sector warnings, clickable damage reports, a recruit-with-inputs shortcut and optional removal of marked posts.

**Limits.** The maps share fixed starting landmarks with seeded extra pockets. There are no building upgrade tiers or housing economy in this ruleset. The AI uses a finite build plan and lane choices. Dense formations can queue, and labels can hide at overview zoom. Zoom or use the Orders list for busy pockets. Hardware GPU, exported binaries and other operating systems were not tested.

## Comparison sheet

Record one row per match. Use 1 for low and 5 for high. For repetitive work, 5 means a lot of repetition.

| Variant, seed, rival | First-turn clarity | Meaningful decisions | Combat readability | Comeback potential | Repetitive work | Want another round | Notes |
| --- | --- | --- | --- | --- | --- | --- | --- |
| B · opening | | | | | | | |
| B · midgame | | | | | | | |
| Other experiment | | | | | | | |
