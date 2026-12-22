# G13 — Building ranges, adjacencies and synergies

Normal runs ship with **no influences**. To see the example rules, start or continue a run and choose **Debug → Synergy demo (temporary)**. The game flushes the normal run before switching to a separate seed 11 city. The demo has no autosave, uses an in-memory library and disables the persistent opponent browser. Only its sandbox preview can launch a battle.

## Spatial contract

`Geometry/BuildingSpace.cs` is a pure C# query over a single friendly layout. Each `SpatialBuilding` has a unique ID, current kind, category and occupied cells. The city adapter uses the existing rotated placement cells. Combat uses the projected cells of living structures. Doors, output tiles, bounding-box holes, terrain, line of sight, ownership and navigation masks never enter the calculation.

For every pair of occupied tiles, compute `abs(dx) + abs(dy)` and take the minimum. Adjacency requires exactly 1. Diagonal contact and one empty tile both give 2. Radius R includes distances up to R. This supersedes the older GDD square-range proposal for building influence. The G03 Chebyshev fixture helpers remain available for parity.

- `Within(source, range, kind, category)` filters by either or both optional fields. `Affecting(target, radius)` takes a provider-specific radius function. Return null from the function to exclude a provider. Both queries omit the focus ID by default, order results by ordinal ID and return each building once.
- `AffectedCells` unions Manhattan diamonds, clips to the supplied rectangle, removes the source footprint and returns unique tiles in row-major order. For multiple concentric effects the largest radius covers the union. Each effect still tests its own radius.
- `Influence/BuildingInfluence.cs` resolves the eligible contacts. `Value(id)` exposes production, `Inspect` returns the focus, area, incoming production and affected targets, and `Preview` evaluates a replacement without editing the city. Each target value includes its base, final value and individual sources, including suppressed alternatives.

## Configuration and stacking

The optional schema 2 body field `influences` is an array. This fragment contains the three rules used by `CityBuilder/InfluenceDemo.cs`.

```json
{
  "influences": [
    {
      "id": "Rations", "source": "farm", "relationship": "withinRange", "range": 3,
      "targetCategories": ["military"], "stat": "spawnCount", "magnitude": 1, "stacking": "unique"
    },
    {
      "id": "Trade", "source": "barracks", "relationship": "withinRange", "range": 2,
      "targetKinds": ["farm"], "stat": "goldPulse", "magnitude": 2, "stacking": "additive"
    },
    {
      "id": "Shelter", "source": "wall", "relationship": "adjacent", "range": 1,
      "targetCategories": ["economy"], "stat": "goldPulse", "magnitude": 1.5, "stacking": "multiplicative"
    }
  ]
}
```

`ConfigDocument` validates the body and materializes immutable definitions. Each ID must be unique and follow the catalogue identifier format. A source kind may have several IDs. Kinds must exist. Provide at least one target kind or category. The two lists form a union, with a single contact per source, target and definition. Economy denotes gold producers, military denotes unit producers. The spatial layer also recognizes defense, headquarters and support. Production effects require compatible targets. Adjacency takes range 1, and within-range takes an integer from 1 through 32. Magnitudes must be finite, positive and at most 1,000,000,000.

The two production classes are mutually exclusive in the current catalogue. For each target and its production stat, resolve from the unmodified catalogue value every time. Missing military batch size defaults to one.

1. Sort contacts by effect ID and then source ID, both ordinal. Each additive and multiplicative contact qualifies. Keep the first source per unique ID and the largest magnitude among all strongest contacts for the stat. Ties use the first sorted contact.
2. Starting at the base, add each qualifying additive, strongest and unique magnitude in sorted order. Then multiply by each multiplicative magnitude in sorted order. A factor of 1.5 means fifty percent more.
3. Cap gold per pulse at the catalogue gold limit. Floor units per batch once and clamp to 1–100. Existing scar, upkeep, blocking and queue rules run afterward. For example, a farm with Trade and one Shelter pays `(6 + 2) × 1.5 = 12` before scars.
4. Combat and settlement use the same catalogue gold ceiling. `GoldBalance` clamps each battle pulse and the post-battle total from end gold, stipend and loot so saves and snapshots never exceed `ConfigLimits.Gold.Max`.

Only catalogue values and constants enter the calculation. Mutual bonuses cannot feed back into one another. A suppressed contact may win again when another source disappears.

## Invalidation, destruction and recovery

- The builder caches the layout by run revision. A successful command, reset, upgrade, restored run or next round supplies a new revision or interaction. The active inspection depends on selection, kind, rotation and candidate tile. Moving the cursor while inspecting a fixed selection reuses that inspection.
- Candidate cells come from the G06 command quote, including rejected previews. A move omits the original ID from incoming providers and outgoing targets. For each reached target, remove that ID's old contributions before resolving the new ones alongside cached contacts. No command executes during inspection.
- At battle construction, `BattleSession` builds one layout per side and copies derived production into session-owned structures. Identical IDs on opposite sides cannot interact. With no definitions it skips both layouts. The pulse loop reads the cached numbers.
- Each tick pays production before combat. After simultaneous strikes, `DestroyBuildings` removes the entire death batch, then refreshes each changed side once before frame capture and the next pulse. Dead buildings immediately leave the layout. No income is clawed back, no cooldown or charge resets and a surviving producer keeps its prepaid queue. The player's placed buildings and catalogue remain unchanged.
- The battlefield inspector uses cumulative preview removals until reset, then live session values during playback. Its ordinary hover data refreshes on a destruction revision. G11 and G12 continue to store authoritative cities, rules and replay position. Reconstruction re-creates the same layouts through battle preparation and replay. No cache enters a snapshot or save.
- The existing canonical balance fingerprint covers the complete body, including every authored definition. Omitting the optional field preserves the shipped fingerprint and all six starter profiles. Even an explicit empty array changes the body hash. Custom configurations need matching recordings and starter traces.

