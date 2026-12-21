using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.CityBuilder;

public enum CityInteractionMode
{
    Idle,
    PlaceBuilding,
    MoveBuilding,
    BuyLand,
    ClearTerrain,
}

public sealed class CityBuilderInteraction
{
    public RunState Run { get; private set; }
    public CityInteractionMode Mode { get; private set; } = CityInteractionMode.Idle;
    public ShopToolbarCategory SelectedCategory { get; private set; } = ShopToolbarCategory.Economy;
    public string? SelectedBuildingId { get; private set; }
    public string? PlacementKind { get; private set; }
    public int PlacementRotation { get; private set; }
    public int PlacementFacing { get; private set; }
    public int? HoverX { get; private set; }
    public int? HoverY { get; private set; }
    public CommandPreview? ActivePreview { get; private set; }
    public int PreviewRevision { get; private set; }
    public int RunRevision { get; private set; }

    public string? ActiveRejection => ActivePreview is { Legal: false } p ? p.Message : null;

    public CityBuilderInteraction(RunState run) => Run = run;

    public void ResetRun(RunState run)
    {
        Run = run;
        RunRevision++;
        CancelModes(keepSelection: false);
    }


    public void SelectCategory(ShopToolbarCategory category)
    {
        if (category != SelectedCategory)
            CancelModes(keepSelection: false);
        SelectedCategory = category;
        InvalidatePreview();
    }

    public void SelectBuilding(string? buildingId)
    {
        SelectedBuildingId = buildingId;
        if (Mode is CityInteractionMode.MoveBuilding or CityInteractionMode.PlaceBuilding)
            CancelModes(keepSelection: true);
        InvalidatePreview();
    }

    public void BeginPlace(string kind)
    {
        if (!ShopCatalog.IsShopKind(Run.Config, kind)) return;
        SelectedBuildingId = null;
        PlacementKind = kind;
        PlacementRotation = 0;
        PlacementFacing = 0;
        Mode = CityInteractionMode.PlaceBuilding;
        InvalidatePreview();
    }

    public void BeginMove(string buildingId)
    {
        var building = FindBuilding(buildingId);
        if (building is null || BuildingCatalog.IsHeadquartersKind(building.Kind)) return;
        SelectedBuildingId = buildingId;
        PlacementKind = building.Kind;
        PlacementRotation = building.Rot;
        PlacementFacing = building.Facing;
        Mode = CityInteractionMode.MoveBuilding;
        InvalidatePreview();
    }

    public void BeginBuyLand() => EnterLandMode(CityInteractionMode.BuyLand);

    public void BeginClearTerrain() => EnterLandMode(CityInteractionMode.ClearTerrain);

    private void EnterLandMode(CityInteractionMode mode)
    {
        PlacementKind = null;
        SelectedBuildingId = null;
        Mode = mode;
        InvalidatePreview();
    }

    public void CancelModes(bool keepSelection = false)
    {
        Mode = CityInteractionMode.Idle;
        PlacementKind = null;
        PlacementRotation = 0;
        PlacementFacing = 0;
        if (!keepSelection) SelectedBuildingId = null;
        InvalidatePreview();
    }

    public void RotatePlacement()
    {
        if (Mode is not (CityInteractionMode.PlaceBuilding or CityInteractionMode.MoveBuilding)) return;
        PlacementRotation = (PlacementRotation + 1) % 4;
        ForcePreviewRefresh();
    }

    public void CycleOutputFacing()
    {
        if (Mode != CityInteractionMode.PlaceBuilding) return;
        if (PlacementKind is null || !CanConfigureOutput(PlacementKind)) return;
        PlacementFacing = (PlacementFacing + 1) % 4;
        ForcePreviewRefresh();
    }

    public bool CanConfigureOutput(string kind) =>
        BuildingCatalog.IsMilitaryKind(Run.Config, kind)
        && !BuildingCatalog.HasAuthoredOutput(Run.Config, kind);

