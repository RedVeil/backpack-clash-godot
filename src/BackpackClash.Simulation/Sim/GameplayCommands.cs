using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Sim;

public abstract record GameplayCommand;

public sealed record PlaceBuildingCommand(string Kind, int X, int Y, int Rot = 0, int Facing = 0) : GameplayCommand;

public sealed record MoveBuildingCommand(string BuildingId, int X, int Y, int Rot) : GameplayCommand;

public sealed record SetFoodPriorityCommand(string BuildingId, FoodPriority Priority) : GameplayCommand;

public sealed record SetOutputDirectionCommand(string BuildingId, int Facing) : GameplayCommand;

public sealed record UpgradeBuildingCommand(string BuildingId, string Into) : GameplayCommand;

public sealed record GameplayBuyTileCommand(int X, int Y, int ExpectedPrice) : GameplayCommand;

public sealed record GameplayClearTerrainCommand(int X, int Y) : GameplayCommand;

public sealed record BlockedExit(string Message, FootprintCell? Cell, int Facing);

public sealed record CommandPreview(
    bool Legal,
    string? Code,
    string? Message,
    double? GoldDelta,
    string? BuildingId,
    IReadOnlyList<FootprintCell>? Footprint,
    FootprintCell? Output)
{
    public BlockedExit? OutputWarning { get; init; }
}

public abstract record CommandResult
{
    public sealed record Success(RunState Run, CommandPreview Preview) : CommandResult;
    public sealed record Rejection(RunState Run, string Code, string Message, CommandPreview Preview) : CommandResult;
}

public static partial class GameplayCommands
{
    public static CommandPreview Evaluate(RunState run, GameplayCommand command) =>
        Evaluate(run, command, out _, out _);

    private static CommandPreview Evaluate(
        RunState run, GameplayCommand command, out OpponentMatch? battle, out CityState? movedCity)
    {
        battle = null;
        movedCity = null;
        var shape = ParameterIssue(command);
        if (shape is not null) return shape;
        return command switch
        {
            CommitCityCommand commit => EvaluateCommit(run, commit, out battle),
            BeginBattleCommand => EvaluateBattle(run, null),
            ApplyBattleResultCommand apply => EvaluateBattle(run, apply),
            BeginBuildPhaseCommand => EvaluateBeginBuild(run),
            GearCommand gear => EvaluateGear(run, gear, out movedCity),
            SellBuildingCommand sell => EvaluateSale(run, sell),
            PlaceBuildingCommand place => EvaluatePlace(run, place),
            MoveBuildingCommand move => EvaluateMove(run, move, out movedCity),
            SetFoodPriorityCommand priority => EvaluatePriority(run, priority),
            SetOutputDirectionCommand facing => EvaluateFacing(run, facing),
            UpgradeBuildingCommand upgrade => EvaluateUpgrade(run, upgrade),
            GameplayBuyTileCommand buy => EvaluateLand(run, new BuyTileLandCommand(buy.X, buy.Y, buy.ExpectedPrice)),
            GameplayClearTerrainCommand clear => EvaluateLand(run, new ClearTerrainLandCommand(clear.X, clear.Y)),
            _ => Rejection("wrong-phase", "The command was not recognized.", new CommandQuote()),
        };
    }

    public static CommandResult Execute(RunState run, GameplayCommand command)
    {
        var preview = Evaluate(run, command, out var battle, out var movedCity);
        if (!preview.Legal || preview.Code is not null)
        {
            return new CommandResult.Rejection(
                run,
                preview.Code ?? "wrong-phase",
                preview.Message ?? "The command was rejected.",
                preview);
        }
        // Old snapshots can survive in queued callbacks. Only one caller can claim each transition.
        if (command is BeginBattleCommand or ApplyBattleResultCommand &&
            !run.Commitment!.TryAdvance(run.Phase))
        {
            var stale = StaleBattle();
            return new CommandResult.Rejection(run, stale.Code!, stale.Message!, stale);
        }
        if (movedCity is not null)
            return new CommandResult.Success(ReferenceEquals(movedCity, run.City) ? run : run with { City = movedCity }, preview);
        return new CommandResult.Success(Apply(run, command, battle), preview);
    }

