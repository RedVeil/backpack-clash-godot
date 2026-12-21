using Godot;

namespace BackpackClash.Map;

public partial class IsoMapOverlayLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private MapSession? _session;
    private int? _hoverX;
    private int? _hoverY;
    private int? _selectedX;
    private int? _selectedY;
    private bool _showGridLines;
    private bool _suppressSingleTileHover;

    public bool ShowGridLines
    {
        get => _showGridLines;
        set
        {
            _showGridLines = value;
            QueueRedraw();
        }
    }

    public void SetSession(MapSession session)
    {
        _session = session;
        QueueRedraw();
    }

    public void SetSuppressSingleTileHover(bool suppress)
    {
        if (_suppressSingleTileHover == suppress) return;
        _suppressSingleTileHover = suppress;
        QueueRedraw();
    }

    public void SetHover(int? x, int? y)
    {
        if (_hoverX == x && _hoverY == y) return;
        _hoverX = x;
        _hoverY = y;
        QueueRedraw();
    }

    public void SetSelection(int? x, int? y)
    {
        if (_selectedX == x && _selectedY == y) return;
        _selectedX = x;
        _selectedY = y;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        if (_showGridLines)
        {
            var map = _session.Map;
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width + map.NeutralWidth; x++)
                    DrawGridDiamond(x, y);
            }
        }

        if (_selectedX is int sx and >= 0 && _selectedY is int sy and >= 0)
            DrawOutlineDiamond(sx, sy, MapPalette.SelectionOutline, 3f);

        if (!_suppressSingleTileHover
            && _hoverX is int hx and >= 0 && _hoverY is int hy and >= 0
            && (hx != _selectedX || hy != _selectedY))
            DrawOutlineDiamond(hx, hy, MapPalette.HoverOutline, 2f);
    }

    private void DrawGridDiamond(int x, int y) =>
        DrawClosedDiamond(x, y, MapPalette.GridLine, 1f);

    private void DrawOutlineDiamond(int x, int y, Color color, float width) =>
        DrawClosedDiamond(x, y, color, width);

    private void DrawClosedDiamond(int x, int y, Color color, float width)
    {
        var pts = _grid.ClosedDiamondOutline(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray();
        DrawPolyline(pts, color, width);
    }
}