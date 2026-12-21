using BackpackClash.Battlefield;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Geometry;
using Godot;

namespace BackpackClash.Map;

/// <summary>Batched isometric terrain layer for a prepared battlefield. One node draws all tiles.</summary>
public partial class BattlefieldTerrainLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private readonly List<(int X, int Y, int Sort)> _drawOrder = [];
    private AssembledBattlefield? _battlefield;

    public void SetBattlefield(AssembledBattlefield battlefield)
    {
        _battlefield = battlefield;
        _drawOrder.Clear();
        for (var y = 0; y < battlefield.Height; y++)
        {
            for (var x = 0; x < battlefield.Width; x++)
                _drawOrder.Add((x, y, _grid.DepthSortKey(x, y)));
        }

        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_battlefield is null) return;
        foreach (var (x, y, _) in _drawOrder)
        {
            var cell = _battlefield.CellAt(new GridCoord(x, y));
            if (cell is null) continue;
            DrawDiamond(x, y, MapPalette.Terrain(cell.Terrain));
            var tint = BattlefieldPalette.CellTint(cell);
            if (tint.A > 0f) DrawDiamond(x, y, tint);
        }
    }

    private void DrawDiamond(int x, int y, Color color)
    {
        if (color.A <= 0f) return;
        DrawColoredPolygon(
            _grid.DiamondCorners(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray(),
            color);
    }
}