    private static RunState Apply(RunState run, GameplayCommand command, OpponentMatch? battle) => command switch
    {
        CommitCityCommand => Commit(run, battle!),
        BeginBattleCommand => run with { Phase = GameplayPhase.Battle },
        ApplyBattleResultCommand apply => ApplyFightResult(run, apply.Fight),
        BeginBuildPhaseCommand => BeginBuildPhase(run),
        SellBuildingCommand sell => Sell(run, sell),
        PlaceBuildingCommand place => ApplyPlace(run, place),
        SetFoodPriorityCommand change => run with
        {
            City = run.City with
            {
                Buildings = run.City.Buildings.Select(b =>
                    b.Id == change.BuildingId ? b with { Priority = change.Priority } : b).ToArray()
            }
        },
        SetOutputDirectionCommand facing => ApplyFacing(run, facing),
        UpgradeBuildingCommand upgrade => ApplyUpgrade(run, upgrade),
        GameplayBuyTileCommand buy => ApplyLand(run, new BuyTileLandCommand(buy.X, buy.Y, buy.ExpectedPrice)),
        GameplayClearTerrainCommand clear => ApplyLand(run, new ClearTerrainLandCommand(clear.X, clear.Y)),
        _ => run,
    };

    private static CommandPreview EvaluateLand(RunState run, LandCommand land)
    {
        var closed = BuildClosed(run);
        if (closed is not null) return closed;
        var param = LandCommandRunner.LandParameterIssue(land);
        if (param.Code is not null) return Rejection(param.Code, param.Message!, new CommandQuote());
        var outcome = LandCommandRunner.Run(run, land);
        if (outcome is LandCommandOutcome.Fail fail)
            return Rejection(fail.Code, fail.Message, CommandQuote.FromLand(fail.Quote));
        return Legal(CommandQuote.FromLand(((LandCommandOutcome.Ok)outcome).Quote));
    }

    private static RunState ApplyLand(RunState run, LandCommand land)
    {
        var outcome = LandCommandRunner.Run(run, land);
        if (outcome is not LandCommandOutcome.Ok ok)
            throw new InvalidOperationException("Land command was rejected after evaluate accepted it.");
        return ok.Run;
    }

    private static CommandPreview EvaluatePlace(RunState run, PlaceBuildingCommand command)
    {
        var closed = BuildClosed(run);
        if (closed is not null) return closed;
        if (!ShopCatalog.IsShopKind(run.Config, command.Kind) || run.Config.IsArmies && !run.Shop.Kinds.Contains(command.Kind))
            return Rejection("not-shop-kind", "Only shop buildings can be bought.", new CommandQuote());
        if (ShopCatalog.IsUnfinished(run.Config, command.Kind))
            return Rejection("unfinished", "Support effects are unavailable.", new CommandQuote());
        var facing = BuildingPlacement.FacingAt(
            run.Config.Buildings[command.Kind].Footprint, command.Rot, 0);
        var cost = PrototypeA.Armies.Price(run.Config, run.City, command.Kind);
        var cells = PlacementRuntime.CellsFor(run.Config, command.Kind, command.X, command.Y, command.Rot);
        var output = MilitaryOutput(run, command.Kind, command.X, command.Y, command.Rot, facing);
        var quote = new CommandQuote
        {
            GoldDelta = -cost,
            BuildingId = $"{command.Kind}-{run.City.NextId}",
            Footprint = cells,
            Output = output,
        };
        var door = DoorIssue(run, command.Kind, command.X, command.Y, command.Rot, facing);
        if (door is not null) return Rejection(door.Value.Code, door.Value.Message, quote);
        if (run.City.Gold < cost)
            return Rejection("insufficient-gold", "Not enough gold.", quote);
        var fit = FootprintRejection(run, command.Kind, quote);
        if (!fit.Legal) return fit;
        return WarnIfCovered(run, fit);
    }

    private static RunState ApplyPlace(RunState run, PlaceBuildingCommand command)
    {
        var placed = PlacementMutations.PlaceBuilding(
            run.City, command.Kind, command.X, command.Y, command.Rot, command.Facing, run.Prepared, run.Config);
        if (placed is not PlacementMutationResult.Ok ok)
            throw new InvalidOperationException($"placeBuilding rejected a command evaluate accepted: {((PlacementMutationResult.Fail)placed).Reason}");
        return run with { City = ok.City };
    }

    private static CommandPreview WarnIfCovered(RunState run, CommandPreview preview)
    {
        if (PlacementRuntime.CoveredOutput(run, preview.BuildingId!, preview.Footprint!) is not { } covered)
            return preview;
        var label = run.Config.Buildings[covered.Building.Kind].Label;
        var message = $"Blocks {label} exit at ({covered.Cell.X}, {covered.Cell.Y}).";
        return preview with { OutputWarning = new(message, covered.Cell, covered.Facing) };
    }

