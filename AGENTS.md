# Backpack Clash — Godot port agent contract

This repository ports **Backpack Clash** procedural simulation from TypeScript to **Godot 4 .NET**. Presentation lives in `backpack-clash/`; gameplay logic lives in **`src/BackpackClash.Simulation/`** with **no Godot dependencies**.

## Reference lock

| Item | Value |
|---|---|
| TypeScript repository | `RedVeil/backpack-clash` |
| Frozen migration commit | `390d77e1672c2d4428c1c20a97e3fd40e81a805d` |
| Approved simulation source | `1fa0a0aecaf0298cac29ca2117be360e8c7ac3ec` |
| Sand-movement implementation | `d84446fabb5cda6b9bdaa5e7d9869bba119ed322` |
| Combat rules | `procedural-combat:full-map-v2-sand-movement-v3` |
| Config schema | `2` |
| RNG | `mulberry32-1` |
| Fixture format | `2` |

Details: `docs/migration/GODOT_PORT.md`, `docs/migration/REFERENCE_LOCK.json`.

## Non-negotiable rules

1. **Simulation independence** — No `Godot` types in `BackpackClash.Simulation`. Godot scripts reference the library; never duplicate simulation sources in the Godot project.
2. **Parity before optimization** — Match TypeScript behavior and fixtures first; profile and optimize only after regression tests pass.
3. **Shared validation** — Human and AI actions must use the same command validation when commands are ported.
4. **Regression tests** — Every gameplay change needs standalone tests in `tests/BackpackClash.Simulation.Tests/` (no Godot host).
5. **No scope creep** — No new mechanics or balance changes during the port.
6. **Scoped PRs** — One migration slice per PR (G01, G02, …). See `docs/migration/GODOT_MIGRATION_ROADMAP.md`.

## Project layout

| Path | Role |
|---|---|
| `src/BackpackClash.Simulation/` | Headless simulation, config, RNG, fingerprints, fixture loader |
| `tests/BackpackClash.Simulation.Tests/` | xUnit regression tests |
| `backpack-clash/` | Godot 4 .NET project (Compatibility renderer); smoke UI only until simulation slices land |
| `fixtures/godot/` | Portable JSON regression fixtures from the TypeScript reference |
| `docs/` | GDD, architecture, migration plans (imported from reference where noted) |

## Commands

```bash
export PATH="$HOME/.dotnet:$PATH"
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
```

Godot: open `backpack-clash/project.godot` in Godot 4.6+ (.NET). Main scene: `res://scenes/Main.tscn`.

## G06 status

G06 ports shared build commands and authoritative city state: `CityState`, `RunState`, `GameplayCommands.Evaluate` / `Execute`, placement with explicit origin/rotation, military output checks, upgrades, `buyTile`, and `clearTerrain` integrated with G05 run bootstrap. Headless tests include full `fixtures/godot/land/acquire-and-place-seed-1.json` parity (`LandAcquisitionTests`) and `BuildCommandsTests`. See `docs/migration/G06_BUILD_COMMANDS.md`.

## G09a status

G09a wires G09 `BattleSession` into the G07a battlefield view: fixed-timestep `BattlePlaybackController`, unit/building/effect layers, battle HUD, debug diagnostics, mirror-match launch, and run-state restoration. Headless tests include `BattlePlaybackTests`. See `docs/migration/G09A_BATTLE_PLAYBACK.md`.

## G07a status

G07a adds a Godot battlefield preview from the city builder debug dock: `BattlefieldPreviewSession` wraps `BattlePreparation` and `NavigationMaskManager` without touching `RunState`. Dedicated isometric layers render the prepared 54×21 field, mask overlays, hover probes, and preview-only building removal. Headless tests include `BattlefieldPreviewTests`. See `docs/migration/G07a_BATTLEFIELD_VIEWER.md`.

## G07 status

G07 ports full-map battlefield assembly, `prepareBattle`, directional navigation masks, and batched mask regeneration. Headless tests include `fixtures/godot/navigation/prepared-masks-seed-23.json` and the preparation/mask portions of `fixtures/godot/destruction/mask-regeneration-seed-33.json`. Military outputs keep the G06a.2 rigid rotation contract. See `docs/migration/G07_BATTLEFIELD_PREPARATION.md`.

## G06a status

G06a turns the G05a viewer into an interactive build-phase UI: `CityBuilderInteraction` drives previews and execution through `GameplayCommands`; `RunState` is authoritative after each successful command. Godot layers separate terrain, buildings, and previews; toolbar categories (economy / military / defense / land) populate from the shop catalogue. Headless tests include `CityBuilderInteractionTests`. See `docs/migration/G06a_CITY_BUILDER.md`.

## G05 status

G05 ports `generateFullMap` (full-map:v2), `FullMapRuntime` validation, purchase frontiers, and `TileLand` acquisition. Terrain fixtures match via `GenerateForRunSeed` with prepared manifest config (direct run-seed RNG, as exported). Land tests cover pricing, purchase, rejections, and escalation.

## G05a status

G05a replaces the G01 smoke grid with an isometric map viewer: `ProceduralRunStart` city generation from the manifest development config, 64×32 2:1 diamonds, terrain and ownership overlays, HQ footprint placeholders, camera controls, tile inspector, and debug seed UI. Headless tests include `IsometricGridTests` and `MapViewerDataTests` (Godot `IsometricGrid` / `MapSession` referenced from the test project). See `docs/migration/G05a_MAP_VIEWER.md`.

## G05 status

G05 ports full-map generation (`FullMapGenerator`) and `TileLand.BuyTile`. Headless tests include `FullMapGenerationTests` and `LandAcquisitionTests` against `fixtures/godot/terrain/` and `fixtures/godot/land/`.

## G04 status

G04 ports terrain runtime from `src/terrain/` (construction, clearing, movement, ranged, footprint profile) on top of the immutable G02 terrain table. Parcel occupancy and `TerrainState` support construction validation and forest clearing. Headless tests include `TerrainTests` (ported from `terrain.test.ts`) plus manifest terrain checks.

## G03 status

G03 completes `footprint.ts` geometry (rotation, placement, overlap, adjacency, influence) and placement helpers from `placement.ts`. Building footprints come from the materialized G02 catalogue (`fixtures/godot/manifest.json`, revised grid). Headless tests include `FootprintTests` against `fixtures/godot/footprints/revised-catalogue-rotations.json`.

## G02 status

G02 ports full schema 2 config validation (`validate.ts` / `validateTerritory.ts`), envelope load (`document.ts`), footprint helpers, territory generation parameter checks, and manifest config validation. Headless tests include `ConfigValidationTests` against the shipped balance and `fixtures/godot/manifest.json`.

## G01 status

G01 delivers primitives: grid, sides, `mulberry32-1`, strict JSON, SHA-256 fingerprints, manifest/fixture loading, and a Godot smoke grid.