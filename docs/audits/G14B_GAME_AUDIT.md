# Backpack Clash G14b game audit

**Recommendation for the next milestone** — Protect the active run from unrecoverable building moves before extending specialization. Then make the existing catalogue understandable and give paid choices distinct, demonstrable effects. A balancing pass will be more useful after controlling for the side of the battlefield and the local recording history.

## Executive summary

- **One confirmed progression blocker.** A legal paid move can leave a locked military exit outside owned land and too little gold to recover. Saving and reopening preserve the dead end. An unchanged move can also consume the fee. See [F1 and F2](#bugs-and-gameplay-findings).
- **The main loop is playable.** I completed two rendered runs. I also ran 192 automated campaigns to a cap, including three victories. Placement, food redistribution, battle, settlement and recovery work together. In this sample, no city without military production won a battle.
- **Shop breadth overstates gameplay breadth.** There are 12 purchases, 30 permanent branches, one HQ and 13 units. All branches can be bought. Nine support entries occupy space, take damage and run timers without providing support. Ordinary runs have zero G13 influence rules. Food is the live spatial system.
- **Movement and fairness need targeted tests.** Three rams failed to escape despite a physical route (F10). Repeating 702 campaign battles reproduced the entire results CSV. In 756 controlled pairs, swapping sides changed 190 durations and 10 outcomes after reversing perspective. One empty prior campaign provided three easy recorded opponents. These are reasons to control the test pool and orientation before comparing builds.
- **Regression baseline is strong.** 457/457 .NET tests passed. All 42 headless scene processes exited cleanly, with a completion-marker qualification for nine close tests. I checked the files from nine isolated reruns. An isolated project-folder startup failed without the external manifest. No distributable export was tested.

[Findings](#bugs-and-gameplay-findings) · [Inventory](#feature-inventory) · [Catalogue](#building-and-unit-functionality) · [Playthroughs](#rendered-gameplay-and-ux) · [Simulations](#simulation-evidence) · [Architecture](#engineering-assessment) · [Validation](#validation-and-performance) · [Priorities](#recommended-playable-milestones)

## Review boundary

Snapshot taken 25 December 2026 UTC. This audit covers normal play unless a row identifies a debug or historical path.

| Surface | Revision and evidence |
|---|---|
| Godot main | [3ce0be7f87ba03737630b8e169c481109883a45b](https://github.com/RedVeil/backpack-clash-godot/commit/3ce0be7f87ba03737630b8e169c481109883a45b), merge of #22. Clean checkout at test start. All game findings below use this tree. |
| Open PRs | GitHub open PR search on RedVeil/backpack-clash-godot returned zero at intake and on recheck before opening this audit. No independent PR heads or diffs to test. Merged #22 belongs to main. |
| TypeScript prototype | [390d77e1672c2d4428c1c20a97e3fd40e81a805d](https://github.com/RedVeil/backpack-clash/commit/390d77e1672c2d4428c1c20a97e3fd40e81a805d), prototype main and frozen reference. Its GDD and portable fixture directory matched the Godot copies byte for byte. Tested in a separate archive of this commit. |

Reviewed the [GDD](../design/GDD.md), [prototype roadmap](../implementation/ROADMAP.md), [port contract](../migration/GODOT_PORT.md), [reference lock](../migration/REFERENCE_LOCK.json), [Godot roadmap](../migration/GODOT_MIGRATION_ROADMAP.md) and slice specifications through [G14b](../migration/G14B_SPAWN_PROTECTION.md). Earlier TS source IDs in the lock are provenance only. The procedural route is the reference. Legacy Phaser and flow combat are historical.

The shipped development manifest uses v3, fingerprint `56d5c35bf8b78ef876a108f9ab58b99a607d6d5a35ebf9cac227fe5e2e0cdec1`. Normal play copies it, installs spatial food and sand v4, fingerprint `538243e83c70482124dc587a4145852556cf5262f1b4552db16a2e6ac84a833d`, simulation suffix `:godot-g14b-v1`. See `Map/MapSession.cs:Generate`, `Config/FoodRules.cs:NormalGame`, `Snapshot/CitySnapshot.cs:14–26`. The prototype's `src/sim/fight.ts:680–724,1101–1122` and `run.ts:99–127` explain pulse income, upkeep, loot and scars. G10 counts draws as losses, G14 replaces upkeep with capacity, G14b protects exits and defers spawns. [G13](../migration/G13_BUILDING_INFLUENCE.md) explicitly supersedes square influence. Treat design targets and older migration notes accordingly.

**Evidence key.** *Live* means input and observation in the rendered Main scene. *Sim* means a measured public-API experiment on the unchanged library. *Test* means a repository regression or Godot scene. *Code* means inspection or an inference. Recommendations are judgments. Paths below are relative to [simulation](../../src/BackpackClash.Simulation/), [Godot scripts](../../backpack-clash/Scripts/) or [tests](../../tests/BackpackClash.Simulation.Tests/). Coordinates are local, zero-based, with clockwise quarter-turn index in the third position. [Console extracts](g14b/observations.txt) include timing, recovery, priority and reproduction evidence.

## Bugs and gameplay findings

Severity reflects impact. **Blocker** stops the current run. **High** changes competitive outcomes or wastes meaningful investment. **Medium** causes avoidable loss, misleading decisions or release risk. **Low** is a narrower usability or maintenance concern. Design gaps are identified separately from defects.

### F1 · Blocker · A paid move can strand the saved city

**Sim, code.** Reproduced through shared commands, including a save/load round trip. No state injection. Temporary invalid exits are intentional. The missing escape from an unaffordable correction is the defect.

1. Create a normal v4 run with seed `mulberry32-1:11`, fresh starter library and local provider. Buy Barracks at (7,3,2), leave it unfed, commit, record, begin and settle the scripted loss. Start round 2 with 64g.
2. Buy the 11 tiles x=10…20 at y=5, repeat at y=6, then (10,7), in that order. Twelve cost 2g each and eleven cost 3g each. Balance is 7g.
3. Move locked `barracks-2` to (0,3,3). The command accepts the footprint, charges 6g and places the exit at (4,2). Save and reload with `RunAutosave`.
4. Fight rejects with `output-out-of-bounds`. Moving back rejects with `insufficient-gold`. The next land price is 3g, balance 1g. HQ is fixed, there is no sale, undo or free credit and income requires combat. New Run forfeits the city.

`Sim/GameplayCommands.cs:128–197` checks the door on purchase, only footprint and fee on move. `Sim/PlacementRuntime.cs:53–76` checks occupied cells. `Snapshot/CitySnapshot.cs:108` permits unresolved build states. `Sim/BattlePreparation.cs:345–366` rejects at commitment. `CityBuilder/CityBuilderInteraction.cs:200–239,398–411` uses that same command. Seeded reproduction uses the library because the debug map disables normal Fight. Test an exit covered by another paid move as a related risk. That variant remains an inference.

### F2 · Medium · Confirming an unchanged position spends gold

**Live, sim.** In session A round 2 select the scarred Range at (8,9,0), choose Move and click its original origin without rotating. Gold fell 83 → 77. A separate seed-11 Barracks check spent 7 → 1 at identical coordinates. The preview quotes the fee, but no change is required. `Sim/GameplayCommands.cs:162–197` and `Sim/PlacementMutations.cs:MoveBuilding` calculate the fee independently. Specialization also changes the fee basis from purchase price to 20 for all zero-cost child definitions. Range 6g became Longbowmen 4g in the UI. The latter is a configured rule worth explaining.

### F3 · High · Outcomes can depend on field orientation

**Sim, code.** Use seed 2, Farm (8,8,0), Barracks (5,13,1). Fight the mirror and begin round 2. Upgrade to Guardhouse. Prepare against the Ranged round-2 starter with battle seed `mulberry32-1:1133663413`. Swap the exact cities and reuse the seed. The left side lost both times, at ticks 1439 and 937. Repeating each direction reproduced those ticks. At tick 197 the first difference in sorted side-normalized unit kind, position and HP appears. The 15-HP Guard stood at (37,13) versus (38,14) after reflecting x as 53−x. Both traces show aggro on unit 6.

`SandMovement/SandMovementResolver.cs:218–243` ranks larger world x first. `SandCombat/BattleSession.cs:212` issues global spawn IDs and `CombatWorld.Candidates.cs:Laterals,Advance` uses ID parity and modulo. These are plausible sources of asymmetry. The unique cause and any population-wide advantage remain unproven. Document whether this trade-off is intentional before revising versioned combat.

### F4 · High · Paid support buildings have no support action

**Live, sim, code.** Open Economy and inspect Academy, Smithy and Temple. They cost 20–28g from an 80g start and their cards have empty descriptions. Buy one and fight a mirror with only the HQ beside it. Each ends at tick zero with stipend alone. Buying a support specialization changes the kind and HP. Sibling branches within each support family have identical combat parameters. Even with allies there is no configured buff, heal or production effect. In a fight sustained by other buildings, the general cycle timer can still advance. See [shop capture](g14b/economy.jpg), `CityBuilder/ShopCategories.cs:16–20`, `UI/ShopBuildingDescriptions.cs:TextFor`, `SandCombat/BattleSession.cs:131–160,269–293`.

The same information gap affects working towers. Select Magic Tower and compare its three 36g options. Frost applies no slow and has 12/1.6 = 7.5 nominal damage per second versus the base 16/1.5 ≈ 10.7 with identical HP and range. Lightning does 30/2 = 15. Buying Battering Ram leaves the same unit on a 6.5s interval versus 6s, trading throughput for 20 building HP. These are material differences concealed by name-and-price buttons. See `UI/CityBuilderUi.cs:402–421,775–800`, `SandCombat/CombatWorld.Sight.cs:FireTower`.

### F5 · High · A disposable run can seed easy subsequent wins

**Sim, live.** In a fresh local library play seed 999 with just the keep through three losses, recording every commitment. Keep that library, start seed 11, buy Barracks (7,3,2) and Farm (4,4,0). Make no further purchases. The first three opponents were recorded keeps, each beaten in 554 ticks. Balances reached 82, 130, 178g. Round 4 selected a scripted opponent. The rendered second session independently showed recorded opponents in all three rounds.

`Sim/OpponentProvider.cs:LocalOpponentProvider.Select` prioritizes compatible fresh same-round recordings before starters. Neither record strength nor military viability weights the pool. Preserving losses is useful. Treating every local recording as equally suitable can make the opening easier to manipulate and skew playtest data. This is a local balance exposure, with no evidence of an online exploit.

### F6 · Medium · Passive matches consume the full clock and can pay more

**Sim, code.** Mirror a lone Farm, Market or Tower on seed 11. All take 1,500 ticks and draw, paying respectively 62 → 182g, 58 → 182g and 54 → 66g including stipend. No army can hurt a keep. An unsupplied Barracks mirror ends immediately. `BattleSession.cs:SustainsIdleBattle,FinishIfNeeded` treats an economic pulse or tower as sufficient activity. Finish Battle skips the wait. Shorter fights yield fewer pulses, so prolonging combat can improve the economy even on a loss. This conflicts with the GDD's fixed settlement direction. Changing the early-out alone would change gold.

### F7 · Medium · Deployment and combat explanations are incomplete

**Live, code.** Green placement can coexist with zero food, as intended. The separate shortage warning is useful. The player still has to infer the relationship between supply speed, scar yield and an occupied door. No ordinary deployment route or LOS forecast explains a stalled attack. Select a Pikeman. The attack tint includes diagonals such as (1,1) relative to it, but a reach-two melee strike must be cardinal. The radius also ignores map boundaries and blockers. This last discrepancy is code-derived. See `Map/IsoMapBattleUnitLayer.cs:106–133`, `Battlefield/BattleUnitPosition.cs:TilesWithinRadius`, `CombatWorld.Sight.cs:CanStrike`. The debug panel has decision text that normal playback lacks. The results card reports raw IDs like `archery-3` and aggregate kills without attribution or a normal-run end reason beyond the outcome. See `UI/BattlePlaybackUi.cs:232–271`.

### F8 · Medium · Standalone startup depends on the migration tree

**Test, code.** Copy the Debug-built `backpack-clash/` directory, including its generated assemblies, outside any parent containing `fixtures/godot`. Run the usual headless five-frame smoke. It returned 0 while logging `InvalidOperationException: Could not locate fixtures/godot/manifest.json` in `Main.cs:32,392–408`. The intact checkout starts normally. This demonstrates a packaging dependency and a weak smoke signal. A packaged PCK was not tested.

### F9 · Medium · Some closing assertions can be bypassed by normal quit

**Test, code.** Run each G12 close scenario. The process exits 0 without the final `[G12] save-failure` marker. `UI/RunSaveFailureCheck.cs:55–56,109–132,153–182` awaits frames after buttons that can quit through `Main.Menus.cs:139–175,235`. The post-quit assertions cannot be relied on. Independent file checks below found the expected durable data. The coverage gap concerns the test itself.

### F10 · High · Supplied rams oscillate despite a physical exit

**Sim.** Start seed 29. Place Farm (8,12,0) then Workshop (5,13,1). Fight the mirror and begin round 2. Prepare against the Cavalry round-2 starter with seed `mulberry32-1:1239778351`. Record occupied cells and decisions every tick. Three rams spawned, made zero attacks and never passed x=8. Defeat at tick 723. Ram 1 made 289 cell changes across six cells, including repeated (6,13) ↔ (6,14). All 1,449 collected player unit observations were escape or escape-charging. The diagnostics counted three excluded spawns, zero trapped ticks, zero missing forward routes and no atomic failures.

A four-neighbor breadth-first check on the initial physical mask, excluding building cells, reached neutral (21,3) from (4,15) in 35 steps via (1,13). [Trace and route](g14b/observations.txt) are at the end of the file. The route requires backtracking. This establishes physical access at deployment. Safe passage during combat remains uncertain. In `SandCombat/CombatWorld.Candidates.cs:90–139,184–207` escape tries permitted and then open steps, backward last. Previous-step demotion excludes escape. The trapped counter only observes an empty list of options. A loop with legal moves evades that metric. Preserve the local movement design while testing sustained failure to leave exclusion.

## Feature inventory

**C** = Complete and functional for the stated scope. **I** = Implemented but incomplete. **X** = Implemented but inaccessible through normal gameplay. **P** = Placeholder or nonfunctional for the indicated purpose. **M** = Planned but missing. A row can distinguish a working base mechanic from a separate absent effect. A C classification can rest on code and tests. The live sample is specified below.

| Status | Player-facing feature | Actual contract and evidence |
|---|---|---|
| C | Menu and run lifecycle | New, Continue, replacement confirmation, pause/resume, return, quit, retry and failed-save choices. New Run randomizes the seed. Post-cap restart derives another seed. `Main.Menus.cs`, `UI/RunMenu.cs`, `Sim/RunBootstrap.cs`. |
| C | World and HQ | Full-map v2, 21×21 city plus six neutral columns per side. 108–144 starting tiles, compact connected ownership, 6×6 grass HQ. Persistent geography, reflected opposing half, 54×21 battle. `Territory/Generate/FullMapGenerator.cs`, `Sim/ProceduralRunStart.cs`, `Battlefield/BattlefieldAssembly.cs`. |
| C | Camera and map controls | Isometric framing, middle drag, wheel zoom, WASD/arrows, reset, legend, tile picking, UI input guards and ownership overlays. `Map/IsoMapCamera.cs`, `IsoMapController.cs`, `UI/CityBuilderUi.cs`. |
| C | Land and clearing | Buy any edge-adjacent locked terrain permanently. Starts at 2g, +1 per 12 acquired, different from GDD 4/+2 per five. Stale price and neutral purchases rejected. Clear owned forest to grass for 5g. `Sim/TileLand.cs`, `LandCommandRunner.cs`. |
| X | Free land | UI counter and credit spending, escalation and grant helper work. Runs start at zero, reward count is zero and no normal grant path exists. `Sim/RunBootstrap.cs`, `TileLand.cs:GrantLandUnlocks`, `LandAcquisitionTests.cs`. |
| C | Terrain and LOS | Grass ordinary. Forest needs clearing, movement modifier 0.5, outgoing allowed, incoming/through rays blocked. Rock blocks construction, travel and rays. Water blocks construction/travel, allows rays. Ownership does not slow combat. Fertile and mineral buildable. `Terrain/ApprovedTerrainRules.cs`, `Battlefield/BattlefieldMovementValidation.cs`, `SandCombat/CombatWorld.Sight.cs`. |
| C | Fertile output | Capacity × (1 + 0.5 × fertile share of occupied cells). Independent of gold and scar yield. `Terrain/TerrainFootprint.cs`, `Food/FoodNetwork.cs:Build`. |
| X / M | Deposits and mining | Generic mineral requirement checks exist. Runtime construction passes no mine requirement and there is no Mine to buy. `Terrain/TerrainConstruction.cs`, `Sim/BattlePreparation.cs:RequirementsForBuilding`. |
| C | Unlimited building and placement | Fixed Economy, Military, Defense, Land toolbar. No random draft. Footprint ghost, costs, error text, irregular shapes, R rotation, rigid door, right-click cancel, Shift repeat and selection. Locked, overlapping, impassable and invalid initial exits rejected. `CityBuilder/CityBuilderInteraction.cs`, `Sim/GameplayCommands.cs`. |
| I | Reposition and management | Fresh moves free. Later moves/rotations cost ceil(20% of base price), fallback 4g. No safe recovery from F1. No-op fee F2. HQ immovable. |
| C / I | Specialization | Ten families each have three permanent branches. Purchase, stat replacement, same footprint/facing, identity, priority and scar retention work. Choice information and individual branch effects incomplete. `Sim/BuildingUpgrade.cs`, `GameplayCommands.cs:242–292`. |
| M | Further management | No sell, demolition/refund in the city, paid repair, general levels 1–3, global unlocks or ordinary route forecast. Sandbox removal does not sell a building. |
| C | Live gold ledger | Start 80g. Retain reserves, earn surviving pulses until destruction, gain loot from all destroyed enemy buildings with positive loot, then 12g stipend. Clamp to 0…1 billion. No food-mode upkeep. `BattleSession.cs:Pulse,FinishIfNeeded`, `Sim/GameplayCommands.Progression.cs:NextGold`. |
| M | Target economy | No fixed duration-independent economic payout, survivor/destroyed settlement split, specialist-only raid payout or guaranteed win premium. Live pulse income is prototype behavior. |
| C | Food network | Minimum occupied-cell Manhattan distance, no LOS requirement. Multiple providers, conserved fractional capacity, fair allocation within High → Normal → Low. Click counter, focus suppliers, inspect utilization, preview indirect changes, edit priorities free in Build. Destruction removes links and reallocates live. No stockpile. `Food/FoodAllocator.cs`, `FoodNetwork.cs`, `UI/CityBuilderUi.Food.cs`. |
| C | Production and denial | Food ratio scales timer speed down to zero. Friendly occupancy can block a door. Living military doors exclude enemies, including secondary cells. Shared protection persists until last owner dies. Melee may strike via door. Ready charge waits and retries even after starvation. Fractional overflow survives release. `CombatWorld.OutputProtection.cs`, `BattleSession.cs:Pulse,TrySpawn`, `MilitaryProductionStatus.cs`. |
| X | Alternate production | Prepaid batch queue, zero-demand support for self-sufficiency, v3 upkeep/missed pulses, multi-cell movement and attack helpers. All normal military entries have positive demand and spawn one single-cell fighter. `SpawnProtectionTests.cs`, `FoodIntegrationTests.cs`. |
| X | Production synergies | Debug → Synergy demo. Farm +1 military batch within 3, Barracks +2 Farm gold within 2, adjacent Wall ×1.5 economy pulse. Unique, strongest, additive and multiplicative policies, previews and removal recomputation. No normal rows. `Config/InfluenceDefinition.cs`, `Influence/BuildingInfluence.cs`, `CityBuilder/InfluenceDemo.cs`. |
| M | Broader synergies | No distinct-neighbor Market scaling, receiver combinations/thresholds, global counts, continuous unit auras or permanent unlocks. |
| C | Commitment and preparation | Freeze city, match privately, validate terrain, deployments and permanent routes before combat. Save encounter before reveal and attempt recording. Tactical structures can obstruct movement. `RunCoordinator.cs:31–62`, `Sim/BattlePreparation.cs`. |
| C / I | Autonomous movement | Directional masks, lanes, HQ attraction in enemy town, congestion, escape/fallback, temporary target suppression, simultaneous contests and atomic movement. Rebuild on destruction. Orientation issue F3. `SandCombat/CombatWorld.Candidates.cs`, `CombatWorld.Step.cs`, `SandMovement/`. |
| C | Attacks and deaths | Five orders, immediate reach before target rank/access/distance. Melee cardinal, ranged Euclidean with corner-aware rays. Towers after spawns before movement. Post-move strikes commit together. Unit cooldown progresses with an immediate target. `CombatWorld.Targets.cs`, `CombatWorld.Sight.cs`, `CombatWorld.Step.cs:ChooseStrikes,ApplyStrikes`. |
| I | Battle viewing | HP, timer, resources, food inspection, selection radii, movement and hit effects, pause, single step, 0.25/0.5/1/2/4/8×, Finish Battle, inspect/reopen results. Limited explanation in normal play, F7. `Battlefield/BattlePlaybackController.cs`, `UI/BattlePlaybackUi.cs`. |
| C | Outcome and scars | 50ms tick, 75s cap. Keep destruction wins, simultaneous destruction, timeout or armies gone draw. Draw counts as loss. Ten wins or three losses end run. Structures return at full HP. Eligible destroyed buildings scar until surviving a fight. Gold pulses floor to 75%, military earns 0.75 charge. `GameplayCommands.Progression.cs:ApplyFightResult`. |
| I / M | Progression and debrief | Round and final totals, kills, destruction, gold, loot, scars and inspection exist. No overtime, choice of boons/gold/land, persistent boon stacking, per-source damage/heal, efficiency or synergy-loss accounting. |
| C | Offline opponents | Six fixed legal traces × 12 rounds. Mixed 11, Infantry 1, Cavalry 3, Ranged 17, Defensive 69, Economy 16. Fresh recorded same round → scripted same round → recorded previous round, then deferred duplicates and mirror. Up to eight tries per pool/pass. Same-run excluded. `Snapshot/StarterOpponents.cs:FoodProfiles`, `Sim/OpponentProvider.cs`. |
| I / M | Match quality and AI | Sparse-pool fallback works. No record weighting, dynamic planning, adaptive budgets, AI campaigns, self-play or evolution. Source selection can be influenced through prior runs, F5. |
| C | Run persistence | One local slot, backup, previous boundary, phase checks, autosaves, interrupted combat replay, settled results restoration, retry and confirmed replacement. Camera, speed, selection and card state reset. `Saves/RunAutosave.cs`, `BattleReconstruction.cs`, `RunSaveStore.cs`. |
| I | Opponent archive | Content-addressed cities and separate pre-fight occurrences with origin, record, version, terrain, priorities, scars and rotation. No complete historical battle/outcome ledger or integrated portable import/export. `Snapshot/CitySnapshot.cs`, `SnapshotLibrary.cs`. |
| X | Developer tools | Debug seed/random maps, library filters, forced sources, selected snapshot, mirror preview, mask layers, hover diagnostics, temporary removal/reset, sandbox restart and return. Accessible by Debug, isolated from campaign progression. `Main.cs`, `UI/OpponentBrowser.cs`, `BattlefieldPreviewPanel.cs`. |
| M | Balance and deferred scope | No integrated balance editor, tournament runner, AI analytics or production UI overhaul. Deferred concepts include Granary reserves, new resources, traps, roads, factions/heroes, research, rarities, directional effects and online play. These are not release defects by default. |

## Building and unit functionality

Derived from [manifest](../../fixtures/godot/manifest.json) `configDocument.config`, [normal food configuration](../../src/BackpackClash.Simulation/Config/FoodRules.cs), [runtime production](../../src/BackpackClash.Simulation/SandCombat/BattleSession.cs) and [controlled duels](g14b/duels.csv). Each parent lists its gold price, HP and footprint. **+g** is the additional cost of any child. Child numbers are replacement HP. Time is nominal seconds. C means the described effect works. I marks a partial fantasy or design goal. P marks a missing role even when the structure can absorb damage. All non-HQ rows were exercised as purchases or upgrades. The 30 child definitions have zero direct shop price and require their parent.

| Parent | Base effect | +g | Branches and actual effects |
|---|---|---:|---|
| City Center / keep · 800 · 6×6 | C Fixed objective, no attack or pulse | — | No upgrade |
| Farm · 18g · 140 · 3×3 | C 6 gold/4s, food 6 radius 4 | 22 | C Plantation 150, 9/4s, food 9 r4. C Ranch 150, 7/3.5s, 8 r5. C Supply Depot 180, 5/5s, 6 r6. |
| Market · 22g · 130 · 3×3 | I 8/5s, food 2 r3, no diversity bonus | 26 | C Trading Post 140, 11/4.5s, 2 r4. C Treasury 200, 7/6s, 0 r0. C Merchant Guild 140, 10/5s, 2 r3. |
| Barracks · 28g · 220 · 9 cells | C Guard/3s, demand 4 | 32 | C Guardhouse 240, Guard/2.8s. C Raider Camp 200, Raider/3.2s. C Pikemen Camp 230, Pikeman/3s. |
| Archery Range · 30g · 200 · 3×4 | C Archer/3.5s, demand 4 | 34 | C Crossbowmen 210, Crossbow/3.6s. C Longbowmen 190, Longbow/3.8s. C Skirmishers 180, Skirmisher/3s. |
| Stables · 34g · 210 · 3×4 | C Light Cav/4s, demand 6 | 38 | C Heavy Cavalry 230, Heavy Cav/4.5s. C Light Cavalry 200, Light Cav/3.6s. C Mounted Archers 190, Horse Archer/4s. |
| Workshop · 36g · 240 · 9 cells | C Ram/6s, demand 6 | 40 | I Battering Ram 260, same Ram/6.5s. I Catapult 220, Catapult/7s, single hit. C Siege Ballista 230, Ballista/7.5s. |
| Tower · 26g · 280 · 11 cells | C 14 damage/1.2s, range 18 | 30 | C Archer Tower 280, 12/1s r21. C Cannon 300, 28/1.8s r15. C Mortar 260, 22/2.4s r24. All single target. |
| Magic Tower · 32g · 240 · 3×3 | C 16/1.5s r18 | 36 | I Frost Tower 240, 12/1.6s. I Flame Tower 240, 18/1.4s. I Lightning Tower 240, 30/2s. All r18. No slow, burn or chain. |
| Wall · 4g · 220 · 1×1 | C Obstruction, destructible cover, friendly towers shoot over it | — | No levels. Adjacent bonus exclusive to demo. |
| Academy · 28g · 180 · 9 cells | P 8s timer, no teaching, buff, gold, food or training | — | No branch |
| Smithy · 20g · 160 · 2×3 | P 6s timer, no smithing | 24 | P Armoury, Weaponsmith, Engineering Workshop each 170, 6s. No mitigation, weapon or siege bonus. |
| Temple · 24g · 200 · 3×3 | P 5s timer, no healing or buff | 28 | P Hospital, War Shrine, Sanctuary each 210, 5s. No heal, aura or attack. |

Keep, Wall and both tower families give no loot and cannot scar. Military buildings give 5g, support 6g, economic parents 8g and their upgrades 10g. All these latter families can scar. Each tower attacks the nearest eligible visible enemy unit using centroid range, one occupied ray origin, and a hard limit of three columns into neutral territory. No tower targets an enemy building. A longer radius does not enable cross-city fire.

### Unit matrix

Every unit can attack buildings. Speed is the movement budget earned per second before terrain and contention. **Reach / seek** gives strike and acquisition radii. **Hits** counts unit/structure strike events in 18 forward duels for the named production building, including overkill. These are exposure counts, not damage or win rates. Where two buildings train the same unit, the first is used here.

| Unit | Status | HP | Damage / seconds | Speed | Reach / seek | Order and implemented distinction | Hits |
|---|---|---:|---|---:|---|---|---:|
| Guard | C | 55 | 10 / 1 | 13.5 | 1 / 5 | Smash, melee, peels to units | 612 / 1007 |
| Pikeman | C | 60 | 11 / 1.1 | 12 | 2 / 5 | Smash, longer cardinal reach, no anti-cavalry multiplier | 566 / 977 |
| Raider | C | 40 | 9 / 0.9 | 16.5 | 1 / 5 | Loot, prioritizes lootable buildings, no exclusive payout | 367 / 907 |
| Archer | C | 35 | 8 / 1.2 | 12.6 | 6 / 11 | Hunt, ranged, local unit preference | 502 / 310 |
| Crossbow | C | 40 | 14 / 1.5 | 11.4 | 8 / 12 | Hunt, slower heavy shot | 462 / 517 |
| Longbow | C | 32 | 10 / 1.3 | 12 | 9 / 13 | Hunt, longer reach | 541 / 465 |
| Skirmisher | C | 30 | 7 / 1 | 15.6 | 3 / 5 | Loot, short ranged | 145 / 575 |
| Light Cav | C | 45 | 11 / 1 | 19.5 | 1 / 5 | Rush, forward pursuit bias, can peel | 212 / 490 |
| Heavy Cav | C | 70 | 14 / 1.2 | 16.5 | 1 / 5 | Smash, higher HP, no charge impact | 352 / 684 |
| Horse Archer | C | 38 | 8 / 1.1 | 18 | 6 / 11 | Hunt, fast, no independent kite action | 520 / 356 |
| Ram | C | 90 | 25 / 2 | 9.6 | 1 / 5 | Siege, melee, ignores units as targets | 0 / 134 |
| Catapult | I | 55 | 30 / 2.5 | 8.4 | 14 / 17 | Siege, structures only, no area damage | 0 / 97 |
| Ballista | C | 50 | 35 / 2.8 | 7.8 | 12 / 15 | Siege with unit peeling, single target | 80 / 43 |

**Missing abilities and content (M).** No Defend or Support order, armor/penetration, healing, charge, slow, splash, explicit counters, per-battle production limit or special status pipeline. No Homestead, Mine, Mercenary Camp, Training Grounds, Monument, distinct heavy infantry/swarm/berserker/flail, fire archer, raiding cavalry, siege tower or mercenary specialists. The prospective Fortress, Bombard, healing and other tower roles have no equivalent mechanical implementation just because a name is similar. See `Config/GameConfigModels.cs:7–54`, `SandCombat/CombatWorld.Targets.cs:11–20`, `CombatWorld.Step.cs:ApplyStrikes`, `Map/UnitVisuals.cs`. The current catalogue uses role for visual distinctions and order/peel/range for combat. No special AntiCav damage path was found.

## Rendered gameplay and UX

**Live.** Ran the Debug Main scene under Godot 4.6 .NET with real desktop mouse and keyboard input, software OpenGL, dummy audio, 1280×720 logical canvas and a dedicated data directory. No edited saves. The first run used an empty local history. The second started from the final card with the same library. Both sessions reached 0–3. I used normal playback, pause, Step, 2× and Finish Battle. I did not watch every tick at 1×.

| Session | Actions | Observed outcome |
|---|---|---|
| A · seed 1548642547 · R1 | Farm preview on forest rejected. Farm (4,4), buy the missing exit tile (11,11), Range (8,9). Green footprint but 0/4, capacity 6. Upgrade Farm to Ranch. | Manhattan gap 5 exceeded Farm radius 4. Ranch supplied 4/4 from capacity 8. 8g left. Defeat at 33.6s, 5 vs 11 spawns, scarred Range. 71 + 12 = 83g. |
| A · R2 | Reconfirm Range origin for 6g, specialize Longbowmen for 34g, clear forest (6,14) for 5g and place Magic Tower there for 32g. | Gold 6, scar retained and supply speed 100%. Defeat at 41.9s, 3 vs 16 spawns. Next balance 95g. |
| A · R3 | Upgrade Magic Tower to Frost for 36g. | Scripted defeat at 36.7s. 3 vs 9 spawns, final 141g, four buildings including HQ, 136 owned tiles. |
| B · seed 3885036859 | Restart reset gold to 80 and generated a new city. Commit with only HQ for three rounds. | All three opponents were recorded. Defeats at 35.0, 40.1, 40.1s. Enemy spawned 10, 7, 7. Balances 92, 104, 116g. One building and 108 tiles at the end. |

**Subjective assessment.** Reach versus capacity was the clearest decision. Buying a longer connection repaired a real shortage. Color changes and supplier names made the result legible. The downscaled city view made ownership, terrain and building silhouettes hard to separate. Several defenses and support structures look like colored floor tiles. Selecting a scarred building showed both 100% food speed and 75% yield. They describe different multipliers but still leave time to first spawn unclear. A player can commit with no force, learn nothing about the rival until combat, then see little explanation of why a lane failed. Keep the hidden opponent. Give players an own-city readiness forecast and link results to the buildings that produced them.

### Captured evidence

| Ordinary Main, desktop captures | Rendered FoodCheck, scripted seed 11 |
|---|---|
| [Economy and support cards](g14b/economy.jpg) | [Placement changes another building's speed](g14b/placement.png) |
| [Final results, session A](g14b/final.jpg) | [Selected Farm](g14b/farm.png) and [High priority preview](g14b/priority.png) |
| [Recorded opponent, session B](g14b/recorded.jpg) | [In-battle food inspection](g14b/battle.png) |

![Ranch, Longbowmen and Frost Tower run ending at three losses](g14b/final.jpg)

## Simulation evidence

The temporary .NET drivers were outside the repository. They referenced the unchanged Release simulation project. The evidence files contain outputs only. The experiments below are independent of normal save files and do not require modified balance.

### Full campaigns

[702 battle rows](g14b/runs.csv) cover 12 policies × seeds 1–16. Each campaign had a new `StarterOpponents.CreateLibrary` with `MemorySnapshotStore`. All 702 opponents were scripted. For each round use `RunBootstrap.CreateProceduralRun` at start, then shared build commands, `CommitCityCommand` with local provider and recorder, `RecordCommit`, `BeginBattleCommand`, `Combat.RunToCompletion`, exact result settlement, and next build until a cap. A second process produced byte-identical CSV. This checks the logged outcomes. Frame equality was tested separately in the regression suite.

Every round retry the **whole** order left to right, even if a prior round already bought the building. Skip impossible or unaffordable actions. A + entry upgrades the first matching parent. For placement, exclude occupied tiles and friendly exits from owned cells, sort origins by descending x then ascending y (rear uses ascending x), and take the first legal distinct rotation in catalogue rotation order. Reject zero-supply military additions when there is already a non-HQ building. No moving, clearing, expansion, priority changes or look-ahead. Layout column uses `kind@x.y.rotation` in placement order. Empty layout means HQ only. Pre-gold is after shopping. Post-gold includes settlement.

| Policy | Attempt order | Battles W/L/D | Won runs / 16 | Zero player spawns | Median seconds | Median final gold |
|---|---|---:|---:|---:|---:|---:|
| empty | Pass | 0/48/0 | 0 | 48 | 27.33 | 116 |
| cash | Market, Market, Farm | 0/48/0 | 0 | 48 | 31.28 | 324 |
| tower | Tower, Magic Tower, Tower | 0/44/4 | 0 | 48 | 39.18 | 29 |
| infantry | Farm, Barracks twice, +Guardhouse, +Pikemen Camp | 25/48/0 | 0 | 19 | 36.80 | 343.5 |
| archers | Farm, Range twice, +Longbowmen, +Crossbowmen | 4/47/1 | 0 | 33 | 32.60 | 204 |
| horses | Farm, Stables, +Heavy Cavalry, Farm, Stables | 7/48/0 | 0 | 33 | 34.10 | 294.5 |
| siege | Farm, Workshop, +Catapult, Farm, Workshop | 1/48/0 | 0 | 34 | 32.45 | 258 |
| ram | Same, +Battering Ram | 1/48/0 | 0 | 34 | 33.55 | 258 |
| mixed | Farm, Barracks, Range, +Plantation, +Guardhouse, +Longbowmen | 34/45/1 | 1 | 16 | 36.80 | 443 |
| rear | Same order, reverse origin preference | 42/43/0 | 2 | 17 | 37.40 | 539.5 |
| fort | Farm, Tower, Barracks, +Cannon, +Guardhouse | 11/46/2 | 0 | 29 | 37.25 | 221.5 |
| greed | Market, Farm, +Trading Post, Range, +Longbowmen, Barracks | 8/48/0 | 0 | 40 | 32.80 | 352.5 |

**Interpretation.** 133 wins, 561 losses and eight draws (seven timeouts, one simultaneous keep fall on mixed seed 16 R2). Three win caps and 189 loss caps. All 399 zero-spawn rows had zero opening demand, including 255 outside deliberate nonmilitary controls. The greedy placement policy often failed to fit a supplied force and could then fill space with more farms. These figures are a stress test of a rigid shopping order. They do not measure human win probability or establish unit dominance. Only 12 battles opened with partial supply. Opponent mix also depends on survival to later rounds.

The three winning runs used mixed seed 1 and rear seeds 1 and 11. Rear seed 11 finished 10–0 with Plantation, Guardhouse and Longbowmen. Mixed seed 1 instead ended with three Plantations, three Guardhouses and 1,545g. Rear seed 1 finished with 1,726g. Gold can cease to constrain that policy while land remains unexpanded. A useful next comparison should let the agent buy space and reserve deployment cells before spending on economy.

### Controlled comparisons

[756 paired rows](g14b/duels.csv) represent 1,512 battles. For every base and specialization except HQ, use the first three seeds starting at 1 that permit the forward placement rule above, a supplied military site where applicable and a scar-free build after a round-1 mirror. Place Farm first only for military families. Keep the base or specialize on round 2. Fight all six round-2 starter snapshots and reverse the locked city arguments to `BattlePreparation.PrepareBattle` with the same battle seed. Use `BattleSession` with diagnostics, inspect `Current.Attacks` after each tick, and run until complete. All sites and rotations are in the file as x.y.rotation. The outcome columns each describe the left side in that orientation. Diagnostics and attack counts describe the forward battle. No strategic decision agent or artificial gold grant was used.

- **Matched within families.** Guardhouse won 10/18, base Barracks 9, Pikemen 8 and Raider Camp 4. Crossbowmen won 4 versus base Range 1. Heavy Cavalry won 6 versus Stables 2. Different families fit different seeds. These small samples cannot rank the whole catalogue.
- **Siege.** Workshop, Battering Ram and Catapult each won 1/18, Siege Ballista 0/18 with one draw. Rams and catapults never hit a unit. Ballistas made 80 unit hits and 43 structure hits. This agrees with the peel flags. Poor siege outcomes combine slow cycles, layout, movement F10 and lack of an escort. Test screened siege before tuning damage.
- **Defense.** Tower, Archer Tower, Cannon and Mortar each failed to fire in 12/18 fights on their shared sites. Magic Tower fired in 17/18 on its different sites. All were defending without an army. Range alone cannot establish that a shot was possible given cover, timing and the neutral cap.
- **Movement.** Peak 20 living units. 144 excluded spawns across the forward battles. Zero atomic execution failures, safeguard activations or trapped ticks. Twenty fights produced player units but no player unit strikes. F10 shows why these counters alone cannot certify effective travel.
- **Symmetry.** 746/756 outcomes inverted correctly including six draw/draw pairs. Three win/win, one loss/loss and six decisive/draw mismatches. Reverse the perspective of the last outcome column before comparing winners. No random reroll was necessary for F3.

**Shortage control.** Seed 11, Barracks (7,3,2), Farm (4,4,0), Range (0,3,0), 4g left. Mirror and count player spawns through tick 600. Normal split 75%/75% gave 7 Guards and 6 Archers. Set Barracks High for 100%/50%, 9 and 4. Set it Low for 50%/100%, 4 and 8. Counts are for this interval and include clock rounding. Priority changes when units arrive without changing batch size. Destruction, pending spawns and blocked reload are covered separately in `FoodIntegrationTests.cs`, `SpawnProtectionTests.cs` and the rendered FoodCheck.

## Engineering assessment

| Impact | Assessment and consequence |
|---|---|
| Strength | Engine-independent simulation, validated config and shared commands make full runs and side reversals practical. Fixed ticks, explicit seeds, sorted ties and reconstruction from committed cities protect replay. The one-use commitment and exact result checks reject stale or duplicate payments. See `Sim/BattleCommitment.cs`, `GameplayCommands.Progression.cs`, `Saves/BattleReconstruction.cs`. |
| High · state validation | Preview, mutation, snapshot reconstruction and deployment each check different subsets. The gap can strand a player (F1). Move pricing repeats in evaluation and mutation. Land commands run through the same calculation twice on successful execution. Keep one authoritative legality and pricing result for paid transformations while preserving editable temporary layouts. |
| High · content changes | Runtime data spans a migration JSON file, inline food JSON, kind checks, hard-coded profile fingerprints and trace arrays. `StarterOpponents.Populate` returns no starters for an unrecognized fingerprint. A balance edit can therefore turn a fresh library into mirrors and make old saves incompatible. Test the playable package, starter population and save compatibility together for every content release. |
| Medium · presentation | `UI/CityBuilderUi.cs` is about 1,000 lines plus partials for food. It handles shop construction, selection, debug tools, preview and combat transitions. `Map/IsoMapController.cs` is about 600 lines. Food-specific description generation leaves unrelated shop cards blank. A role-independent stat description and shared inspection model would prevent another F4. |
| Medium · history | Snapshot occurrence keys include run and round. City content is deduplicated separately. `SnapshotLibrary.cs:38–69,78–109` reads each occurrence on startup and loads bodies on demand. Recording failure returns false with a warning. `RunCoordinator.cs:49–62` continues to battle. A write failure can leave a playable run without its opponent occurrence. No evidence of save loss in these tests. No unlimited-history timing or concurrent-writer guarantee. |
| Medium · frame cost | `RunAutosave.cs:Update,Save` synchronously serializes, rereads, validates and rotates files on changes and about every 1.5 playback seconds. `RunSaveStore.cs` flushes writes. Recovery replays to the saved tick. `BattlefieldBattleDriver.cs:FinishBattle` runs the remaining fight synchronously. Allocation measurements below justify profiling slow devices. No observed frame-time threshold breach is claimed. |
| Medium · scaling | Per-fighter pre/post target queries scan relevant rows and protected exits, then endpoints and LOS. `CombatWorld.Step.cs:Commit` builds execution state for accepted moves. Live destruction batches masks and supply efficiently. `FoodNetwork.cs` caches by state identity and reuses equivalent networks. Preserve those wins. Profile large real armies before changing deterministic order. |
| Low · obsolete paths | `GameplayCommands.EvaluateFacing` always rejects, making `ApplyFacing` unreachable through dispatch. `IsCoordinate(int)` always returns true. `SimulationHost.SmokeGridInBounds` has no tracked caller. Parcel market validators and v3 playback still serve compatibility. Separate obsolete command stubs from the tested fixture contract. |
| Low · inactive configuration | Standard combat ignores military upkeep under food, global melee reach in favor of per-unit range, generic neutral count in favor of full-map geometry and unit-size tuning for cell occupancy. Zero credits stay on the HUD. Support intervals do not map to an effect. `Config/GameConfigModels.cs`, `BattleSession.cs:EarnSpawnCycle,TrySpawn`, `CombatWorld.Sight.cs`. |

### Persistence and test confidence

One local slot under `user://saves`. Build changes autosave. Encounter capture precedes reveal. Active, backup and archived previous boundary serve different purposes. Damaged active can recover a validated backup. Incompatible or inaccessible active data does not silently revert to an older run. The archive is diagnostic. Opponents live separately under `user://opponents`. The current save embeds both cities and tick, so a change in library contents need not change the fight. Recovery cost grows with tick. Cross-version continuation requires compatible rules and data.

Meaningful coverage includes rotated footprints and output failures, generated maps, fixture masks and digests, fair allocation, 72 starter snapshots per supported profile family, rejected duplicate settlement, injected write failures, exact remaining replay frames and blocked production across reload. See `RigidRotationTests`, `CombatBattleFixtureTests`, `StarterReplayTests`, `RunRecoveryTests` and `SpawnProtectionTests`. The test assembly references the Godot project but runs without an engine process. G09 [documents](../migration/G09_SAND_COMBAT.md) corrected identity after frame 990 for seed 43 and invalid original deployment for seed 53. Its combat test uses a special frozen projection. These are explicit parity exceptions. The fixtures do not cover the full live v4 catalogue.

Missing gates include affordable escape after any accepted build sequence, mirrored winners across normal v4 layouts, detection of unproductive movement loops, proof of a distinct benefit for each purchase, post-exit save assertions, a shipped-data launch and long-history loading. UI geometry and scripted button checks cannot establish legibility or player understanding.

## Validation and performance

Linux x64 Debian 13, AMD EPYC 9V45 host, four CPU quota equivalents, SDK 8.0.428, Godot `4.6.stable.mono.official.89cea1439`. The preinstalled standard Godot did not provide the required .NET runtime. Used workspace-local official binaries. Build artifacts, drivers, save files and development dependencies are excluded from this PR.

| Check | Result |
|---|---|
| `dotnet build BackpackClash.sln -c Release` | Success, 20.35s including restore. 13 test-project warnings. CS8785 Godot script-path generator cannot see GodotProjectDir, 12 nullable warnings in BuildCommandsTests, BuildingVisualsTests, CityBuilderInteractionTests and RigidRotationTests. |
| `dotnet test BackpackClash.sln -c Release --no-build` | 457 passed, zero failed/skipped. Reported 14s. VSTest fell back to a temporary artifacts directory. |
| `dotnet build backpack-clash -c Debug` | Success, zero warnings/errors. Main headless five-frame smoke clean in the repo. See F8 for negative control. |
| G10–G14b Godot scenes | 14 launches each at 1280×720, 1600×900, 1920×1080, fixed 30fps. All exited 0 without logged engine errors. 33 emitted explicit check or checkpoint output. Nine close tests have caveat F9. |
| Isolated close rechecks | Nine further launches, each with a fresh data root. After process exit all three resolutions retained Build with Barracks and 52g on failed close, Build with added Farm and 34g on successful retry, Battle with both and tick 0 on failed battle close. File-state checks do not prove every dialog assertion executed. |
| Rendered | Main sessions A and B plus rendered `FoodCheck.tscn` at 1280×720. Mesa llvmpipe 25.0.7 Compatibility, V-Sync unsupported warning. No hardware FPS claim. |
| Prototype | Node 24.22.3, `npm ci --ignore-scripts`, `npm test` 1,243 passed and 12 skipped in 149.49s. `npm run build` succeeded with a large JS chunk warning. `npm run bench` and `npm run bench:procedural` each passed, 25.82s and 69.91s suite times. The latter includes 1,000 consecutive battles. No Phaser visual playtest. |

**Reproduction.** Build as above, substitute the Mono binary for `godot`. For each size set `BC_LAYOUT_VIEWPORT` and a fresh writable `XDG_DATA_HOME`. Use `godot --headless --path backpack-clash --fixed-fps 30 res://scenes/NAME.tscn`. Run UiLayoutCheck, BattlefieldPreviewLayoutCheck, RunProgressionCheck, OpponentLibraryCheck, InfluenceCheck and FoodCheck. Repeat OpponentLibraryCheck with `-- reload`. Use RunRecoveryCheck with `-- build`, `-- battle`, `-- results`, `-- continue` in order, then RunSaveFailureCheck with `-- close-build`, `-- close-build-retry`, `-- close-battle`. See [G12](../migration/G12_SAVE_RECOVERY.md). For rendered FoodCheck omit headless, supply `BC_FOOD_SCREENSHOTS` and use a graphics display. The first local scene batch collided with a file at the chosen data directory and aborted before startup. The table covers the rerun in valid directories. The desktop also required the authenticated X11 environment.

### Existing benchmarks

Ran the Release test command with `DOTNET_TieredCompilation=0`, separate `--filter FullyQualifiedName~NAME` and `--logger "console;verbosity=detailed"` for CombatBenchmarkTests, FoodBenchmarkTests and DensePlacementBenchmark. All six cases passed. These are CPU measurements. No suite here certifies a rendering budget.

| Prepared v3 battle | Ticks / simulated time | Replay off median | Replay on median | Peak units / mask rebuilds |
|---|---|---:|---:|---:|
| Mixed vs military, fixture 43 | 1,058 / 52.90s | 25.26 ms | 33.24 ms | 11 / 3 |
| Ranged vs defense, frozen projection 53 | 805 / 40.25s | 16.65 ms | 19.09 ms | 8 / 1 |

Seven measured after two warm-ups. Diagnostics enabled, no atomic failures or occupancy safeguards. Excludes field preparation. Food medians in µs per operation, seven samples, were early 9.677, dense 72-link 227.845, complete 24×48 637.883, fresh preview 299.393, cached 0.038, two deaths 85.123. Influence at 288 buildings took 0.86 ms median build and 22.63 ms for 2,000 previews. Synthetic loads are separate from regular play. For historical context only, the TS flow benchmark's early-small medians were 97.48/121.16 ms off/on and congestion-gate 379.58/1,049.70 ms. Workloads and rules differ.

### Additional v4 measurements

F3 forward Guardhouse battle, 1,439 ticks. Release, tiered compilation disabled, three warm-ups and 15 measurements with Stopwatch and current-thread allocated bytes. Memory stores only. Some background desktop and prototype work shared the machine. Maxima describe this sample only.

| Operation | Median ms | Max ms | Median allocated KiB |
|---|---:|---:|---:|
| Construct session from prepared field and finish | 42.051 | 49.914 | 10,444 |
| Same, read Current every tick | 48.033 | 55.059 | 14,310 |
| RunAutosave.Load at tick 1,200 | 40.488 | 46.641 | 14,942 |
| Create fresh library with 72 starters | 28.362 | 29.720 | 32,210 |
| Advance one tick and save changed checkpoint | 3.976 | 7.240 | 4,821 |

The allocation column includes short-lived objects and cannot establish retained memory. The save sample advances through consecutive ticks after 1,200. Full recovery includes validation and reconstruction. These operations merit profiling with a large history and real storage before moving work off-thread. No mobile, controller, audio, GPU, exported build, multi-process writer, long soak of the Godot UI or human balance study was performed. No gameplay, production, fixture or test code was changed.

## Recommended playable milestones

These are prioritized design and engineering recommendations. Each should end in a playable run with save/reload coverage and a version decision wherever outcomes change.

### 1. Immediate correction

1. **A city that can always continue (F1, F2).** A player can experiment with temporarily blocked exits, identify the problem before paying, and always undo or recover an invalid committed-building move without spending unavailable gold. Reconfirming an identical layout costs zero. Include recovery of existing stranded saves. Verify the seed-11 sequence through the next settled battle.
2. **Reliable deployment and fair contests (F10, F3, F7).** Give the player a pre-fight escape/route warning, let physically connected squads escape local loops and verify reversed encounters under a documented fairness rule. Accept against seed 29, seed 2 and a paired corpus including blocked and shared doors. Version changed combat outcomes and preserve old-recording isolation.
3. **An honest opening shop (F4).** Until each support family has a working identity, clearly isolate unfinished purchases from normal investment. Display actual production, range, target classes and upgrade deltas including regressions. Confirm a new player can compare Frost and Lightning and understand the same-unit Ram branch before committing.

### 2. Finish existing features

1. **A complete specialization run (G15).** Start with a playable economy, military, defense and support combination. Offer distinct permanent trade-offs, functioning local influence and explicit stacking, show before/after supply and cooldowns, remove lost effects live and explain them on the results screen. Verify every paid branch has a measurable use under normal rules.
2. **A meaningful local ladder (F5).** Continue retaining every city for research. Separate archive retention from matchup eligibility, blend viable starters with recordings, expose post-battle provenance and record both cities, outcome and rules for replay. A prior empty campaign should no longer dictate the next three matches. Test sparse, corrupted and upgraded pools.
3. **A portable, recoverable build (F8, F9).** Ship validated content with the game and test a standalone launch into a playable battle without the source tree. Verify close, retry and recovery from another process. Keep historical fixture loading separate. Profile save latency and resolve the test generator warning before treating smoke results as release evidence.

### 3. New features worth developing

1. **City-building rivals (G16).** Several legal planners purchase land, clear terrain, retain exits and prioritize food through the same command boundary. Let the player finish a run against varied, recorded strategies. Use paired sides and pinned pools for evaluation.
2. **A complete round economy and reward choice (G17, F6).** Decide pulse versus fixed payout and overtime together. Make a win offer a previewable land, gold or boon decision. Ensure fast and slow play, draw settlement and interrupted reward selection cannot duplicate payouts. Add repair or sell choices where they create a genuine alternative to waiting out scars.
3. **Replayable balance lab (G18).** Reopen a recorded matchup, compare both orientations, inspect movement loops and supplier loss, then run fixed-seed tournaments with denominators, action histories, cap rates and timing. Require a reproducible path from an outlier to its in-game replay.

### 4. Polish that can wait

**Readable battlefield and debrief (G19).** Improve silhouettes, territory contrast, dense badge collisions, keyboard hints, and end-card navigation. Replace opaque IDs with display names and map focus, distinguish landed hits from projected ranges, and preserve useful camera context. Verify at the three tested viewports plus smaller windows and with first-time players. Keep the decision-critical cost, exit and effect information in the earlier milestones.