    private static CommandPreview EvaluateMove(RunState run, MoveBuildingCommand command, out CityState? movedCity)
    {
        movedCity = null;
        if (BuildClosed(run) is { } closed) return closed;
        var current = FindBuilding(run, command.BuildingId);
        if (current is null)
            return Rejection("unknown-building", $"No building has id {command.BuildingId}.", new CommandQuote());

        var next = PlacedBuilding.Make(run.Config, current.Kind, current.Id, command.X, command.Y, command.Rot,
            current.Facing, current.Scarred, current.Locked, current.Priority);
        var military = BuildingCatalog.IsMilitaryKind(run.Config, current.Kind);
        var output = military ? BuildingFacing.ResolvedOutput(next, run.Config) : null;
        var unchanged = SameCells(current.Cells, next.Cells) &&
            (!run.Config.IsClash || current.Kind != "academy" || current.Rot == next.Rot) &&
            (!military || BuildingFacing.ResolvedOutput(current, run.Config) == output);
        var fee = unchanged ? 0 : PlacementRuntime.MoveFee(run, current);
        var quote = new CommandQuote
        {
            GoldDelta = -fee,
            BuildingId = current.Id,
            Footprint = next.Cells,
            Output = output?.Cell,
        };
        if (BuildingCatalog.IsHeadquartersKind(current.Kind))
            return Rejection("immovable", "The headquarters cannot be moved.", quote);
        var fit = unchanged ? Legal(quote) : FootprintRejection(run, current.Kind, quote, current.Id);
        if (!fit.Legal) return fit;

        // Vacate the source before checking its exit. Check only affected doors so legacy
        // saves with multiple blocked exits can be repaired one building at a time.
        var candidate = unchanged ? run.City : run.City with
        {
            Buildings = run.City.Buildings.Select(b => b.Id == current.Id ? next : b).ToArray(),
            Gold = run.City.Gold - fee,
        };
        if (military && BuildingFacing.FacingIssue(candidate, next, next.Facing, run.Prepared, run.Config) is { } issue)
        {
            var problem = BuildingFacing.OutputProblem(issue);
            if (current.Locked && !unchanged) return Rejection(problem.Code, problem.Message, quote);
            fit = fit with { OutputWarning = new(problem.Message, output?.Cell, next.Facing) };
        }
        else
        {
            fit = WarnIfCovered(run, fit);
            if (current.Locked && !unchanged && fit.OutputWarning is { } warning)
                return fit with { Legal = false, Code = "output-blocked", Message = warning.Message };
        }
        if (run.City.Gold < fee)
            return Rejection("insufficient-gold", "Not enough gold.", quote);
        movedCity = candidate;
        return fit;
    }

    private static CommandPreview EvaluatePriority(RunState run, SetFoodPriorityCommand command)
    {
        if (BuildClosed(run) is { } closed) return closed;
        var building = FindBuilding(run, command.BuildingId);
        if (building == null) return Rejection("unknown-building", "Unknown building.", new CommandQuote());
        var quote = new CommandQuote { BuildingId = building.Id, GoldDelta = 0, Footprint = building.Cells };
        if (run.Config.Food?.Demands.ContainsKey(building.Kind) != true)
            return Rejection("not-consumer", "Only military food consumers have priorities.", quote);
        if (!Enum.IsDefined(command.Priority))
            return Rejection("invalid-priority", "Unknown food priority.", quote);
        return Legal(quote);
    }

    private static CommandPreview EvaluateFacing(RunState run, SetOutputDirectionCommand command)
    {
        var closed = BuildClosed(run);
        if (closed is not null) return closed;
        var current = FindBuilding(run, command.BuildingId);
        if (current is null)
            return Rejection("unknown-building", $"No building has id {command.BuildingId}.", new CommandQuote());
        var quote = new CommandQuote
        {
            GoldDelta = 0,
            BuildingId = current.Id,
            Footprint = current.Cells,
            Output = BuildingFacing.AuthoredOutput(current, run.Config)?.Cell
                       ?? BuildingFacing.OutputCell(current.Cells, command.Facing),
        };
        if (!BuildingCatalog.IsMilitaryKind(run.Config, current.Kind))
            return Rejection("not-military", "Only military buildings have an output direction.", quote);
        return Rejection(
            "output-direction-fixed",
            "Rotate the building to change its output direction.",
            quote);
    }

