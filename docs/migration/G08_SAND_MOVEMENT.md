# G08 — Simultaneous sand movement

G08 implements the headless resolver and atomic execution in `src/BackpackClash.Simulation/SandMovement/`. The caller supplies one snapshot and ranked candidates for every unit, including stationary occupants. Resolution never writes to the snapshot.

## Reference

The source is [RedVeil/backpack-clash at 390d77e](https://github.com/RedVeil/backpack-clash/tree/390d77e1672c2d4428c1c20a97e3fd40e81a805d/src/sim/sandMovement).

- `src/sim/sandMovement/{types,cells,resolver,execute,index}.ts` define the data, priority, waves, projections and execution.
- `src/sim/sandMovement/{resolver.test,testHelpers,resolver.bench}.ts` supply regression cases and workloads.
- `src/migration/sandFixtureReplay.ts` defines the movement fixture input and expected summary.
- `src/sim/sandCombat/step.ts` defines the G09 integration boundary.

## Resolving a tick

Create one `SandMovementResolver` per simulation and reuse it for sequential ticks. Each instance owns its dense occupancy and claim arrays, footprint storage, flat forward and reverse edges, queues and traversal stack. Use separate instances for concurrent or nested resolutions. Keep input collections immutable while using results, since accepted moves reference the submitted footprints.

1. Call `ResolveSandMovements(field, intentions, options)`. Duplicate ids and overlapping in-bounds starts return an empty batch with `duplicate-id` or `overlapping-start`. String and numeric ids are distinct.
2. Candidates use row-major cell indices internally. A stay matches the origin as a set. For movement, budget, bounds and navigation are checked in that order. Navigation receives each destination cell, including retained cells, and the mover's id, side, origin and destination.
3. Evaluation uses the rightmost occupied column and the topmost row in it on even ticks or the bottommost on odd ticks. Ties use ordinal id text. The accepted list follows this order across waves.
4. Each wave skips static failures, settles stays and builds dependencies on the occupants of acquired cells. Iterative traversal rejects swaps and longer cycles. Reverse edges propagate permanent blocks and defer followers when an alternative could release a cell.
5. The resolver labels viable claims and wakes rivals and dependents as labels settle. Higher-priority deferred claims reserve their cells. A failed dependency can release a claim to another mover in the same wave. Accepted destinations remain claimed, including retained cells. A stalled wave promotes every deferred unit once. The default limit is 64 waves.
6. The final sweep counts any movers dropped to avoid overlap. `ProjectOccupancy` and `PlacementOverlaps` use `GridCoord` keys. The latter reports shared cells even when a unit remains stationary.

## Intentional correction to the frozen resolver

The frozen TypeScript cascade skips subsequent dependencies once a candidate becomes deferred. A temporary block processed first can therefore hide a permanent block and reserve an otherwise free cell. G08 continues checking deferred candidates as permanent blocks propagate through the reverse edges. Any required cell whose stuck occupant has no later escape makes the candidate fail in the current wave. Only surviving deferrals propagate to followers. This preserves priority for viable claims and releases impossible claims regardless of submission order.

The regression covers all 120 orders of the five-unit case and all 5,040 orders with an extra dependency and follower. Both frozen movement fixtures remain unchanged.

## Counts and execution

A completed resolution includes aggregate counts. Empty submissions, nonpositive field dimensions and invalid inputs omit counts. The pass count includes the final check for open units when the cap permits it. Rejections count candidate attempts. A contest increments the contest count only when another mover claims the first acquired cell. A stationary decision from the optional callback counts as a rejection and skips the contest and alternative records. Stalled promotions produce no rejection. Enable `SandResolverOptions.Diagnostics` to collect detailed traces.

Construct `SandExecutionState` from the same intentions. `ExecuteSandMovements(result.Accepted)` validates ids, current footprints, remaining budgets and current occupancy. It removes all departures from a temporary map before checking arrivals. Only a valid batch updates the live dictionaries. The execution anchor is the leftmost cell, breaking ties by smallest Y. Each moved unit pays its cost once. An invalid or repeated batch returns no displacements. Empty destination footprints are rejected before writes.

## G09 handoff

- Generate ranked candidates and movement budgets from the common pre-movement world. Keep candidate generation, combat and tick scheduling outside G08.
- Supply `SandBattlefield.IsNavigable` from the current G07 masks and world. The reference checks physical blockers, all living buildings and per-unit planned permissions. Ordinary advance uses the side's strategic mask during planning. Enemy buildings can be transparent to that mask while still blocking physical movement. Refresh masks externally after building removal.
- Supply `ShouldRemainStationary` for the lost melee contest rule. The projected winner anchor uses the top of the rightmost destination column on both tick parities.
- Check `InvalidReason`, placement overlaps and the executed displacement count before publishing positions. Use the resulting budgets without charging costs again. G09 owns the handling of gain for units that stayed and the post-movement attack checks.

## Verification

`SandMovementFixtureTests` compares both frozen movement summaries in full and checks G07 seed 23 before and after a barracks removal. `SandMovementTests` covers conflicts, deferred choices, diagnostics, invalid input, execution rollback and occupancy invariants. Stress cases include 2,048-unit chains in each direction, a 500-unit blocked chain, 500 two-by-two footprints and 12 seeded groups of over 600 units with four shuffles each.

```bash
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash/BackpackClash.csproj -c Debug
```
