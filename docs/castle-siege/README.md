# Castle Siege B3 · Kingdom expansion

Choose a capital, grow a tax base and decide how far to stretch your defenses. One army must cover two different jobs. Every soldier you send abroad leaves a gap at home. The rival has already committed both halves of its army before you see its terrain.

[Playtest results and benchmarks](B3-PLAYTEST.md) · [Raw trials](trials/b3/) · [B2 notes](B2.md) · [B1 notes](B1.md)

![An invasion on the left and a home defense on the right, independently zoomed in Godot](screens/b3-both.png)

## Launch

Install **Godot 4.6 .NET** and the **.NET 8 SDK**. The first restore needs NuGet access. In the repository root, with the .NET Godot executable available as `godot`, run

```sh
git switch prototype/b-castle-siege
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --path backpack-clash
```

Or import `backpack-clash/project.godot`, build C# and press F5. The branch starts in `res://scenes/CastleSiege.tscn`. The migration scene remains at `res://scenes/Main.tscn`. B3 has separate saves. No account or game server is required.

## Play a first match

1. **Start empty.** For a gentler opening choose [New match](screens/b3-setup.png) → Empty kingdom → 17 → 48×48 → Raiders → Easy → Start match. Leave Generated rivals selected. Click the Basin 3 label, then place your free 4×4 Keep on grass near the center. Cyan marks controlled land. Mouse wheel zooms, middle drag or WASD pans and F fits the map.
2. **Feed the town.** Put a farm on four gold tiles and a woodcutter on four trees. Check for 4/4 in the placement preview. Put a barracks on grass. Drag Militia to 20. This uses 19 construction points, 20 food, 10 wood and 8 jobs. Select a row of the ledger to jump to its suppliers and consumers.
3. **Choose a second investment.** A second farm, a second barracks and two houses can support 40 militia. A quarry pays for towers. Try spanning the gap between a lake and a mountain with palisades, then place a gate over one section. Select **Expand** and hover near the boundary to see how much land an Outpost would add. [Example opening](screens/b3-opening.png).
4. **Scout and split.** Tab to Invasion. You can attack immediately. To see the Keep, use Build guild and place it at home. Each purchase reveals information immediately and clears undo history. Choose an edge or All edges, then press 60% to replace both formations. Return home and move defenders from the Keep to a vulnerable mill using right-drag to erase and left-drag to paint. Check the Home, Away and Left columns.
5. **Commit both.** Resolve red orders first. The review shows idle soldiers and unused points that will expire. Watch in cyan on both battlefields. Try Space to pause, 4× to accelerate, L to stack and Expand to follow a breach. Click an event to find the fight. Both or Esc restores the two views.
6. **Recover.** In [Aftermath](screens/b3-results.png), compare both damage lists. The next grant includes the tax you earned. Your requested quantities and positions persist. Select **Orders → Pin** before cuts. Try rebuilding supply first or review **Trim**. Protect a raided district through one round, then recall its old orders and check the deployment counts. Spend your new grant each round. Trimming alone gradually reduces your army.
7. **Try the same attack on a different kingdom.** Commit a round, then start a different seed with the same preset. Toggle Generated rivals to **Library first**. Look for Recorded in the header. You can also view [Replays](screens/b3-archive.png) from New match without replacing the active run.

### Editable starting points

Use Generated rivals, Normal and 48×48 unless specified. The table gives reproducible combinations. **Swap maps** exchanges the two terrain seeds. Roll map generates a fresh seed. Starting a match replaces the active save and keeps recordings.

| New match | Seed and rival | Construction seasons already played | Try this |
|---|---|---:|---|
| [Empty kingdom](screens/b3-founding.png) | 17 Raiders | 0 | Choose between the four suggested basins or found elsewhere. |
| Quick opening | 42 Settlers | 1 | Compare another local line of production with advancing control. |
| Exposed iron | 17 Raiders | 2 | Trace iron into shared weapons and armor orders. |
| Open farmland | 17 Reavers | 3 | Move a garrison from the capital to a distant farm. |
| Mountain fort | 91 Engineers | 2 | Check coverage at the saddles against rams. |
| [River realm](screens/b3-river.png) | 42 Pincers, 64×64 | 2 | Compare the three crossings and block one with a barricade. |
| [Outpost chain](screens/b3-relay.png) | 17 Pincers | 3 | Select Expansion, preview removing a middle relay, confirm and undo. |
| [Grand siege](screens/b3-town.png) | 42 Pincers, 64×64 | 5 | Watch the four approaches and protect manufacturing. |
| [Intelligence](screens/b3-invasion.png) | 91 Growers | 5 | Inspect exact defenders. Try a four-way split against a concentrated attack. |

