using BackpackClash.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBattleUnitLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private BattlePlaybackSession? _session;
    private UnitMotionPresenter? _motion;
    private int? _selectedUnitId;
    private int _lastFrameTick = -1;
    private readonly List<(int Sort, int UnitId)> _drawOrder = [];
    private Dictionary<int, BattleUnit> _livingUnits = [];

    public void SetBattle(BattlePlaybackSession session, UnitMotionPresenter motion, int? selectedUnitId)
    {
        var frame = session.Combat.Current;
        if (!session.Controller.Paused
            && ReferenceEquals(_session, session)
            && frame.Tick == _lastFrameTick
            && selectedUnitId == _selectedUnitId)
        {
            _selectedUnitId = selectedUnitId;
            QueueRedraw();
            return;
        }

        if (session.Controller.Paused
            && frame.Tick == _lastFrameTick
            && selectedUnitId == _selectedUnitId
            && ReferenceEquals(_session, session))
        {
            _selectedUnitId = selectedUnitId;
            return;
        }

        _session = session;
        _motion = motion;
        _selectedUnitId = selectedUnitId;
        _lastFrameTick = frame.Tick;
        _livingUnits = frame.Units.Where(u => u.Alive).ToDictionary(u => u.Id);
        _drawOrder.Clear();
        foreach (var unit in _livingUnits.Values)
        {
            var anchor = unit.Cell;
            _drawOrder.Add((_grid.DepthSortKey(anchor.X, anchor.Y), unit.Id));
        }

        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        QueueRedraw();
    }

    public void ClearBattle()
    {
        _session = null;
        _motion = null;
        _livingUnits.Clear();
        _drawOrder.Clear();
        _selectedUnitId = null;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null || _motion is null) return;
        var config = _session.PreparedBattle.Config;
        foreach (var (_, unitId) in _drawOrder)
        {
            if (!_livingUnits.TryGetValue(unitId, out var live)) continue;
            _motion.TryGetVisualCenter(live.Id, live, out var center);
            UnitVisuals.DrawUnit(_grid, this, center.X, center.Y, live.Kind, config, live.Side, live.Hp, live.MaxHp);
            if (_selectedUnitId == live.Id)
            {
                var pos = GodotCenter(_grid.LogicalCenterToWorld(center.X, center.Y));
                DrawArc(pos, 14f, 0, MathF.Tau, 32, Colors.Yellow, 2f);
            }
        }

        DrawSelectionOverlays(config);
    }

    private void DrawSelectionOverlays(GameConfigRoot config)
    {
        if (_selectedUnitId is not int id) return;
        if (!_livingUnits.TryGetValue(id, out var unit)) return;
        var decision = _session!.Combat.FindDecision(id);
        _motion!.TryGetVisualCenter(id, unit, out var center);
        var world = GodotCenter(_grid.LogicalCenterToWorld(center.X, center.Y));
        if (decision is { } d && d.Aggro is { } aggro)
        {
            var aggroCenter = GodotCenter(_grid.GridToWorldCenter(aggro.X, aggro.Y));
            DrawLine(world, aggroCenter, new Color(1f, 0.85f, 0.2f, 0.55f), 1.5f);
        }

        if (decision?.Candidates is { Length: > 0 } candidates)
        {
            var next = candidates[0];
            var nextWorld = GodotCenter(_grid.GridToWorldCenter(next.X, next.Y));
            DrawLine(world, nextWorld, new Color(0.2f, 1f, 0.4f, 0.5f), 1.2f);
        }

        var origins = unit.Cells.Select(c => c).ToList();
        if (decision is not null)
        {
            DrawRadiusTiles(origins, decision.AcquisitionRange, new Color(0.2f, 0.55f, 1f, 0.07f));
            DrawRadiusTiles(origins, decision.AttackRange, new Color(1f, 0.35f, 0.35f, 0.12f));
        }
        else if (config.Units.TryGetValue(unit.Kind, out var spec))
        {
            var acquisition = spec.AcquisitionRange ?? 1;
            var attack = spec.AttackRange ?? 1;
            DrawRadiusTiles(origins, acquisition, new Color(0.2f, 0.55f, 1f, 0.07f));
            DrawRadiusTiles(origins, attack, new Color(1f, 0.35f, 0.35f, 0.12f));
        }
    }

    private static Vector2 GodotCenter(System.Numerics.Vector2 v) => new(v.X, v.Y);

    private void DrawRadiusTiles(IReadOnlyList<GridCoord> origins, double radius, Color fill)
    {
        foreach (var tile in BattleUnitPosition.TilesWithinRadius(origins, radius))
        {
            var poly = _grid.DiamondCorners(tile.X, tile.Y).Select(c => new Vector2(c.X, c.Y)).ToArray();
            DrawColoredPolygon(poly, fill);
        }
    }
}