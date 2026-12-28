using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public sealed record Board(int Seed, int Side, Scenario Profile, ImmutableArray<Ground> Tiles,
    ImmutableArray<GridCoord> Settlements)
{
    [JsonIgnore] public int Width => Side + 2 * Strip;
    [JsonIgnore] public int End => Side + Strip;
    public bool Interior(GridCoord c) => c.X >= Strip && c.Y >= Strip && c.X < End && c.Y < End;
    public Ground At(GridCoord c) => Tiles[c.Index(Width)];
    public static Board Create(int seed, int side = DefaultSide, Scenario profile = Scenario.Founding)
    {
        if (side is not (48 or 64) || !Enum.IsDefined(profile)) throw new ArgumentOutOfRangeException(nameof(side));
        return new Geography(seed, side, profile).Generate();
    }
}

/// <summary>Four habitable basins around a watershed. Local coordinates rotate and
/// vary with the seed. Routes are checked in footprint space before planting.</summary>
internal sealed class Geography(int seed, int n, Scenario scenario)
{
    private readonly Mulberry32Rng _rng = new(Mulberry32Rng.FormatSeed((uint)seed));
    private readonly Ground[] _map = new Ground[(n + Strip * 2) * (n + Strip * 2)];
    private readonly HashSet<int> _commons = [];
    private int Roll(int k) => (int)(_rng.NextUint32() % k);
    private int W => n + 2 * Strip;
    private int Index(int x, int y) => (y + Strip) * W + x + Strip;
    private bool In(int x, int y) => x >= 0 && x < n && y >= 0 && y < n;
    private int Half => n / 2;

