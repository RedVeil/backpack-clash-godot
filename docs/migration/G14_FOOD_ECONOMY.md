# G14 — Food production, spatial distribution and military priorities

A farm and two barracks in range on grass share six capacity. Each barracks receives three of its four required food and advances at 75% speed. Giving one High priority changes those speeds to 100% and 50%. Losing the farm stops both cooldowns. No inventory fills up, no spawn spends food and no capacity carries into another round.

Gold still pays for purchases, specialization, locked moves, land and clearing. Economic pulses, gold caps, loot and the G10 stipend calculation continue unchanged. Normal military production no longer charges upkeep. This intentionally changes end gold, spawn timing, battle outcomes and later buying power. See [G14a](G14A_FOOD_UI.md) for the overlay and priority controls.

## Validated configuration and provisional balance

`MapSession.Generate` passes the prototype body through `FoodRules.NormalGame` in the simulation. It adds the following schema 2 section and validates the entire resulting body. The abbreviated example shows the wire format. A complete configuration must include every military kind in `demands`, including specializations.

```json
{
  "economy": {
    "version": "spatial-food-v1",
    "defaultPriority": "normal",
    "producers": { "farm": { "capacity": 6, "range": 4 } },
    "demands": { "barracks": 4 }
  }
}
```

Omit the entire section for legacy upkeep. Unknown versions fail validation. Capacity and demand are integers from zero through 1,000,000,000. Range is an integer from zero through the G13 limit of 32. Producer entries require a gold-producing catalogue kind. An omitted producer contributes nothing. Only military kinds accept demand. Zero demand is self-sufficient. Priority defaults to Normal when omitted and accepts `high`, `normal` or `low`.

| Producer | Food | Range | Provisional role |
|---|---:|---:|---|
| farm | 6 | 4 | Fully supports any one base military building |
| plantation | 9 | 4 | Supports two infantry or ranged buildings at full speed |
| ranch | 8 | 5 | Trades one capacity for reach compared with plantation |
| supplyDepot | 6 | 6 | Extends coverage without raising capacity |
| market, merchantGuild | 2 | 3 | Supplements a nearby farm while focusing on gold |
| tradingPost | 2 | 4 | Extends market reach |
| treasury | 0 | 0 | Gold only |

| Military family including all specializations | Demand |
|---|---:|
| barracks, guardhouse, pikemenCamp, raiderCamp | 4 |
| archery, crossbowmen, longbowmen, skirmishers | 4 |
| stables, heavyCavalry, lightCavalry, mountedArchers | 6 |
| workshop, batteringRam, catapultWorks, siegeBallista | 6 |

Specializing keeps the family's food requirement so the unit choice alone cannot starve the network. The opening 80 gold buys a farm for 18 and barracks, archery, stables or workshop for 28, 30, 34 or 36. A farm plus barracks leaves 34. No other prices or catalogue stats change.

## Spatial eligibility and terrain

`FoodNetwork` represents one friendly city. For each consumer, G13 `BuildingSpace.Affecting` tests each provider's inclusive radius against the minimum Manhattan distance between occupied cells. An edge appears once, including for rotated or irregular footprints. Holes, doors, output cells, intervening obstacles and intervening consumers contribute no range or transport. Enemy projection reflects the entire layout and preserves all distances, so preparation can reuse each local network independently.

`TerrainFootprint.FootprintProfile` counts the rotated occupied cells through the territory occupancy index. `TerrainFootprint.FoodProductionBonus` sums each terrain's footprint proportion times its configured `territory.terrain[kind].foodBonus`. Multiply base capacity by one plus this fractional bonus. Half coverage at the shipped fertile bonus of 0.5 yields 7.5 from six. In food mode the validated bonus range is zero through 999,999,999 to bound the product. A scar affects the existing gold pulse or military charge once. It has no separate food multiplier.

## Constrained allocation

`FoodAllocator.Solve` takes producer records, consumer records and eligible links without a city or Godot dependency. It sorts IDs ordinally, deduplicates links and orders them by producer then consumer. Dinic breadth-first layers and blocking flows traverse this order, including reverse arcs. These arcs can redirect a flexible consumer from farm A to B so a consumer restricted to A still gets service.

Process High, Normal and Low in that order. Within a tier, maximize the smallest fraction of demand met, freeze the constrained group, then maximize the next smallest fraction. For example, demands three and six competing for six receive two and four. Disconnected surplus cannot cross a missing edge.

