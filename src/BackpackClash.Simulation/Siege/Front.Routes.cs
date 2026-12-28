using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public sealed partial class Front
{
    private readonly PriorityQueue<GridCoord, (int, int)> _open = new();
    private readonly int[] _cost;
    private readonly GridCoord[] _first;
    private static readonly GridCoord[] Steps = [new(1, 0), new(0, 1), new(0, -1), new(-1, 0)];

    private bool ClearShot(GridCoord from, GridCoord to, bool friendly)
    {
        int n = from.Distance(to);
        for (int i = 1; i < n; i++)
        {
            int x = from.X + (int)Math.Round((to.X - from.X) * i / (double)n);
            int y = from.Y + (int)Math.Round((to.Y - from.Y) * i / (double)n);
            int id = _structures[x + Width * y];
            if (Land.Map[x + Width * y] == Ground.Mountain) return false;
            if (id > 0 && !friendly && Land.City[id - 1].Kind.Barrier()) return false;
        }
        return true;
    }

    private int Obstacle(Fighter u, GridCoord at)
    {
        for (int y = 0; y < u.Stats.Height; y++)
            for (int x = 0; x < u.Stats.Width; x++)
            {
                int id = _structures[at.Offset(x, y).Index(Width)];
                if (id > 0 && (u.Invader || Land.City[id - 1].Kind != Site.Gate)) return id;
            }
        return 0;
    }

    private bool Traffic(Fighter u, GridCoord at)
    {
        for (int y = 0; y < u.Stats.Height; y++)
            for (int x = 0; x < u.Stats.Width; x++)
                if (_occupied[at.Offset(x, y).Index(Width)] is { } other && other != u) return true;
        return false;
    }

    private readonly Dictionary<(int Width, int Height, bool Reroute), int[]> _fields = new();

    // A wide column and a narrow column can require opposite turns at a
    // saddle. Give followers a detour around queues which have stopped moving.
    private int Congestion(Fighter u, GridCoord at)
    {
        for (int y = 0; y < u.Stats.Height; y++)
            for (int x = 0; x < u.Stats.Width; x++)
                if (_occupied[at.Offset(x, y).Index(Width)] is { Invader: true } other && Tick - other.Moved >= 20) return 95;
        return 0;
    }

    private bool Inside(Fighter u, GridCoord at) => Land.Board.Interior(at) && Land.Board.Interior(at.Offset(u.Stats.Width - 1, u.Stats.Height - 1));
    private int Terrain(Fighter u, GridCoord at)
    {
        if (!Inside(u, at)) return -1;
        int cost = 0;
        for (int y = 0; y < u.Stats.Height; y++)
            for (int x = 0; x < u.Stats.Width; x++)
            {
                var tile = Land.Map[at.Offset(x, y).Index(Width)];
                if (!tile.Passable()) return -1;
                if (tile == Ground.Forest) cost = 6;
            }
        return cost;
    }

    private int Entry(Fighter u, int id)
    {
        if (id <= 1) return 0;
        // A column can focus damage on one segment. Rams prefer short breaches.
        return _hp[id] * (u.Order.Unit == Product.Ram ? 2 : 5) / 10;
    }

    // One reverse cost field per footprint, rebuilt after each breach. All shapes
    // of the Keep are sources. A structure costs once on entry, regardless of depth.
    private GridCoord March(Fighter u)
    {
        bool reroute = u.Waiting >= 5 || Tick - u.LastProgress >= 50;
        if (reroute) u.DetourUntil = Tick + 50;
        reroute = u.DetourUntil > Tick;
        var shape = (u.Stats.Width, u.Stats.Height, reroute);
        if (!_fields.TryGetValue(shape, out var dist))
        {
            FieldBuilds++; dist = new int[Land.Map.Length];
            Array.Fill(dist, int.MaxValue);
            _fields.Add(shape, dist);
            _open.Clear();
            int serial = 0;
            foreach (var target in _cells[1])
            {
                if (Terrain(u, target) < 0) continue;
                dist[target.Index(Width)] = 0;
                _open.Enqueue(target, (0, serial++));
            }
            while (_open.TryDequeue(out var c, out var priority))
            {
                if (dist[c.Index(Width)] < priority.Item1) continue;
                int id = Obstacle(u, c);
                int cost = priority.Item1 + 10 + Terrain(u, c) + (reroute ? Congestion(u, c) : 0);
                foreach (var d in Steps)
                {
                    var prev = c.Offset(d.X, d.Y);
                    if (Terrain(u, prev) < 0 || cost >= dist[prev.Index(Width)]) continue;
                    int total = cost + (id == 0 || id == Obstacle(u, prev) ? 0 : Entry(u, id));
                    if (total >= dist[prev.Index(Width)]) continue;
                    dist[prev.Index(Width)] = total;
                    _open.Enqueue(prev, (total, serial++));
                }
            }
        }
        int current = dist[u.At.Index(Width)];
        if (current < u.BestRoute)
        {
            u.BestRoute = current;
            u.LastProgress = Tick;
        }
        var best = u.At;
        int score = int.MaxValue;
        foreach (var d in Steps)
        {
            var next = u.At.Offset(d.X, d.Y);
            if (!next.Inside(Width) || dist[next.Index(Width)] == int.MaxValue) continue;
            // Let congested columns flow around each other, but never let
            // repeated lateral detours reverse the march indefinitely.
            if ((u.Stats.Width > 1 || Tick - u.LastProgress > 60) && dist[next.Index(Width)] >= current) continue;
            int value = dist[next.Index(Width)] + Terrain(u, next) + Entry(u, Obstacle(u, next));
            if (Traffic(u, next)) value += reroute ? 120 : 14 + Math.Min(u.Waiting * 3, 10);
            if (next == u.From) value += 16;
            if (value >= score) continue;
            score = value;
            best = next;
        }
        return best;
    }

    // Bounded local search for intercepts and raids. Stop within reach, so a
    // knight or ram need not be able to occupy a target's exact anchor.
    private GridCoord Route(Fighter u, GridCoord goal, bool breach)
    {
        LocalSearches++; goal = new(Math.Min(goal.X, Width - u.Stats.Width), Math.Min(goal.Y, Width - u.Stats.Height));
        Array.Fill(_cost, int.MaxValue);
        _open.Clear();
        _first[u.At.Index(Width)] = u.At;
        _cost[u.At.Index(Width)] = 0;
        _open.Enqueue(u.At, (0, 0));
        int serial = 0;
        int budget = 90;
        while (budget-- > 0 && _open.TryDequeue(out var c, out _))
        {
            if (c == goal || c != u.At && Math.Abs(c.X - goal.X) + Math.Abs(c.Y - goal.Y) == 1 && (breach || Obstacle(u, goal) != 0))
                return _first[c.Index(Width)];
            int previous = Obstacle(u, c);
            foreach (var d in Steps)
            {
                var next = c.Offset(d.X, d.Y);
                int terrain = Terrain(u, next);
                if (terrain < 0) continue;
                int ix = next.Index(Width), cost = _cost[c.Index(Width)] + 10 + terrain;
                if (cost >= _cost[ix]) continue;
                int id = Obstacle(u, next);
                if (id != 0 && !breach) continue;
                if (id != 0 && id != previous && id != _structures[goal.Index(Width)])
                    cost += Entry(u, id);
                if (next != goal && Traffic(u, next)) cost += c == u.At && u.Waiting >= 2 ? 80 : 24;
                if (cost >= _cost[ix]) continue;
                _cost[ix] = cost;
                _first[ix] = c == u.At ? next : _first[c.Index(Width)];
                int h = Math.Abs(goal.X - next.X) + Math.Abs(goal.Y - next.Y);
                _open.Enqueue(next, (cost + 10 * h, serial++));
            }
        }
        return u.At;
    }
}