    public Board Generate()
    {
        var villages = new List<GridCoord>();
        int quarter = n / 4;
        for (int i = 0; i < 4; i++)
        {
            var c = new GridCoord(quarter + (i % 2) * Half + Roll(5) - 4, quarter + (i / 2) * Half + Roll(5) - 4);
            villages.Add(c);
            foreach (var p in Rectangle(c.Offset(-2, -2), 8, 8)) _commons.Add(Index(p.X, p.Y));
        }
        // Three broad routes across the watershed. A winding river runs all
        // the way to both coasts, so some deployment columns are unusable.
        int[] passes = [5 + Roll(5), Half - 3 + Roll(6), n - 10 + Roll(5)];
        int span = scenario == Scenario.Fortress ? 3 : scenario == Scenario.River ? 6 : 4;
        int offset = Roll(5) - 2, drift = 1;
        var river = new int[n];
        for (int y = 0; y < n; y++)
        {
            if (Roll(4) == 0) drift = -drift;
            if (Roll(3) != 0) offset = Math.Clamp(offset + drift, -4, 4);
            int center = river[y] = Half + offset;
            int width = scenario == Scenario.River ? 3 : 1;
            for (int x = center - width; x <= center + width; x++)
                _map[Index(x, y)] = passes.Any(p => y >= p && y < p + span) ? Ground.Bridge : Ground.River;
        }
        void Place(int x, int y, Ground terrain)
        {
            if (!In(x, y) || _commons.Contains(Index(x, y))) return;
            int ix = Index(x, y);
            if (_map[ix] == Ground.Grass) _map[ix] = terrain;
        }
        // Spurs run from both coasts into the interior, broken by wide saddles.
        for (int s = 0; s < 2; s++)
        {
            int pass = quarter + Roll(7) - 3;
            int y = Half + Roll(7) - 3;
            for (int j = 0; j < Half - 2; j++)
            {
                if (Roll(3) > 0) y = Math.Clamp(y + Roll(3) - 1, Half - 4, Half + 4);
                if (j >= pass && j < pass + span) continue;
                int x = s == 0 ? j : n - j - 1;
                int depth = Roll(3) + (scenario == Scenario.Fortress ? 3 : 1);
                for (int k = -1; k < depth; k++) Place(x, y + k, Ground.Mountain);
            }
        }
        foreach (var c in villages)
        {
            int sign = c.X < Half ? -1 : 1;
            int vertical = c.Y < Half ? -1 : 1;
            int cx = c.X + 1 + sign * (7 + Roll(4)), cy = c.Y + 1 + vertical * Roll(5);
            int rx = 3 + Roll(3), ry = 3 + Roll(4);
            for (int x = -rx; x <= rx; x++)
                for (int y = -ry; y <= ry; y++)
                    if (x * x * ry * ry + y * y * rx * rx <= rx * rx * ry * ry + Roll(20)) Place(cx + x, cy + y, Ground.Lake);
            int x0 = c.X + 1 + Roll(7) - 3;
            int y0 = c.Y + vertical * (7 + Roll(4));
            for (int i = -5; i < 7; i++)
            {
                y0 += Roll(3) - 1;
                for (int j = 0; j < 2 + Roll(2); j++) Place(x0 + i, y0 + j, Ground.Mountain);
            }
        }
        Connect();
        var board = new Board(seed, n, scenario, [.. _map], []);
        foreach (var c in villages)
        {
            var initial = new Territory(board, [new Building(1, Site.Keep, c.Offset(Strip, Strip))]);
            int dir = c.X < Half ? 1 : -1;
            Grow(c.X + dir * 6, c.Y + 1, Ground.Fertile, 15 + Roll(8), initial);
            Grow(c.X + 1, c.Y + (c.Y < Half ? 7 : -6), Ground.Forest, 20 + Roll(11), initial);
            Grow(c.X, c.Y < Half ? Half - 6 : Half + 6, Ground.Rock, 13 + Roll(7), initial);
            Grow(c.X, c.Y < Half ? c.Y - 8 : c.Y + 10, Ground.Iron, 12 + Roll(7), initial);
        }
        for (int j = 0; j < 4; j++)
        {
            int y = (j * n / 4) + Roll(n / 4);
            Grow(river[y] + (j % 2 == 0 ? 5 : -5), y, Ground.Fertile, 22);
            Grow(Roll(n), Roll(n), Ground.Forest, 25);
        }
        // Very tight river valleys occasionally leave a cluster hemmed
        // in by cliffs. Add an inland seam rather than isolated speckles.
        foreach (var kind in new[] { Ground.Iron, Ground.Rock })
            if (_map.Count(t => t == kind) < 44) Grow(Half, Half, kind, 18);
        int turn = Roll(4);
        GridCoord Transform(GridCoord p, int size)
        {
            for (int i = 0; i < turn; i++) p = new(n - size - p.Y, p.X);
            return p.Offset(Strip, Strip);
        }
        var rotated = new Ground[W * W];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                rotated[Transform(new(x, y), 1).Index(W)] = _map[Index(x, y)];
        return new(seed, n, scenario, [.. rotated], [.. villages.Select(v => Transform(v, 4))]);
    }

