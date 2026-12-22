using BackpackClash.Simulation.SandCombat;

namespace BackpackClash.Battlefield;

/// <summary>Queues single-tile motion segments for cosmetic interpolation between logical ticks.</summary>
public sealed class UnitMotionPresenter
{
    private readonly Dictionary<int, Queue<(double FromX, double FromY, double ToX, double ToY)>> _segments = [];
    private readonly Dictionary<int, (double FromX, double FromY, double ToX, double ToY, double Duration, double Elapsed)> _active = [];

    public void Clear()
    {
        _segments.Clear();
        _active.Clear();
    }

    public void OnTickAdvanced(BattleFrame before, BattleFrame after, double tickDurationSeconds)
    {
        var beforePos = before.Units.ToDictionary(u => u.Id, LogicalCenter);
        foreach (var unit in after.Units)
        {
            if (!unit.Alive || !unit.Moved) continue;
            if (!beforePos.TryGetValue(unit.Id, out var from)) from = LogicalCenter(unit);
            var to = LogicalCenter(unit);
            if (NearlyEqual(from, to)) continue;
            if (!_segments.TryGetValue(unit.Id, out var queue))
            {
                queue = new Queue<(double, double, double, double)>();
                _segments[unit.Id] = queue;
            }

            queue.Enqueue((from.X, from.Y, to.X, to.Y));
        }

        EnsureActive(tickDurationSeconds);
    }

    public void AdvanceInterpolation(double deltaSeconds, double tickDurationSeconds)
    {
        var finished = new List<int>();
        foreach (var (id, state) in _active)
        {
            var elapsed = state.Elapsed + deltaSeconds;
            if (elapsed >= state.Duration)
            {
                finished.Add(id);
            }
            else
            {
                _active[id] = state with { Elapsed = elapsed };
            }
        }

        foreach (var id in finished)
        {
            _active.Remove(id);
            EnsureActive(tickDurationSeconds);
        }
    }

    public bool TryGetVisualCenter(int unitId, BattleUnit logical, out (double X, double Y) center)
    {
        if (_active.TryGetValue(unitId, out var motion))
        {
            var t = motion.Duration <= 0 ? 1 : Math.Clamp(motion.Elapsed / motion.Duration, 0, 1);
            center = (
                motion.FromX + (motion.ToX - motion.FromX) * t,
                motion.FromY + (motion.ToY - motion.FromY) * t);
            return true;
        }

        center = LogicalCenter(logical);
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

    private static (double X, double Y) LogicalCenter(BattleUnit unit) =>
        (unit.TargetX, unit.TargetY);

    private static bool NearlyEqual((double X, double Y) a, (double X, double Y) b) =>
        Math.Abs(a.X - b.X) < 0.001 && Math.Abs(a.Y - b.Y) < 0.001;
}