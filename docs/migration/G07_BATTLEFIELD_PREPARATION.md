# G07 — Battlefield assembly and battle preparation

Status: implemented in `BackpackClash.Simulation`.

## Scope

- Full-map v2 battlefield assembly from two procedural city states: 21×21 city, 6-column neutral half, 54×21 combined field. Dimensions come from the configured maps.
- Local/world conversion, opponent mirroring, terrain, ownership, building identity, headquarters, and military outputs.
- `BattlePreparation.PrepareBattle` for the active full-map procedural rules: seed check, complete-map territory validation (terrain, ownership, seed, acquired tiles, structure, limits, configured dimensions) before assembly, footprint projection, deployment validation, permanent route checks, and tactical deployment diagnostics.
- Directional navigation masks and a manager that rebuilds masks after one or more building removals. The manager owns cumulative building alive state; callers may pass the original preparation building list on every regeneration without reviving earlier removals. `Initialize` resets topology revision to 1 for a new battle on the same manager instance.

G06a.2 rigid output rotation is preserved. Preparation resolves each military output from the materialized footprint and rotation, then transforms occupied cells, output cell, and output facing together. Independent facing selection is not used.

## Out of scope (later slices)

- Battlefield preview presentation is implemented separately in G07a (`G07a_BATTLEFIELD_PREVIEW.md`).
- Unit movement, aggro, combat, spawning, playback, and production battlefield artwork.
- Historical parcel assembly, variable neutral generation, flow-field search, and sand-movement v1/v2.

## Tests

- `BattlefieldAssemblyTests` — dimensions, regions, terrain copy, mirroring, coordinate round trips, immutability, rejection.
- `BattlePreparationTests` — determinism, ownership, resolved outputs, missing headquarters.
- `BattlefieldOutputRotationTests` — asymmetric footprints, off-center outputs, mirrored rotated buildings, materialized rectangular outputs.
- `NavigationMaskTests` — enclosed pockets, dead ends, friendly vs enemy buildings, army symmetry, batched regeneration, cumulative destruction lifecycle.
- `BattlePreparationTests` — malformed complete-map rejection on both sides before assembly.
- Fixture parity: `fixtures/godot/navigation/prepared-masks-seed-23.json` and the preparation/mask portions of `fixtures/godot/destruction/mask-regeneration-seed-33.json`.

## Validation

```text
dotnet build BackpackClash.sln -c Release  → succeeded
dotnet test BackpackClash.sln -c Release --no-build → 164 passed
```

Godot C# project: `dotnet build backpack-clash/BackpackClash.csproj -c Debug /p:GodotProjectDir=...` succeeded. Headless Godot startup was not run (no Godot 4 .NET binary on this image).

## Fixture notes

The committed navigation and destruction fixtures match the C# masks, including SHA-256 digests. Those fixture cities use headquarters, farms, walls, towers, and authored-output military buildings (barracks, workshop). Rectangular military buildings in later battle fixtures still store TypeScript independent facing; G08+ should keep using G06a.2 rotation-resolved outputs rather than restoring that facing.
