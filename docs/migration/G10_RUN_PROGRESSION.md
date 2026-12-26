# G10 — Integrated playable round loop and run progression

> [G12](G12_SAVE_RECOVERY.md) adds the start and pause menus and persistent runs. This page describes the original G10 milestone.

Run `res://scenes/Main.tscn` in Godot 4.6 .NET. The initial city uses the existing default procedural seed. Expand land and place buildings with the category shop. The HUD shows gold, round, wins, losses, caps and free land credits.

## Playing a round

1. Press **Fight** at the lower right. The city may consist of just the keep. Fix any reported placement or output error and try again. A failed launch leaves the current build intact.
2. Watch **Run battle**, adjust speed, pause and step, or use **Finish Battle**. Finishing runs the same session through the remaining ticks and clears transient effects. Neither Escape nor the sandbox shortcuts can leave a committed fight.
3. Completion settles the round once, even if it ends on tick zero. The result shows casualties, production totals, remaining gold, stipend, loot, updated record and scar changes. **Inspect battlefield** dismisses the card. **Show results** reopens it.
4. **Continue to next round** returns to the same city and camera with a fresh shop and cleared selection. At either configured cap the card also shows the final run result, rounds played, record, available gold, buildings and owned tiles. **Start new run** uses a new Mulberry32 seed and the normal run bootstrap.

**Debug → Preview battlefield** still offers a sandbox with mirror or procedural opposition, simulated removal, diagnostics, restart and exits to preview or city. It never acquires a run commitment. Its results cannot settle a round.

## Simulation contract

The reference is `RedVeil/backpack-clash` at `390d77e1672c2d4428c1c20a97e3fd40e81a805d`, particularly `src/sim/{run,commands,types,economy}.ts` and `src/game/{fightScene,fightContinue.test}.ts`.

| Shared command | Transition | Guard and effect |
|---|---|---|
| `CommitCity` | Build → Committed | Lock a candidate city. Select opposition and run G07 placement, output, terrain and routing checks before publishing a commitment. |
| `BeginBattle` | Committed → Battle | Require the current identity and prepared city. Use the single combat session bound to the commitment. |
| `ApplyBattleResult` | Battle → Settled | Require the matching ID and the exact completed G09 result. Apply resources, scars, counters and caps together. |
| `BeginBuildPhase` | Settled → Build | Reject finished runs. Clear settlement and commitment, refresh the catalogue and lock existing buildings. |

Both evaluation and execution go through `GameplayCommands`. The ID is the JSON tuple of run key, canonical run seed and round. The battle seed uses the existing `battle:{round}` derivation. A single-use transition guard rejects duplicate starts and settlements even from retained snapshots. A second combat session with the same seed cannot supply the result.

`RunCoordinator` connects the builder to playback. It publishes only a successful launch, settles on the first completed frame and ignores repeated or unrelated callbacks. The Godot layer presents the settled values. It never computes the reward. The existing G09 combat rules, development config and fixtures remain unchanged.

## Settlement and differences from the freeze

- Gold becomes `fight.PlayerEndGold + run.Config.Stipend + fight.Loot`. The combat balance already includes production and upkeep. The starting balance never enters the sum again.
- **A draw stays a draw in combat and counts as one loss in the run.** The frozen implementation left the loss counter unchanged. A draw can therefore end a run in defeat. A win increments wins and a defeat increments losses. The round advances once, including at the cap.
- The city retains its footprint cells, IDs, upgrades, rotations, outputs, terrain, ownership and remaining land credits. Full maps have no parcel market refresh. Existing buildings stay locked. New purchases remain unlocked until commitment.
- Combat destruction never removes a city building. Eligible destroyed buildings become or stay scarred. Eligible survivors recover. G09 applies the configured scar yield on subsequent pulses. Look for an amber crack and hover for the effect and recovery rule.
- The frozen scene settled on Continue. G10 settles before showing the card so inspection and continuation can use the updated record. Finished runs remain Settled and reject further building and combat commands.

## Moving buildings after commitment

A change to the occupied cells or military exit (including its direction) costs the configured move fee for a locked building. Zero-cost specializations use the existing 20g price basis. Confirming an identical layout costs nothing and leaves the saved city untouched.

The builder checks the proposed layout with the old footprint vacated. A locked building cannot move onto another exit or end a move with its own exit occupied, unowned or impassable. Fresh buildings can still temporarily obstruct deployment. The preview flags the affected exit and Fight requires all exits to be clear.

For older Build saves, select the affected military building or the locked building covering its exit. **Move (0g)** allows a legal correction. The waiver depends on the conflict among locked buildings and terrain, so placing a fresh wall over an exit cannot unlock a free relocation. Repairing the conflict restores normal pricing. This changes Build commands only. Save format, combat rules and recorded cities are unchanged.

## Verification

Run from the repository root with .NET 8 and a Godot .NET executable on PATH.

```bash
dotnet build BackpackClash.sln -c Release
dotnet test BackpackClash.sln -c Release --no-build
dotnet test BackpackClash.sln -c Release --no-build --filter FullyQualifiedName~RunProgressionTests
dotnet build backpack-clash/BackpackClash.csproj -c Release
dotnet build backpack-clash/BackpackClash.csproj -c Debug
for size in 1280x720 1600x900 1920x1080; do
  BC_LAYOUT_VIEWPORT=$size godot --headless --path backpack-clash --fixed-fps 30 res://scenes/RunProgressionCheck.tscn
done
```

The xUnit suite covers actual G09 results, including the seed 43 mixed battle, stale and foreign results, scar transitions, terrain and building persistence, both caps, playback equivalence and a deterministic full run. The Godot check sends mouse input through the real main scene, places a farm and barracks in successive rounds, watches accelerated playback, finishes later battles, inspects results, restarts after the cap and exercises debug restart and a keep-only fight. It checks control bounds, camera restoration, map identity and cleanup of combat and placement state.

## Limits

The development opponent is a local mirror. Symmetric cities often draw. `IOpponentProvider` selects a city before G07 clones both sides and reflects the opponent. Replacing selection requires no combat or settlement changes. Runs are in memory only. There is no matchmaking, network service, opponent storage, AI planning or save format.
