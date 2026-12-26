# Godot migration roadmap (scoped PRs)

G01–G12 establish the playable port. G13 starts the post-prototype work with reusable spatial queries and opt-in effects. Each row is a **separate PR** against `main`.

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
| **G13** | [Building ranges, adjacencies and synergies](G13_BUILDING_INFLUENCE.md) | G06a, G09, G11, G12 | Deterministic footprint ranges and production modifiers, contextual previews, isolated demo and recovery tests. |
| **G14** | [Food production, spatial distribution and military priorities](G14_FOOD_ECONOMY.md) | G13 | Fair priority allocation, live production, previews, replay and compatible recordings. |
| **G14a** | [Food visualization and priority editing](G14A_FOOD_UI.md) | G14 | City and live combat overlays, supply inspection, network previews and build-phase priorities. |
| **G14b** | [Military output protection and deferred production](G14B_SPAWN_PROTECTION.md) | G14a | Enemy movement restrictions, melee access, fractional charge and live blocked-output feedback under v4. |
| Repair | [Reliable deployment and fair contests](RELIABLE_DEPLOYMENT.md) | G14b | City exit warnings, escape routes and reflected v5 battles. |
| G15 | Building upgrades and specializations | G14 | Recompute building effects and production after upgrades. |
| G16 | AI city building and opponent generation | G15 | Plan cities through shared build commands. |
| G17 | Round rewards and boons | G16 | Integrate rewards with the run loop. |
| G18 | Balance sandbox and automated simulations | G17 | Reproduce and compare simulation runs. |
| G19 | Visual and UI overhaul | G18 | Refresh presentation and interaction. |

## Workflow

1. Read `docs/migration/GODOT_PORT.md` for the TypeScript source map.
2. Implement in `BackpackClash.Simulation` first; add tests that consume `fixtures/godot/`.
3. Wire minimal Godot presentation only when needed for smoke or inspection.
4. Record reference metadata in fixture `source` blocks; do not change committed fixture bytes without re-export from TypeScript.

## Explicitly out of scope for the G01–G12 port

- Legacy Phaser square-city route as default
- Flow-field combat as default
- Balance or mechanic changes beyond the explicit G10 draw settlement rule
- Combining multiple migration slices in one PR