    public bool CanConfigureOutputWhileSelected()
    {
        if (Mode != CityInteractionMode.Idle || SelectedBuildingId is null) return false;
        var building = FindBuilding(SelectedBuildingId);
        return building is not null && CanConfigureOutput(building.Kind);
    }

    public bool SetOutputFacing(int facing)
    {
        if (facing is < 0 or > 3) return false;
        if (Mode == CityInteractionMode.Idle && SelectedBuildingId is not null)
        {
            var building = FindBuilding(SelectedBuildingId);
            if (building is null || !CanConfigureOutput(building.Kind)) return false;
            var preview = GameplayCommands.Evaluate(Run, new SetOutputDirectionCommand(building.Id, facing));
            if (!preview.Legal) return false;
            Run = ApplySuccess(GameplayCommands.Execute(Run, new SetOutputDirectionCommand(building.Id, facing)));
            RunRevision++;
            InvalidatePreview();
            return true;
        }

        if (Mode == CityInteractionMode.PlaceBuilding && PlacementKind is not null && CanConfigureOutput(PlacementKind))
        {
            PlacementFacing = facing;
            ForcePreviewRefresh();
            return true;
        }

        return false;
    }

    public bool SetHover(int? x, int? y)
    {
        if (HoverX == x && HoverY == y) return false;
        HoverX = x;
        HoverY = y;
        RecalculatePreview();
        return true;
    }

    public string? HoverCostSummary()
    {
        if (Mode == CityInteractionMode.Idle || HoverX is null) return null;
        var preview = ActivePreview;
        if (preview?.GoldDelta is double delta)
            return delta == 0 ? "Cost: free" : $"Cost: {(int)Math.Round(-delta)} gold";
        if (Mode == CityInteractionMode.BuyLand)
            return $"Cost: {CurrentLandPrice.Price} gold";
        return null;
    }

    public bool TryExecuteAt(int x, int y, bool keepModeAfterSuccess)
    {
        if (Mode == CityInteractionMode.Idle)
        {
            var hit = PlacementRuntime.BuildingAt(Run.City.Buildings, x, y);
            SelectBuilding(hit?.Id);
            return hit is not null;
        }

        var preview = PreviewForTile(x, y);
        if (preview is null || !preview.Legal) return false;

        var command = CommandForTile(x, y);
        if (command is null) return false;

        var executed = GameplayCommands.Execute(Run, command);
        if (executed is CommandResult.Rejection) return false;

        var previousMode = Mode;
        var selectedId = SelectedBuildingId;
        Run = ApplySuccess(executed);
        RunRevision++;
        if (previousMode == CityInteractionMode.MoveBuilding)
        {
            SelectedBuildingId = selectedId;
            CancelModes(keepSelection: true);
        }
        else if (previousMode is CityInteractionMode.BuyLand or CityInteractionMode.ClearTerrain)
        {
            /* stay in land mode */
        }
        else if (previousMode == CityInteractionMode.PlaceBuilding && keepModeAfterSuccess)
        {
            /* shift+click */
        }
        else
            CancelModes(keepSelection: false);

        InvalidatePreview();
        return true;
    }

    public bool TryUpgradeSelected(string into)
    {
        if (SelectedBuildingId is null) return false;
        var result = GameplayCommands.Execute(Run, new UpgradeBuildingCommand(SelectedBuildingId, into));
        if (result is CommandResult.Rejection) return false;
        Run = ApplySuccess(result);
        RunRevision++;
        InvalidatePreview();
        return true;
    }

    public static int DisplayedMoveFee(PlacedBuilding building, GameConfigRoot config) =>
        building.Locked ? PlacementRuntime.MoveFee(config, building.Kind) : 0;

    public LandPriceQuote CurrentLandPrice =>
        TileLand.LandPrice(Run.City.Territory, Run.Procedural.FullMap.Pricing, Run.FreeLandUnlocks);

    public PlacedBuilding? SelectedBuilding =>
        SelectedBuildingId is null ? null : FindBuilding(SelectedBuildingId);

