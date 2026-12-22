using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public sealed record CommitCityCommand(IOpponentProvider? Opponent = null, SnapshotLibrary? Recorder = null) : GameplayCommand;
public sealed record BeginBattleCommand : GameplayCommand;
public sealed record ApplyBattleResultCommand(string BattleId, BattleResult Fight) : GameplayCommand;
public sealed record BeginBuildPhaseCommand : GameplayCommand;

public static partial class GameplayCommands
{
    private static CommandPreview EvaluateCommit(RunState run, CommitCityCommand command, out OpponentMatch? battle)
    {
        battle = null;
        if (BuildClosed(run) is { } closed) return closed;

        if (run.Procedural.Battlefield.CombatRules != BattlefieldRulesValidation.SandMovementCombatRulesV3)
            return Rejection("unsupported-mode", "Run battles require sand movement v3.", new CommandQuote());

        // A retained Build value may be delivered again after the library has changed.
        if (command.Recorder?.AlreadyRecorded(run) == true) return StaleBattle();

        battle = (command.Opponent ?? new MirrorOpponentProvider()).SelectOpponent(MatchmakingContext.FromRun(run));
        if (battle.Result is BattlePreparationResult.Fail fail)
        {
            var issue = fail.Issues?.FirstOrDefault(i => i.Side == BattleSide.Player);
            var id = issue?.BuildingId ?? (fail.Side == BattleSide.Player ? fail.BuildingId : null);
            var quote = new CommandQuote
            {
                BuildingId = id,
                Footprint = id is null ? null : FindBuilding(run, id)?.Cells,
                Output = issue?.LocalCell is { } cell ? new FootprintCell(cell.X, cell.Y) : null,
            };
            var (code, message) = issue is null ? (fail.Code, fail.Message) : BuildingFacing.OutputProblem(issue.Issue);
            return Rejection(code, id is null ? message : $"{id} — {message}", quote);
        }
        return Legal(new CommandQuote { GoldDelta = 0 });
    }

    private static RunState Commit(RunState run, OpponentMatch match, SnapshotLibrary? recorder)
    {
        var battle = ((BattlePreparationResult.Ok)match.Result).Context;
        var committed = run with
        {
            City = battle.Cities[0],
            Phase = GameplayPhase.Committed,
            Commitment = new BattleCommitment(run, battle, match.Info),
            Encountered = match.Info.ContentId is { } id ? run.Encountered.Add(id) : run.Encountered,
        };
        recorder?.RecordCommit(committed);
        return committed;
    }

    private static CommandPreview StaleBattle() =>
        Rejection("stale-battle", "This is not the current battle.", new CommandQuote());

    private static CommandPreview EvaluateBattle(RunState run, ApplyBattleResultCommand? apply)
    {
        if (apply is not null && run.Phase == GameplayPhase.Settled)
            return Rejection("already-settled", "This battle has already been settled.", new CommandQuote());
        if (run.Over) return Rejection("run-complete", "The run is over.", new CommandQuote());
        if (run.Phase != (apply is null ? GameplayPhase.Committed : GameplayPhase.Battle))
            return Rejection("wrong-phase", "This battle action is unavailable now.", new CommandQuote());
        if (run.Commitment is not { } current || !current.IsCurrent(run)) return StaleBattle();
        if (apply is null) return Legal(new CommandQuote { GoldDelta = 0 });
        if (apply.BattleId != current.Id) return StaleBattle();
        if (current.Combat.Result is not { } result)
            return Rejection("incomplete-battle", "The battle is still in progress.", new CommandQuote());
        // A debug replay can have identical seed, battlefield and numbers. Require the exact result.
        if (!ReferenceEquals(result, apply.Fight)) return StaleBattle();
        return Legal(new CommandQuote { GoldDelta = NextGold(run, result) - run.City.Gold });
    }

    private static double NextGold(RunState run, BattleResult fight) =>
        fight.PlayerEndGold + run.Config.Stipend + fight.Loot;

    internal static RunState ApplyFightResult(RunState run, BattleResult fight)
    {
        var destroyed = fight.PlayerDestroyedIds.ToHashSet(StringComparer.Ordinal);
        var scarred = new List<string>();
        var recovered = new List<string>();
        var buildings = run.City.Buildings.Select(building =>
        {
            if (!run.Config.Buildings[building.Kind].Scars) return building;
            var damaged = destroyed.Contains(building.Id);
            if (damaged == building.Scarred) return building;
            (damaged ? scarred : recovered).Add(building.Id);
            return building with { Scarred = damaged };
        }).ToArray();

        // G10 intentionally charges a draw against the loss cap without changing G09's outcome.
        var wins = run.Wins + (fight.Outcome == "win" ? 1 : 0);
        var losses = run.Losses + (fight.Outcome is "loss" or "draw" ? 1 : 0);
        RunEnd? end = losses >= run.Config.LossesToEnd ? RunEnd.LossCap
            : wins >= run.Config.WinsToEnd ? RunEnd.WinCap : null;
        var gold = NextGold(run, fight);
        return run with
        {
            City = run.City with { Buildings = buildings, Gold = gold },
            Wins = wins, Losses = losses, Round = run.Round + 1,
            Over = end.HasValue, EndReason = end, Phase = GameplayPhase.Settled,
            Settlement = new RoundSettlement(run.Round, run.Config.Stipend, gold, scarred, recovered,
                TerritoryParcelGeometry.OwnedTiles(run.City.Territory).Count),
        };
    }

    private static CityState LockBuildings(CityState city) =>
        city with { Buildings = PlacementRuntime.LockAllBuildings(city.Buildings) };

    private static CommandPreview EvaluateBeginBuild(RunState run)
    {
        if (run.Over) return Rejection("run-complete", "The run is over.", new CommandQuote());
        return run.Phase != GameplayPhase.Settled
            ? Rejection("wrong-phase", "Settle the battle first.", new CommandQuote())
            : Legal(new CommandQuote { GoldDelta = 0 });
    }

    private static RunState BeginBuildPhase(RunState run) => run with
    {
        City = LockBuildings(run.City),
        Shop = ShopCatalog.CatalogueShop(run.Config),
        Phase = GameplayPhase.Build,
        Commitment = null,
        Settlement = null,
    };
}
