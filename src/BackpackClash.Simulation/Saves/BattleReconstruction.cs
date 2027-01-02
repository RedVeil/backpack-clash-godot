using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.Saves;

internal static class BattleReconstruction
{
    private static RunState BeforeSettlement(RunState run, SavedEncounter battle, CityState player) => run with
    {
        Phase = GameplayPhase.Committed, City = player, Round = battle.Round,
        FreeLandUnlocks = run.Settlement?.PriorCredits ?? run.FreeLandUnlocks,
        Wins = battle.Wins, Losses = battle.Losses, Over = false, EndReason = null, Settlement = null,
    };

    internal static void Validate(RunState run, SavedEncounter battle, SavedResult? result)
    {
        var settled = run.Phase == GameplayPhase.Settled;
        var source = battle.Opponent;
        if (battle.RunId != run.InstanceId || battle.Round != run.Round - (settled && !(run.Config.IsSnapshotRun && run.Over) ? 1 : 0)
            || battle.Wins < 0 || battle.Wins >= run.Config.WinsToEnd
            || battle.Losses < 0 || battle.Losses >= run.Config.LossesToEnd
            || battle.Round != battle.Wins + battle.Losses + 1
            || battle.Wins + (result?.Outcome == "win" ? 1 : 0) != run.Wins
            || battle.Losses + (result?.Outcome is "draw" or "loss" ? 1 : 0) != run.Losses
            || battle.Id != BattleCommitment.IdFor(run with { Round = battle.Round })
            || battle.BattleSeed != Mulberry32Rng.BattleSeed(run.Seed, battle.Round)
            || battle.RecordingKey != SnapshotOccurrence.KeyFor(run.InstanceId, battle.Round)
            || battle.Tick is < 0 or > ConfigLimits.MaxSimTicks || run.Phase == GameplayPhase.Committed && battle.Tick != 0
            || !Enum.IsDefined(source.Source) || source.Diagnostic is not { Length: <= 8192 }
            || source.Source == OpponentSource.Mirror && (source.ContentId != null || battle.Player.ContentId() != battle.Enemy.ContentId())
            || source.Source == OpponentSource.Recorded && source.ContentId == null
            || source.ContentId is { } id && (!run.Encountered.Contains(id) || id != battle.Enemy.ContentId()))
            throw new InvalidDataException("Invalid commitment, opponent or battle tick.");
        if (!settled && battle.Player.ContentId() != CitySnapshot.Capture(run.City, SnapshotRules.For(run.Config)).ContentId())
            throw new InvalidDataException("Committed city mismatch.");
    }

    internal static RunState Restore(RunState run, SavedEncounter battle)
    {
        var player = SnapshotReconstruction.Restore(battle.Player, run.Config, run.Prepared);
        var enemy = SnapshotReconstruction.Restore(battle.Enemy, run.Config, run.Prepared);
        if (BattlePreparation.PrepareBattle(player, enemy, run.Config, run.Prepared, battle.BattleSeed)
            is not BattlePreparationResult.Ok ok)
            throw new InvalidDataException("Cannot reconstruct the committed battlefield.");

        // Bind to G07's new clones. Keep the ordinary single-use phase and exact result guards.
        var committed = BeforeSettlement(run, battle, ok.Context.Cities[0]);
        var commitment = new BattleCommitment(committed, ok.Context, battle.Opponent);
        committed = committed with { Commitment = commitment };
        if (run.Phase == GameplayPhase.Committed) return committed;
        var active = ((CommandResult.Success)GameplayCommands.Execute(committed, new BeginBattleCommand())).Run;
        var combat = commitment.Combat;
        if (battle.Tick > combat.MaxTicks) throw new InvalidDataException("Battle tick exceeds duration.");
        while (combat.Tick < battle.Tick)
            if (!combat.AdvanceTick()) throw new InvalidDataException("Battle ended before checkpoint.");
        if (run.Phase == GameplayPhase.Battle) return active;

        ValidateSettlement(run, battle, commitment);
        if (!commitment.TryAdvance(GameplayPhase.Battle)) throw new InvalidDataException("Stale settlement.");
        return run with { Commitment = commitment };
    }

    // Recalculate on the pre-fight values only for comparison. Publish the saved ledger unchanged.
    internal static void ValidateSettlement(RunState run, SavedEncounter battle, BattleCommitment commitment)
    {
        var fight = commitment.Combat.Result ?? throw new InvalidDataException("Battle is incomplete.");
        var before = BeforeSettlement(run, battle, commitment.Prepared.Cities[0]);
        var expected = GameplayCommands.ApplyFightResult(before, fight);
        if (SnapshotJson.Write(expected.Settlement) != SnapshotJson.Write(run.Settlement)
            || run.Config.IsSnapshotRun && expected.FreeLandUnlocks != run.FreeLandUnlocks
            || SnapshotJson.Write(expected.City) != SnapshotJson.Write(run.City)
            || (expected.Wins, expected.Losses, expected.EndReason) != (run.Wins, run.Losses, run.EndReason))
            throw new InvalidDataException("Battle settlement mismatch.");
    }
}
