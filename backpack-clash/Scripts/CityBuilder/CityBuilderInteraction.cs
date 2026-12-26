using System.Collections.Generic;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Influence;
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
    public event Action<RunState>? CityChanged;
    public CityInteractionMode Mode { get; private set; } = CityInteractionMode.Idle;
    public ShopToolbarCategory SelectedCategory { get; private set; } = ShopToolbarCategory.Economy;
    public ShopToolbarCategory? ExpandedCategory { get; private set; }
    public string? SelectedBuildingId { get; private set; }
    public string? PlacementKind { get; private set; }
    public int PlacementRotation { get; private set; }
    public int? HoverX { get; private set; }
    public int? HoverY { get; private set; }
    public CommandPreview? ActivePreview { get; private set; }
    public InfluenceView? Influence { get; private set; }
    public bool ShowInfluence { get; private set; } = true;
    private BuildingInfluence? _layout;
    private int _layoutRevision = -1;
    private (int Revision, string? Selection, string? Kind, int Rotation, int? X, int? Y) _focus;
    public int PreviewRevision { get; private set; }
    public int RunRevision { get; private set; }

    public string? ActiveRejection => ActivePreview is { Legal: false } p ? p.Message : null;

    public CityBuilderInteraction(RunState run) => Run = run;

    public void SetInfluenceVisible(bool visible)
    {
        if (visible == ShowInfluence) return;
        ShowInfluence = visible;
        InvalidatePreview();
        PreviewRevision++;
    }

    public void ResetRun(RunState run)
    {
        Run = run;
        RunRevision++;
        ExpandedCategory = null;
        SelectedCategory = ShopToolbarCategory.Economy;
        HoverX = HoverY = null;
        CancelModes(keepSelection: false);
    }


    public void ToggleCategory(ShopToolbarCategory category)
    {
        if (ExpandedCategory == category)
        {
            CancelModesForCategory(category);
            ExpandedCategory = null;
            InvalidatePreview();
            return;
        }

        if (ExpandedCategory is not null || SelectedBuildingId is not null)
            CancelModes(keepSelection: false);
        ExpandedCategory = category;
        SelectedCategory = category;
        InvalidatePreview();
    }

    public bool IsCategoryExpanded(ShopToolbarCategory category) => ExpandedCategory == category;

    public bool IsActiveShopKind(string kind) =>
        Mode == CityInteractionMode.PlaceBuilding && PlacementKind == kind;

    public bool IsActiveLandTool(CityInteractionMode landMode) => Mode == landMode;

    public void SelectBuilding(string? buildingId)
    {
        if (buildingId is not null) ExpandedCategory = null;
        SelectedBuildingId = buildingId;
        if (Mode is CityInteractionMode.MoveBuilding or CityInteractionMode.PlaceBuilding)
            CancelModes(keepSelection: true);
        InvalidatePreview();
    }

    public void TogglePlace(string kind)
    {
        if (!ShopCatalog.CanBuy(Run.Config, kind)) return;
        if (Mode == CityInteractionMode.PlaceBuilding && PlacementKind == kind)
        {
            CancelModes(keepSelection: false);
            return;
        }

        BeginPlace(kind);
    }

    public void BeginPlace(string kind)
    {
        if (!ShopCatalog.CanBuy(Run.Config, kind)) return;
        SelectedBuildingId = null;
        PlacementKind = kind;
        PlacementRotation = 0;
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
        Mode = CityInteractionMode.MoveBuilding;
        InvalidatePreview();
    }

    public void ToggleBuyLand()
    {
        if (Mode == CityInteractionMode.BuyLand)
        {
            CancelModes(keepSelection: false);
            return;
        }

        BeginBuyLand();
    }

    public void ToggleClearTerrain()
    {
        if (Mode == CityInteractionMode.ClearTerrain)
        {
            CancelModes(keepSelection: false);
            return;
        }

        BeginClearTerrain();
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
        if (!keepSelection) SelectedBuildingId = null;
        InvalidatePreview();
    }

    public void RotatePlacement()
    {
        if (Mode is not (CityInteractionMode.PlaceBuilding or CityInteractionMode.MoveBuilding)) return;
        var kind = PlacementKind ?? MoveSourceBuilding?.Kind;
        if (kind is null || !Run.Config.Buildings.TryGetValue(kind, out _)) return;
        var footprint = Run.Config.Buildings[kind].Footprint;
        PlacementRotation = FootprintGeometry.NextRotation(footprint, PlacementRotation);
        ForcePreviewRefresh();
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
        var updated = ApplySuccess(executed);
        if (!ReferenceEquals(updated, Run))
        {
            Run = updated;
            CityChanged?.Invoke(Run);
            RunRevision++;
        }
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

    public GameplayCommand? FoodCandidate =>
        PlacementKind != null && ActivePreview?.Legal == true && HoverX is int x && HoverY is int y
            ? CommandForTile(x, y) : null;

    public bool TryUpgradeSelected(string into) =>
        SelectedBuildingId is { } id && ExecuteSelected(new UpgradeBuildingCommand(id, into));

    public bool TrySetPriority(FoodPriority priority) =>
        Mode == CityInteractionMode.Idle && SelectedBuildingId is { } id &&
        ExecuteSelected(new SetFoodPriorityCommand(id, priority));

    private bool ExecuteSelected(GameplayCommand command)
    {
        var result = GameplayCommands.Execute(Run, command);
        if (result is CommandResult.Rejection) return false;
        Run = ApplySuccess(result);
        CityChanged?.Invoke(Run);
        RunRevision++;
        InvalidatePreview();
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

    public bool IsOutputBlocked(CommandPreview? preview) =>
        preview is { OutputWarning: { } warning } && warning.Cell == preview.Output ||
        preview is { Legal: false, Code: not null } p
        && p.Code.StartsWith("output", StringComparison.Ordinal);

    public int? MovePreviewOutputFacing()
    {
        if (Mode != CityInteractionMode.MoveBuilding || SelectedBuildingId is null) return null;
        if (HoverX is not int x || HoverY is not int y) return null;
        var source = FindBuilding(SelectedBuildingId);
        if (source is null || !BuildingCatalog.IsMilitaryKind(Run.Config, source.Kind)) return null;
        return BuildingOutputResolution.PlacedOutput(Run.Config, source.Kind, x, y, PlacementRotation)?.Facing;
    }

    public string? CursorTooltipText()
    {
        if (Mode == CityInteractionMode.Idle && HoverX is null) return null;
        var parts = new List<string>();
        if (Mode == CityInteractionMode.Idle && HoverX is int x && HoverY is int y
            && PlacementRuntime.BuildingAt(Run.City.Buildings, x, y) is { Scarred: true } building)
            parts.Add($"{Run.Config.Buildings[building.Kind].Label} • Scarred\n" +
                   $"Operates at {Run.Config.ScarYield:P0} yield. Survive a battle to recover.");
        var cost = HoverCostSummary();
        if (cost is not null) parts.Add(cost);
        if (ActiveRejection is not null) parts.Add(ActiveRejection);
        if (ActivePreview is { Legal: true, OutputWarning: { } warning })
            parts.Add($"{warning.Message}\nClear the exit before fighting.");
        if (Influence != null) parts.Add(Influence.Summary);
        return parts.Count == 0 ? null : string.Join("\n", parts);
    }

    private void CancelModesForCategory(ShopToolbarCategory category)
    {
        if (category == ShopToolbarCategory.Land)
        {
            if (Mode is CityInteractionMode.BuyLand or CityInteractionMode.ClearTerrain)
                CancelModes(keepSelection: false);
            return;
        }

        if (Mode == CityInteractionMode.PlaceBuilding && PlacementKind is not null)
        {
            var def = Run.Config.Buildings[PlacementKind];
            if (ShopCategories.CategoryFor(def, PlacementKind) == category)
                CancelModes(keepSelection: false);
        }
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
        var previous = Influence;
        UpdateInfluence(next);
        if (ReferenceEquals(previous, Influence) && PreviewsEqual(ActivePreview, next)) return;
        ActivePreview = next;
        PreviewRevision++;
    }

    private void UpdateInfluence(CommandPreview? preview)
    {
        if (!ShowInfluence || Run.Config.Influences.IsEmpty || Run.City.Territory.Map is not { } map ||
            (PlacementKind == null ? SelectedBuildingId == null : preview?.Footprint == null))
        {
            Influence = null;
            return;
        }

        // A selected building's relationships do not depend on mouse position.
        var key = (RunRevision, SelectedBuildingId, PlacementKind, PlacementRotation,
            PlacementKind == null ? null : HoverX, PlacementKind == null ? null : HoverY);
        if (Influence != null && _focus == key) return;
        _focus = key;
        if (_layout == null || _layoutRevision != RunRevision)
        {
            _layout = BuildingInfluence.ForCity(Run.Config, Run.City);
            _layoutRevision = RunRevision;
        }
        int width = map.Width + map.NeutralWidth;
        if (PlacementKind is { } kind && preview is { Footprint: { } cells, BuildingId: { } id })
        {
            var candidate = new SpatialBuilding(id, kind, Run.Config.Buildings[kind].Category,
                [.. cells.Select(c => new GridCoord(c.X, c.Y))]);
            Influence = new(_layout.Preview(candidate, width, map.Height));
        }
        else Influence = SelectedBuilding is { } selected
            ? new(_layout.Inspect(selected.Id, width, map.Height)) : null;
    }

    private static bool PreviewsEqual(CommandPreview? a, CommandPreview? b)
    {
        if (a is null && b is null) return true;
        if (a is null || b is null) return false;
        return a.Legal == b.Legal
               && a.Code == b.Code
               && a.Message == b.Message
               && a.OutputWarning == b.OutputWarning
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
            GameplayCommands.Evaluate(Run, new PlaceBuildingCommand(PlacementKind, x, y, PlacementRotation)),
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
            new PlaceBuildingCommand(PlacementKind, x, y, PlacementRotation),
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