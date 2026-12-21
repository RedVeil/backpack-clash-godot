using BackpackClash.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBattlefieldBuildingLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private BattlefieldPreviewSession? _session;
    private int _layoutRevision = -1;
    private readonly List<(int Sort, int Side, int Index, PreparedBuilding Building)> _drawOrder = [];

    public void SetSession(BattlefieldPreviewSession session)
    {
        var revision = session.MaskManager.Revision;
        if (_layoutRevision != revision || !ReferenceEquals(_session, session))
        {
            _drawOrder.Clear();
            for (var side = 0; side < 2; side++)
            {
                var list = session.OriginalBattle.Buildings[side];
                for (var i = 0; i < list.Count; i++)
                {
                    var building = list[i];
                    var anchor = building.Cells[0];
                    _drawOrder.Add((_grid.DepthSortKey(anchor.X, anchor.Y), side, i, building));
                }
            }

            _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
            _layoutRevision = revision;
        }

        _session = session;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        var config = _session.OriginalBattle.Config;
        foreach (var (_, side, index, building) in _drawOrder)
        {
            if (!_session.IsBuildingAlive(side, index)) continue;
            var kind = _session.BuildingKind(side, building.Id);
            var fill = MapPalette.BuildingFill(kind);
            var outline = TeamOutline((BattleSide)side);
            var cells = building.Cells.Select(c => new FootprintCell(c.X, c.Y)).ToList();
            BuildingVisuals.DrawFootprintFill(_grid, this, cells, fill with { A = fill.A * 0.8f }, outline, 2f);
            if (building.Output is { } output && BuildingCatalog.IsMilitaryKind(config, kind))
                BuildingVisuals.DrawMilitaryOutput(_grid, this, new FootprintCell(output.Cell.X, output.Cell.Y), output.Facing, blocked: false);
        }
    }

    private static Color TeamOutline(BattleSide side) =>
        side == BattleSide.Player
            ? new Color(0.2f, 0.55f, 1.0f, 0.95f)
            : new Color(1.0f, 0.35f, 0.35f, 0.95f);
}