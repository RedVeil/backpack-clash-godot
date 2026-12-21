# Godot migration roadmap (scoped PRs)

Status: G07 battlefield assembly and battle preparation; G07a interactive battlefield preview and navigation mask visualization. Each row is a **separate PR** against `main`. Order follows `docs/migration/GODOT_PORT.md`.

| ID | Scope | Depends on | Acceptance (summary) |
|---|---|---|---|
| **G01** | Solution layout, simulation library, RNG, canonical JSON, manifest/fixtures, Godot smoke grid | — | Solution builds; tests pass without Godot; RNG + fingerprint parity; Godot loads main scene |
| G02 | Full config `validate.ts` port + envelope load | G01 | Development config loads with zero issues; fingerprint stable |
| G03 | Footprints, rotation, revised catalogue | G02 | Footprint fixture passes |
| G04 | Terrain table + construction checks | G02 | Construction validation fixtures |
| G05 | Full-map generation + `buyTile` | G03–G04 | Terrain/map fixtures |
| G05a | Isometric map viewer (Godot) | G05 | Headless viewer tests; Godot smoke |
| **G06** | Shared build commands | G05 | Land/placement fixtures |
| G06a | Interactive isometric city builder (Godot) | G06 | Interaction tests; Godot smoke |
| **G07** | Battlefield assembly + `prepareBattle` | G06 | Navigation/prepared mask fixtures |
| G07a | Interactive isometric battlefield viewer + navigation mask visualization (Godot) | G07 | Preview scene smoke; overlay/inspection/removal/reset tests; 1280×720 and 1920×1080 layout |
| G08 | Sand movement resolver | G07 | Movement fixtures |
| G09 | Sand combat + fight loop | G08 | Targeting, lanes, battle fixtures |
| G10 | Godot territory/build presentation | G09 | UI smoke; no new mechanics |

## Workflow

1. Read `docs/migration/GODOT_PORT.md` for the TypeScript source map.
2. Implement in `BackpackClash.Simulation` first; add tests that consume `fixtures/godot/`.
3. Wire minimal Godot presentation only when needed for smoke or inspection.
4. Record reference metadata in fixture `source` blocks; do not change committed fixture bytes without re-export from TypeScript.

## Explicitly out of scope for port PRs

- Legacy Phaser square-city route as default
- Flow-field combat as default
- Balance or mechanic changes
- Combining multiple migration slices in one PR