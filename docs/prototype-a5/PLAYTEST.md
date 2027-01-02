# Rendered playtest

Two complete campaigns and a workshop sequence ran at **1280×720 and 1920×1080** in Godot 4.6 .NET using the Compatibility renderer, Mesa llvmpipe and an X11 virtual display. The campaigns finished 5–0 and 2–3 at each size. These are two strategies repeated at two resolutions. See [the five-minute guide](README.md) to play without the script.

![Round four](screenshots/city-4.png)

## Reproduce the capture

From the repository root, build the debug project and import as described in the [launch guide](README.md). Run each command in a graphical session. Copy the contents of `user://a5-tour` between runs to preserve both sets.

```sh
godot --path backpack-clash --resolution 1280x720 --audio-driver Dummy -- --a5-tour
godot --path backpack-clash --resolution 1920x1080 --audio-driver Dummy -- --a5-tour
```

[The tour](../../backpack-clash/Scripts/Kingdoms/KingdomGame.Tour.cs) drives the normal scene with scripted mouse and key events, direct planning commands and the game's automatic planner. It advances the real battle in fixed ticks, waits for rendered frames and saves viewport PNGs. It uses isolated memory stores and stable test run identifiers. Ordinary play creates a new run ID and uses the on-disk library, so opponent identities can differ. The [disk integration tests](../../tests/BackpackClash.Simulation.Tests/KingdomIntegrationTests.cs) separately reopen the stores and exercise backup recovery.

## Two openings with Humans and The General

| | [Seed 80000](screenshots/city-1.png) | [Seed 91](screenshots/alternate.png) |
|---|---|---|
| Planner | Balanced | Fortress |
| First commitment | Barracks top and Phalanx bottom. The middle relies on defenses and redirected troops. | Barracks, Clan Hall and Rifle Range across three fronts. A Plantation sits in reserve. |
| Occupancy and supply | 18/25 cells, 5/10 food, 100% | 17/25 cells, 6/5 food, 83% |
| Troops per wave, top / middle / bottom | 3.4 / 0 / 5.1 | 2.31 / 1.83 / 1.04 |
| Battle seconds | 96.2, 55.0, 54.2, 52.0, 55.3 | 68.7, 95.9, 108, 108, 108 |
| Outcome | [Five wins](screenshots/report-5.png), no timeouts | [Loss, win, loss, win, draw](screenshots/alternate-result.png). The draw cost the last life. |

The first Phalanx dealt 4,335 damage in the opener. Bottom fell first. Ten reinforcements went to each remaining lane. Middle then fell to end the battle. The other opening faced the recorded version of this same kingdom. Its last battle dealt 12,933 damage but destroyed no bastion. The opponent's defenses dealt 3,539 damage and all six bastions finished at full HP. This illustrates how local defenses can hold a front while the overall battle stalls. See the [controlled comparisons](BALANCE.md) for the larger sample.

## What to look for

| Interaction | Rendered evidence and checks |
|---|---|
| Faction and commander | [Setup](screenshots/setup.png) offers independent selections. The tour also pairs the Alchemist with [Orks](screenshots/ability-Orks.png) and [Dwarves](screenshots/ability-Dwarves.png). |
| Inventory, market and Human flexibility | [Opening](screenshots/opening.png) shows nine paid offers and four gift options. Pin Shield Hall, reroll, undo, take Spear Camp and buy the Hall. Open [Recipes](screenshots/recipes.png), make Pikemen, then undo the purchases and craft. [Round two](screenshots/expansion.png) shows the fourth expansion option. Attach one piece and undo it. |
| Different rolls on one definition | In the seed 42 [workshop](screenshots/workshop.png), compare the two Barracks in the [reserve after rearranging](screenshots/recipe-spears.png). One rolled Alone +44%, the other Adjacent +24%. |
| Irregular footprints | [Drag Shield Hall and press R](screenshots/rotate.png). Release, undo, then reposition Barracks and Blacksmith for free. |
| Spatial changes and overlays | [Drag Reflection onto Blacksmith](screenshots/socket.png). The backward link activates the Forward roll and takes Barracks armor from 8 to 40. Compare [after attachment](screenshots/reflection.png). |
| Keyword inheritance | [Spear Camp](screenshots/recipe-spears.png) turns Barracks into Pikemen Camp. [Shield Hall](screenshots/recipe-shield.png) then makes [Phalanx](screenshots/phalanx.png). Both confirmations preserve the primary's Crafted +27% roll. |
| Improvement | Confirm [Ork sacrifice](screenshots/ability-Orks.png) and [Dwarven fusion](screenshots/ability-Dwarves.png) in separate sandboxes. Both recipients reached level one. |
| Independent deployment | [Assign producers](screenshots/deployment.png) and [drag a Watchtower](screenshots/coverage.png) to a middle bank. The preview clips range at the front boundaries. |
| Fighting and recovery | [Save and resume](screenshots/resume.png) paused at tick 204. [Three active lanes](screenshots/battle.png) show the second fight. In the [defense example](screenshots/defense.png) a defense has passed 100 damage. |
| Capture and redistribution | [First capture](screenshots/capture.png) and [report](screenshots/report-1.png) show the closed front, 20 redirected troops and two enemy bastions down. Replay returned to the same report with one history entry. |
| Progression | Follow [round two](screenshots/report-2.png), [three](screenshots/report-3.png), [four](screenshots/report-4.png) and the [fifth inventory](screenshots/city-5.png) through [victory](screenshots/report-5.png). |
| Offline recordings | Inspect the [saved city](screenshots/recording.png) and its [deployment](screenshots/recording-field.png). [Local 8207EC](screenshots/local.png) appeared after commitment in the second campaign. |

**1920×1080 captures** · [Setup](screenshots/setup-1080.png) · [Market](screenshots/opening-1080.png) · [Range](screenshots/coverage-1080.png) · [Battle](screenshots/battle-1080.png) · [Late inventory](screenshots/city-5-1080.png) · [Final report](screenshots/alternate-result-1080.png)

![Three-lane battle](screenshots/battle.png)

## Findings and limits

- At 720p, longer site names compete with small footprints. The board abbreviates names and the inspector provides full details. The movement preview shows a limited number of changes. Inspect individual items after a large edit.
- Range shading originally extended outside the walkable strip. The final overlay follows the road and stays on the selected front. Guard reach and survivability also increased after the [pilot](BALANCE.md).
- Dense melee groups overlap visually. Pause, step and zoom help distinguish targets. The two sides stayed within their lanes in the inspected frames. Automated tests cover bounds, blocked paths and mirrored results.
- The script exercises the actual controls for purchasing, rotation, placement, socketing, deployment, commitment, recovery and replay. It selects some workshop transactions directly and accelerates battle time. Human planning time, physical mouse comfort, perceived difficulty and enjoyment were not measured.

## Player comparison sheet

Try both openings with auto plan disabled, then repeat one with different purchases. Rate each quality from 1 to 5 and note what made you move a site or change lanes.

| Measure | 80000 | 91 | Repeat |
|---|---|---|---|
| First-turn clarity | | | |
| Meaningful inventory choices | | | |
| Combat readability | | | |
| Comeback potential | | | |
| Repetitive work (5 = frequent) | | | |
| Desire for another run | | | |
| Planning time per round | | | |
| Turning point | | | |
