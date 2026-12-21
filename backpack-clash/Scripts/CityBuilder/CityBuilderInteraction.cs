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
    public string? ActiveRejection => ActivePreview is { Legal: false } p ? p.Message : null;

    public CityBuilderInteraction(RunState run) => Run = run;

    public void ResetRun(RunState run)
    {
        Run = run;
        CancelModes(keepSelection: false);
    }

    public void SelectCategory(ShopToolbarCategory category)
    {
        SelectedCategory = category;
        if (category == ShopToolbarCategory.Land) return;
        CancelModes(keepSelection: true);
    }

    public void SelectBuilding(string? buildingId)
    {
        SelectedBuildingId = buildingId;
        if (Mode is CityInteractionMode.MoveBuilding or CityInteractionMode.PlaceBuilding)
            CancelModes(keepSelection: true);
        RecalculatePreview();
    }

    public void BeginPlace(string kind)
    {
        if (!ShopCatalog.IsShopKind(Run.Config, kind)) return;
        SelectedBuildingId = null;
        PlacementKind = kind;
        PlacementRotation = 0;
        PlacementFacing = 0;
        Mode = CityInteractionMode.PlaceBuilding;
        RecalculatePreview();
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
        RecalculatePreview();
    }

    public void BeginBuyLand() => EnterLandMode(CityInteractionMode.BuyLand);

    public void BeginClearTerrain() => EnterLandMode(CityInteractionMode.ClearTerrain);

    private void EnterLandMode(CityInteractionMode mode)
    {
        PlacementKind = null;
        SelectedBuildingId = null;
        Mode = mode;
        RecalculatePreview();
    }

    public void CancelModes(bool keepSelection = false)
    {
        Mode = CityInteractionMode.Idle;
        PlacementKind = null;
        PlacementRotation = 0;
        PlacementFacing = 0;
        if (!keepSelection) SelectedBuildingId = null;
        RecalculatePreview();
    }

    public void RotatePlacement()
    {
        if (Mode is not (CityInteractionMode.PlaceBuilding or CityInteractionMode.MoveBuilding)) return;
        PlacementRotation = (PlacementRotation + 1) % 4;
        RecalculatePreview();
    }

    public void CycleOutputFacing()
    {
        if (Mode is not (CityInteractionMode.PlaceBuilding or CityInteractionMode.MoveBuilding)) return;
        if (PlacementKind is null || !BuildingCatalog.IsMilitaryKind(Run.Config, PlacementKind)) return;
        if (BuildingCatalog.HasAuthoredOutput(Run.Config, PlacementKind)) return;
        PlacementFacing = (PlacementFacing + 1) % 4;
        RecalculatePreview();
    }

    public bool SetOutputFacing(int facing)
    {
        if (facing is < 0 or > 3) return false;
        if (Mode == CityInteractionMode.Idle && SelectedBuildingId is not null)
        {
            var building = FindBuilding(SelectedBuildingId);
            if (building is null || !BuildingCatalog.IsMilitaryKind(Run.Config, building.Kind)) return false;
            if (BuildingCatalog.HasAuthoredOutput(Run.Config, building.Kind)) return false;
            var preview = GameplayCommands.Evaluate(Run, new SetOutputDirectionCommand(building.Id, facing));
            if (!preview.Legal) return false;
            Run = ApplySuccess(GameplayCommands.Execute(Run, new SetOutputDirectionCommand(building.Id, facing)));
            RecalculatePreview();
            return true;
        }

        if (Mode is CityInteractionMode.PlaceBuilding or CityInteractionMode.MoveBuilding)
        {
            if (PlacementKind is null || !BuildingCatalog.IsMilitaryKind(Run.Config, PlacementKind)) return false;
            if (BuildingCatalog.HasAuthoredOutput(Run.Config, PlacementKind)) return false;
            PlacementFacing = facing;
            RecalculatePreview();
            return true;
        }

        return false;
    }

    public void SetHover(int? x, int? y)
    {
        HoverX = x;
        HoverY = y;
        RecalculatePreview();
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
        if (previousMode == CityInteractionMode.MoveBuilding)
        {
            SelectedBuildingId = selectedId;
            CancelModes(keepSelection: true);
        }
        else if (previousMode is CityInteractionMode.BuyLand or CityInteractionMode.ClearTerrain)
        {
            /* consecutive land actions */
        }
        else if (previousMode == CityInteractionMode.PlaceBuilding && keepModeAfterSuccess)
        {
            /* shift+click repeat placement */
        }
        else
            CancelModes(keepSelection: false);

        RecalculatePreview();
        return true;
    }

    public bool TryUpgradeSelected(string into)
    {
        if (SelectedBuildingId is null) return false;
        var result = GameplayCommands.Execute(Run, new UpgradeBuildingCommand(SelectedBuildingId, into));
        if (result is CommandResult.Rejection) return false;
        Run = ApplySuccess(result);
        RecalculatePreview();
        return true;
    }

    public LandPriceQuote CurrentLandPrice =>
        TileLand.LandPrice(Run.City.Territory, Run.Procedural.FullMap.Pricing, Run.FreeLandUnlocks);

    public PlacedBuilding? SelectedBuilding =>
        SelectedBuildingId is null ? null : FindBuilding(SelectedBuildingId);

    public PlacedBuilding? MoveSourceBuilding =>
        Mode == CityInteractionMode.MoveBuilding && SelectedBuildingId is not null
            ? FindBuilding(SelectedBuildingId)
            : null;

    private void RecalculatePreview()
    {
        ActivePreview = HoverX is int x && HoverY is int y ? PreviewForTile(x, y) : null;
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