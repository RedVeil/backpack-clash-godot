using Godot;

namespace BackpackClash.Map;

public partial class IsoMapTerrainLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private MapSession? _session;
    private readonly List<(int X, int Y, int Sort)> _drawOrder = [];
    private bool _showOwnershipOverlay = true;

    public bool ShowOwnershipOverlay
    {
        get => _showOwnershipOverlay;
        set
        {
            _showOwnershipOverlay = value;
            QueueRedraw();
        }
    }

    public void SetSession(MapSession session)
    {
        _session = session;
        _drawOrder.Clear();
        var map = session.Map;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width + map.NeutralWidth; x++)
                _drawOrder.Add((x, y, _grid.DepthSortKey(x, y)));
        }

        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        var map = _session.Map;
        foreach (var (x, y, _) in _drawOrder)
        {
            var tile = _session.TileAt(x, y);
            if (tile is null) continue;
            DrawDiamond(x, y, MapPalette.Terrain(tile.Value.Terrain));
            if (_showOwnershipOverlay)
            {
                if (x >= map.Width)
                    DrawDiamond(x, y, MapPalette.NeutralTint);
                else
                {
                    var code = _session.OwnershipCodeAt(x, y);
                    var frontier = _session.IsPurchaseFrontier(x, y);
                    var tint = MapPalette.OwnershipTint(code, frontier);
                    if (tint.A > 0f) DrawDiamond(x, y, tint);
                }
            }
        }

        foreach (var building in _session.Buildings)
        {
            foreach (var cell in building.Cells)
                DrawHeadquartersCell(cell.X, cell.Y);
        }
    }

    private void DrawHeadquartersCell(int x, int y)
    {
        DrawColoredPolygon(DiamondPoints(x, y), MapPalette.HeadquartersFill);
        var outline = _grid.ClosedDiamondOutline(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray();
        DrawPolyline(outline, MapPalette.HeadquartersOutline, 2f);
    }

    private void DrawDiamond(int x, int y, Color color)
    {
        if (color.A <= 0f) return;
        DrawColoredPolygon(DiamondPoints(x, y), color);
    }

    private Vector2[] DiamondPoints(int x, int y) =>
        _grid.DiamondCorners(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray();
}