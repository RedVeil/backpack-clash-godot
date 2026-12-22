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
        var rebuild = !ReferenceEquals(_session?.Buildings, session.Buildings);
        if (rebuild)
        {
            _drawOrder.Clear();
            foreach (var building in session.Buildings)
                _drawOrder.Add((_grid.DepthSortKey(building.X, building.Y), building));
            _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        }

        var selectionChanged = _selectedBuildingId != selectedBuildingId;
        _session = session;
        _selectedBuildingId = selectedBuildingId;
        if (rebuild || selectionChanged)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        foreach (var (_, building) in _drawOrder)
        {
            if (building.Id == _selectedBuildingId) continue;
            DrawBuildingVisual(building, MapPalette.BuildingFill(building.Kind), MapPalette.BuildingOutline, 1.5f);
        }

        if (_selectedBuildingId is not null)
        {
            var selected = _session.Buildings.FirstOrDefault(b => b.Id == _selectedBuildingId);
            if (selected is not null)
                DrawBuildingVisual(selected, MapPalette.BuildingFill(selected.Kind), MapPalette.SelectionOutline, 3f);
        }
    }

    private void DrawBuildingVisual(PlacedBuilding building, Color fill, Color outline, float width)
    {
        BuildingVisuals.DrawCategorySilhouette(_grid, this, building, _session!.Config, fill, outline, width);
        if (building.Scarred)
        {
            var anchor = building.Cells[0];
            var point = _grid.GridToWorldCenter(anchor.X, anchor.Y);
            var center = new Vector2(point.X, point.Y - 9);
            DrawCircle(center, 11, new Color("44232b"));
            DrawPolyline([center + new Vector2(3, -8), center + new Vector2(-4, 1),
                center + new Vector2(4, -1), center + new Vector2(-3, 8)], new Color("ffac73"), 3);
        }
        if (!BuildingCatalog.IsMilitaryKind(_session.Config, building.Kind)) return;
        var resolved = BuildingFacing.ResolvedOutput(building, _session.Config);
        if (resolved is null) return;
        var blocked = BuildingVisuals.IsMilitaryOutputBlocked(
            building, _session.Run.City, _session.Prepared, _session.Config);
        BuildingVisuals.DrawMilitaryOutput(_grid, this, resolved.Value.Cell, resolved.Value.Facing, blocked);
    }
}