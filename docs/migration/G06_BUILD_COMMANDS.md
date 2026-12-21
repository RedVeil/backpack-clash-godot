# G06 — Shared build commands and authoritative city state

Status: implemented in `BackpackClash.Simulation`.

## Scope

- Immutable `CityState` / `RunState` with gold, territory, placed buildings (`PlacedBuilding`), shop catalogue, and build-phase gates.
- `GameplayCommands.Evaluate` / `GameplayCommands.Execute` for `placeBuilding`, `moveBuilding`, `setOutputDirection`, `upgradeBuilding`, `buyTile`, and `clearTerrain`.
- Placement validation uses explicit placement origin and rotation (`PlacementRuntime`); occupied cells are authoritative for land checks (`LandCheck.ConstructionBlock`).
- Reuses G05 `ProceduralRunStart` / `RunBootstrap` and G04 terrain clearing.

## Out of scope (later slices)

- `commitCity`, battle lifecycle, parcel market commands, interactive build UI.

## Tests

- `LandAcquisitionTests.AcquireAndPlaceFixture_LandParity` — full `fixtures/godot/land/acquire-and-place-seed-1.json` command flow.
- `BuildCommandsTests` — preview/execute consistency, phase and gold rejections, determinism.
- `BuildCommandRegressionTests` — shop key order, move fees, irregular footprints, upgrades, clearing, free land credits, military output rejection codes, reference `firstLegalFarm` search, full city-state replay.

## Validation (2025-12-21)

```text
dotnet build BackpackClash.sln -c Release  → succeeded
dotnet test BackpackClash.sln -c Release --no-build → 100 passed
```

Godot headless startup was not run on this cloud image (no Godot 4 .NET binary installed). Manual smoke: open `backpack-clash/project.godot` in Godot 4.6+ .NET and run the main scene (G05a map viewer).