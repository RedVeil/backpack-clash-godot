# G14b military output protection

## Rules and compatibility

`FoodRules.NormalGame` sets `procedural-combat:full-map-v2-sand-movement-v4` on a private copy of the development config before validation and fingerprinting. The frozen manifest and its combat fixtures use v3. Direct v3 battles still allow enemies on outputs, target footprints and miss blocked production pulses.

| Profile | Config fingerprint |
| --- | --- |
| Frozen development | `56d5c35bf8b78ef876a108f9ab58b99a607d6d5a35ebf9cac227fe5e2e0cdec1` |
| Normal game with food | `538243e83c70482124dc587a4145852556cf5262f1b4552db16a2e6ac84a833d` |

The normal game uses the `:godot-g14b-v1` simulation suffix. Snapshot matching checks the complete rules and selects starter profiles by config fingerprint. Existing saves with incompatible rules cannot resume under v4.

## Movement and attacks

Each living military building reserves its projected output against the opposing side. Friendly units may cross or occupy it. Movement checks every destination cell, including secondary cells of a large unit. The destruction batch rebuilds reservations from survivors, so a shared output stays protected until its final owner falls.

In v4, melee acquisition and the post-movement strike query both consider protected outputs. A guard two cells from the nearest footprint can hit the building across its adjacent output. The footprint and output resolve to the same building in the candidate set, so a strike applies damage once. Ranged units and towers retain their footprint endpoints and line-of-sight rules.

## Production and feedback

A completed cycle earns charge. At one whole charge the building pauses its timer and retries the output each tick, even after losing its food supply. A successful spawn consumes exactly one charge. A scarred building earning 0.75 per cycle holds 1.5 after two blocked cycles, retains 0.5 on release and produces three units per four cycles over time. Waiting adds no extra charge.

Additional units in a batch are prepaid. At most one unit leaves each building per tick. Destruction cancels further releases. A pending unit or prepaid queue shows a full production ring. The battle inspector checks live occupancy independently of food allocation, so it can distinguish a ready unit waiting for space from production slowed or stopped by hunger.

## Regression checks

`SpawnProtectionTests` covers both sides, shared reservations, multi-cell occupancy, v3 and v4 attack endpoints, damage, fractional production, food loss, queues and destruction. The save test slows the first guard until the next cycle completes, saves during this blockage and reconstructs the battle by replaying to the saved tick. It compares every frame of two independent runs, every remaining frame after reload and the complete results.

Run `dotnet build BackpackClash.sln -c Release` and `dotnet test BackpackClash.sln -c Release --no-build`. Build the Godot project in Debug before running the headless scenes. Include the G14a food check and the G12 recovery and save-failure scenarios.
