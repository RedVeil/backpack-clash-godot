using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public sealed record Board(int Seed, int Side, Scenario Profile, ImmutableArray<Ground> Tiles,
    ImmutableArray<GridCoord> Settlements)
{
    public static readonly int[] Sizes = [48, 72, 96];
    [JsonIgnore] public int Width => Side + 2 * Strip;
    [JsonIgnore] public int End => Side + Strip;
    public bool Interior(GridCoord c) => c.X >= Strip && c.Y >= Strip && c.X < End && c.Y < End;
    public bool CanFound(GridCoord at) => Settlements.IsEmpty || at.Distance(Settlements[0]) <= 3;
    public Ground At(GridCoord c) => Tiles[c.Index(Width)];
    public static Board Create(int seed, int side = DefaultSide, Scenario profile = Scenario.Founding)
    {
        if (!Sizes.Contains(side) || !Enum.IsDefined(profile)) throw new ArgumentOutOfRangeException(nameof(side));
        return new Geography(seed, side, profile).Generate();
    }
}

/// <summary>Grow a watershed and broken ridges before choosing a settlement.
/// Reject disconnected coasts instead of carving roads through the landscape.</summary>
internal sealed class Geography(int seed, int n, Scenario scenario)
{
    private readonly Mulberry32Rng _rng = new(Mulberry32Rng.FormatSeed((uint)seed));
    private readonly Ground[] _map = new Ground[(n + Strip * 2) * (n + Strip * 2)];
    private int Roll(int k) => (int)(_rng.NextUint32() % k);
    private int W => n + 2 * Strip;
    private int Index(int x, int y) => (y + Strip) * W + x + Strip;
    private GridCoord Cell(int i) => new(i % W, i / W);
    private bool In(int i) => i % W >= Strip && i % W < n + Strip && i / W >= Strip && i / W < n + Strip;
    private bool Square(int i, Func<int, bool> fits) => fits(i) && fits(i + 1) && fits(i + W) && fits(i + W + 1);
    private IEnumerable<int> Area()
    {
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) yield return Index(x, y);
    }

    private void Landscape()
    {
        void Brush(int x, int y, int r, Ground type)
        {
            for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++)
            {
                if (x + i < 0 || y + j < 0 || x + i >= n || y + j >= n || i*i + j*j > r*r + Roll(2)) continue;
                _map[Index(x+i, y+j)] = type;
            }
        }
        // Curving spines with a correlated heading, variable widths and gaps.
        int ranges = n * n / (scenario == Scenario.Fortress ? 325 : 470) + 2;
        for (int k = 0; k < ranges; k++)
        {
            int x = Roll(n), y = Roll(n), dx = Roll(2) * 2 - 1, dy = Roll(3)-1;
            bool vertical = Roll(2) == 1;
            int length = 8 + Roll(22), gap = Roll(length);
            for (int i = 0; i < length; i++)
            {
                if (Math.Abs(i - gap) > 3) Brush(vertical ? y : x, vertical ? x : y, 1 + Roll(2), Ground.Mountain);
                if (Roll(4) == 0) dy = Math.Clamp(dy + Roll(3)-1, -1, 1);
                x += dx; y += dy;
            }
        }
        for (int k = 0; k < n*n/850 + 1; k++)
        {
            int x = Roll(n), y = Roll(n);
            for (int j = 0; j < 7; j++)
            {
                Brush(x, y, 2 + Roll(3), Ground.Lake);
                x += Roll(5)-2; y += Roll(5)-2;
            }
        }
        bool turn = Roll(2) == 0;
        int offset = n/5 + Roll(n*3/5), drift = Roll(3)-1, fork = n/4 + Roll(n/2);
        int next = 5 + Roll(12), width = scenario == Scenario.River ? 2 : 1;
        for (int i = 0; i < n; i++)
        {
            if (Roll(4) == 0) drift = Roll(3)-1;
            offset = Math.Clamp(offset + (Roll(3) == 0 ? 0 : drift), 3, n-4);
            if (i > next+4) next += 14 + Roll(14);
            bool crossing = i >= next;
            for (int j = -width; j <= width; j++)
                _map[turn ? Index(i,offset+j) : Index(offset+j,i)] = crossing ? Ground.Bridge : Ground.River;
            if (i != fork) continue;
            int dir = Roll(2)*2-1, d = fork;
            for (int j = 1; j < n/4 + 2; j++)
            {
                if (Roll(2) == 0) d += Roll(3)-1;
                int a = offset+j*dir;
                Brush(turn ? d : a, turn ? a : d, 1, j is > 5 and < 11 ? Ground.Bridge : Ground.River);
            }
        }
    }

    public Board Generate()
    {
        while (true)
        {
            Array.Clear(_map);
            Landscape();
            // Find grass in the interior, allowing considerable variation in
            // distance to the four coasts. Preserve room beside the free Keep.
            int origin = -1;
            for (int j = 0; j < 400; j++)
            {
                int margin = n/4;
                int i = Index(margin + Roll(n-2*margin-3), margin + Roll(n-2*margin-3));
                if (!Rectangle(Cell(i).Offset(-2,-1), 7, 6).All(c => _map[c.Index(W)] == Ground.Grass)) continue;
                origin = i; break;
            }
            if (origin < 0 || !Connected(origin)) continue;
            if (!_map.Contains(Ground.River) || !_map.Contains(Ground.Lake) || !_map.Contains(Ground.Bridge)) continue;
            if (!Plant(origin)) continue;
            return new(seed, n, scenario, [.. _map], [Cell(origin)]);
        }
    }

    private bool Connected(int start)
    {
        var seen = new bool[_map.Length];
        var swept = new bool[_map.Length];
        var queue = new Queue<int>();
        bool Walk(int i) => In(i) && _map[i].Passable();
        queue.Enqueue(start);
        while (queue.TryDequeue(out int i))
        {
            if (seen[i]) continue;
            seen[i] = true;
            if (!Square(i, Walk)) continue;
            swept[i] = swept[i+1] = swept[i+W] = swept[i+W+1] = true;
            queue.Enqueue(i-1); queue.Enqueue(i+1); queue.Enqueue(i-W); queue.Enqueue(i+W);
        }
        if (swept.Count(t => t) < n*n*59/100) return false;
        foreach (int i in Area())
            if (!swept[i] && _map[i].Passable()) _map[i] = Ground.Mountain;
        foreach (int edge in Enumerable.Range(0,4))
        {
            int Mouth(int t) => edge switch
            {
                0 => Index(t,0), 1 => Index(t,n-2), 2 => Index(0,t), _ => Index(n-2,t)
            };
            if (Enumerable.Range(0,n-1).Count(t => Square(Mouth(t), Walk)) < n/4) return false;
        }
        return true;
    }

    private bool Plant(int origin)
    {
        int[] steps = [1,-1,W,-W];
        // Expansion distances, not concentric rings. The second flood covers
        // every possible Keep footprint, even a site across a narrow inlet.
        int[] Distance(int pad)
        {
            var distance = Enumerable.Repeat(int.MaxValue, _map.Length).ToArray();
            var q = new Queue<int>();
            foreach (var c in Rectangle(Cell(origin).Offset(-pad,-pad),4+2*pad,4+2*pad))
            {
                int i = c.Index(W);
                if (!_map[i].Passable()) continue;
                distance[i] = 0; q.Enqueue(i);
            }
            while (q.TryDequeue(out int i))
                foreach (int d in steps)
                    if (In(i+d) && distance[i+d] == int.MaxValue && _map[i+d].Passable())
                    { distance[i+d] = distance[i]+1; q.Enqueue(i+d); }
            return distance;
        }
        int radius = Site.Keep.Radius();
        var home = Distance(0);
        var fringe = Distance(3);
        bool Clear(int i) => In(i) && _map[i] == Ground.Grass && home[i] >= 4;
        bool Nearby(int i) => Clear(i) && home[i] <= radius - 4;
        bool Outer(int i) => Clear(i) && fringe[i] > radius;
        var cores = Area().Where(i => Square(i, Nearby)).ToList();
        bool Patch(Ground kind, int count, List<int> choices, Func<int,bool> allowed)
        {
            while (choices.Count > 0)
            {
                int at = Roll(choices.Count), core = choices[at];
                choices[at] = choices[^1]; choices.RemoveAt(choices.Count-1);
                if (!Square(core, allowed)) continue;
                var growth = new List<int>();
                void Add(int i)
                {
                    _map[i] = kind;
                    count--;
                    foreach (int d in steps) growth.Add(i+d);
                }
                Add(core); Add(core+1); Add(core+W); Add(core+W+1);
                while (count > 0 && growth.Count != 0)
                {
                    int j = Roll(growth.Count), i = growth[j];
                    growth[j] = growth[^1]; growth.RemoveAt(growth.Count-1);
                    if (allowed(i)) Add(i);
                }
                return true;
            }
            return false;
        }
        foreach (var kind in new[] {Ground.Fertile, Ground.Forest, Ground.Rock, Ground.Forest})
            if (!Patch(kind, 5 + Roll(2), cores, Nearby)) return false;
        if ((scenario == Scenario.Farmland || Roll(3) != 0) && !Patch(Ground.Fertile, 5, cores, Nearby)) return false;
        var outer = Area().Where(i => Square(i, Outer)).ToList();
        var iron = outer.Where(i => home[i] <= radius + Kingdom.Vision - 1 && Square(i, j => home[j] <= radius+8)).ToList();
        if (!Patch(Ground.Iron, 9 + Roll(7), iron, Outer)) return false;
        foreach (var kind in new[] { Ground.Fertile, Ground.Forest, Ground.Rock, Ground.Iron })
        {
            int target = n*n / (kind == Ground.Forest ? 16 : kind == Ground.Fertile ? 23 : 38);
            int total = _map.Count(t => t == kind);
            while (total < target)
            {
                int size = 6 + Roll(kind is Ground.Forest or Ground.Fertile ? 42 : 19);
                if (!Patch(kind, size, outer, Outer)) return false;
                total += size;
            }
        }
        return true;
    }
}