    private static RunState ApplyFacing(RunState run, SetOutputDirectionCommand command)
    {
        var next = PlacementMutations.SetFacing(run.City, command.BuildingId, command.Facing)
                   ?? throw new InvalidOperationException("setFacing rejected a command evaluate accepted.");
        return run with { City = next };
    }

    private static CommandPreview EvaluateUpgrade(RunState run, UpgradeBuildingCommand command)
    {
        var closed = BuildClosed(run);
        if (closed is not null) return closed;
        var current = FindBuilding(run, command.BuildingId);
        if (current is null)
            return Rejection("unknown-building", $"No building has id {command.BuildingId}.", new CommandQuote());
        if (ShopCatalog.IsUnfinished(run.Config, current.Kind) || ShopCatalog.IsUnfinished(run.Config, command.Into))
            return Rejection("unfinished", "Support effects are unavailable.", new CommandQuote());
        var option = PrototypeA.Armies.Options(run.Config, run.City, current.Kind)
            .FirstOrDefault(row => row.Into == command.Into);
        var output = MilitaryOutputCells(run, current.Kind, current.Cells, current.Rot, current.Facing);
        if (option is null)
            return Rejection("unknown-upgrade", "That building cannot specialize into that kind.", new CommandQuote
            {
                BuildingId = current.Id,
                Footprint = current.Cells,
                Output = output,
            });
        var quote = new CommandQuote
        {
            GoldDelta = -option.Cost,
            BuildingId = current.Id,
            Footprint = current.Cells,
            Output = output,
        };
        var intoCells = PlacementRuntime.CellsFor(run.Config, option.Into, current.X, current.Y, current.Rot);
        var sameFootprint = SameCells(intoCells, current.Cells)
                            && BuildingPlacement.FacingAt(
                                run.Config.Buildings[option.Into].Footprint, current.Rot, current.Facing)
                            == current.Facing;
        if (!sameFootprint)
            return Rejection(
                "footprint-changed",
                "A specialization keeps the footprint of the building it replaces.",
                quote);
        if (run.City.Territory.Map is not null)
        {
            var block = LandCheck.ConstructionBlock(run.City.Territory, option.Into, current.Cells, run.Prepared, run.Config);
            if (block is not null)
                return Rejection(block, LandCheck.LandBlockMessage(block), quote);
        }
        if (run.City.Gold < option.Cost)
            return Rejection("insufficient-gold", "Not enough gold.", quote);
        return Legal(quote);
    }

    private static RunState ApplyUpgrade(RunState run, UpgradeBuildingCommand command)
    {
        var next = BuildingUpgrade.UpgradeBuilding(run.City, command.BuildingId, command.Into, run.Config)
                   ?? throw new InvalidOperationException("upgradeBuilding rejected a command evaluate accepted.");
        return run with { City = next with { Kit = next.Kit?.Release(command.BuildingId, command.Into, run.Config) } };
    }

    private static CommandPreview FootprintRejection(
        RunState run,
        string kind,
        CommandQuote quote,
        string? ignoreId = null)
    {
        var blocked = PlacementRuntime.FootprintIssueCells(
            run.City.Buildings, run.City.Territory, kind, quote.Footprint!, run.Prepared, run.Config, ignoreId);
        if (blocked == "bounds")
            return Rejection("out-of-bounds", "The footprint is out of bounds.", quote);
        if (blocked == "overlap")
            return Rejection("overlap", "The footprint overlaps another building.", quote);
        if (blocked is not null)
            return Rejection(blocked, LandCheck.LandBlockMessage(blocked), quote);
        return Legal(quote);
    }

    private static (string Code, string Message)? DoorIssue(
        RunState run,
        string kind,
        int originX,
        int originY,
        int rot,
        int facing)
    {
        if (!BuildingCatalog.IsMilitaryKind(run.Config, kind)) return null;
        var probe = PreviewBuilding(run, kind, originX, originY, rot, facing);
        var issue = BuildingFacing.FacingIssue(run.City, probe, probe.Facing, run.Prepared, run.Config);
        return issue is null ? null : BuildingFacing.OutputProblem(issue);
    }

    private static FootprintCell? MilitaryOutput(
        RunState run,
        string kind,
        int originX,
        int originY,
        int rot,
        int facing)
    {
        if (!BuildingCatalog.IsMilitaryKind(run.Config, kind)) return null;
        return BuildingFacing.BuildingOutput(PreviewBuilding(run, kind, originX, originY, rot, facing), run.Config);
    }