1. Try a common ratio of one for active consumers. In the flow graph the source connects to consumers with their requested totals. Earlier fully supplied consumers retain their total demand. Active ones request demand times the trial ratio. Each eligible consumer connects to its producers with capacity greater than all requests combined. Producer-to-sink arcs cap total output.
2. If flow falls short, take the vertices reachable from the source in the residual graph. This minimum cut contains a deficient consumer set and all its remaining neighbors. Subtract the fixed requests in this set from its neighboring capacity and divide by its active demand. This gives a strictly smaller upper bound on the common ratio. Retry at that bound.
3. When feasible, the last deficient set is now tight. Its consumers exhaust every neighboring producer, so no other consumer could use any of that supply while preserving these totals. Freeze that group and remove its neighbors from subsequent solves. Retry the rest at one. If the full tier fits immediately, retain its totals and leave its routes flexible in every lower tier. This also preserves lower-tier service across equivalent higher-tier allocations.
4. Save the complete feasible flow on each pass, including fixed consumers outside the tight group. The result includes a row for each eligible link, even when it carries zero. Per-building contribution lists contain positive transfers only.

**Precision and bounds.** The standalone solver accepts zero or finite amounts from 1e-9 through 1e18. It scales binary64 inputs by 2^82, enough to represent every accepted input exactly as a `BigInteger`. Each trial multiplies all capacities by the candidate denominator. Feasibility and cuts use exact integer arithmetic with no convergence epsilon. Terrain arithmetic, returned ratios, transfers and cooldowns use doubles. Independently summing rounded transfers can differ by floating-point roundoff. Tests compare small totals to ten decimal places.

For C consumers, P producers, V = C + P + 2 and E equal to eligible links plus C + P, Dinic costs O(V²E) arithmetic operations and O(V + E) storage per flow. As the ratio decreases, the minimal source side of the cut shrinks monotonically because only source capacities change. A repeated deficient set is impossible at its own bound. The implementation caps each search at C + 1 flows. Every completed search freezes at least one active consumer or completes the tier. A conservative total bound is O(C²V²E), excluding integer bit costs. The independent small-network test enumerates every consumer subset and its joint reachable capacity to derive all binding constraints across 500 seeded networks, then shuffles input order.

## Combat ordering

1. G07 prepares both networks. At session creation each living military structure caches its speed, `min(1, received / demand)`, or one for zero demand. G13 resolves batch sizes and gold pulses from the catalogue.
2. In placement order, player then enemy, decrement the cooldown by tick duration times speed. Zero speed freezes it. A new structure starts with a full interval remaining. On expiry add the normal interval, retaining overshoot. Towers and gold buildings use unscaled time.
3. An economic pulse pays its G13 value with the existing scar floor. A military pulse first checks output occupancy. A blocked pulse misses this opportunity, retains food and adds no charge. Legacy mode also checks affordability. A valid pulse adds one charge, or the configured scar yield. At one charge, remove one, pay any legacy upkeep, spawn one unit and enqueue the remainder of the current G13 batch.
4. If no fresh unit spawned, a free output can release one previously earned queued unit even at zero speed. A blocked output keeps that queue. Supply changes never resize existing queues or alter deployed units.
5. Towers, movement and simultaneous unit strikes follow G09. After navigation removes the death batch, each affected side drops all dead producers, consumers and incident links together. It solves once if the network changed and refreshes G13 values before frame capture. The next pulse reads the new speeds. No prior progress is reset or recalculated. Combat deaths leave the persistent layout intact.

## G14a inspection and invalidation

```csharp
var network = FoodNetwork.ForCity(run.Config, run.City);
var food = network.Allocation;
var producer = food.Producers[farmId];
var consumer = food.Consumers[barracksId];
var command = new SetFoodPriorityCommand(barracksId, FoodPriority.High);
var preview = FoodNetwork.Preview(run, command);
var opening = preparedBattle.Food(BattleSide.Player).Allocation;
var live = session.Food(BattleSide.Enemy);
```

- `Eligible` exposes spatial links separately. `Summary` reports available, allocated, demand, unused, unsatisfied, partial and unsupplied. `ProducerSupply.Source` includes base capacity, fractional terrain bonus, effective capacity and range. Inspect `Supplied`, `Allocated` and `Remaining` for distribution. `ConsumerSupply.Consumer` holds demand and priority. Read `Received`, `Unsatisfied`, `Satisfaction`, `ProductionSpeed` and `Suppliers` for service.
- Preview accepts place, move (including rotation), upgrade and priority commands. It uses shared command validation and immutable build transformations. Compare the entire `Before` and `After` dictionaries by ID. Rejection returns the normal quote and a null `After`. Progression commands cannot enter this API. Use `GameplayCommands.Execute` to publish an edit. Changing priority is free during Build, including on locked military buildings.
- Weak caches key networks by configuration and city identity, occupancy by territory and previews by run revision. Build changes create new state. Each revision caches up to 128 command quotes, reusing equivalent network solutions across positions. A new candidate still scans the food layout. Prepared clones share the immutable opening network. Combat filters cached links on destruction and performs no allocation work on unchanged ticks.

