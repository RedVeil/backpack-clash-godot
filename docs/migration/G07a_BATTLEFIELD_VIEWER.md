# G07a — Interactive isometric battlefield viewer

Status: implemented in Godot presentation + headless preview tests.

## Scope

- **Preview entry** from the city builder debug dock (`Preview battlefield`) using the live `RunState` city, a deterministic procedural opponent (`preview-opponent:<round>` derived run seed), or **mirror match** (same cloned city on both sides).
- **`BattlePreparation.PrepareBattle`** for assembly and route validation; failures surface in the HUD status line with deployment detail when available.
- **Battlefield preview mode** renders the prepared 54×21 world (both cities, neutral band, terrain, world-footprint buildings, military outputs) without mutating `RunState`. Returning to the city builder restores camera position/zoom and the unchanged city.
- **Navigation mask overlays** from `NavigationMaskManager` / `NavigationMaskLayers` only (no Godot-side mask rules).
- **Collapsible right debug panel**: overlay and side selectors, legend, hover tile probe, simulated destruction toggle, preview reset, grid and camera controls.
- **Simulated destruction** marks navigation buildings dead and regenerates masks; headquarters are protected.

## Out of scope

Unit movement, combat, spawning, AI planning, economy changes, and production art (same as G07).

## How to use

1. Open `backpack-clash/project.godot` in Godot 4.6+ (.NET) and run `Main`.
2. Open **Debug** (top-left), optionally enable **Mirror match**, then click **Preview battlefield**.
3. Use the right **Battlefield preview** panel (or **BF debug** if collapsed) for masks, inspection, and destruction debug.
4. **Back to city builder** exits preview without changing gold, buildings, land, or run seed.

## Tests

- `BattlefieldPreviewTests` — preparation, run immutability, picking, mirror projection, mask removal/reset, overlay metadata.
- `IsometricGridTests.PickTile_WorksOnCombinedBattlefieldWidth` — 54×21 picking stride.
- Optional Godot headless smoke: `scenes/BattlefieldPreviewLayoutCheck.tscn` with `BC_LAYOUT_VIEWPORT=1280x720` or `1920x1080`.

## Validation

```text
dotnet build BackpackClash.sln -c Release "/p:GodotProjectDir=<repo>/backpack-clash/"
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug "/p:GodotProjectDir=<repo>/backpack-clash/"
```