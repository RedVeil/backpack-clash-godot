# G09a — Interactive isometric battle playback

Godot presentation for `BackpackClash.Simulation.SandCombat.BattleSession`, extending the G07a battlefield preview. Combat rules are unchanged; the client only advances ticks, renders snapshots, and consumes per-tick events once.

## Workflow

1. Build in the G06a city builder.
2. Open **Battlefield preview** (debug dock).
3. Inspect masks and layout; optional preview-only building removal.
4. Click **Start battle** (preview destruction is reset first).
5. Watch playback, pause, step, change speed, inspect units.
6. Review results on the top bar when complete.
7. **Restart**, return to **Preview**, or **City** (restores pre-battle run state and camera).

Mirror match and procedural opponent options match G07a. `RunState` is fingerprinted before battle and checked after exit.

## Playback architecture

| Piece | Role |
|---|---|
| `BattlePlaybackController` | Fixed timestep via real-time accumulator; speeds 0.25×–8×; `MaxTicksPerFrame` cap |
| `BattlePlaybackSession` | `PreparedBattle` + `BattleSession` with diagnostics and decisions |
| `BattlefieldBattleDriver` | Per-tick callbacks → `UnitMotionPresenter` + `BattlePresentationEvents` |
| `IsoMapBattleUnitLayer` / `IsoMapBattleEffectsLayer` | Batched `Node2D` drawing |
| `IsoMapBattlefieldBuildingLayer` | Live `BattleFrame` buildings keyed by `(side, id)` |
| `BattlePlaybackUi` | Top HUD + bottom transport |

Simulation APIs added for presentation (read-only): `LiveNavigationMasks`, `LiveNavigationRevision`, `FindDecision`.

## Controls

| Input | Action |
|---|---|
| Space | Pause / resume |
| Right arrow | Single tick while paused |
| +/- | Playback speed |
| Escape | Exit to battlefield preview |
| Bottom bar | Pause, step, speed, restart, preview, city |
| BF debug panel | Masks, diagnostics, unit inspect on click |

## Automated tests

`BattlePlaybackTests` covers logical vs trace coordinates, speed invariance, variable frame deltas, pause/step snapping, restart determinism, attack/destruction consumption, duplicate building IDs, city run stability, and playback-only completion via `BattlePlaybackController`.

```bash
dotnet build BackpackClash.sln -c Release
DOTNET_ROLL_FORWARD=LatestMajor dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Release
```

## Runtime verification

Godot 4.6+ .NET: open `backpack-clash/project.godot`, run main scene, preview → start battle. Layout viewports: 1280×720, 1600×900, 1920×1080. Screenshots at 1280×720 and 1920×1080 require a local Godot run (not captured in CI here).

## Known limitations

- Cosmetic attack lines use instant traces (no travel-time gameplay).
- Results panel is compact in the top bar; no persistent run progression.
- Full unit inspect text lives in the BF debug panel when a unit is selected.

## Manual playtesting checklist

- [ ] Mirror match includes all buildings, upgrades, rotations, and purchased tiles.
- [ ] Preview destruction reset before battle.
- [ ] City gold/buildings unchanged after battle exit.
- [ ] Pause does not advance ticks; step advances exactly one.
- [ ] 8× speed matches 1× outcome on the same prepared battle.
- [ ] Destroyed buildings disappear; masks update after destruction.
- [ ] Duplicate building IDs on opposing sides render and inspect correctly.
- [ ] UI does not click through onto the map.