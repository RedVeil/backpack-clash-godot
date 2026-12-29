# Prototype A3 — Asymmetric Races, Commanders and Buildcraft

[Field guide and prices](CATALOGUE.md) · [Playtest and balance report](PLAYTEST.md) · [Screenshot gallery](screenshots/) · [Earlier A2 design](../prototype-a2/README.md)

**Start with Humans, Marshal, seed 42, Midgame.** Select the House to see what it supplies. Hover over the Royal Guard branch on the Barracks, then try the same seed with the Economy opening and Heavy Cavalry. The first army screens archers. The second pays for cavalry with a Trading Post and a second Farm.

![Match setup with the Marshal selected](screenshots/setup-1080.png)

## Launch

Use the complete checkout of `prototype/a-backpack-clash`, the .NET 8 SDK and **Godot 4.6 .NET**. Run from the repository root with the .NET executable on your PATH as `godot`.

```sh
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash
```

You can also open `backpack-clash/project.godot` in the .NET editor and press F5. The game reads the shared fixture manifest from the checkout. After restoring packages, play is offline. No opponent library is required.

Pick your race, then one of its three commanders. Both stay fixed for the match. Choose the rival race to see its commanders, or leave either choice on Random. A separate seeded draw resolves the rival. Reuse 17, 42 or 91 for direct comparisons. Selecting a different race leaves the terrain unchanged. Hover the two army names during planning or combat for commander effects.

| Opening | What you start with |
|---|---|
| Quick | One local food producer and the commander's primary troop site, paid from 102g. One sector credit. |
| Keep only | The same 102g and one credit, with all purchases up to you. |
| Midgame | Two troop sites, local support, upgraded food and an income site. |
| Twins | Two copies of the same infantry family. Compare Conscription with Elite Training. |
| Volley | Blast Arrows on ranged troops, an elite screen and, for Dwarves, a Cannon Tower. |
| Economy | Upgraded income, a second food producer and a mounted or engineering line. |

The last four examples spend from a 225g budget, include two preset items and two sector credits, and face an opponent that has made two extra rounds of purchases. All start on round one and remain editable. The normal market still offers a free pick.

## Plan a city

- **Build** by clicking a card and pointing at the map. Gold outlines show territory. A legal preview quotes the full price, including required connected land and clearing. Click to confirm. Rotate with **R**, move a selected building with **M**, cancel with right click and undo with **Ctrl+Z**. **F** frames the city, the wheel zooms, middle drag pans and **L** toggles labels.
- **Expand** along owned edges in 3×3 sectors. A credit pays for the next sector automatically. Sectors start at 7g and rise by 3g every three acquisitions. Buy inner gaps first. Losses and even rounds award a credit, at most one per round. Each side has a 30×30 city on a single shared battlefield.
- **Feed** troop producers through local routes. The header shows supplied demand and total capacity. Spare food across town cannot feed a distant site. Set High, Normal or Low priority in its inspector. Shortages slow recruitment proportionally. An empty route stops it. Leave a path out of the green exit.
- **Specialize** a site at II and advance the same branch at III. The inspector shows the branch price, eventual advancement, food, slot and production changes. **Tab** cycles longer comparisons. Stars identify exclusives. Ineligible choices name their required commander where space permits. Undo a planning mistake before fighting. Later, selling a committed site refunds 60% of the investment, rounded down.
- **Equip** with **G**. Choose one of three gifts per round. Buy from five offers, pin useful ones and reroll unpinned offers for 5g. Click or drag an owned item to a highlighted site or slot. Occupied slots exchange compatible items. Incompatible and sold-site gear returns to inventory. A branch preview warns when an item will move. Compatible sites have one slot at I and II and two at III. No paid slot levels remain in A3.

## Nine builds to try

