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
        else EnsureAllActive(tickDurationSeconds);
    }

    public void AdvanceInterpolation(double deltaSeconds, double tickDurationSeconds)
    {
        if (_snapLogical || deltaSeconds <= 0) return;
        var unitIds = _active.Keys.Concat(_segments.Keys).Distinct().ToList();
        foreach (var unitId in unitIds)
        {
            var budget = deltaSeconds;
            while (budget > 0)
            {
                if (!_active.ContainsKey(unitId))
                {
                    if (!TryStartNextSegment(unitId, tickDurationSeconds)) break;
                }

                if (!_active.TryGetValue(unitId, out var motion)) break;
                var remaining = motion.Duration - motion.Elapsed;
                if (remaining <= 0)
                {
                    _active.Remove(unitId);
                    continue;
                }

                if (budget < remaining)
                {
                    _active[unitId] = motion with { Elapsed = motion.Elapsed + budget };
                    budget = 0;
                }
                else
                {
                    budget -= remaining;
                    _active.Remove(unitId);
                    TryStartNextSegment(unitId, tickDurationSeconds);
                    if (budget <= 0) break;
                }
            }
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

    private void EnsureAllActive(double tickDurationSeconds)
    {
        foreach (var id in _segments.Keys)
            TryStartNextSegment(id, tickDurationSeconds);
    }

    private bool TryStartNextSegment(int unitId, double tickDurationSeconds)
    {
        if (_active.ContainsKey(unitId)) return true;
        if (!_segments.TryGetValue(unitId, out var queue) || queue.Count == 0) return false;
        var (fx, fy, tx, ty) = queue.Dequeue();
        _active[unitId] = (fx, fy, tx, ty, tickDurationSeconds, 0);
        return true;
    }

    private static bool NearlyEqual((double X, double Y) a, (double X, double Y) b) =>
        Math.Abs(a.X - b.X) < 0.001 && Math.Abs(a.Y - b.Y) < 0.001;
}