Rivals have distinct priorities. Raiders favor early cavalry, Wardens fortify, Legion trains guards, Rangers prefer archers and Engineers build rams. Growers invest in housing and markets, Settlers extend control, Pincers divide their army, Vanguard concentrates troops and Reavers target peripheral approaches. All spend real grants through the same placement, supply and deployment rules. Presets use the final season's **remaining** points. A developed town can start with zero points left, with editable buildings and orders. Both sides advance to the next grant together.

## Territory and construction

![Four possible settlement basins on seed 17](screens/b3-founding.png)

Each kingdom has 48×48 playable cells by default or 64×64 for a longer approach. A five-tile staging strip surrounds each side. Corners are closed. The generator builds a winding river, crossings, lakes, coastal ridges and inland passes. It connects routes using a 2×2 footprint before growing contiguous resource regions. The suggested basins reserve open grass. Farms favor river valleys, mineral deposits favor mountain seams and forests cluster around lakes.

* The entire rotated footprint must fit. R rotates, Esc cancels and Ctrl+Z reverses a planning edit or brush stroke. Use **View** to cycle borders, expansion links, deposits, workers, damage, coverage, defenders and an unobstructed view. L toggles names. Posts or Landings toggles your formation overlay.
* Control spreads in four directions from every occupied tile of a connected hub. Mountain and deep water stop it. A pass, bridge or ford can carry it around the obstacle. Buildings do not interrupt influence. Connections in the expansion view show which hubs relay control. They are schematic lines. Resources circulate globally.
* Only the first Keep is free of the control requirement. Its position is fixed once established. A relay needs its full footprint inside existing control. Moving one checks the network **without** its old influence. Green shows land gained, red shows land lost and the panel counts offline buildings. [Removing a link](screens/b3-offline.png) leaves the sites standing, with no production or defense service. Reconnect them or move them back. Invalid orders stay visible.
* Moving is free and retains damage, staffing and orders. Removing refunds only this round's spending. A guild bought or upgraded this round can move but cannot be sold until the next round. A destroyed relay still carries reduced service for one round. An intact alternate link restores full service to its dependents.
* Ordinary buildings need grass. Only a matching collector can cover a resource cell. Forest adds six movement ticks. Bridges and the natural ford are walkable. Only barricades may be built on a crossing.

| Building | Cells | Build points | Stone | Function at full service |
|---|---|---:|---:|---|
| Keep | 4×4 | 0 | 0 | Radius 12, 12 base workers, 6 food, 850 HP, range 5 |
| Outpost | 2×2 | 4 | 0 | Radius 8, 115 HP |
| Village hall | 3×3 | 9 | 0 | Radius 11, up to 12 residents |
| Fortress | 3×3 | 10 | 5 | Radius 9, 360 HP, range 8 |
| House | 2×2 | 4 | 0 | Up to 8 residents |
| Market | 3×2 | 5 | 0 | One job, up to 2 extra tax |
| Scout guild | 2×2 | 4 | 0 | One per kingdom, starts at level 1 |
| Farm / woodcutter | 2×2 | 6 | 0 | 6 food / wood per matching tile |
| Iron mine / quarry | 2×2 | 7 / 5 | 0 | 4 iron / stone per matching tile |
| Smith / bowyer | 2×3 | 7 / 6 | 0 | 32 combined weapons and armor / 30 bows |
| Barracks | 3×3 | 7 | 0 | 20 combined militia and guards |
| Archery range | 3×3 minus a corner | 7 | 0 | 15 archers. The missing corner can be occupied. |
| Stables / siege works | 4×2 | 8 | 0 | 10 knights / 6 rams |
| Archer / bolt tower | 2×2 | 2 | 3 | 155 / 135 HP, range 7. Bolts prioritize heavy targets. |
| Palisade / gate / barricade | 1×1 | 0 | 0 or 1 | 75 / 90 / 42 HP. First 15 combined each round are free. |
| Stone wall | 1×1 | 0 | 1 | 165 HP, preserves free sections |

## People and orders

