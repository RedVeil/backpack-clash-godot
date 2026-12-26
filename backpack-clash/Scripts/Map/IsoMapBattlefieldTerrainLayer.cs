using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBattlefieldTerrainLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private AssembledBattlefield? _field;
    private readonly List<(int X, int Y, int Sort)> _drawOrder = [];

    public void SetField(AssembledBattlefield field)
    {
        _field = field;
        _drawOrder.Clear();
        for (var y = 0; y < field.Height; y++)
        {
            for (var x = 0; x < field.Width; x++)
                _drawOrder.Add((x, y, _grid.DepthSortKey(x, y)));
        }

        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_field is not { } battlefield) return;
        var regions = new TerritoryRegion[battlefield.Width, battlefield.Height];
        foreach (var (x, y, _) in _drawOrder)
        {
            var cell = battlefield.CellAt(new BackpackClash.Simulation.Geometry.GridCoord(x, y));
            if (cell is null) continue;
            TerrainVisuals.DrawTile(this, _grid, x, y, cell.Terrain);
            regions[x, y] = cell switch
            {
                BattlefieldCell.OwnedCity owned => owned.Owner == BattleSide.Player
                    ? TerritoryRegion.Player : TerritoryRegion.Enemy,
                BattlefieldCell.CentralNeutral or BattlefieldCell.ExtraNeutral => TerritoryRegion.Neutral,
                _ => TerritoryRegion.Unowned,
            };
        }

        TerrainVisuals.DrawBorders(this, _grid, regions);
    }
}