| Race and commander | Start | Try this |
|---|---|---|
| Humans · Marshal | [Midgame](screenshots/settlement.png) | Keep the Barracks and Archery Range within two tiles for the mixed-family bonus. Put Elite Training in the second Royal Guard slot. Compare [Heavy Cavalry](screenshots/marshal-cavalry.png) with the same commander. |
| Humans · Merchant Prince | [Economy](screenshots/commerce.png) | Keep the Guild Hall by a House for 6g every 8 seconds. Decide when to stop investing and cover the more expensive troop sites. |
| Humans · Castellan | Quick | Place walls and a tower within two tiles of Pikemen. Leave an exit. Save for a Bastion and add ranged damage behind the screen. |
| Orks · Beastmaster | [Midgame](screenshots/wilderness.png) | Preview clearing the forest by the Trappers. Preserve open land, specialize Beast Pens into [Tuskgard](screenshots/boars.png) and keep the Hunters nearby. |
| Orks · Iron Warlord | [Twins](screenshots/ironclads.png) | Make one hut Ironclads. Fit a Smith between the lines, then compare Iron Boars with a second infantry upgrade. |
| Orks · Horde Lord | Twins | Spread Hunter Camps so they share fewer tiles. Try a Warband with Conscription. Watch the exit queue before multiplying the wave again. |
| Dwarves · Forge King | [Midgame](screenshots/industry.png) | Keep the Mine near the Foundry. Specialize the Clan Hall into Kingsguard, supply it, then use the discounted 20g advancement. |
| Dwarves · Master Engineer | [Volley](screenshots/artillery.png) | Add a Howitzer and Marksmen. Protect a mobile Engineering line with Clan troops so the army can take the enemy Keep. |
| Dwarves · Mountain Lord | Quick | Fit a Mine over stone or beside minerals. Put a Mountain Fort near deposits and spend the extra income on mobile troops. |

## Fight, recover and replay

Planning has no timer. Fight starts automatic production. A warning lets you return for unused gifts or local shortages. Fix blocked or sealed exits before committing. Hover a troop for its origin, equipment and deployed stats. Inspect its building for current supply, supports and production. Use **Space** to pause, **Right** to step, **+ / −** to change speed or **Finish** to simulate the rest. Watch replay from the report or continue into preparation.

Destroy the opposing 1,600 HP Keep, or lead on Keep HP and then buildings destroyed at 112 seconds. A tie consumes a loss. Reach five wins before five losses. Keep unspent gold, production income and loot. Receive 42g for the next round plus 20g on a loss or draw. Buildings return at full HP, with a scar after destruction. A scar slows production to 85% until the site survives a round. A destroyed support stops affecting new production during the battle. Already deployed troops retain their stats.

## Opponents and saves

The rival follows a repeatable buying plan. Swarm uses the commander's reserve, Ranged favors missile troops, Elite adds cavalry or Clan Halls, Economy brings commerce forward and Siege favors anti-building troops. Relaxed delays development and uses gifts. Standard can buy one paid item per round. Veteran can reroll and buy several. All use the same command prices, food routes, placement and branch restrictions. The rival rebuilds a ghost city from the seed and round, projecting 54 seconds of intact income plus the stipend, with ordinary even-round land credits. It receives no loot, loss grant or combat multiplier. If its preferred purchases fail in a rich, crowded city, it tries another troop line or fortification. It cannot see the player's plan. The different settlement budgets matter in the [league results](PLAYTEST.md).

A3 uses one autosave in `user://prototype-a/v3`. Starting over prompts before replacing an active run. A2 stays in its own directory. The run key records the resolved commanders and setup. City snapshots carry each army, land, resources, scars, item ledger, offers, pins and levels. The rules identifier is `backpack-clash:armies-v3` with a catalogue fingerprint. Recovery rebuilds committed combat from both frozen cities, battle seed and elapsed ticks. Undo history and camera position are local to the planning session.

[Army catalogue](../../src/BackpackClash.Simulation/PrototypeA/ArmyCatalogue.cs) · [Commander rules](../../src/BackpackClash.Simulation/PrototypeA/Armies.cs) · [District calculations](../../src/BackpackClash.Simulation/PrototypeA/Districts.cs) · [Offline plans](../../src/BackpackClash.Simulation/PrototypeA/ArmyPlans.cs)
