using Godot;

namespace BackpackClash.Map;

public partial class BattlefieldCursorLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private int? _hoverX;
    private int? _hoverY;

    public void SetHover(int? x, int? y)
    {
        if (_hoverX == x && _hoverY == y) return;
        _hoverX = x;
        _hoverY = y;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_hoverX is not int x || _hoverY is not int y) return;
        var points = _grid.ClosedDiamondOutline(x, y)
            .Select(c => new Vector2(c.X, c.Y))
            .ToArray();
        DrawPolyline(points, MapPalette.HoverOutline, 2f);
    }
}
