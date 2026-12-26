using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapPreviewLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private MapSession? _session;
    private CityBuilderInteraction? _interaction;
    private List<(int X, int Y)> _frontierCache = [];
    private List<(int X, int Y)> _clearableCache = [];
    private int _frontierCacheKey = -1;
    private int _clearableCacheKey = -1;
    private CityInteractionMode _cachedMode = CityInteractionMode.Idle;
    private int _lastPreviewRevision = -1;
    private int _lastRunRevision = -1;
    internal InfluenceView? DrawnInfluence { get; private set; }

    public void Bind(MapSession session, CityBuilderInteraction interaction, bool forceRedraw = true)
    {
        _session = session;
        _interaction = interaction;
        _frontierCacheKey = -1;
        _clearableCacheKey = -1;
        if (forceRedraw) QueueRedraw();
    }

    public void RefreshIfPreviewChanged()
    {
        if (_interaction is null) return;
        if (_interaction.PreviewRevision == _lastPreviewRevision
            && _interaction.RunRevision == _lastRunRevision
            && _interaction.Mode == _cachedMode) return;
        _lastPreviewRevision = _interaction.PreviewRevision;
        _lastRunRevision = _interaction.RunRevision;
        _cachedMode = _interaction.Mode;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null || _interaction is null) return;
        var mode = _interaction.Mode;

        if (mode == CityInteractionMode.BuyLand)
            DrawFrontierHighlights();

        if (mode == CityInteractionMode.ClearTerrain)
            DrawClearableTiles();

        DrawnInfluence = _interaction.Influence;
        if (DrawnInfluence is { } view) DrawInfluence(view);

        var source = _interaction.MoveSourceBuilding;
        if (source is not null)
            BuildingVisuals.DrawFootprintFill(
                _grid, this, source.Cells, MapPalette.MoveSourceTint, MapPalette.GridLine, 1f);

        var preview = _interaction.ActivePreview;
        if (preview?.Footprint is { Count: > 0 } footprint)
        {
            var fill = preview.Legal ? MapPalette.PreviewValid : MapPalette.PreviewInvalid;
            var outline = preview.Legal ? MapPalette.PreviewOutlineValid : MapPalette.PreviewOutlineInvalid;
            BuildingVisuals.DrawFootprintFill(_grid, this, footprint, fill, outline, 2.5f);
        }

        DrawPreviewOutput(preview);
        if (preview?.OutputWarning is { Cell: { } door } warning && door != preview.Output)
            BuildingVisuals.DrawMilitaryOutput(_grid, this, door, warning.Facing, blocked: true);
    }

    private void DrawInfluence(InfluenceView view)
    {
        foreach (var cell in view.Inspection.Area)
            DrawColoredPolygon(_grid.DiamondCorners(cell.X, cell.Y).Select(c => new Vector2(c.X, c.Y)).ToArray(),
                new Color("8275ff42"));

        foreach (var building in _session!.Buildings)
        {
            var role = view.Role(building.Id);
            if (role == InfluenceRole.None) continue;
            var color = role switch
            {
                InfluenceRole.Provider => new Color("ffbf46"),
                InfluenceRole.Receiver => new Color("42f1ff"),
                _ => new Color("ff79cf")
            };
            BuildingVisuals.DrawFootprintFill(_grid, this, building.Cells, color with { A = 0.18f }, color, 2.5f);
        }
    }

    private void DrawPreviewOutput(CommandPreview? preview)
    {
        if (preview?.Output is not { } output) return;
        if (!IsMilitaryPreview()) return;
        var facing = PreviewOutputFacing();
        if (facing is null) return;
        var blocked = _interaction!.IsOutputBlocked(preview) || !preview.Legal;
        BuildingVisuals.DrawMilitaryOutput(_grid, this, output, facing.Value, blocked);
    }

    private bool IsMilitaryPreview()
    {
        if (_interaction is null) return false;
        return _interaction.Mode switch
        {
            CityInteractionMode.PlaceBuilding => _interaction.PlacementKind is not null
                && BuildingCatalog.IsMilitaryKind(_session!.Config, _interaction.PlacementKind),
            CityInteractionMode.MoveBuilding => _interaction.MoveSourceBuilding is { } b
                && BuildingCatalog.IsMilitaryKind(_session!.Config, b.Kind),
            _ => false,
        };
    }

    private int? PreviewOutputFacing()
    {
        if (_interaction is null) return null;
        if (_interaction.Mode == CityInteractionMode.PlaceBuilding && _interaction.PlacementKind is not null)
            return BuildingOutputResolution.FacingForPlacement(
                _session!.Config, _interaction.PlacementKind, _interaction.PlacementRotation);

        if (_interaction.Mode == CityInteractionMode.MoveBuilding)
            return _interaction.MovePreviewOutputFacing();
        return null;
    }

    private void DrawFrontierHighlights()
    {
        if (_session is null) return;
        var key = _session.Map.Acquired ^ (_session.FreeLandUnlocks << 16);
        if (_frontierCacheKey != key)
        {
            _frontierCache.Clear();
            var map = _session.Map;
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width; x++)
                {
                    if (_session.IsPurchaseFrontier(x, y))
                        _frontierCache.Add((x, y));
                }
            }

            _frontierCacheKey = key;
        }

        foreach (var (x, y) in _frontierCache)
        {
            var center = _grid.GridToWorldCenter(x, y);
            var inset = _grid.ClosedDiamondOutline(x, y)
                .Select(c => System.Numerics.Vector2.Lerp(center, c, 0.84f))
                .Select(c => new Vector2(c.X, c.Y)).ToArray();
            DrawPolyline(inset, MapPalette.FrontierBuyHighlight, 2.5f, true);
        }
    }

    private void DrawClearableTiles()
    {
        if (_session is null) return;
        var key = HashCode.Combine(
            _session.Map.Acquired,
            _session.Territory.Map?.Terrain.Length ?? 0,
            _session.Gold.GetHashCode());
        if (_clearableCacheKey != key)
        {
            _clearableCache.Clear();
            var map = _session.Map;
            var table = TerrainTableRuntime.FromConfig(_session.Run.Procedural);
            var index = TerritoryParcelGeometry.BuildOccupancyIndex(_session.Territory);
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width; x++)
                {
                    var tile = index.TileAt(x, y);
                    if (tile is null) continue;
                    if (!table.IsKnownKind(tile.Value.Terrain)) continue;
                    if (!table[tile.Value.Terrain].Clearing.Clearable) continue;
                    _clearableCache.Add((x, y));
                }
            }

            _clearableCacheKey = key;
        }

        foreach (var (x, y) in _clearableCache)
            DrawColoredPolygon(
                _grid.DiamondCorners(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray(),
                MapPalette.ClearableHighlight);
    }
}