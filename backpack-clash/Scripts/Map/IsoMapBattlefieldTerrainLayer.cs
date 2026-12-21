using BackpackClash.Battlefield;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBattlefieldTerrainLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private BattlefieldPreviewSession? _session;
    private readonly List<(int X, int Y, int Sort)> _drawOrder = [];

    public void SetSession(BattlefieldPreviewSession session)
    {
        _session = session;
        _drawOrder.Clear();
        for (var y = 0; y < session.Height; y++)
        {
            for (var x = 0; x < session.Width; x++)
                _drawOrder.Add((x, y, _grid.DepthSortKey(x, y)));
        }

        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        var battlefield = _session.Battlefield;
        foreach (var (x, y, _) in _drawOrder)
        {
            var cell = battlefield.CellAt(new BackpackClash.Simulation.Geometry.GridCoord(x, y));
            if (cell is null) continue;
            DrawDiamond(x, y, MapPalette.Terrain(cell.Terrain));

            var tint = cell switch
            {
                BattlefieldCell.OwnedCity owned => TeamTint(owned.Owner, 0.16f),
                BattlefieldCell.LockedCity locked => TeamTint(locked.City, 0.08f),
                BattlefieldCell.CentralNeutral => MapPalette.NeutralTint,
                BattlefieldCell.ExtraNeutral extra => TeamTint(extra.City, 0.12f),
                _ => Colors.Transparent,
            };
            if (tint.A > 0f)
                DrawDiamond(x, y, tint);
        }
    }

    private static Color TeamTint(BattleSide side, float alpha) =>
        side == BattleSide.Player
            ? new Color(0.2f, 0.55f, 1.0f, alpha)
            : new Color(1.0f, 0.35f, 0.35f, alpha);

    private void DrawDiamond(int x, int y, Color color)
    {
        if (color.A <= 0f) return;
        DrawColoredPolygon(_grid.DiamondCorners(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray(), color);
    }
}