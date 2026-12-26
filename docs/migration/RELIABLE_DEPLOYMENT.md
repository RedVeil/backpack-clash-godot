# Reliable deployment and fair contests

## Before Fight

Select the warning beside **Fight** to inspect the affected building and highlight its exit. Repeated clicks cycle through warnings, with blocking problems first. The tooltip lists the sites and exit coordinates. The check runs on the current Build city, without choosing an opponent, committing a city or writing a recording.

| Warning | Meaning | Player action |
|---|---|---|
| Exit blocked | The output is occupied, outside owned land or impassable. Fight rejects the city. | Clear the exit or reposition the producer. |
| No route | Buildings and terrain seal the exit off from the first neutral column. | Open a gap or accept the risk. Destruction may open a route later. |
| Detour | A route exists but requires a backward step. | Allow extra travel time or reorient the exit. |
| Shared exit | More than one producer uses the same tile. | Separate the doors to reduce waiting. |

The last three warnings are advisory. The route check permits lateral travel, including over unowned walkable land. It uses the player's terrain, first neutral column and occupied building cells. It cannot predict enemy terrain, unit traffic, targeting, survival or the time to cross the entire field. Food supply remains a separate indicator.

## Movement and reflection

For a fixed battle seed, exchanging the two cities should reflect the fight horizontally. A unit at (x, y) corresponds to one at (width − 1 − x, y) on the opposite side. Compare unit and building states, elapsed ticks and the winning **city**. Wins become losses from the player's perspective and draws stay draws. Player-only settlement, raw event order and global replay IDs are outside that comparison.

- A unit's ordinal within its army drives lateral ties and HQ attraction cadence. Simultaneous enemy spawns cannot change that ordinal. Global IDs still identify movement, targeting, playback and attack events.
- The resolver gives priority to the frontmost occupied column measured from each army's own edge. Alternating row priority breaks depth ties. On an even-width field, opposing single-cell units tied in both depth and row stand an odd number of columns apart. They cannot both claim the same destination with one cardinal step. The generic resolver retains a stable ID order for residual ties.
- A single-cell unit outside its advance mask with no target uses cardinal distances to the nearest physically reachable advance lane. Each escape candidate reduces that distance by one, including alternatives in a contest. Traffic can make a unit wait. A component with no such lane can still lead to an approach beside an enemy structure or protected exit. A completely sealed unit waits. Destruction invalidates both armies' cached distances after the navigation and output-reservation updates.
- The ordinary lane, attack, pursuit, cooldown and simultaneous strike rules still apply. The progress guarantee concerns escape steps on an unchanged field. Units can change direction when they acquire a target or the field changes. The shipped catalogue uses single-cell units.

## Compatibility

Normal games use `procedural-combat:full-map-v2-sand-movement-v5`, simulation suffix `:godot-deployment-v1` and config fingerprint `7712ca60f7ba56aa528bed8de7d7f141b0a623bbc163ff85076bb021355ac0a1`. The v4 output reservations and deferred production remain active. All six food starter recipes are enabled for the new fingerprint and checked by replaying their purchases and settlements.

As with [v4](G14B_SPAWN_PROTECTION.md), saves and recordings require exact rules. **Finish a v4 run on the previous build before switching.** The new build reports an incompatible save and requires confirmation to replace it. Old recordings stay outside v5 matchmaking. Explicit v3 and v4 configurations retain their original combat behavior. No frozen fixture or saved record is rewritten.

## Verification

Run the following from the repository root using .NET 8 and Godot 4.6 .NET.

```sh
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet build backpack-clash -c Debug
godot --headless --path backpack-clash --fixed-fps 30 res://scenes/DeploymentCheck.tscn
```

Set `BC_LAYOUT_VIEWPORT` to `1280x720`, `1600x900` or `1920x1080`. For screenshots run the same scene on a display without `--headless` and set `BC_DEPLOYMENT_SCREENSHOTS` to an existing directory.

[DeploymentTests](../../tests/BackpackClash.Simulation.Tests/DeploymentTests.cs) covers the two audit cases, five paired fixtures, shared and blocked doors, a sealed pocket opening after destruction, an obstructed far edge, mid-escape replay and version isolation.

| Audit case | Observed on v4 | Observed on v5 |
|---|---|---|
| Seed 29, Workshop vs Cavalry, battle 1239778351 | Three rams stayed at x ≤ 8. No attacks. | All three reached enemy territory and collectively struck buildings three times. The city still lost at tick 813. |
| Seed 2, Guardhouse vs Ranged, battle 1133663413 | The left city lost at ticks 1439 and 937. | Guardhouse won in both orientations at tick 1422. |

For a larger comparison, the [audit duel table](https://github.com/RedVeil/backpack-clash-godot/blob/d771189a78029f84188f97f815eaff615c4bb27a/docs/audits/g14b/duels.csv) supplies seed, Farm, site, specialization and opponent. Rebuild each opening, settle its mirror, specialize in round two where applicable, then prepare the two cities in both orders with the same round seed. The 756 pairs covered 543,663 matched ticks. The original 10 outcome discrepancies and 190 duration discrepancies fell to zero. The check also compared reflected unit kind, location, HP, movement budget and cooldown, building HP, cycle and charge, attack counts and gold. Repeating the corpus reproduced the same summary CSV. This sample measures orientation sensitivity. It cannot establish balance between unit families.
