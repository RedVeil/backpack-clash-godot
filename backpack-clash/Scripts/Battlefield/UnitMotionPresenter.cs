using BackpackClash.Simulation.SandCombat;

namespace BackpackClash.Battlefield;

/// <summary>Queues single-tile motion segments for cosmetic interpolation between logical ticks.</summary>
public sealed class UnitMotionPresenter
{
    private readonly Dictionary<int, Queue<(double FromX, double FromY, double ToX, double ToY)>> _segments = [];
    private readonly Dictionary<int, (double FromX, double FromY, double ToX, double ToY, double Duration, double Elapsed)> _active = [];
    private bool _snapLogical;

    public void Clear()
    {
        _segments.Clear();
        _active.Clear();
        _snapLogical = false;
    }

    public void SetSnapLogical(bool snap)
    {
        _snapLogical = snap;
        if (snap) SnapToLogical();
    }

    public void SnapToLogical()
    {
        _active.Clear();
        foreach (var queue in _segments.Values)
            queue.Clear();
    }

    public void OnTickAdvanced(BattleFrame before, BattleFrame after, double tickDurationSeconds)
    {
        var beforePos = before.Units.ToDictionary(u => u.Id, BattleUnitPosition.LogicalCenter);
        foreach (var unit in after.Units)
        {
            if (!unit.Alive || !unit.Moved) continue;
            if (!beforePos.TryGetValue(unit.Id, out var from)) from = BattleUnitPosition.LogicalCenter(unit);
            var to = BattleUnitPosition.LogicalCenter(unit);
            if (NearlyEqual(from, to)) continue;
            if (!_segments.TryGetValue(unit.Id, out var queue))
            {
                queue = new Queue<(double, double, double, double)>();
                _segments[unit.Id] = queue;
            }

            queue.Enqueue((from.X, from.Y, to.X, to.Y));
        }

        if (_snapLogical) SnapToLogical();
        else EnsureActive(tickDurationSeconds);
    }

    public void AdvanceInterpolation(double deltaSeconds, double tickDurationSeconds)
    {
        if (_snapLogical) return;
        var finished = new List<int>();
        foreach (var (id, state) in _active)
        {
            var elapsed = state.Elapsed + deltaSeconds;
            if (elapsed >= state.Duration)
                finished.Add(id);
            else
                _active[id] = state with { Elapsed = elapsed };
        }

        foreach (var id in finished)
        {
            _active.Remove(id);
            EnsureActive(tickDurationSeconds);
        }
    }

    public bool TryGetVisualCenter(int unitId, BattleUnit logical, out (double X, double Y) center)
    {
        center = BattleUnitPosition.LogicalCenter(logical);
        if (_snapLogical) return false;
        if (_active.TryGetValue(unitId, out var motion))
        {
            var t = motion.Duration <= 0 ? 1 : Math.Clamp(motion.Elapsed / motion.Duration, 0, 1);
            center = (
                motion.FromX + (motion.ToX - motion.FromX) * t,
                motion.FromY + (motion.ToY - motion.FromY) * t);
            return true;
        }

        return false;
    }

    private void EnsureActive(double tickDurationSeconds)
    {
        foreach (var (id, queue) in _segments)
        {
            if (_active.ContainsKey(id) || queue.Count == 0) continue;
            var (fx, fy, tx, ty) = queue.Dequeue();
            _active[id] = (fx, fy, tx, ty, tickDurationSeconds, 0);
        }
    }

    private static bool NearlyEqual((double X, double Y) a, (double X, double Y) b) =>
        Math.Abs(a.X - b.X) < 0.001 && Math.Abs(a.Y - b.Y) < 0.001;
}