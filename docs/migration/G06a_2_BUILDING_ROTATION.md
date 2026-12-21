# G06a.2 — Building previews, compact UI, rigid output rotation

Intentional parity differences from the frozen TypeScript prototype (`390d77e`):

| Area | TypeScript prototype | Godot G06a.2 |
|---|---|---|
| Military output on rect footprints | Independent facing (`F`, Out 0–3) with midpoint output tile | Rotation-zero output materialized at config load; output cell and facing rotate with footprint |
| Distinct rotations | Often cells-only symmetry | Cells, output position, and output direction all distinguish orientations (square military → 4 rotations) |
| `setOutputDirection` | Legal for dynamic-output buildings | Always rejected for military; rotate instead |
| City builder chrome | Right context panel | Compact selection row above toolbar; cursor tooltip for costs/rejections |

Fixture JSON under `fixtures/godot/` is unchanged. Rotation expectations in `footprints/revised-catalogue-rotations.json` still match `FootprintGeometry.RotateFootprint` for authored outputs.

## Regression focus

- `RigidRotationTests` — materialized outputs, four-way military rotation, preview vs execute, upgrades.
- `CityBuilderInteractionTests` — category toggle, placement cancel, rotation cycle.
- `CityBuilderUiLayoutTests` — headless Godot layout scene when `GODOT_BIN` is set.