## G14 integration

Create a `BuildingSpace` for the friendly city or reuse the living side's space. For each consumer call `space.Affecting(consumer, provider => supplyRanges.GetValueOrDefault(provider.Kind))` with a dictionary of nullable radii. Each returned provider gives one edge in the allocation graph. Keep capacities, demand, priority and the allocation algorithm in G14. Reuse the same layout revision and death boundary when refreshing those edges. No food is produced or allocated by G13.

## Manual playtest

1. Note the current city and gold. Launch **Debug → Synergy demo (temporary)**. The farm starts selected. Its violet area reaches the barracks. Pink marks the two-way relationship. The tooltip shows gold rising from 6 to 8 and batch size from 1 to 2. Hover the selected building's name for full details.
2. Toggle **Show influence ranges** off and on. Choose a wall and hover next to the farm, then diagonally. Cyan marks a receiver only at edge contact. Select the farm after placing the wall to see the amber provider. Avoid the military door.
3. Move the farm west, beyond range of the barracks. Compare its preview with the committed move. Move or place barracks and press **R**. Check the rotated area and output arrow, green and red validity feedback, and clipping at the map edge. Right-click to cancel. Click empty land to clear selection.
4. Reload the demo, enable **Mirror match** and choose **Preview battlefield**. Hover the farm. Enable **Simulate building destruction**, remove the player barracks, then hover both farms. Expect 6 on the player side and 8 on the enemy side. **Reset preview destruction** restores both. **Start battle** starts with a fresh layout. Hover a producer during playback to inspect live effects.
5. Return to the city. Press Escape, choose **Discard debug map and return to menu**, then **Continue Run**. Verify the original city, gold and opponent records remain intact.

## Reproduction

Run from the repository root with .NET 8 and Godot 4.6 .NET on PATH. The xUnit layout checks use the Debug assembly and `GODOT_BIN`.

```bash
set -e
export GODOT_BIN="$(command -v godot)"
dotnet build BackpackClash.sln -c Release
dotnet build backpack-clash/BackpackClash.csproj -c Release
dotnet build backpack-clash/BackpackClash.csproj -c Debug
dotnet test BackpackClash.sln -c Release --no-build
dotnet test BackpackClash.sln -c Release --no-build \
  --filter 'FullyQualifiedName~BuildingInfluenceTests|FullyQualifiedName~InfluenceIntegrationTests' \
  --logger 'console;verbosity=detailed'
dotnet test BackpackClash.sln -c Release --no-build \
  --filter FullyQualifiedName~DensePlacementBenchmark --logger 'console;verbosity=detailed'
```

For the complete Linux headless matrix, run the [G12 verification loop](G12_SAVE_RECOVERY.md#verification) with `InfluenceCheck` added to its list of scenes. To run just the new scene use

```bash
for size in 1280x720 1600x900 1920x1080; do
  BC_LAYOUT_VIEWPORT="$size" godot --headless --path backpack-clash --fixed-fps 30 res://scenes/InfluenceCheck.tscn
done
```

## Validation results and limits

Measured on Linux x64 with .NET SDK 8.0.428, runtime 8.0.34 and Godot 4.6 stable Mono, based on main `6f88f31`.

| Check | Result |
|---|---|
| Release solution | Passed with 13 existing test-project warnings from nullable analysis and the Godot source generator |
| Godot project, Release and Debug | Both passed with zero warnings and zero errors |
| Clean Godot headless import | Passed |
| Complete xUnit suite with GODOT_BIN set | 397 passed, 0 failed, 0 skipped |
| G13 subset, included in total | 38 passed |
| Explicit headless matrix | 39 successful processes, 13 per viewport including the G13 scene at all three sizes |

The first combined run exposed a G12 test dependency. G11 had recorded a keep-only city and the G12 close-during-battle check settled immediately against it. The save-failure scene now uses an in-memory library and a barracks mirror. All three viewport runs passed in sequence with the shared G11 reload data.

The standalone Release benchmark fills a 24×24 grid with 36 farms and 252 walls. It times layout construction over an existing space and cycles through 2,000 wall replacement previews with adjacency active. After one warm-up, the medians of five iterations were **4.99 ms** for construction and **90.29 ms** for 2,000 previews (about **45 µs per query**). This measures simulation work only. Timings depend on the machine. Building pairs are scanned on layout rebuilds, so very large layouts may warrant indexing after profiling.

Only friendly gold pulses and military batch sizes are configurable here. The tooltip summarizes up to four lines plus a legend. The full breakdown is available on the selection title and in battlefield debug inspection. Headless checks exercise drawing state, controls and computed values. Color contrast and readability still need a visual playtest.