## Persistence and compatibility

G11 and G12 keep their version 1 containers. Food mode uses simulation tag `prototype-0.3:godot-g14-v1` and the full canonical configuration fingerprint `17f751fed10893cc45d708239711950ccb96fd645f8f986f91b0cd1648147360`. The prototype retains its G10 tag, original balance hash and upkeep. The frozen TypeScript fixtures are unchanged.

`SnapshotBuilding.Priority` stores High as 1 and Low as 2. Omission always decodes as Normal (0), even when a new purchase would default to High or Low. This preserves legacy canonical bytes. Invalid enum values and non-normal priorities on nonmilitary or legacy buildings fail reconstruction. Priority changes affect content identity while physical layout grouping stays unchanged. Movement, upgrades, locking and settlement copy the placed record. Only authoritative state is saved. City restoration recomputes food, and G12 replays the locked pair to its bounded tick without matchmaking or a second settlement.

Mismatched saves are reported as incompatible. Loading does not replace them or fall back across rules. Recorded opponents stay indexed but are excluded from incompatible matchmaking. Historical playback requires the matching legacy configuration. No automatic migration is attempted.

The new Mixed, Infantry, Cavalry, Ranged, Defensive and Economy profiles use seeds 11, 1, 3, 17, 69 and 16. Their 72 bodies come from legal purchases, two opening mirrors and subsequent seed-1 keep matches. Tests compare each replayed commitment to its stored trace and observe a spawn from every military building in every food profile round. Legacy traces remain separately fingerprinted. Custom balance fingerprints need matching traces or recordings, with G11 mirror fallback available.

## Reproduction and measurements

Use the .NET 8 SDK and a Godot .NET executable. Run from the repository root.

```bash
export GODOT_BIN="$(command -v godot)"
"$GODOT_BIN" --headless --path backpack-clash --import
dotnet build BackpackClash.sln -c Release --no-incremental
dotnet build backpack-clash/BackpackClash.csproj -c Release
dotnet build backpack-clash/BackpackClash.csproj -c Debug
dotnet test BackpackClash.sln -c Release --no-build
DOTNET_TieredCompilation=0 dotnet test BackpackClash.sln -c Release --no-build \
  --filter FullyQualifiedName~FoodBenchmarkTests --logger 'console;verbosity=detailed'
```

For the separate headless matrix follow the [G12 loop](G12_SAVE_RECOVERY.md#verification) with `InfluenceCheck` added to the first scene list. Give each viewport a fresh data directory and retain it across its reload and recovery steps.

Linux x64, AMD EPYC 9V74, .NET SDK 8.0.428, runtime 8.0.34 and Godot 4.6 stable Mono. The benchmark reports median microseconds per operation across seven samples after two warmup samples. The city rebuilds reuse the territory occupancy index and start with a new city identity. The synthetic dense grid exercises food geometry independently of combat deployment validation.

| Workload | Operations per sample | Median µs per operation |
|---|---:|---:|
| Seed 11 keep, farm and barracks | 200 | 18.034 |
| 21×21 grass grid, 12 farms, 23 archery ranges, 72 links | 100 | 262.477 |
| Fully connected 24 producers and 48 unequal consumers, 1,152 links | 30 | 814.953 |
| Fresh farm placement quotes cycling 12 locations among 23 ranges | 200 | 495.891 |
| Same placements, cached run revision | 2,000 | 0.041 |
| Remove one farm and one range together from dense grid, redistribute | 100 | 154.909 |

Fresh placements include G06 validation, candidate construction and the network query. Repeated quotes measure cache lookup only. The death benchmark excludes navigation and rendering. Costs depend on hardware and network topology. Scanning footprint pairs, allocating residual graphs and exact integer arithmetic dominate the larger workloads. Very large AI searches may benefit from incremental spatial updates and reusable flow buffers. The current bounded preview cache clears at 128 entries. No allocation history is stored per replay frame.

## Verification against main 1b4947a

| Check | Result |
|---|---|
| Clean headless import | Passed |
| Release solution rebuild | 0 errors and the same 13 test-project warnings as the baseline, 12 nullable and one Godot script generator warning |
| Godot C# project Release and Debug | Both passed with 0 errors and 0 warnings |
| Complete xUnit suite with GODOT_BIN | 430 passed, 0 failed, 0 skipped |
| Separate headless scene processes | 39 passed, 13 each at 1280×720, 1600×900 and 1920×1080 |
| Isolated benchmark run | 1 passed |

The test runner also reported its fallback temporary artifacts directory. No unexpected regression was observed. The balance values remain provisional. These checks cover simulation and headless interactions, with no visual balance playtest or G14a UI.