Opening construction is **60 points**. Each new round replaces unused points with **24 plus earned tax**, capped at **36**. No goods, recruits, surviving troops or free sections carry over. Your buildings, chosen production quantities, staffing and deployment intentions do. Nothing ticks down during planning.

* Set resident counts at houses and village halls. Each building spends one food per two residents, rounded up separately. Each supported resident provides one worker on top of the Keep's 12. Housing food takes priority over recruitment when calculating support. [People](screens/b3-workers.png) shows residents, jobs, worker sources and the next tax contribution.
* Tax is `min(12, floor(population / 4) + min(2 × working markets, floor(population / 8)))`. The current legal plan determines the next grant. Raids affect the next plan's productivity, without clawing back earned points.
* Collectors have 0, 1 or 2 jobs for zero, half or full yield. Each processor employs one worker per eight total orders, rounded up per site. Training uses one per five total orders. Adjustments update immediately. A shared capacity applies across both sliders on a smith or barracks.
* Select a production site, open [Orders](screens/b3-orders.png) or select a resource to inspect its sources and uses. **+** on a troop row uses spare goods first, then orders missing equipment if facilities and workers permit. Shift-click requests up to five. Use the sliders to deliberately overbook while redesigning.
* The ledger blocks commitment on insufficient goods or labor, excess orders, excess posts and obstructed footprints. Select an error to locate it. **Withdraw marked** removes just the invalid posts. [Trim](screens/b3-trim.png) previews a feasible reduction, prioritizing food and early recipes. It can reduce housing, staffing and orders, withdraw excess posts and dismantle newly purchased defenses without stone. Apply explicitly and undo if needed. **Pin / Recall** remembers staffing and production by building kind and origin across saves and rounds. Recall leaves formations alone.

| Order | Inputs for one | Body | HP | Role |
|---|---|---|---:|---|
| Weapon or armor | 1 iron each | — | — | Shared smith |
| Bow | 1 wood | — | — | Bowyer |
| Militia | 1 food plus 1 wood per pair, rounded up per barracks | 1×1 | 54 | Cheap mass and perimeter guards |
| Guard | 1 food, 1 weapon, 1 armor | 1×1 | 125 | Heavy infantry |
| Archer | 1 food, 1 bow | 1×1 | 45 | Range 5 |
| Knight | 2 food, 1 weapon | 2×1 | 94 | Fast raider |
| Ram | 1 food, 3 wood | 2×2 | 230 | 90 damage to defenses, 55 to Keep, 45 to other sites |

## Scouting and deployment

The [Invasion map](screens/b3-guild.png) starts with terrain and legal entry strips. Select a revealed structure to inspect it. Each guild purchase is immediate and closes the undo history because the information has already been seen. The full investment costs 22 construction points. Disconnecting the guild suspends access until it is linked again. Raid damage leaves learned levels intact.

| Level | Extra points | Cumulative | New information |
|---:|---:|---:|---|
| 0 | 0 | 0 | Terrain, resources and open entrances |
| 1 | 4 | 4 | Borders and Keep |
| 2 | 3 | 7 | Fortifications, including towers and gates |
| 3 | 4 | 11 | Economic and military sites |
| 4 | 5 | 16 | Garrison reports in a 4×4 grid of regions. Light under 6, medium 6–15, heavy 16+. Bows if at least half are archers, otherwise melee. |
| 5 | 6 | 22 | Exact defending units and positions |

The planning UI receives a filtered survey. Hidden buildings, original IDs, enemy order quantities, territorial links and attacking posts are excluded. Scout levels never affect landing legality. The incoming layout appears at commitment.

* Select a troop and drag with 1×1, 3×3 or 5×5 brushes, or use Box for a rectangle. Right-drag erases. Clear one type, a front or the selected edge. Painting counts complete footprints and cannot spend a soldier twice. Defenders may start anywhere in controlled terrain clear of buildings, including on gates.
* On Invasion, paint any combination of the four cyan strips. Each occupied lane must have two walkable tiles inward. The red closed lanes and corners cannot accept posts. The edge buttons choose where the **next** quick split goes. They do not limit manual painting.
* Quick splits replace both layouts, rounding 35%, 60%, 80% or 100% by type. Rams lead the assault. The rest form near the Keep. If a strip fills, extra units try the other edges. Check Left for unposted troops. Manual orders can keep every unit at home at a crown cost.
* Drag a continuous wall path. The preview shows the elbow, construction cost and first obstruction. Release to place the valid run. Use Gate to replace a section. Right-drag removes sections. Defenders cross gates and fire over friendly barriers. Attackers can breach barriers. Peaks block shots. The caps are 90 combined barrier sections and eight combined towers.

