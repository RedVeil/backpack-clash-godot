# G05a — Isometric map viewer (Godot)

Status: implemented on branch `cursor/g05a-isometric-map-viewer-e270`.

## Scope

Headless **G05** map data (`ProceduralRunStart.CreateCity` via manifest development config) rendered in Godot 4.6 .NET (Compatibility) using a 2:1 isometric **view transform** only. Simulation coordinates stay orthogonal.

## Controls

| Input | Action |
|---|---|
| W / A / S / D or arrow keys | Pan camera |
| Middle mouse drag | Pan camera |
| Mouse wheel | Zoom toward cursor (clamped) |
| Left click on map | Select tile (inspector panel) |
| Hover map | Highlight tile under cursor |
| **Generate map** | Regenerate from seed field |
| **Random seed** | Pick a random `mulberry32-1` seed and regenerate |
| **Reset camera** | Frame full map (city + neutral half) |
| **Ownership overlays** | Toggle ownership tints |
| **Grid lines** | Toggle diamond outlines |

UI panels use `mouse_filter = stop`; hovering or clicking them does not pan the camera or pick tiles. Hover highlights clear while the pointer is over UI.

## Implementation notes

- **`IsometricGrid`** (`backpack-clash/Scripts/Map/IsometricGrid.cs`): 64×32 diamond projection, `GridToWorldCenter`, `WorldToGridFloat`, diamond hit-testing with a 3×3 neighbor search (edge/corner safe). No physics colliders.
- **`MapSession`**: loads manifest config, `ProceduralRunStart.CreateCity`, exposes frontier counts and ownership codes (`'1'` starting, `'2'` acquired, `'0'` locked, neutral column).
- **Rendering**: two `Node2D` layers — terrain + HQ footprints drawn once per regeneration (`_Draw`, sorted by `y` then `x`); overlay layer redraws hover/selection/grid only.
- **Camera**: child `Camera2D`; initial framing from map world bounds; viewport resize reframes on `SizeChanged`.

## Tests

- **xUnit** (no Godot host): `IsometricGridTests`, `MapViewerDataTests`; full suite `dotnet test BackpackClash.sln -c Release`.
- **Godot headless** (after `dotnet build` in `backpack-clash/` or `Godot --headless --import` once):

  ```bash
  export PATH="$HOME/.dotnet:$PATH"
  export DOTNET_ROOT="$HOME/.dotnet"
  cd backpack-clash && dotnet build -c Debug /p:GodotProjectDir="$PWD"
  Godot_v4.6-stable_mono_linux.x86_64 --path . --headless --quit-after 5
  ```

  Expect log line: `G05a map loaded seed=… starting=… frontier=…`.

## Visual smoke

Interactive camera, wheel zoom, and tile picking were not automated in CI (no display recording in the default cloud image). Manual verification: open `backpack-clash/project.godot` in Godot 4.6+ and run the main scene.