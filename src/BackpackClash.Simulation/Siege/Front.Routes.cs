using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public sealed partial class Front
{
    private readonly PriorityQueue<GridCoord, (int, int)> _open = new();
    private readonly int[] _cost = new int[Width * Height];
    private readonly GridCoord[] _first = new GridCoord[Width * Height];
    private static readonly GridCoord[] Steps = [new(1, 0), new(0, 1), new(0, -1), new(-1, 0)];

    private bool ClearShot(GridCoord from, GridCoord to, bool friendly)
    {
        int n = from.Distance(to);
        for (int i = 1; i < n; i++)
        {
            int x = from.X + (int)Math.Round((to.X - from.X) * i / (double)n);
            int y = from.Y + (int)Math.Round((to.Y - from.Y) * i / (double)n);
            int id = _structures[x + Width * y];
            if (id > 0 && !friendly && Land.City[id - 1].Kind.Barrier()) return false;
        }
        return true;
    }

    private int Obstacle(Fighter u, GridCoord at)
    {
        for (int y = 0; y < u.Stats.Height; y++)
            for (int x = 0; x < u.Stats.Width; x++)
            {
                int id = _structures[at.Offset(x, y).Index()];
                if (id > 0 && (u.Invader || Land.City[id - 1].Kind != Site.Gate)) return id;
            }
        return 0;
    }

    private bool Traffic(Fighter u, GridCoord at)
    {
        for (int y = 0; y < u.Stats.Height; y++)
            for (int x = 0; x < u.Stats.Width; x++)
                if (_occupied[at.Offset(x, y).Index()] is { } other && other != u) return true;
        return false;
    }

    // Weighted A*. A short detour beats breaking a strong wall, especially for infantry.
    // Charge for entering a structure, not for each occupied tile inside it.
    private GridCoord Route(Fighter u, GridCoord goal, bool breach)
    {
        goal = new(Math.Min(goal.X, Width - u.Stats.Width), Math.Min(goal.Y, Height - u.Stats.Height));
        Array.Fill(_cost, int.MaxValue);
        _open.Clear();
        _first[u.At.Index()] = u.At;
        _cost[u.At.Index()] = 0;
        _open.Enqueue(u.At, (0, 0));
        int serial = 0;
        while (_open.TryDequeue(out var c, out _))
        {
            if (c == goal) return _first[c.Index()];
            int previous = Obstacle(u, c);
            foreach (var d in Steps)
            {
                var next = c.Offset(d.X, d.Y);
                if (next.X < 0 || next.Y < 0 || next.X + u.Stats.Width > Width || next.Y + u.Stats.Height > Height) continue;
                int ix = next.Index(), cost = _cost[c.Index()] + 10;
                if (cost >= _cost[ix]) continue;
                int id = Obstacle(u, next);
                if (id != 0 && !breach) continue;
                if (id != 0 && id != previous && id != _structures[goal.Index()])
                    cost += _hp[id] * (u.Order.Unit == Product.Ram ? 2 : 8) / 10;
                if (next != goal && Traffic(u, next)) cost += c == u.At && u.Waiting >= 2 ? 80 : 24;
                if (cost >= _cost[ix]) continue;
                _cost[ix] = cost;
                _first[ix] = c == u.At ? next : _first[c.Index()];
                int h = Math.Abs(goal.X - next.X) + Math.Abs(goal.Y - next.Y);
                _open.Enqueue(next, (cost + 10 * h, serial++));
            }
        }
        return u.At;
    }
}
