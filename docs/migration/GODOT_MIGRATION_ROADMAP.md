# Godot migration roadmap (scoped PRs)

G12 adds automatic run saves and deterministic battle recovery to the G10 loop and G11 library. Each row is a **separate PR** against `main`. Order follows `docs/migration/GODOT_PORT.md`.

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
| G07a | Interactive battlefield viewer + mask overlays (Godot) | G07 | `BattlefieldPreviewTests`; Godot layout smoke |
| **G08** | [Simultaneous sand movement resolver](G08_SAND_MOVEMENT.md) | G07 | Movement fixtures, atomic execution, G07 mask integration, deterministic stress tests |
| **G09** | [Deterministic sand combat and fight loop](G09_SAND_COMBAT.md) | G08 | Targeting, lanes, production, destruction, full replay digests and diagnostics. Intentional differences cover building identity in seed 43 and G06a.2 deployment in seed 53. |
| **G09a** | Interactive isometric battle playback (Godot) | G09 | `BattlePlaybackTests`; Godot preview → battle smoke |
| **G10** | [Integrated playable round loop and run progression](G10_RUN_PROGRESSION.md) | G06a, G07, G09a | Shared commitment and settlement commands, mirror fights, consecutive rounds, scars, final summary and restart. Draws count as losses. |
| **G11** | [Persistent local opponent library and round matchmaking](G11_OPPONENT_LIBRARY.md) | G06, G07, G09a, G10 | Record committed cities, select deterministic opponents, replay six legal starter profiles, browse and fight snapshots in the debug sandbox. |
| **G12** | [Persistent run saves and interrupted battle recovery](G12_SAVE_RECOVERY.md) | G09a, G10, G11 | One active run, start and pause menus, phase-safe autosaves, deterministic battle and results restoration, cross-process smoke checks. |

## Workflow

1. Read `docs/migration/GODOT_PORT.md` for the TypeScript source map.
2. Implement in `BackpackClash.Simulation` first; add tests that consume `fixtures/godot/`.
3. Wire minimal Godot presentation only when needed for smoke or inspection.
4. Record reference metadata in fixture `source` blocks; do not change committed fixture bytes without re-export from TypeScript.

## Explicitly out of scope for port PRs

- Legacy Phaser square-city route as default
- Flow-field combat as default
- Balance or mechanic changes beyond the explicit G10 draw settlement rule
- Combining multiple migration slices in one PR
