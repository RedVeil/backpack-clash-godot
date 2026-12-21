using BackpackClash.Battlefield;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBattlefieldOverlayLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private BattlefieldPreviewSession? _session;
    private int? _hoverX;
    private int? _hoverY;
    private bool _showGridLines;

    public bool ShowGridLines
    {
        get => _showGridLines;
        set
        {
            _showGridLines = value;
            QueueRedraw();
        }
    }

    public void SetSession(BattlefieldPreviewSession session)
    {
        _session = session;
        QueueRedraw();
    }

    public void SetHover(int? x, int? y)
    {
        if (_hoverX == x && _hoverY == y) return;
        _hoverX = x;
        _hoverY = y;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        if (_showGridLines)
        {
            for (var y = 0; y < _session.Height; y++)
            {
                for (var x = 0; x < _session.Width; x++)
                {
                    var outline = _grid.ClosedDiamondOutline(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray();
                    DrawPolyline(outline, MapPalette.GridLine, 1f);
                }
            }
        }

        if (_hoverX is int hx && _hoverY is int hy)
        {
            var poly = _grid.ClosedDiamondOutline(hx, hy).Select(c => new Vector2(c.X, c.Y)).ToArray();
            DrawPolyline(poly, MapPalette.HoverOutline, 2f);
        }
    }
}