using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBuildingLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private MapSession? _session;
    private string? _selectedBuildingId;
    private readonly List<(int Sort, PlacedBuilding Building)> _drawOrder = [];

    public void SetSession(MapSession session, string? selectedBuildingId)
    {
        _session = session;
        _selectedBuildingId = selectedBuildingId;
        _drawOrder.Clear();
        foreach (var building in session.Buildings)
            _drawOrder.Add((_grid.DepthSortKey(building.X, building.Y), building));
        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        foreach (var (_, building) in _drawOrder)
        {
            if (building.Id == _selectedBuildingId) continue;
            DrawBuilding(building, MapPalette.BuildingFill(building.Kind), MapPalette.BuildingOutline, 1.5f);
            DrawOutputMarker(building);
        }

        if (_selectedBuildingId is not null)
        {
            var selected = _session.Buildings.FirstOrDefault(b => b.Id == _selectedBuildingId);
            if (selected is not null)
            {
                DrawBuilding(selected, MapPalette.BuildingFill(selected.Kind), MapPalette.SelectionOutline, 3f);
                DrawOutputMarker(selected);
            }
        }
    }

    private void DrawBuilding(PlacedBuilding building, Color fill, Color outline, float width)
    {
        foreach (var cell in building.Cells)
        {
            DrawColoredPolygon(DiamondPoints(cell.X, cell.Y), fill);
            var pts = _grid.ClosedDiamondOutline(cell.X, cell.Y).Select(c => new Vector2(c.X, c.Y)).ToArray();
            DrawPolyline(pts, outline, width);
        }
    }

    private void DrawOutputMarker(PlacedBuilding building)
    {
        var output = BuildingFacing.BuildingOutput(building, _session!.Config);
        if (output is null) return;
        var pts = DiamondPoints(output.Value.X, output.Value.Y);
        DrawColoredPolygon(pts, MapPalette.OutputMarker);
    }

    private Vector2[] DiamondPoints(int x, int y) =>
        _grid.DiamondCorners(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray();
}