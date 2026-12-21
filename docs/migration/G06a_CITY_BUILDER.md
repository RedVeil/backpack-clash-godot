# G06a — Interactive isometric city builder (Godot)

Status: implemented on branch `cursor/g06a-interactive-city-builder-8d4f`.

## Scope

Transforms the G05a map viewer into a build-phase prototype backed by **G06** `RunState` and `GameplayCommands`. Presentation never duplicates simulation rules: all previews use `GameplayCommands.Evaluate`, mutations use `GameplayCommands.Execute`, and `RunState` updates only after successful commands.

## Controls

| Input | Action |
|---|---|
| W / A / S / D or arrows | Pan camera (unchanged) |
| Middle mouse drag | Pan |
| Mouse wheel | Cursor-centered zoom |
| **Economy / Military / Defense / Land** | Toolbar categories |
| Shop buttons (row above toolbar) | Start placement or land modes |
| **R** | Rotate footprint in place / move |
| **F** | Cycle military output facing (when not authored) |
| **Left click** | Confirm action on map |
| **Shift + left click** | Repeat building placement |
| **Right click / Escape** | Cancel mode or clear selection |
| **Debug** (top-left) | Seed, regenerate, camera, overlays |
| **Legend** (bottom-left) | Terrain swatches |

## Architecture

- **`MapSession`**: thin view over `RunState` (generated via `RunBootstrap.CreateProceduralRun`).
- **`CityBuilderInteraction`**: headless interaction state machine (modes, previews, execute); tested in xUnit.
- **Map layers**: terrain (static per regeneration), buildings (`IsoMapBuildingLayer`), previews (`IsoMapPreviewLayer`), hover/grid (`IsoMapOverlayLayer`).
- **`CityBuilderUi`**: top HUD, bottom toolbar, right context panel, collapsible debug + legend.

## Tests

```bash
export PATH="$HOME/.dotnet:$PATH"
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
```

- `CityBuilderInteractionTests` — mode cancel, placement execute/reject, rotation, land buy, reset.
- Existing G06 `BuildCommandsTests` / regression suite unchanged.

### Godot headless smoke

```bash
cd backpack-clash && dotnet build -c Debug /p:GodotProjectDir="$PWD"
Godot_v4.6-stable_mono_linux.x86_64 --path . --headless --quit-after 5
```

Expect log: `G06a city builder loaded seed=…`.

## Manual gameplay checklist

1. Regenerate map — selection and modes reset; gold and buildings match run start.
2. Place a farm — ghost footprint, green/red validity, gold drops only on success.
3. Shift+click multiple farms — stays in placement until cancel.
4. Select built structure — footprint highlight; Move shows fee in panel.
5. Military building — output tile visible in preview and after place; rotate when authored output follows rotation.
6. Land → Purchase — all frontier tiles highlighted; consecutive buys; price / free credits in panel.
7. Land → Clear terrain — forest highlight on owned clearable tiles; gold updates.
8. Upgrade button — only when legal per `Evaluate`; gold and kind update.
9. UI hover — moving over panels does not pick tiles; wheel/drag over UI blocked.
10. Debug panel hidden by default; ownership toggle still available.

## Performance notes

- Hover preview uses `PreviewRevision` / cached coordinates; `Evaluate` is not called every frame.
- Frontier and clearable highlights are cached until territory or mode changes.
- Terrain is not rebuilt on selection-only updates; ownership refreshes in place after land commands.

## Limitations

- Placeholder isometric tiles and procedural silhouettes (no sprite art).
- Output direction uses panel **Out 0–3** buttons and **F** during placement (not during move).
- Interactive visuals are not recorded in CI on the default cloud image (no Godot binary / display).
- `MapViewerUi.cs` remains in tree but is unused (replaced by `CityBuilderUi`).