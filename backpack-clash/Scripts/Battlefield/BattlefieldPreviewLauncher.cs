using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Battlefield;

public abstract record BattlefieldPreviewPrepareResult
{
    public sealed record Ok(BattlefieldPreviewSession Session) : BattlefieldPreviewPrepareResult;

    public sealed record Fail(
        string Code,
        string Message,
        IReadOnlyList<string>? Details = null) : BattlefieldPreviewPrepareResult
    {
        public string ToReadableMessage()
        {
            if (Details is not { Count: > 0 })
                return $"Battlefield preview failed ({Code}): {Message}";
            return $"Battlefield preview failed ({Code}): {Message}\n{string.Join("\n", Details)}";
        }
    }
}

/// <summary>Builds a preview-only prepared battlefield from the live player city without mutating it.</summary>
public static class BattlefieldPreviewLauncher
{
    public const string OpponentSeedLabel = "battlefield-preview:opponent";

    public static BattlefieldPreviewPrepareResult Prepare(RunState liveRun, bool mirrorMatch)
    {
        try
        {
            CityState opponent;
            if (mirrorMatch)
            {
                opponent = liveRun.City;
            }
            else
            {
                var opponentSeed = Mulberry32Rng.DeriveSeed(liveRun.Seed, OpponentSeedLabel);
                opponent = ProceduralRunStart.CreateCity(
                    liveRun.Config,
                    liveRun.Prepared,
                    opponentSeed).City;
            }

            var battleSeed = Mulberry32Rng.BattleSeed(liveRun.Seed, liveRun.Round);
            var result = BattlePreparation.PrepareBattle(
                liveRun.City,
                opponent,
                liveRun.Config,
                liveRun.Prepared,
                battleSeed);
            return result switch
            {
                BattlePreparationResult.Ok ok =>
                    new BattlefieldPreviewPrepareResult.Ok(new BattlefieldPreviewSession(ok.Context)),
                BattlePreparationResult.Fail fail => FromFailure(fail),
                _ => new BattlefieldPreviewPrepareResult.Fail(
                    "preparation-failed",
                    "Battle preparation returned an unknown result."),
            };
        }
        catch (Exception ex)
        {
            return new BattlefieldPreviewPrepareResult.Fail(
                "preview-exception",
                $"Unable to prepare battlefield: {ex.Message}");
        }
    }

    public static BattlefieldPreviewPrepareResult FromFailure(BattlePreparationResult.Fail fail)
    {
        var details = new List<string>();
        if (fail.Side is { } side)
            details.Add($"Side: {SideLabel(side)}");
        if (fail.BuildingId is not null)
            details.Add($"Building: {fail.BuildingId}");
        if (fail.Cell is { } failCell)
            details.Add($"World cell: ({failCell.X}, {failCell.Y})");
        if (fail.AssemblyCause is not null)
            details.Add($"Assembly: {fail.AssemblyCause.Message}");
        if (fail.Issues is { Count: > 0 })
        {
            foreach (var issue in fail.Issues)
            {
                var cellText = issue.WorldCell is { } world ? $" at ({world.X}, {world.Y})" : "";
                details.Add($"{SideLabel(issue.Side)} building {issue.BuildingId}: {issue.Issue}{cellText}");
            }
        }

        if (fail.HeadquartersWithoutApproach is { Count: > 0 })
            details.Add(
                $"Headquarters without approach: {string.Join(", ", fail.HeadquartersWithoutApproach.Select(SideLabel))}");
        if (fail.RouteCause is not null)
            details.Add($"Route inspection: {fail.RouteCause.Message}");

        return new BattlefieldPreviewPrepareResult.Fail(fail.Code, fail.Message, details);
    }

    private static string SideLabel(BattleSide side) =>
        side == BattleSide.Player ? "Player" : "Enemy";
}

/// <summary>Preview mode state machine. Exiting clears the preview without touching the live run.</summary>
public sealed class BattlefieldPreviewState
{
    public BattlefieldPreviewSession? Session { get; private set; }
    public bool IsActive => Session is not null;

    public BattlefieldPreviewPrepareResult Enter(RunState liveRun, bool mirrorMatch)
    {
        var result = BattlefieldPreviewLauncher.Prepare(liveRun, mirrorMatch);
        if (result is BattlefieldPreviewPrepareResult.Ok ok)
            Session = ok.Session;
        return result;
    }

    public void Exit() => Session = null;
}