    private void Connect()
    {
        // Keep the main 2×2 component. A rare isolated basin is joined by a
        // two-wide pass, then any remaining impassable slivers become cliffs.
        var seen = new bool[_map.Length];
        var swept = new bool[_map.Length];
        var queue = new Queue<int>();
        void Flood()
        {
            Array.Clear(seen); Array.Clear(swept);
            queue.Enqueue(_commons.Min());
            while (queue.TryDequeue(out int i))
            {
                if (seen[i]) continue;
                seen[i] = true;
                if (i % W < Strip || i % W >= n + Strip - 1 || i / W < Strip || i / W >= n + Strip - 1) continue;
                if (!_map[i].Passable() || !_map[i + 1].Passable() || !_map[i + W].Passable() || !_map[i + W + 1].Passable()) continue;
                swept[i] = swept[i + 1] = swept[i + W] = swept[i + W + 1] = true;
                queue.Enqueue(i - 1); queue.Enqueue(i + 1); queue.Enqueue(i - W); queue.Enqueue(i + W);
            }
        }
        Flood();
        foreach (int i in _commons.Order())
        {
            if (swept[i]) continue;
            int a = _commons.Min();
            void Carve(int t)
            {
                foreach (int d in new[] { 0, 1, W, W + 1 })
                    if (!_map[t + d].Passable()) _map[t + d] = _map[t + d] == Ground.Mountain ? Ground.Grass : Ground.Bridge;
            }
            while (a % W != i % W) { a += Math.Sign(i % W - a % W); Carve(a); }
            while (a != i) { a += Math.Sign(i - a) * W; Carve(a); }
            Flood();
        }
        // A chain of lakes can seal a coast. Ensure both halves of each
        // coast admit formations by cutting a short saddle to the main basin.
        for (int side = 0; side < 4; side++)
            for (int half = 0; half < 2; half++)
            {
                int Tile(int t, int d) => side switch
                {
                    0 => Index(t, d),
                    1 => Index(n - 1 - d, t),
                    2 => Index(t, n - 1 - d),
                    _ => Index(d, t)
                };
                int start = half * Half;
                bool Open(int t) => swept[Tile(t, 0)] && swept[Tile(t, 1)];
                if (Enumerable.Range(start, Half - 1).Count(t => Open(t) && Open(t + 1)) >= 4) continue;
                int center = start + Half / 2;
                for (int d = 0; d < Half; d++)
                {
                    if (swept[Tile(center, d)] && swept[Tile(center + 1, d)] && swept[Tile(center, d + 1)] && swept[Tile(center + 1, d + 1)]) break;
                    for (int t = center - 3; t < center + 3; t++)
                    {
                        int i = Tile(t, d);
                        if (!_map[i].Passable()) _map[i] = _map[i] == Ground.River ? Ground.Bridge : Ground.Grass;
                    }
                }
                Flood();
            }
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int i = Index(x, y);
                if (!swept[i] && _map[i].Passable()) _map[i] = Ground.Mountain;
            }
    }

    private void Grow(int x, int y, Ground kind, int count, Territory? initial = null)
    {
        bool Free(int i) => i % W >= Strip && i % W < n + Strip && i / W >= Strip && i / W < n + Strip && _map[i] == Ground.Grass && !_commons.Contains(i);
        int score = int.MaxValue, core = -1;
        var bias = kind == Ground.Fertile ? Ground.River : kind == Ground.Forest ? Ground.Lake : Ground.Mountain;
        for (int r = 0; r < n - 1; r++) for (int col = 0; col < n - 1; col++)
            {
                int i = Index(col, r);
                if (!Free(i) || !Free(i + W) || !Free(i + 1) || !Free(i + 1 + W)) continue;
                int value = 3 * (Math.Abs(x - col) + Math.Abs(y - r)) + Roll(6);
                if (_map[i - 1] == bias || _map[i - W] == bias || _map[i + 2] == bias || _map[i + 2 * W] == bias) value -= 10;
                if (initial != null)
                {
                    var cell = new GridCoord(col + Strip, r + Strip);
                    if (initial.At(cell) == Service.Outside || initial.At(cell.Offset(1, 0)) == Service.Outside ||
                        initial.At(cell.Offset(0, 1)) == Service.Outside || initial.At(cell.Offset(1, 1)) == Service.Outside) value += 500;
                }
                if (value < score) { score = value; core = i; }
            }
        if (core < 0) return;
        List<int> fringe = [];
        void Add(int i)
        {
            _map[i] = kind; count--;
            fringe.Add(i - 1); fringe.Add(i + 1); fringe.Add(i - W); fringe.Add(i + W);
        }
        Add(core); Add(core + 1); Add(core + W); Add(core + W + 1);
        while (count > 0 && fringe.Count > 0)
        {
            int j = Roll(fringe.Count), i = fringe[j];
            fringe[j] = fringe[^1]; fringe.RemoveAt(fringe.Count - 1);
            if (Free(i)) Add(i);
        }
    }
}
