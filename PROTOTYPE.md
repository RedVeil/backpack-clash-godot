# Current build — Prototype A6.1

**[Launch Inventory City and Three-Lane Tower Defense](docs/prototype-a6/README.md)** · [Catalogue](docs/prototype-a6/CATALOGUE.md) · [Playtest and screenshots](docs/prototype-a6/PLAYTEST.md)

Open `backpack-clash/project.godot` in Godot 4.6 .NET and press F5. Build on the blue half, inspect the red city, and watch both armies use the roads you shape. The [3 × 5 building area behind the center bastion](docs/prototype-a6/screenshots/rear.png) has room for a Barracks and Market together. Take two bastions or lead on points after 90 seconds. Win five times before losing three lives. A6 uses its own offline saves and recordings under `user://prototype-a/v6`.

Advance two troops across a bridge to start earning control points. A captured lane pays 5 points per second for the rest of the battle. [How control works](docs/prototype-a6/README.md#frontline-control) · [Results across 256 fights](docs/prototype-a6/PLAYTEST.md#same-battles-at-four-rates)

![Blue holds the center and south while red advances in the north](docs/prototype-a6/screenshots/split.png)

# Historical build — Prototype A5

**[Launch Inventory Kingdoms and Three-Lane Warfare](docs/prototype-a5/README.md)** · [Design](docs/prototype-a5/DESIGN.md) · [Catalogue](docs/prototype-a5/CATALOGUE.md) · [Rendered playtest](docs/prototype-a5/PLAYTEST.md) · [Balance](docs/prototype-a5/BALANCE.md)

Launch A5 with `godot --path backpack-clash res://scenes/Kingdoms.tscn`. Choose any faction and commander, fit sites into a protected inventory and deploy them across three lanes. Capture two bastions per battle and win five battles before three defeats. Offline snapshots and the active save live under `user://prototype-a/v5`. For the earlier A4 game, run `godot --path backpack-clash res://scenes/Clash.tscn`.

# Historical build — Prototype A4

**[Launch Asynchronous Snapshot Matchmaking and Run Progression](docs/prototype-a4/README.md)** · [Matchmaking and persistence](docs/prototype-a4/MATCHMAKING.md) · [Rendered playtest](docs/prototype-a4/PLAYTEST.md) · [Balance results](docs/prototype-a4/BALANCE.md)

Start a Snapshot run with any commander. Reach five wins before three defeats against offline cities matched by round and record. A4 uses a separate v4 save and ships with a starter library. The [A3 field guide](docs/prototype-a3/README.md), [A2 guide](docs/prototype-a2/README.md) and original brief below remain available for comparison.

# Prototype A — Backpack Clash
Branch `prototype/a-backpack-clash`

**Question to answer** — Is fitting a powerful army into awkward terrain fun enough to drive repeated matches? Focus on compact spatial optimization, visible combinations and one connected battlefield.

## Gameplay

1. Preserve compact irregular purchased land, terrain constraints, rising expansion costs, gold construction, land credits, moving/rotating buildings and existing upgrade choices. Retune starting space for the new Keep and military footprints. Let the player get a supplied army out on turn one, with genuine pressure to expand or rearrange. Provide a movable preview, actual costs and free correction of stranded exits.
2. Keep G14 local finite food and player priorities. Show how placing, rotating, moving, upgrading or removing a building changes the whole affected allocation. Make shortfalls and actual production speed legible. Keep the existing behavior for accepting shortages with a warning.
3. Make stacking spatial support the distinctive addition. Implement at least three useful, mechanically different interactions. Suggested first pass: a 2×3 Smith adds armor to adjacent military buildings, a drill yard increases deployment speed on marked tiles in a rotatable forward strip, a mill increases nearby farm output. Use existing catalogue equivalents if appropriate. Support all eligible targets. Multiple sources can stack, one contribution per source/target pair even when several tiles touch. Keep combat bonuses bounded, e.g. armor points with diminishing damage reduction. Avoid circular production bonuses. Document snapshot vs live effects upon destruction. Verify actual spawned troops and farm output change. Main hides unfinished support in #27. Only expose functioning cards and upgrades, no placeholder purchases.
4. Highlight exact affected tiles, connected targets and before/after numbers during placement. Inspect a building to see sources, stack totals, caps, supply and effective output. Make the decision between another barracks, support or expansion understandable without a spreadsheet.
5. Keep existing military building exits, timed production, single shared map, field battle, enemy city assault and Keep damage. Protect access and validate rotations. Preserve existing hidden opposing layout during planning, defensive towers, round damage, timeout and recovery where compatible. Infantry, ranged, cavalry and siege must have distinct useful roles. No army painting, separate invasions, global processing sliders or production chains.

## Acceptance examples

- In the midgame example, show a legal rotation or move that trades one support target for another. Two Smiths can affect one Barracks. Removing one removes exactly its own bonus. Repositioning a mill changes food distribution and explains the consequence.
- Compare a dense supported army with an expansion-heavy army on the same initial seed and opponent. Watch units emerge from actual exits, meet, attack buildings and progress through the results screen. Verify blocked spawn recovery, destruction, upgrade effects, save/load and replay. Record whether a repeated cluster dominates.

## Implementation mandate

Build and playtest the complete experimental game on this branch. The goal is for the owner to choose a game direction by playing several rounds, including a loss and a recovery. A design doc, headless rules, a showcase scene or a partial migration alone fails this task. Plan briefly, implement end to end, exercise the game, tune and fix issues found. Use the existing Godot 4 .NET project and isometric presentation. Launch straight into this prototype or offer it as the obvious default in the main menu. No debug setup, external services, second player, or existing opponent library required.

Both experiments start independently from RedVeil/backpack-clash-godot main at 4fdefdca524bbb934a072dd12a3c1a9658e9a5f9. Work only on this branch. Keep main, open PR #23 and the other prototype untouched. These are mutually exclusive experiments, not sequential migration slices. This brief explicitly authorizes new gameplay for this experimental ruleset only. Follow AGENTS.md for architecture and testing. Inspect the actual current run, shop, G13/G14, combat v5, opponent, save and playback code first. Preserve existing baseline tests, fixture data and parity behavior under their original rulesets. Keep authoritative logic in the headless C# simulation, with deterministic seeds and shared validation for human and CPU. Isolate prototype saves, opponents, snapshots and replay versions from existing data and each other. Do not lose or silently convert old saves. Avoid speculative engine rewrites. One PR per experiment, no merge. If a PR already exists for the branch use it.

## Shared building footprints

| Buildings | Occupied tiles |
| --- | --- |
| Small house, tower, farm, iron mine, woodcutter, quarry | 2×2 |
| Smith and comparable processors | 2×3 |
| Barracks | 3×3 |
| Archery range | 3×3 with one corner cell removed, 8 occupied cells |
| Stables and siege workshop | 4×2 |
| Keep | 4×4 |

Apply to every corresponding building that exists in this version. Do not add a resource chain to A to fill this table. The cut corner is genuinely free. Rotate in 90° steps. Use the same geometry for rendering, previews, selection, movement, collision, outputs where applicable, AI, terrain, range and combat. Upgrades keep the footprint. Smaller extraction sites should cost and yield a little less than large equivalents. Verify starting layouts, affordable opening moves and map generation after resizing.

## Common playtest contract

- Unlimited planning, clear round commitment, readable automatic combat, results with causes and next-round effects, persistent city, next round, decisive match end, restart and seed replay. Support pause and speed controls. Preserve save/resume. Make the active variant, controls, costs, attack direction and failure reasons visible. Test mouse interaction and camera/UI at 1280×720 and 1920×1080.
- Offer at least two repeatable offline opposition styles (early aggression and fortified/ranged) that progress legally across rounds. Use the same seed choices 17, 42, 91 and a comparable difficulty selector in both experiments. Same seed means repeatability within each variant, not identical terrain across games. Avoid mirror-only opponents. Include a quick playable opening and a ready midgame example that can be edited before fighting.
- Make the first meaningful decision possible immediately. Target 1–2 minute battles at normal speed with an upper bound and explicit timeout outcome. Preserve existing match rules if compatible. Make several rounds of adaptation possible. Use configurable provisional values where unspecified and list material choices in the PR.
- Test the actual player journey. Start fresh, edit the layout, fight, inspect results, adapt after damage, save/reload and finish a match. Try at least two distinct strategies. Run seeded headless matches for both opponents on all three seeds. Inspect stalls, timeouts, side bias, first-round knockouts, dominant builds and unrecoverable losses. Tune obvious failures, rerun and report actual results. Keep regression tests for new mechanics, determinism and restoration.
- Run dotnet build BackpackClash.sln -c Release and dotnet test BackpackClash.sln -c Release --no-build. Build the playable Godot .NET project and run it with the editor-compatible build as applicable. Capture real rendered evidence of planning, battle and results where supported. If tooling is missing, attempt setup using repo instructions, continue all feasible work and state exactly what remains unverified. Never claim playtesting from unit tests alone.
- Deliver code, brief launch instructions, controls, a five-minute playtest route and screenshots or replay evidence. Include a short comparison sheet for the owner to rate first-turn clarity, meaningful decisions, combat readability, comeback potential, repetitive work and desire for another round. Report build time spent planning per round if measurable, battle duration, damage, timeouts and outcome. Include known limitations. No release polish, online multiplayer or unrelated migration work.