    private static FootprintCell? MilitaryOutputCells(
        RunState run,
        string kind,
        IReadOnlyList<FootprintCell> cells,
        int rot,
        int facing)
    {
        if (!BuildingCatalog.IsMilitaryKind(run.Config, kind)) return null;
        var box = BuildingPlacement.FootprintBounds(cells);
        var probe = new PlacedBuilding(
            "preview", kind, box.X, box.Y, box.W, box.H, rot, facing, cells, false, false);
        return BuildingFacing.BuildingOutput(probe, run.Config);
    }

    private static PlacedBuilding PreviewBuilding(
        RunState run,
        string kind,
        int originX,
        int originY,
        int rot,
        int facing) =>
        PlacedBuilding.Make(run.Config, kind, "preview", originX, originY, rot, facing);

    private static bool SameCells(IReadOnlyList<FootprintCell> a, IReadOnlyList<FootprintCell> b) =>
        a.Count == b.Count && a.Zip(b).All(pair => pair.First.X == pair.Second.X && pair.First.Y == pair.Second.Y);

    private static PlacedBuilding? FindBuilding(RunState run, string id) =>
        run.City.Buildings.FirstOrDefault(b => b.Id == id);

    private static CommandPreview? ParameterIssue(GameplayCommand command)
    {
        switch (command)
        {
            case PlaceBuildingCommand place:
                if (!IsCoordinate(place.X) || !IsCoordinate(place.Y))
                    return Rejection("invalid-coordinate", "Coordinates must be integers.", new CommandQuote());
                if (!IsRotation(place.Rot))
                    return Rejection("invalid-rotation", "Rotation must be 0, 1, 2, or 3.", new CommandQuote());
                if (!IsFacing(place.Facing))
                    return Rejection("invalid-facing", "Facing must be 0, 1, 2, or 3.", new CommandQuote());
                break;
            case MoveBuildingCommand move:
                if (!IsCoordinate(move.X) || !IsCoordinate(move.Y))
                    return Rejection("invalid-coordinate", "Coordinates must be integers.", new CommandQuote());
                if (!IsRotation(move.Rot))
                    return Rejection("invalid-rotation", "Rotation must be 0, 1, 2, or 3.", new CommandQuote());
                break;
            case SetOutputDirectionCommand facing:
                if (!IsFacing(facing.Facing))
                    return Rejection("invalid-facing", "Facing must be 0, 1, 2, or 3.", new CommandQuote());
                break;
            case GameplayBuyTileCommand buy:
                if (!IsCoordinate(buy.X) || !IsCoordinate(buy.Y))
                    return Rejection("invalid-coordinate", "Coordinates must be integers.", new CommandQuote());
                if (buy.ExpectedPrice < 0)
                    return Rejection("invalid-price", "The expected price must be a non-negative integer.", new CommandQuote());
                break;
            case GameplayClearTerrainCommand clear:
                if (!IsCoordinate(clear.X) || !IsCoordinate(clear.Y))
                    return Rejection("invalid-coordinate", "Coordinates must be integers.", new CommandQuote());
                break;
        }
        return null;
    }

    private static CommandPreview? BuildClosed(RunState run)
    {
        if (run.Over) return Rejection("run-complete", "The run is over.", new CommandQuote());
        if (run.Phase != GameplayPhase.Build)
            return Rejection("wrong-phase", $"That action is not available during {run.Phase.ToString().ToLowerInvariant()}.", new CommandQuote());
        return null;
    }

    private static bool IsCoordinate(int value) => true;

    private static bool IsRotation(int value) => value is >= 0 and <= 3;

    private static bool IsFacing(int value) => value is >= 0 and <= 3;

    private static CommandPreview Rejection(string code, string message, CommandQuote quote) =>
        new(false, code, message, quote.GoldDelta, quote.BuildingId, quote.Footprint, quote.Output);

    private static CommandPreview Legal(CommandQuote quote) =>
        new(true, null, null, quote.GoldDelta, quote.BuildingId, quote.Footprint, quote.Output);

    private sealed class CommandQuote
    {
        public double? GoldDelta { get; init; }
        public string? BuildingId { get; init; }
        public IReadOnlyList<FootprintCell>? Footprint { get; init; }
        public FootprintCell? Output { get; init; }

        public static CommandQuote FromLand(LandQuote quote) => new()
        {
            GoldDelta = quote.GoldDelta,
            Footprint = quote.Footprint,
        };
    }
}
