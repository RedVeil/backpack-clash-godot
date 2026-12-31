# Offline snapshots

The game loads [starters-v5.pack](starters-v5.pack) from the checkout and player recordings from `user://prototype-a/v5/players/v1/`. The v1 suffix identifies the existing directory adapter. Nothing imports v4 saves or publishes a sandbox city. The read-only library browser shows local entries first. Page through snapshots with the arrows and switch between inventory and field positions.

## Commitment and recovery

The city includes the seed, faction, leader, record, bank, shop, pins, queued expansion pieces, unlocked cells, item identities, orientations, rolled values, paid amounts, improvement levels, equipment links, deployment copy IDs, assignments and fallback. Definition IDs resolve footprints and crafted roles through the fingerprinted catalogue. Inputs are copied before battle. Health, rates, regions and wave counters are rebuilt through [the simulation](../../src/BackpackClash.Simulation/Kingdoms/).

Exclude the active source and all other stages. Minimize absolute win distance, then prefer unseen source runs, then unseen layouts. The layout hash ignores equipment, investment, source IDs, bank and keyword rolls. It hashes sorted definition, position and rotation triples. Within equal candidates, give recorded and generated origins an equal chance to be preferred, then use seeded priorities in ordinal source order. No army-strength comparison occurs. A different round means a different snapshot. Repeated source runs remain possible when necessary. Reproducibility requires the same library, seed and history. Starting a new run creates a fresh GUID even on a repeated seed.

Mulberry32 derives independent streams from seed, label and round. The labels separate shop rolls, gifts, keywords, land, bot strategy, opponent ranking and combat formation offsets. Recorded source IDs distinguish runs and never seed item draws.

The active and backup JSON files in v5 contain checksummed state, history, both frozen plans when committed, and the elapsed tick. Save before publishing a content-addressed body and an immutable source/round marker. A retry writes the same occurrence. Preparation edits save immediately. Combat checkpoints every 30 ticks and on exit. On recovery, validate plans, restore the frozen pair, simulate to the recorded tick, and verify any already settled result. The report can play a new simulation from the frozen pair without another payout. A missing original opponent file cannot change a committed fight. The index skips damaged local records. Checksums detect accidental corruption. An offline player can still deliberately edit the save.

## Generate the bundled population

Run from the root with the game closed.

```sh
dotnet run --project tools/BuildcraftTrials -c Release -- --a5 --generate
```

[Generator](../../tools/BuildcraftTrials/KingdomTrials.cs) starts 540 runs with seeds 10000 + 97 × index. It rotates all 18 starts and ten buying profiles. In each round it shops legally, freezes every survivor, orders by wins and a separate seeded tie break, then pairs neighbors. A final odd player fights the preceding peer. Each participant settles a separate actual battle with its own seed. A draw gives both participants a loss when both simulations draw. The generator rejects missing records and any group below 12 independent sources. Keep the first 115 per record at most, in seeded generation order, and compress the checksummed entries as gzip JSON lines. No player saves are opened.

| Round | Bundled records and independent source counts |
|---|---|
| 1 | 0–0 × 115 |
| 2 | 1–0 × 115, 0–1 × 115 |
| 3 | 2–0 × 91, 1–1 × 115, 0–2 × 115 |
| 4 | 3–0 × 37, 2–1 × 115, 1–2 × 115 |
| 5 | 4–0 × 15, 3–1 × 88, 2–2 × 115 |
| 6 | 4–1 × 37, 3–2 × 115 |
| 7 | 4–2 × 77 |

The bundled set has 1,380 snapshots from 497 represented runs, 1,379 distinct layout hashes, 459 Human, 506 Ork and 415 Dwarven snapshots. All 18 faction/commander combinations appear. The pack occupies 547,103 bytes. SHA-256 is `aa53397bfbd8011046a834a381cbde6859cb307663e96e6b0c498d8565ddf653`.

The rules ID combines `inventory-kingdoms:v5.2` and a fingerprint of definitions, recipes, kits, tradeoffs, acquisition parameters, geometry choices, timing and keyword magnitudes. Bump the rules ID for behavioral changes outside that data and regenerate the pack. This build validates all bundled entries eagerly. Large local collections may slow startup. Back up the entire v5 directory to preserve recordings.
