# Inventory Kingdoms and Three-Lane Warfare

[Rules](DESIGN.md) · [107 items](CATALOGUE.md) · [Keywords](KEYWORDS.md) · [Recipes](RECIPES.md) · [Offline opponents](MATCHMAKING.md) · [Playtest](PLAYTEST.md) · [Balance](BALANCE.md)

![A developed Human inventory](screenshots/city-4.png)

## Launch

Use the full checkout of `prototype/a-backpack-clash`, .NET 8 and **Godot 4.6 .NET** on your PATH as `godot`. Run from the repository root.

```sh
dotnet build backpack-clash/BackpackClash.csproj -c Debug
godot --headless --path backpack-clash --editor --quit
godot --path backpack-clash
```

You can also open `backpack-clash/project.godot` in the .NET editor and press F5. Keep the bundled [opponents](starters-v5.pack) beside the project in this checkout. After dependency restore the game runs offline. The old [A4 guide](../prototype-a4/README.md), game scene and v4 saves are separate.

## A five-minute run

1. Choose **Humans**, **The General**, click the seed value and type **80000**. Press **Start run**. If an unfinished run exists, starting again confirms replacement. **Resume run** loads preparation, a paused fight or the latest report.
2. Take **Spear Camp** from the free row. Buy **Shield Hall**. Open **Recipes**. Green rows are available. Combine your starting Barracks with Spear Camp, then combine Pikemen Camp with Shield Hall. Check the inherited roll and confirm each change. If a new footprint would overlap, find the result in reserve.
3. Click the paid Barracks to add another source of troops. Move the pointer over the board to see possible gains. **R** rotates around the held cell. Click to place or drag directly from reserve. Right click or **Esc** cancels. Store a site with its inspector button or drop it in reserve. **Ctrl+Z** reverses planning edits, including purchases. The wheel zooms, middle drag pans and **Fit view** recenters. Gold outlines show keyword cells and mint outlines show support.
4. Buy an overlay, then click or drag onto a compatible highlighted site. Drag from an occupied socket to transfer, or press **Remove**. In the shop, **Pin** keeps a paid offer through rolls and rounds. **Reroll** replaces unpinned paid offers for 5g. Keep an eye on food and the number of unplaced defenses.
5. Press **Deployment** or **Tab**. Assign each site with T, M or B. Try Phalanx and Barracks on different lanes with the Watchtower protecting the third. Drag each defense from the right list to a bank slot. Traps and barriers use the road. Move a post by picking it up again. Choose a fallback lane or let **Balance** alternate future reinforcements. **Auto plan** can redo the whole plan, including purchases, positions and assignments. Undo restores your previous plan.
6. Press **Fight** or **Enter**. A second press accepts any warning. Take two enemy bastions. At 108 seconds the surviving bastion count decides, then aggregate HP. A draw costs a life. Use **Space**, **Right**, speed buttons, **+ / −**, **Finish**, hover inspection, wheel zoom, middle drag and **F** to reframe. **Save & exit** during a fight preserves the exact tick.
7. Compare both sides on the report. Replay freely. Continue to claim another pick and expand. Select a shape above the board, rotate and click to attach anywhere along an edge. Cancel to save it for later. The run ends at five wins or three losses. Start another run to meet your recorded cities.

## Other builds to try

- **Dwarves + Alchemist**. Buy a second Clan Hall. Select the better roll as primary and fuse. Try a veteran frontline with a rapid ranged backline. Compare an early Steam Foundry made with Ram Yard.
- **Orks + Castellan**. Use War Drums beside the War Hut. Feed an unwanted economy site worth at least 12g to a tower. Try two attack lanes, a fortified third lane and a preferred fallback.
- **Workshop sandbox**, seed 42. A separate teaching inventory gives you duplicates, Reflection, Magnification and both Phalanx ingredients. Move Blacksmith beside a troop site and aim it away. Attach Reflection to cover both directions. The sandbox never saves or publishes a city.

![Three fronts](screenshots/battle.png)
