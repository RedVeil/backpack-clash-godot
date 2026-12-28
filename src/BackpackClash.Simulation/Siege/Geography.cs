using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

/// <summary>Three passes across a watershed. Obstructions are shaped before resource growth,
/// so harvesting never opens or closes an approach.</summary>
internal sealed class Geography(int seed, Scenario scenario)
{
    private readonly Mulberry32Rng _rng = new(Mulberry32Rng.FormatSeed((uint)seed));
    private readonly Ground[] _map = new Ground[Width * Height];
    private readonly HashSet<int> _passes = [];
    private readonly HashSet<int> _plains = [];
    private int Roll(int n) => (int)(_rng.NextUint32() % n);

    public Kingdom Generate()
    {
        int[] crossings = [1 + Roll(2), 8 + Roll(2), 15 + Roll(3)];
        int span = scenario switch { Scenario.Fortress => 2, Scenario.River => 4, _ => 3 };
        foreach (int y in crossings)
            for (int i = 0; i < span; i++) _passes.Add(y + i);
        int x = 20 + Roll(9), breadth = scenario == Scenario.River ? 4 : 2 + Roll(2);
        int drift = Roll(2) == 1 ? 1 : -1;
        for (int y = 0; y < Height; y++)
        {
            if (Roll(4) == 0) drift *= -1;
            if (Roll(3) != 0) x = Math.Clamp(x + drift, 18, 30);
            for (int i = -1; i < breadth + 1; i++)
                _map[new GridCoord(x + i, y).Index()] = _passes.Contains(y) ? Ground.Bridge : Ground.River;
        }

        // A wide, irregular lake on one bank and spurs along the opposite bank.
        int basin = Roll(2);
        int lakeX = basin == 0 ? 13 : 38 + Roll(5);
        int lakeY = Roll(2) == 0 ? 6 : 13;
        int rx = 3 + Roll(3), ry = 2 + Roll(2);
        for (int dx = -rx; dx <= rx; dx++)
            for (int dy = -ry; dy <= ry; dy++)
                if (dx * dx * ry * ry + dy * dy * rx * rx <= rx * rx * ry * ry + Roll(14))
                    Block(lakeX + dx, lakeY + dy, Ground.Lake);

        int ridges = scenario == Scenario.Fortress ? 7 : 4;
        for (int i = 0; i < ridges; i++)
        {
            int y = new[] { 6, 13, 0, Height - 1 }[i % 4];
            int start = i < 2 && basin == 1 ? 10 : 33 + Roll(8);
            int length = 6 + Roll(7);
            int slope = Roll(2) == 0 ? 1 : -1;
            for (int j = 0; j < length; j++)
            {
                if (Roll(4) == 0) slope = -slope;
                if (Roll(3) == 0) y = Math.Clamp(y + slope, 0, Height - 1);
                int depth = 1 + Roll(scenario == Scenario.Fortress ? 4 : 3);
                for (int k = -1; k < depth; k++) Block(start + j, y + k, Ground.Mountain);
            }
        }
        Connect();
        // Preserve multiple entirely clear building areas on both banks.
        foreach (var origin in new GridCoord[] { new(48, 1), new(48, 8), new(48, 15), new(9, crossings[1]) })
            foreach (var c in Rectangle(origin, 5, 5)) _plains.Add(c.Index());
        foreach (var type in new[] { Ground.Fertile, Ground.Iron, Ground.Forest, Ground.Rock })
        {
            foreach (int region in new[] { 0, 2, 1 }) Grow(type, region, 15 + Roll(7));
            int missing = 40 - _map.Count(t => t == type);
            if (missing > 0) Grow(type, 1, missing + 4);
        }
        return new([.. _map], [], []);
    }

    private void Block(int x, int y, Ground ground)
    {
        if (x < Strip + 1 || x > 46 || y < 0 || y >= Height || _passes.Contains(y)) return;
        int i = y * Width + x;
        if (_map[i] == Ground.Grass) _map[i] = ground;
    }

    // Flood the 2×2 anchor grid. Remove any slivers or islands outside the
    // swept area of a ram. Every smaller footprint can then reach a main lane.
    private void Connect()
    {
        bool[] swept = new bool[_map.Length], seen = new bool[_map.Length];
        var queue = new Queue<int>();
        queue.Enqueue(0);
        while (queue.TryDequeue(out int i))
        {
            if (i < 0 || i >= Width * (Height - 1) || i % Width == Width - 1 || seen[i]) continue;
            seen[i] = true;
            if (!_map[i].Passable() || !_map[i + 1].Passable() ||
                !_map[i + Width].Passable() || !_map[i + Width + 1].Passable()) continue;
            swept[i] = swept[i + 1] = swept[i + Width] = swept[i + Width + 1] = true;
            queue.Enqueue(i - 1);
            queue.Enqueue(i + 1);
            queue.Enqueue(i - Width);
            queue.Enqueue(i + Width);
        }
        for (int i = 0; i < swept.Length; i++)
            if (!swept[i] && _map[i].Passable()) _map[i] = Ground.Mountain;
    }

    private void Grow(Ground kind, int region, int count)
    {
        bool Free(GridCoord p) => p.Inside() && p.X >= Strip && _map[p.Index()] == Ground.Grass && !_plains.Contains(p.Index());
        int cx = new[] { 11 + Roll(5), 27 + Roll(9), 41 + Roll(7) }[region];
        int cy = 1 + Roll(18);
        // Select a rich core, with a bias towards foothills and riverbanks.
        int best = int.MaxValue;
        GridCoord core = default;
        for (int y = 0; y < Height - 1; y++)
            for (int x = Strip; x < Width - 1; x++)
            {
                var c = new GridCoord(x, y);
                if (!Free(c) || !Free(c.Offset(1, 0)) || !Free(c.Offset(0, 1)) || !Free(c.Offset(1, 1))) continue;
                int score = 4 * Math.Abs(x - cx) + 2 * Math.Abs(y - cy) + Roll(8);
                var neighbor = kind == Ground.Fertile ? Ground.River : Ground.Mountain;
                if (x > 1 && (_map[c.Index() - 2] == neighbor || y > 1 && _map[c.Index() - 2 * Width] == neighbor)) score -= 9;
                if (score >= best) continue;
                best = score;
                core = c;
            }
        if (best == int.MaxValue) return;
        var edge = new List<GridCoord>();
        void Add(GridCoord p)
        {
            _map[p.Index()] = kind;
            count--;
            edge.Add(p.Offset(1, 0));
            edge.Add(p.Offset(-1, 0));
            edge.Add(p.Offset(0, 1));
            edge.Add(p.Offset(0, -1));
        }
        foreach (var p in Rectangle(core, 2, 2)) Add(p);
        while (count > 0 && edge.Count > 0)
        {
            int index = Roll(edge.Count);
            var p = edge[index];
            edge.RemoveAt(index);
            if (Free(p)) Add(p);
        }
    }
}
