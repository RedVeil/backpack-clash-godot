# Prototype A4 — Asynchronous Snapshot Matchmaking and Run Progression

[Opponent library](MATCHMAKING.md) · [Rendered playtest](PLAYTEST.md) · [Balance findings](BALANCE.md) · [Building, commander and gear catalogue](../prototype-a3/CATALOGUE.md)

**Win five battles before losing three.** You keep your city. At each commitment a new offline rival arrives from another run at the same stage. A draw costs a life. At 4–2, round seven decides the run.

![Choose a commander, opening and seed](screenshots/setup.png)

## Launch

Use the full checkout of `prototype/a-backpack-clash`, the .NET 8 SDK and **Godot 4.6 .NET** on your PATH as `godot`. Run from the repository root.

```sh
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash
```

You can also open `backpack-clash/project.godot` in the .NET editor and press F5. The game reads the shared fixture manifest and [starter pack](starters-v4.pack) from the checkout. Once the build dependencies are restored, play requires no connection, account, downloads or generation step.

## First run

1. Choose **Snapshot run**, a race, a commander and a map. Try the Human Marshal on 42. **Quick** buys local food and a troop site from your 102g. **Keep only** leaves all 102g to spend. Both start with one sector credit. A new run replaces the active save after confirmation if unfinished. Previous cities remain in the library.
2. Select a building card and point at a tile for the cost including connected land and clearing. Click to build. Rotate with **R**, move with **M**, cancel with right click and undo with **Ctrl+Z**. **F** frames the city, the wheel zooms, middle drag pans and **L** toggles labels.
3. Put food close to military sites, set priority in the inspector and leave the green exit clear. Look for an Archery Range near the Marshal’s Barracks for the mixed-family bonus. Specialize at II and advance the same branch at III. **Tab** pages long inspections. Hover your commander for traits.
4. Open **G** for gear. Pick one gift, buy from five offers, pin or reroll for 5g. Click or drag owned gear between compatible sites during preparation. A third-level site can hold two compatible items. Try a Mine near minerals with the Mountain Lord, or leave forests standing around a Beastmaster’s Hunters.
5. Press **Fight** or **Enter**. Resolve blocked exits. An unclaimed gift or food shortage prompts a warning. A second press accepts it. The rival’s identity, record and army appear only when battle starts. **Fort** labels a generated source and **Local** a city recorded on this installation.
6. Hover to inspect. Use **Space** to pause, **Right** to step, **+ / −** to change speed, or **Finish** to compute the remaining fight. Destroy the opposing Keep, or lead on Keep HP and then buildings destroyed at 112 seconds. **Watch replay** is available from the report. **Next round** returns to the same city. **History** lists completed encounters.
7. **Menu** or **Save & exit** returns to setup. **Resume run** restores the latest city or report. A restored fight pauses at the saved tick. After the last fight, start another run with the same settings or return to setup to change them.

![Four wins and two losses before round seven](screenshots/decider.png)

## What carries over

Keep unspent gold, production through the moment each building falls, and earned loot. Add **42g** for every continuing round. Get one sector credit after rounds **2, 4 and 6** if the run continues and there is room under the existing cap. A credit automatically pays for the next 3×3 sector. Paid sectors start at 7g and rise 3g every three acquisitions. There are no outcome-specific grants. A terminal report retains actual earnings and gives no stipend, sector reward or next shop.

Destruction stops production, defense and support for that battle. Food and local bonuses update immediately. Surviving troops keep their deployed stats. All sites return intact next round with the same IDs, upgrades, position, rotation, gear and priority. There are no scars or repair actions.

## Offline tools

**Inspect library** on setup shows counts, filters, a map, site levels and equipped items. Cycle round, commander and origin, then use the arrows. **Test vs Quick start** fights the selected snapshot against the setup commander’s opening, even across stages. It returns an outcome and time without settling or recording a city. **Reset test** discards the temporary comparison and filters. **Refresh** rereads the local index. No control clears player recordings.

**Scripted sandbox** retains A3 opponent controls and example cities, including Midgame, Twins, Volley and Economy. It shares the one A4 autosave slot and stays outside matchmaking and recording. [Storage, compatibility and regeneration](MATCHMAKING.md) explain the files. The [historical A3 guide](../prototype-a3/README.md) describes the earlier fixed-rival experiment.
