using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using Godot;

namespace BackpackClash.UI;

/// <summary>Miniature isometric footprint preview for shop cards (geometry cached per kind).</summary>
public partial class ShopFootprintPreview : Control
{
    public ShopFootprintPreview()
    {
        ClipContents = true;
    }

    private readonly IsometricGrid _grid = new();
    private string? _cachedKind;
    private Footprint? _cachedFootprint;
    private Color _tint = Colors.White;

    public void SetBuilding(string kind, GameConfigRoot config, Color categoryTint)
    {
        _tint = categoryTint;
        if (_cachedKind == kind && _cachedFootprint is not null) return;
        _cachedKind = kind;
        _cachedFootprint = config.Buildings.TryGetValue(kind, out var def) ? def.Footprint : null;
        QueueRedraw();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (_cachedFootprint is not { } footprint) return;
        var area = Size;
        if (area.X < 4f || area.Y < 4f)
            area = CustomMinimumSize;
        if (area.X < 4f || area.Y < 4f)
            area = new Vector2(CityBuilderUiLayout.ShopPreviewSize, CityBuilderUiLayout.ShopPreviewSize);

        var cells = footprint.Cells.ToList();
        var minX = cells.Min(c => c.X);
        var maxX = cells.Max(c => c.X);
        var minY = cells.Min(c => c.Y);
        var maxY = cells.Max(c => c.Y);
        if (footprint.Output is { } output)
        {
            minX = Math.Min(minX, output.X);
            maxX = Math.Max(maxX, output.X);
            minY = Math.Min(minY, output.Y);
            maxY = Math.Max(maxY, output.Y);
        }

        var gridPoints = new List<Vector2>();
        foreach (var cell in cells)
            gridPoints.AddRange(_grid.DiamondCorners(cell.X, cell.Y).Select(c => new Vector2(c.X, c.Y)));
        if (footprint.Output is { } anchor)
            gridPoints.AddRange(_grid.DiamondCorners(anchor.X, anchor.Y).Select(c => new Vector2(c.X, c.Y)));

        if (gridPoints.Count == 0) return;

        var min = new Vector2(gridPoints.Min(p => p.X), gridPoints.Min(p => p.Y));
        var max = new Vector2(gridPoints.Max(p => p.X), gridPoints.Max(p => p.Y));
        var span = max - min;
        if (span.X < 1f) span.X = 1f;
        if (span.Y < 1f) span.Y = 1f;

        var padding = 4f;
        var scale = Math.Min((area.X - padding * 2f) / span.X, (area.Y - padding * 2f) / span.Y);
        var center = (min + max) * 0.5f;
        var target = area * 0.5f;

        Vector2 MapPt(Vector2 world) => (world - center) * scale + target;

        var fill = _tint with { A = 0.85f };
        var outline = _tint.Lightened(0.25f);
        foreach (var cell in cells)
        {
            var poly = _grid.DiamondCorners(cell.X, cell.Y).Select(c => MapPt(new Vector2(c.X, c.Y))).ToArray();
            DrawColoredPolygon(poly, fill);
            var line = _grid.ClosedDiamondOutline(cell.X, cell.Y).Select(c => MapPt(new Vector2(c.X, c.Y))).ToArray();
            DrawPolyline(line, outline, 1.2f);
        }

        if (footprint.Output is { } outAnchor)
        {
            var poly = _grid.DiamondCorners(outAnchor.X, outAnchor.Y)
                .Select(c => MapPt(new Vector2(c.X, c.Y))).ToArray();
            DrawColoredPolygon(poly, MapPalette.OutputMarker with { A = 0.75f });
            var centerCell = MapPt(ToGodot(_grid.GridToWorldCenter(outAnchor.X, outAnchor.Y)));
            var dir = BuildingVisuals.FacingScreenDirection(_grid, outAnchor.X, outAnchor.Y, outAnchor.Facing);
            var godotDir = new Vector2(dir.X, dir.Y).Normalized();
            if (godotDir.LengthSquared() < 0.001f) godotDir = new Vector2(0, 1);
            var tip = centerCell + godotDir * Math.Min(10f, scale * 6f);
            var side = new Vector2(-godotDir.Y, godotDir.X) * 3f;
            DrawLine(centerCell, tip, Colors.White, 1.5f);
            DrawColoredPolygon([tip, tip - godotDir * 5f + side, tip - godotDir * 5f - side], Colors.White);
        }
    }

    private static Vector2 ToGodot(System.Numerics.Vector2 v) => new(v.X, v.Y);
}