## Two sieges, one result

Both fronts run at 10 deterministic ticks per second on one clock, with no battlefield commands. Each stops when the Keep falls, all invaders die or 120 seconds elapse. A settled front remains visible while the other continues. Speed, pause, independent pan and zoom, [stacked view](screens/b3-stack.png) and maximization change presentation only. The default puts your invasion on the left. Your units are always cyan.

Invaders enter inward, may raid nearby districts and converge on the capital. Guards return to their posts and limit pursuit to their district. Footprint-specific cost fields account for terrain, detours and breach costs. Local searches resolve nearby fights and stopped columns can detour around queues. Movement priority rotates and damage resolves together. Destroyed obstacles open new routes.

Each crown begins at **150**. Each front costs its defender up to **42** per round.

* Keep loss is `ceil(22 × damage / 850)`.
* Each destroyed economic or training site, including civic buildings, the guild and Outposts, costs 2, capped at 14. Fortifications do not count as economic raids.
* Incoming pressure costs the current round number if attacked. Sending no invasion costs another 8.
* At zero crown health or after round 9, the higher raw remaining health wins. Overkill counts on a double defeat. Exact equality draws.

All structures return between rounds. For the next planning cycle only, destroyed collectors, production capacity, resident contribution and defensive HP lose 25%, rounded down. A hit relay can reduce service in dependent districts. Multiple disruptions and direct damage never multiply. A reduced one-worker market loses its bonus. Keep and base grant remain available. Full effectiveness returns after a safe round. The report shows effects and relocation counts for the next plan.

## Local asynchronous play and persistence

**Generated rivals** locks a legal rival plan before planning. Its offense was placed against a third terrain seed. The same rival renews its city with its own raid damage each round. **Library first** prefers a previously recorded player with a different home seed, identical round and construction season, even [across map sizes](screens/b3-mixed.png). Selection is deterministic. If no compatible recording exists the game builds a legal rival of the right age. A guest remains immutable. Crown totals persist across guest changes, but a guest's city is historical and never rewritten by this battle.

* `Campaign` holds the round lock in the active save. Loading reuses it even if the library changes. Both armies come from one checked ledger per kingdom. The defender and attacker arrays are disjoint. The commit records the checked pair before starting either simulation.
* `SiegeSnapshot` records version `castle-b3-1`, balance `expansion-1`, tick rate, round, season, life, both boards, the city including order and damage state, encoded control, garrison and offense. Each attack stores unit, edge, normalized along-edge coordinate (0–10,000) and depth. Orientation follows the inward edge normal. There are no individual equipment modifiers. `Settings.Reinforcement` scales incoming starting HP only. The default and all baseline tests use **100% (1.0)**.
* `Deployment.Apply` reserves all legal projected positions, then handles displaced large footprints first. Each tries nearest Manhattan distance on the same side, with stable cell ordering, then other sides in enum order. No defense information enters the transfer. Relocations and side changes are reported. An impossible whole-army transfer raises a diagnostic instead of deleting units. The same translation preserves your painted attack if the next opponent changes terrain.
* `SiegeArchive` uses the project's append-only snapshot store with SHA-256 keyed pairs and small recording indexes. Load regenerates geography, recomputes control, and validates versions, grants, footprints, orders, outputs and normalized postings. The active save uses a separate checksummed envelope. This detects corruption. It cannot authenticate a player or prove historical spending.
* Files live under `user://prototype-b/expansion-v3/` in `active-run.json` and `recordings/v1/`. B1, B2 and the migration saves are separate. Completed edits, every 100 combat ticks and normal window close trigger saves. Relaunch reconstructs both fields to the saved tick and pauses ongoing combat. Cameras and undo are session-only. Replaying a recorded pair never replaces the live save. Exit replay returns to your run.

Simulation, tuning and validators live in [Siege](../../src/BackpackClash.Simulation/Siege/). Start with `Catalogue.cs` for costs, yields, unit stats and limits, `Scenarios.cs` for rival preferences, `Ledger.cs` for flow and repair logic and `Front.cs` for scoring. [Godot presentation](../../backpack-clash/Scripts/Siege/) owns input, drawing and cameras. See [measurements, known issues and recommendations](B3-PLAYTEST.md).
