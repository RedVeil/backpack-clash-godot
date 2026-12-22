using BackpackClash.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapBattleUnitLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private BattlePlaybackSession? _session;
    private UnitMotionPresenter? _motion;
    private int? _selectedUnitId;
    private readonly List<(int Sort, BattleUnit Unit)> _drawOrder = [];

    public void SetBattle(BattlePlaybackSession session, UnitMotionPresenter motion, int? selectedUnitId)
    {
        _session = session;
        _motion = motion;
        _selectedUnitId = selectedUnitId;
        var frame = session.Combat.Current;
        _drawOrder.Clear();
        foreach (var unit in frame.Units)
        {
            if (!unit.Alive) continue;
            var cx = unit.Cell.X;
            var cy = unit.Cell.Y;
            _drawOrder.Add((_grid.DepthSortKey(cx, cy), unit));
        }

        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null || _motion is null) return;
        var config = _session.PreparedBattle.Config;
        var frame = _session.Combat.Current;
        foreach (var (_, unit) in _drawOrder)
        {
            if (!frame.Units.Any(u => u.Id == unit.Id && u.Alive)) continue;
            var live = frame.Units.First(u => u.Id == unit.Id);
            _motion.TryGetVisualCenter(live.Id, live, out var center);
            UnitVisuals.DrawUnit(_grid, this, center.X, center.Y, live.Kind, config, live.Side, live.Hp, live.MaxHp);
            if (_selectedUnitId == live.Id)
            {
                var pos = GodotCenter(_grid.LogicalCenterToWorld(center.X, center.Y));
                DrawArc(pos, 14f, 0, MathF.Tau, 32, Colors.Yellow, 2f);
            }
        }

        DrawSelectionOverlays(config, frame);
    }

    private void DrawSelectionOverlays(GameConfigRoot config, BattleFrame frame)
    {
        if (_selectedUnitId is not int id) return;
        var unit = frame.Units.FirstOrDefault(u => u.Id == id && u.Alive);
        if (!unit.Alive) return;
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

        if (config.Units.TryGetValue(unit.Kind, out var spec))
        {
            var range = (int)Math.Max(spec.AttackRange ?? 1, spec.AcquisitionRange ?? 1);
            DrawRangeDiamond(unit.Cell.X, unit.Cell.Y, range, new Color(1f, 0.35f, 0.35f, 0.08f));
        }
    }

    private static Vector2 GodotCenter(System.Numerics.Vector2 v) => new(v.X, v.Y);

    private void DrawRangeDiamond(int cx, int cy, int range, Color fill)
    {
        for (var dy = -range; dy <= range; dy++)
        {
            for (var dx = -range; dx <= range; dx++)
            {
                if (Math.Abs(dx) + Math.Abs(dy) > range) continue;
                var poly = _grid.DiamondCorners(cx + dx, cy + dy).Select(c => new Vector2(c.X, c.Y)).ToArray();
                DrawColoredPolygon(poly, fill);
            }
        }
    }
}