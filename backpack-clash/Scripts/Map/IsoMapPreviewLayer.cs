using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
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

    public void Bind(MapSession session, CityBuilderInteraction interaction)
    {
        _session = session;
        _interaction = interaction;
        QueueRedraw();
    }

    public void Refresh() => QueueRedraw();

    public override void _Draw()
    {
        if (_session is null || _interaction is null) return;
        var map = _session.Map;
        var mode = _interaction.Mode;

        if (mode == CityInteractionMode.BuyLand)
            DrawFrontierHighlights();

        if (mode == CityInteractionMode.ClearTerrain)
            DrawClearableTiles();

        var source = _interaction.MoveSourceBuilding;
        if (source is not null)
            DrawFootprint(source.Cells, MapPalette.MoveSourceTint, MapPalette.GridLine, 1f);

        var preview = _interaction.ActivePreview;
        if (preview?.Footprint is { Count: > 0 } footprint)
        {
            var fill = preview.Legal ? MapPalette.PreviewValid : MapPalette.PreviewInvalid;
            var outline = preview.Legal ? MapPalette.PreviewOutlineValid : MapPalette.PreviewOutlineInvalid;
            DrawFootprint(footprint, fill, outline, 2.5f);
        }

        if (preview?.Output is { } output)
        {
            var legal = preview.Legal && preview.Code is null;
            DrawColoredPolygon(
                DiamondPoints(output.X, output.Y),
                legal ? MapPalette.OutputMarker : MapPalette.PreviewInvalid);
        }

        if (_interaction.HoverX is int hx && _interaction.HoverY is int hy && mode != CityInteractionMode.Idle)
        {
            var outline = preview?.Legal == true ? MapPalette.HoverOutline : MapPalette.PreviewOutlineInvalid;
            DrawClosedDiamond(hx, hy, outline, 2f);
        }
    }

    private void DrawFrontierHighlights()
    {
        if (_session is null) return;
        var map = _session.Map;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                if (!_session.IsPurchaseFrontier(x, y)) continue;
                DrawColoredPolygon(DiamondPoints(x, y), MapPalette.FrontierBuyHighlight);
            }
        }
    }

    private void DrawClearableTiles()
    {
        if (_session is null) return;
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
                DrawColoredPolygon(DiamondPoints(x, y), MapPalette.ClearableHighlight);
            }
        }
    }

    private void DrawFootprint(
        IEnumerable<BackpackClash.Simulation.Geometry.FootprintCell> cells,
        Color fill,
        Color outline,
        float width)
    {
        foreach (var cell in cells)
        {
            DrawColoredPolygon(DiamondPoints(cell.X, cell.Y), fill);
            DrawClosedDiamond(cell.X, cell.Y, outline, width);
        }
    }

    private void DrawClosedDiamond(int x, int y, Color color, float width)
    {
        var pts = _grid.ClosedDiamondOutline(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray();
        DrawPolyline(pts, color, width);
    }

    private Vector2[] DiamondPoints(int x, int y) =>
        _grid.DiamondCorners(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray();
}