# G07a — Interactive battlefield preview and navigation mask visualization

Status: implemented in the Godot presentation layer. This is a presentation/debugging slice; simulation remains independent of Godot.

## Access

1. Run the main scene (`backpack-clash/project.godot` in Godot 4.6+ .NET, or headless).
2. Open the city builder **Debug** panel at top-left.
3. Optionally enable **Mirror match (player city both sides)** to use the player's current city on both sides.
4. Click **Preview Battlefield**.

The preview uses the player's current city layout, generates a deterministic opponent city through `ProceduralRunStart.CreateCity` when mirror match is off, and prepares the battlefield through `BattlePreparation.PrepareBattle`. Preparation failures appear as readable messages in the debug panel and HUD.

Click **Back to City Builder** (or the preview back button) to return. The live city, buildings, gold, purchased land, selection state, camera position, and camera zoom are restored exactly. Preview never mutates `RunState`.

## Controls

| Input | Action |
|---|---|
| W / A / S / D or arrow keys | Pan preview camera |
| Middle mouse drag | Pan preview camera |
| Mouse wheel | Cursor-centered zoom |
| **Back to City Builder** | Exit preview and restore city builder state/camera |
| **Reset camera** | Auto-fit the complete battlefield inside UI-safe margins |
| **Battlefield Debug** | Collapse/expand the compact debug panel |
| Overlay selector | None (default), physical blockers, enclosed areas, general strategic exclusion, general navigable, friendly building blockers, directional exclusion, advance permitted, opening distance up, opening distance down |
| Side selector | Player / Enemy for side-specific overlays |
| Hover a tile | Shows world/local coordinates, terrain, territory, building, military output, blockers, navigability, side advance permissions, directional exclusions, and selected-side opening distances |
| Destroy buildings (preview only) | Click non-HQ buildings to remove them; masks regenerate through `NavigationMaskManager` after each removal |
| Reset buildings | Restore the original prepared buildings and regenerated initial masks |

The city-builder placement grid and shop are hidden during preview.

## Presentation architecture

- Terrain, buildings, mask overlays, and cursor highlight are batched `Node2D` layers (no node per tile). Static terrain/hover/overlay data is cached and only redrawn when data or selection changes.
- Rendering consumes the actual prepared battlefield coordinates (`AssembledBattlefield`, `PreparedBattle.Buildings`, resolved `PreparedBuilding.Output`). The presentation layer does not reconstruct or mirror buildings.
- Building ownership is shown with subtle team-colored outlines (blue player, red enemy); terrain keeps existing `MapPalette` colors and the neutral field uses the existing neutral tint.
- All navigation overlay values come directly from `NavigationMaskLayers`; Godot does not implement alternative navigation rules.
- `BattlefieldPreviewSession` owns the preview-only building alive set and `NavigationMaskManager` lifecycle. Reset reinitializes the manager from the original prepared navigation buildings.

## Tests

Headless xUnit tests (no Godot host required for pure logic):

- `BattlefieldPreviewTests` — battlefield projection/picking at multiple zoom levels, overlay selection and side switching, exact mask layer reads, mirrored building/output presentation, deterministic opponent, readable preparation failures, consecutive preview removals, reset, preservation of original city state, entering/leaving preview mode, tile inspection.
- `BattlefieldPreviewUiLayoutTests` — layout constants/targets and conditional Godot scene check.

Godot scene-level smoke/layout (when `GODOT_BIN` is set):

```bash
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_ROOT="$HOME/.dotnet"
cd backpack-clash && dotnet build -c Debug "/p:GodotProjectDir=${PWD}/"
GODOT_BIN=/path/to/Godot_v4.6-stable_mono_linux.x86_64
BC_LAYOUT_VIEWPORT=1280x720 "$GODOT_BIN" --path . --headless \
  --resolution 1280x720 res://scenes/BattlefieldPreviewLayoutCheck.tscn
BC_LAYOUT_VIEWPORT=1920x1080 "$GODOT_BIN" --path . --headless \
  --resolution 1920x1080 res://scenes/BattlefieldPreviewLayoutCheck.tscn
```

The scene check validates layout controls at both target resolutions, cycles overlays/sides, performs preview removal/reset, and runs the Main scene button flow to verify preview entry, auto-fit bounds, return to city builder, camera restoration, and unchanged live city state.

## Validation record

Executed locally:

- `dotnet build BackpackClash.sln -c Release` — succeeded.
- `dotnet test BackpackClash.sln -c Release --no-build` — 201 passed (including Godot scene checks with `GODOT_BIN` set).
- Godot C# project Debug build — succeeded.
- `BattlefieldPreviewLayoutCheck.tscn` at 1280×720 and 1920×1080 — passed.
- Main scene headless startup — loaded city builder and preview flow in scene check.

Manual checks still outstanding on a machine with a visible display:

- Human visual review of terrain/building/overlay readability and subtle team outlines at both target resolutions.
- Mouse wheel/pan feel, interactive hover inspection, and actual click destruction with pointer input in the rendered window.

Headless mode cannot capture viewport screenshots on this image; no production artwork or unit movement/combat behavior is included.
