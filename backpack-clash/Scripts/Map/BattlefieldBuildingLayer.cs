using BackpackClash.Battlefield;
using BackpackClash.Simulation.Geometry;
using Godot;

namespace BackpackClash.Map;

/// <summary>Draws prepared world-space buildings and their resolved military outputs.</summary>
public partial class BattlefieldBuildingLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private readonly List<(int Sort, BattlefieldBuildingView Building)> _drawOrder = [];
    private BattlefieldPreviewSession? _session;

    public void SetSession(BattlefieldPreviewSession session)
    {
        _session = session;
        _drawOrder.Clear();
        foreach (var building in session.AliveBuildings)
        {
            var sort = int.MinValue;
            foreach (var cell in building.Cells)
                sort = Math.Max(sort, _grid.DepthSortKey(cell.X, cell.Y));
            _drawOrder.Add((sort, building));
        }

        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        foreach (var (_, building) in _drawOrder)
        {
            var fill = MapPalette.BuildingFill(building.Kind);
            var outline = BattlefieldPalette.TeamOutline(building.Side);
            BuildingVisuals.DrawCategorySilhouette(
                _grid,
                this,
                building.Cells,
                building.Kind,
                _session.Battle.Config,
                fill,
                outline,
                2f);

            if (building.Output is { } output)
                BuildingVisuals.DrawMilitaryOutput(
                    _grid,
                    this,
                    new FootprintCell(output.Cell.X, output.Cell.Y),
                    output.Facing,
                    blocked: false);
        }
    }
}
