# G09 — Deterministic sand combat

`BackpackClash.Simulation.SandCombat.BattleSession` runs the active
`procedural-combat:full-map-v2-sand-movement-v3` rules on a G07 prepared battlefield.
The source is [RedVeil/backpack-clash at 390d77e](https://github.com/RedVeil/backpack-clash/tree/390d77e1672c2d4428c1c20a97e3fd40e81a805d/src).
The simulation owns all mutable combat state. It has no Godot, clock, rendering or run progression dependencies.

## Session and playback contract

```csharp
var session = new BattleSession(prepared, new BattleOptions(CollectReplay: true, Diagnostics: true));
BattleFrame opening = session.Current;
if (session.AdvanceTick())
{
    BattleFrame first = session.Current;
}
BattleResult result = session.RunToCompletion();
```

- The opening frame is tick zero. Each successful `AdvanceTick()` advances exactly one tick, including the final tick. Further calls return false. `RunToCompletion()` uses that same loop and resumes from any intermediate tick. An idle battle can finish at tick zero.
- `TickDuration` is the configured number of seconds per tick. Time is the integer tick times that duration. The duration override rounds to the nearest tick, with positive half-ticks rounding up. G07 validates and canonicalizes the mulberry32 seed. The frozen fight consumes no further random draws.
- `Current` is an immutable snapshot. Without replay, frames are built on demand and only the current frame is cached. `Frames` is a read-only view of collected snapshots, empty by default. The result retains the death records needed for observation. `Diagnostics` enables cumulative counters. `CollectDecisions` independently enables per-unit aim, ranked anchors, landing, memory flags, lane bounds and HQ guidance in snapshots.
- Unit IDs start at 1 across both armies. Key buildings by (side, ID). Attack records carry the source side, a unit or tower ID, the opposite side's unit or building ID, damage, kind and both endpoint tiles. Tile centres are (x + 0.5, y + 0.5). The reference trace target coordinates are stored separately. A moved unit's single path tile is its landing cell.
- Each frame includes both balances, building cycles and output geometry, health and maximum health, occupied cells, spawns, casualties and attacks. A tower casualty is removed before movement. A unit-strike casualty appears in that tick's replay with raw HP and an empty trace. Filter by `Alive` for current occupancy. Destroyed buildings stay in placement order with zero HP.

## Reference coverage

| Frozen source | Implementation |
|---|---|
| `sim/battlePreparation.ts`, `sim/fight.ts`, `sim/economy.ts` | G07 projections and seed, session initialization, pulse order, spawning, damage, cleanup, termination and results |
| `sim/sandCombat/{candidates,laneObjectives,hqBand,battlefieldRegion}.ts` | Cardinal movement, masked advance, escape, fallback, pursuit, reverse demotion, congestion and conditional HQ guidance |
| `sim/sandCombat/{targets,geometry,step,types,constants}.ts` | Local scoring, memory, G08 resolution, atomic movement and post-move strikes |
| `sim/unitCombat.ts`, `sim/unitAttackFields.ts`, `battlefield/{attack,ranged,movement}`, `terrain` | Configured attack fields, extended melee, centre-to-centre supercover rays, ordered footprint endpoints and scaled departure costs |
| `migration/{exportFixtures,sandFixtureKit,sandFixtureReplay}.ts`, `sim/observe.ts` | Portable scenario reconstruction, plan and memory assertions, observation counters, replay projection and canonical SHA-256 |

Economy and military pulses run in placement order, player then enemy. A blocked or unaffordable pulse adds no charge and costs nothing. A paid batch releases its first unit and drains at most one prepaid extra on a later free tick. Scarred buildings use the configured yield. Upgrades use the placed kind's catalogue entry. Gold is the live upkeep resource. The reference has no food shortage or allocation loop. Terrain food bonuses remain metadata. The catalogue supplies single-cell units. Spawn checks, translated movement, occupancy and attack geometry support occupied cell lists without introducing new units.

Towers fire after both armies spawn. Their range uses the scaled footprint centroid and their ray starts on an occupied tile. Local decisions read shared rows of living footprints. Melee acquisition blocks on rock, water and buildings. Ranged rays check directional terrain flags and both flanks of exact corners. Towers can shoot over friendly walls. Immediate targets outrank pursuit, then role, accessibility, distance, row and side-relative column break ties. Three unsuccessful movement-ready approaches quiet a target for eight ticks, subject to movement, improved access, immediate strike and liveness checks.

Only enemy-town advancement outside the opposing keep's initial row band can correct toward that band. Eligible objectives ahead within two rows suppress correction. The phase uses successful ordinary steps and unit ID modulo three. Opening distance and three-cell congestion precede HQ bias and alternating bypass ties. The frozen lane scan resolves a building ID to the first matching building across both cities. This matters at tick 991 of the mixed battle, where guard 22 steps from (33,13) to (33,12). Physical occupancy, damage and destruction remain side-specific.

All living units submit intentions to one reusable G08 resolver, including charging and stationary occupants. A lost contest can leave a unit in strike range of the projected winner. Execution validates the whole batch before committing occupancy and budgets. Cooldowns advance only against immediate post-move targets. All unit strikes are selected before applying any unit damage. Building deaths clear physical occupancy and trigger a single cumulative navigation rebuild. A fallen keep ends combat, simultaneous falls draw, and the time limit draws. An empty field with no active producers or towers can end early. Only destroyed enemy buildings contribute loot.

## Frozen fixtures

| Fixture | Result |
|---|---|
| Targeting, LOS and building fallback | All four terrain rays, planning, strike, counters and memory match |
| Lanes, all 11 files | All 14 cases including the footprint band calculation match. Checks cover every nested scenario, plan, navigation layer, trace, available debug field and final memory |
| Production, seed-13 | Both gold balances, spawns, loot and four samples match at 8 s |
| Destruction, seed-33 | G07 before/after masks and digests match. The live 20 s battle draws with tower-2 destroyed at tick 345 and one rebuild |
| Mixed vs military, seed-43 | Win at tick 1058. All fields match, including deaths at 671, 969 and 1058, samples, sand counters and digest of 1,059 frames |
| Ranged vs defensive, seed-53 | G07 rejects the original deployment. With frozen projected outputs, all combat fields match, including the win at tick 805, samples, sand counters and digest of 806 frames |

The exporter can advance a seed while searching for a valid pair. Tests use the stored battle seed, including state 15 for production and 45 for mixed. Fixtures are unchanged. The digests cover the exporter's complete frame projection of index, time, building HP and cycles, and unit positions, HP, kind, intent and target fields.

- Mixed digest `f9ac63e1a1dded43571505ac1652f6015fd561e23644cfc53b3e68ecfcf03ea2`
- Ranged digest `dc3c742151e5985d6a28b5926936106039a8b440c0ef9748a07fb53cc4e35e0a`

### Intentional differences

**G06a.2 affects seed 53 before tick zero.** Both archery ranges have rotation 0 and saved facing 3. Rigid east outputs put archery-2 at (3,11) inside the keep and archery-3 at (12,8) on unowned land. G07 returns `invalid-deployment` with both issues. There is no first simulated tick for that input. A separate combat-only test supplies the frozen north output as an explicit authored anchor (1,-1) for the archery family in a validated, test-local catalogue. G07 then projects (1,8) and (10,5), verified against the frozen TypeScript preparation. Production uses G07 unchanged. This establishes combat parity for that projection only.

**G08 keeps permanent blocking ahead of temporary dependency deferral.** No fixture comparison showed a divergence caused by this correction. The G08 dependency regressions remain in the suite.

## G09a handoff

The Godot client can pause by making no calls, accumulate playback time externally and advance whole ticks at the chosen speed. Render from snapshots, use the prepared terrain for the map and consume each tick's events once. Rendering, controls, interpolation, presentation assets, city restoration and persistent results are outside G09.

## Release verification

```bash
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Release
dotnet test BackpackClash.sln -c Release --no-build --filter 'FullyQualifiedName~CombatBattleFixtureTests|FullyQualifiedName~CombatScenarioFixtureTests|FullyQualifiedName~NavigationMaskTests.DestructionFixture'
DOTNET_TieredCompilation=0 dotnet test BackpackClash.sln -c Release --no-build --filter FullyQualifiedName~CombatBenchmarkTests --logger "console;verbosity=detailed"
```

The solution built with zero errors and 13 existing test-project warnings (12 nullable warnings and the Godot script path generator warning). The standalone Godot C# build succeeded with zero warnings. All 284 tests passed with zero skipped. Separate runs passed 18 fixture checks and four benchmarks.

### Performance

Linux x64, Xeon Platinum 8370C, .NET SDK 8.0.428, runtime 8.0.34, Release, tiered compilation disabled. Times are medians of seven runs after two warmups per row. Measurements include initialization and execution from a prepared battle with aggregate diagnostics enabled. They exclude fixture loading, preparation, digesting and per-unit debug snapshots. Rebuilds exclude initial mask generation.

| Battle | Replay | Simulated | Median | Peak living | Resolver passes | Rebuilds | Safeguards | Atomic failures |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| Mixed | Off | 52.90 s | 52.73 ms | 11 | 1,949 | 3 | 0 | 0 |
| Mixed | On | 52.90 s | 73.59 ms | 11 | 1,949 | 3 | 0 | 0 |
| Ranged, frozen projection | Off | 40.25 s | 38.34 ms | 8 | 1,175 | 1 | 0 | 0 |
| Ranged, frozen projection | On | 40.25 s | 44.07 ms | 8 | 1,175 | 1 | 0 | 0 |
