# Offline snapshot matchmaking

[Play A4](README.md) · [Evaluation](BALANCE.md) · [Source for trials](../../tools/BuildcraftTrials/SnapshotTrials.cs)

## Commitment and recovery

1. The setup key ends in `Local` for competitive Quick and Keep only. A fixed enemy selects the sandbox. At the command boundary, validate phase, deployment and the occurrence key before selection. Preparing a preview has no storage side effects.
2. [LocalOpponentProvider](../../src/BackpackClash.Simulation/Sim/OpponentProvider.cs) takes a locked player copy through the existing `IOpponentProvider` interface. It passes a validated opponent to the same battle preparation used for other modes. Selection reads no troop composition and runs no predictive combat.
3. [RunCoordinator](../../backpack-clash/Scripts/RunCoordinator.cs) saves preparation and the proposed commitment before publishing a recording. The save embeds both locked cities, battle seed, selected occurrence and tick. The local recorder writes content first and then an immutable occurrence keyed by source run ID and round. An interrupted write retries the same commitment before battle begins. A matching existing occurrence is idempotent.
4. Settlement appends one encounter to immutable history. Run IDs and layout IDs come from that history, while the current commitment carries its own opponent. Content IDs are also stored in the encounter set. The result requires the active session’s exact completed battle and can settle once. A terminal run stays on its last round. The report and replay use the frozen fight.
5. Recovery revalidates the record, histories, rules, cities and result digest, then simulates to the saved tick. The replay and resumed battle need neither the original starter nor a player library entry. A missing or unreadable active save can fall back to a checked backup. Incompatible saves require explicit replacement. Replaying, viewing a test fight and abandoning a warning create no occurrences.

## Selection order

For round R, allow only R = wins + losses + 1, 0–4 wins and 0–2 losses. Reject other rounds, the active source run and mismatched rules. Rank by absolute win difference, which at fixed R also orders loss distance. Within each distance prefer fresh source runs and content, then unseen layouts. The layout hash ignores map, bank, shop, gear and building IDs. It compares sorted kind, coordinate and rotation tuples, so the same arrangement on another seed is recognized. Moving a site can change the layout hash. Changing its level alone does not.

Within an equivalent group, draw the preferred origin once using `recordedShare` (default 0.5). Try it first, then the other origin. This is a probability when both pools are available, never a quota. Sort metadata by ordinal source ID before assigning random priorities. Derive a dedicated Mulberry32 stream named `snapshot-match:v4` from the deterministic round battle seed. Terrain, shop and combat streams remain independent. Reusing the same seed, library and history is intentionally repeatable. Use **Random seed** for new draws.

Invalid bodies are logged and skipped. A player deployment problem returns to preparation. When no valid same-round city exists the game rejects commitment. It never silently substitutes a mirror, projected ghost, lower round or easier army.

## Data and validation

| Location | Role |
|---|---|
| `user://prototype-a/v4/active-run.json` | Schema 4 autosave, embedded battle and replay inputs |
| `active-run.backup.json`, `active-run.previous.json` in v4 | Backup and previous boundary for diagnostics |
| `user://prototype-a/v4/players/v1/record-*.json` | Checksummed occurrence metadata. v1 denotes the directory store format |
| `user://prototype-a/v4/players/v1/city-*.json` | Deduplicated, content-addressed authoritative bodies |
| [starters-v4.pack](starters-v4.pack) | Read-only ZIP of canonical index, checksum and individually compressed city bodies |

A2 and A3 paths remain untouched. Each local run gets a new GUID, even on a repeated seed. The source ID and round determine the unique occurrence. The short alias comes from the source ID. The occurrence records origin, wins, losses, army, credits, gold, building count, hashes and rules. The existing enum value `Scripted` identifies generated pack entries in data and CSV. Fixed sandbox rivals have no occurrence.

Snapshot schema 4 binds the configuration fingerprint, map version, combat ID `backpack-clash:snapshots-v4` and A4 replay version. Reconstruct the initial map from each city's own seed to verify starting land, headquarters, terrain changes and building identity order. Validate terrain, sectors, placement, orientation, deployment, levels, exclusive branches, commander, item identities, assignments and shop round. A scar fails validation. The city preserves all map cells, purchased territory, building order, supply priorities and loadout. Health, active units, projectiles, charges, derived support, production and food allocations are rebuilt. Each city's local resources are evaluated before the normal mirrored field projection. Changing balance or simulation behavior requires a compatible rules version and regenerated pack.

The index loads once, with city bodies checked lazily. Inspector compatibility counts reflect metadata and any bad bodies discovered since refresh. Each player record and commander combination keeps up to 40 occurrences per ruleset, favoring distinct layouts and retaining rare late stages independently. Removing a redundant occurrence leaves shared bodies in place. Frozen commitments do not depend on these files. Back up the entire v4 directory to preserve a local collection. Checksums detect corruption. They cannot prove that a manually edited offline city was honestly earned.

## Generate the starter pack

From the repository root with the game closed, run the following. Only the bundled pack is replaced. Local user files are never opened.

```sh
dotnet run --project tools/BuildcraftTrials -c Release -- --a4 --generate
```

The generator starts 252 Keep only runs, 28 per commander, on separate seeds. It cycles five strategy priorities and two spending policies. Six seed variants vary district anchors, reserve openings, duplicate infantry or other primary lines, defensive sites, early item buying and advancement timing. It uses A3 placement fallback, ordinary purchases, exits, food, gifts, rolls and prices. These heuristics have biases. A commander need not buy its signature branch.

At each stage finish shopping, freeze every survivor, sort by record and a deterministic per-round shuffle, and pair adjacent cities. An odd last city fights the preceding peer. Each participant plays its **own** full battle as player against a frozen copy using its own battle seed. Thus two reciprocal battles can differ. Each run settles exactly its own battle once, using real production, loot and the standard expansion schedule. There is no projected income. Capture before the battle, stop at the caps, and reject generation without at least 12 sources at every record.

| Round | Pre-battle record and source count | Total |
|---|---|---:|
| 1 | 0–0 × 252 | 252 |
| 2 | 1–0 × 126, 0–1 × 126 | 252 |
| 3 | 2–0 × 62, 1–1 × 124, 0–2 × 66 | 252 |
| 4 | 3–0 × 31, 2–1 × 92, 1–2 × 95 | 218 |
| 5 | 4–0 × 16, 3–1 × 59, 2–2 × 95 | 170 |
| 6 | 4–1 × 38, 3–2 × 77 | 115 |
| 7 | 4–2 × 58 | 58 |

The shipped pack has **1,317 distinct contents and 929 layout hashes**. It contains 462 Human, 433 Ork and 422 Dwarven occurrences. The first round has 76 distinct layouts across 252 starts. All 58 final-round layouts differ. See [balance](BALANCE.md) for the late commander mix.

Two generator runs produced the same 1,572,263-byte pack. Its SHA-256 digest is `b9416b745c2613be1e4fb00e32549dd1a873df02db4621849a2d172dfb9fed38`.
