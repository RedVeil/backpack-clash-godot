# Prototype B — Castle Siege
Branch `prototype/b-castle-siege`

> **Current build · B4** · [Launch, controls and gameplay rules](docs/castle-siege/README.md) · [Playtests, screenshots and measurements](docs/castle-siege/B4-PLAYTEST.md)
>
> The original brief below is retained for comparison. B4 supersedes its geography, expansion, deployment and balance rules.

## B4 playtest

Does keeping an army make the next construction decision more interesting after a siege? Compare Round Budget (B4a) and Persistent Economy (B4b) in **New match**. Use Quick opening on Standard 72, seed 17, with **AI only** and Normal Raiders as the opening opponent. Send 80% north, then compare the price of restoring the army and how soon you can afford to secure iron. Repeat with 60% away. Changing mode starts a fresh campaign.

**Players first** is the default for normal play. Each round looks for an unfamiliar player who reached that exact round in the same economy and construction season. [Share recorded sieges](docs/castle-siege/README.md#sharing-snapshots) to populate the local library. When no eligible player is available, a new AI kingdom fights its way to your round. Your kingdom continues and the opposing Crown tracks your progress against all rivals combined.

Both economies share the same terrain seed, permanent discovery, controlled construction, limited enemy intelligence and combat. One falling Keep ends the pair at the end of that tick. A timeout or two exhausted invasions compare the surviving Keep fractions. Either loss costs 24 Crown before raids and pressure. An exact tie charges both kingdoms. The active save and recording index are isolated under `user://prototype-b/frontiers-v4/`.

The [B3 rules](docs/castle-siege/B3.md), [results](docs/castle-siege/B3-PLAYTEST.md) and [trial data](docs/castle-siege/trials/b3/) remain available for comparison.

## Original prototype brief

**Question to answer** — Is it fun to run a dispersed economy and decide which pockets of the kingdom to defend while planning a simultaneous invasion?

## Geography and economy

1. Give each side a kingdom approximately the size of the current entire combined battlefield (inspect actual dimensions) with a clearly separated attacker staging strip on one edge. Allow broad access to land from the outset. Spread useful resource pockets across exposed and sheltered areas. Verify viable and comparably rich starts, reachable approaches and room for fortifications. No compact land puzzle, supply radii, shipping routes, adjacent production buffs or military spawn exits.
2. Place 2×2 farms on fertile tiles, quarries on rock, iron mines on iron, woodcutters on forest. Require at least one matching tile. Allow legal partial coverage and override ordinary terrain blocking for the corresponding extraction site. Each matching covered tile yields X of its resource per round. Show tile count, forecast yield and damage modifier before placement. Prevent overlapping or moving a site to harvest twice.
3. Build instantly. Producers convert global inputs to outputs. Provide working chains for wood, iron, food and stone, including weapons, armor and bows. Ensure stone has a real defensive use. Military buildings recruit different units from explicit recipes instead of purchased military levels. Include cheap basic troops, armored infantry, ranged, cavalry and siege. Show the complete path from source to a deployed unit and make a viable low-tech fallback available without iron.
4. Clicking a processor or military building opens integer sliders for selected production, inputs, outputs, capacity and any shared capacity across recipes. Recompute the entire global ledger instantly as orders change. Display produced, used and net for every resource. Clicking a deficit shows contributing buildings with editable orders and map focus. Allow temporary negative plans. Disable combat until legal and explain how to fix each deficit. Never silently rebalance orders or silently discard a damaged building's requested output.
5. Strictly no stockpiling. Each round is one simultaneous production plan with an acyclic chain and deterministic rounding. Preview freely and commit exactly once. Discard unused goods, unspent round allowances and troops at round end. Buildings and orders persist. No harvesting by slider changes, relocation, undo, battle reload or repeated commit. Construction funding was left open. Start with a renewable, nonbankable per-round construction allowance and affordable basic defense plus extra fortifications from stone. Charge construction once, avoid charging existing buildings every round or refund exploits. Treat this as a tunable assumption.

## Deployment and combat

6. Select a troop type and paint on legal tiles anywhere within your own territory for defense or in the opposing map's staging strip for attack. Drag to add, erase to remove. Show both allocations and remaining troops, validate full unit sizes, avoid double-spending and make switching maps easy. Persist both layouts and slider values between rounds and across reloads. If recruitment falls, keep the intended placements visible, mark excess/blocked orders, allow the player to choose what to withdraw and prevent impossible deployments. Provide fast clear by type/area and undo. Warn about deliberately unused troops.
7. Freeze both plans together. Run two actual simultaneous sieges in lockstep. Each player's invaders enter from one direction and encounter only the opposing defenses and assigned defenders. Spawn the committed troops once. No ongoing production, common field battle or transfer between fights. Offer immediate switch between views with persistent live information about the other siege, shared pause/speed and separate end states. A finished siege must not terminate the other. Resolve both together, independent of which camera is active.
8. Make fortification design matter. Include cheap limited walls, a friendly gate, towers and a Keep. Breachable walls, functional siege units and sensible choices between attacking a barrier and walking around it are essential. Defenders should be able to hold a resource pocket instead of all rushing to the map edge. Give useful feedback about threats and breaches. Prevent invulnerable enclosures and endless pathing loops.
9. Restore destroyed buildings for the next round with temporarily reduced contribution. Reuse existing damage rules where appropriate. Otherwise start with a configurable one-round reduction, e.g. 50% output/capacity, and disclose rounding. Keep orders visible above damaged capacity, flag both capacity and resource deficits and let players edit them. A plan must be repairable even after heavy losses. Moving, rebuilding or reloading must not trivially clear penalties. Show both siege outcomes, Keep health damage, which sites were hit and next-round production losses. Define fair simultaneous Keep falls, timeouts, chip damage and match end. Make defensive-only play costly enough to avoid indefinite stalemates.

## Acceptance examples

- Start from an editable midgame with an exposed iron pocket. Paint a split army, fight both sieges, switch cameras and see a mine destroyed. Provide a reproducible seed or scenario. On the next turn the original orders remain, iron goes negative, and the player can cut processing, revise troops and fix deployments. Check recovery after a round without further damage.
- Verify unused resources never carry, exact tile yields, slider persistence, no duplicate units, no double processing, identical siege outcomes under camera switching, legal CPU planning, simultaneous destruction, breached fortifications and save/resume. Compare an aggressive split and a defensive split with the same economy against the same opponent. Verify both castles can be meaningfully threatened.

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