    public PlacedBuilding? MoveSourceBuilding =>
        Mode == CityInteractionMode.MoveBuilding && SelectedBuildingId is not null
            ? FindBuilding(SelectedBuildingId)
            : null;

    public bool IsOutputBlocked(CommandPreview? preview) =>
        preview is { Legal: false, Code: not null } p
        && p.Code.StartsWith("output", StringComparison.Ordinal);

    public int? MovePreviewOutputFacing()
    {
        if (Mode != CityInteractionMode.MoveBuilding || SelectedBuildingId is null) return null;
        if (HoverX is not int x || HoverY is not int y) return null;
        var source = FindBuilding(SelectedBuildingId);
        if (source is null || !BuildingCatalog.IsMilitaryKind(Run.Config, source.Kind)) return null;
        var probe = PlacedBuilding.Make(Run.Config, source.Kind, "preview", x, y, PlacementRotation, source.Facing);
        return BuildingFacing.ResolvedOutput(probe, Run.Config)?.Facing;
    }

    private void InvalidatePreview() => RecalculatePreview();

    private void ForcePreviewRefresh()
    {
        RecalculatePreview();
        PreviewRevision++;
    }

    private void RecalculatePreview()
    {
        CommandPreview? next = HoverX is int x && HoverY is int y ? PreviewForTile(x, y) : null;
        if (PreviewsEqual(ActivePreview, next)) return;
        ActivePreview = next;
        PreviewRevision++;
    }

    private static bool PreviewsEqual(CommandPreview? a, CommandPreview? b)
    {
        if (a is null && b is null) return true;
        if (a is null || b is null) return false;
        return a.Legal == b.Legal
               && a.Code == b.Code
               && a.Message == b.Message
               && a.GoldDelta == b.GoldDelta
               && CellsEqual(a.Footprint, b.Footprint)
               && a.Output == b.Output;
    }

    private static bool CellsEqual(IReadOnlyList<FootprintCell>? a, IReadOnlyList<FootprintCell>? b)
    {
        if (a is null && b is null) return true;
        if (a is null || b is null || a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
            if (a[i].X != b[i].X || a[i].Y != b[i].Y) return false;
        return true;
    }

    private CommandPreview? PreviewForTile(int x, int y) => Mode switch
    {
        CityInteractionMode.PlaceBuilding when PlacementKind is not null =>
            GameplayCommands.Evaluate(Run, new PlaceBuildingCommand(PlacementKind, x, y, PlacementRotation, PlacementFacing)),
        CityInteractionMode.MoveBuilding when SelectedBuildingId is not null =>
            GameplayCommands.Evaluate(Run, new MoveBuildingCommand(SelectedBuildingId, x, y, PlacementRotation)),
        CityInteractionMode.BuyLand =>
            GameplayCommands.Evaluate(Run, new GameplayBuyTileCommand(x, y, CurrentLandPrice.Price)),
        CityInteractionMode.ClearTerrain =>
            GameplayCommands.Evaluate(Run, new GameplayClearTerrainCommand(x, y)),
        _ => null,
    };

    private GameplayCommand? CommandForTile(int x, int y) => Mode switch
    {
        CityInteractionMode.PlaceBuilding when PlacementKind is not null =>
            new PlaceBuildingCommand(PlacementKind, x, y, PlacementRotation, PlacementFacing),
        CityInteractionMode.MoveBuilding when SelectedBuildingId is not null =>
            new MoveBuildingCommand(SelectedBuildingId, x, y, PlacementRotation),
        CityInteractionMode.BuyLand =>
            new GameplayBuyTileCommand(x, y, CurrentLandPrice.Price),
        CityInteractionMode.ClearTerrain =>
            new GameplayClearTerrainCommand(x, y),
        _ => null,
    };

    private PlacedBuilding? FindBuilding(string id) =>
        Run.City.Buildings.FirstOrDefault(b => b.Id == id);

    private static RunState ApplySuccess(CommandResult result) =>
        result is CommandResult.Success success ? success.Run : throw new InvalidOperationException();
}