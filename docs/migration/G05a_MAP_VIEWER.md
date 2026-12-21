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

UI panels use `mouse_filter = stop`; hovering or clicking them does not pan, zoom, or pick tiles. Each frame polls `GuiGetHoveredControl()` so tile highlights clear over UI even when no map input events fire. Middle-mouse drag and wheel zoom do not start over UI; drag cancels on button release, focus loss, or mouse leaving the window.

## Implementation notes

- **`IsometricGrid`** (`backpack-clash/Scripts/Map/IsometricGrid.cs`): 64×32 diamond projection, `GridToWorldCenter`, `WorldToGridFloat`, diamond hit-testing with a 3×3 neighbor search (edge/corner safe). No physics colliders.
- **`MapSession`**: loads manifest config, `ProceduralRunStart.CreateCity`, exposes frontier counts and ownership codes (`'1'` starting, `'2'` acquired, `'0'` locked, neutral column).
- **Rendering**: two `Node2D` layers — terrain + HQ footprints drawn once per regeneration (`_Draw`, sorted by isometric projected vertical position `x + y` then `x`); overlay layer redraws hover/selection/grid only. Diamond outlines repeat the first vertex to close the polyline.
- **Zoom**: cursor-anchored compensation uses `oldZoom / newZoom` in `IsoCameraMath.CursorAnchoredCameraPosition`.
- **Camera**: child `Camera2D`; initial framing from map world bounds; viewport resize reframes on `SizeChanged`.

## Tests

- **xUnit** (no Godot host): `IsometricGridTests`, `IsoCameraMathTests`, `MapViewerDataTests`; full suite `dotnet test BackpackClash.sln -c Release`.
- **Godot headless** (after `dotnet build` in `backpack-clash/` or `Godot --headless --import` once):

  ```bash
  export PATH="$HOME/.dotnet:$PATH"
  export DOTNET_ROOT="$HOME/.dotnet"
  cd backpack-clash && dotnet build -c Debug /p:GodotProjectDir="$PWD"
  Godot_v4.6-stable_mono_linux.x86_64 --path . --headless --quit-after 5
  ```

  Expect log line: `G05a map loaded seed=… starting=… frontier=…`.

## Windows setup

1. Install the **[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)** (8.0.x). Confirm with `dotnet --version` in a terminal.
2. Install **Godot 4.6 .NET** (not the standard build): [Godot downloads](https://godotengine.org/download) → **.NET / C#** → 4.6 stable for Windows.
3. Clone this repository and open `backpack-clash/project.godot` in the Godot 4.6 .NET editor (first open builds the C# solution).
4. From the repo root, headless tests: `dotnet build BackpackClash.sln -c Release` and `dotnet test BackpackClash.sln -c Release --no-build`.

## Visual smoke

Interactive camera, wheel zoom, and tile picking were not automated in CI (no display recording in the default cloud image). Manual verification: open `backpack-clash/project.godot` in Godot 4.6 .NET and run the main scene.