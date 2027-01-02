using BackpackClash.Simulation.Kingdoms;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;

namespace BackpackClash.Simulation.CityDefense;

public sealed record Opening(Cell Origin, int Turn, Cell North, Cell Center, Cell South)
{
    public static readonly Opening Default = new(new(-2, 3), 0, new(1, 1), new(6, 6), new(1, 11));
    public static readonly Opening Classic = new(new(-2, 3), 0, new(1, 2), new(1, 6), new(1, 10));
    public Cell Fort(int lane) => lane switch
    {
        0 => North, 1 => Center, 2 => South, _ => throw new ArgumentOutOfRangeException(nameof(lane))
    };
    public Cell Gate(int lane) => Fort(lane).Shift(Shapes.Steps[0]);
    public HashSet<Cell> Plots() => [.. Shapes.At(Terrain.Island, Turn, Origin)];
    public Opening Move(int lane, Cell pos) => lane switch
    {
        0 => this with { North = pos }, 1 => this with { Center = pos }, 2 => this with { South = pos },
        _ => throw new ArgumentOutOfRangeException(nameof(lane))
    };

    // Rotate occupied cells, not the item's top-left corner. This also handles
    // asymmetric footprints whose bounding box has an empty corner.
    public Item Carry(Item item, Opening next)
    {
        if (item.Pos == null) return item;
        int turns = (next.Turn - Turn + 4) % 4;
        var cells = item.Cells.Select(c => new Cell(c.X - Origin.X, c.Y - Origin.Y)).ToArray();
        for (int i = 0; i < turns; i++)
        {
            int bottom = Shapes.Tiles(Terrain.Island, (Turn + i) % 4).Max(c => c.Y);
            for (int k = 0; k < cells.Length; k++) cells[k] = new(bottom - cells[k].Y, cells[k].X);
        }
        var corner = new Cell(cells.Min(c => c.X), cells.Min(c => c.Y));
        return item with { Pos = next.Origin.Shift(corner), Turn = (item.Turn + turns) % 4 };
    }
}

public static class Terrain
{
    public const int HomeX = -2, RiverX = 12, Height = 13;
    public const int Width = RiverX - HomeX;
    public const string Island = "...xxxxx/xxxxxxxx/xxx...../xxx...../xxx...../xxxxxxxx/...xxxxx";
    // Links from bastion to socket, excluding the common half bridge.
    public const int MinOpening = 4, MaxOpening = 20;
    public static readonly string[] Pieces = ["xx/x.", "xxx", "xx/xx", "xxx/.x.", "xx./.xx", "xxx/x..", "xxx/xx.", "x../xxx/..x", "xxx/xxx"];
    public static readonly string[] Lanes = ["North", "Center", "South"];
    public static int Row(int lane) => 2 + lane * 4;
    public static Cell World(int side, Cell c) => side == 0 ? c : new(2 * RiverX - 1 - c.X, c.Y);
    public static int Distance(Cell a, Cell b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    public static bool Inside(Cell c) => c.X is >= HomeX and < RiverX && c.Y is >= 0 and < Height;
    static Cell Goal(int lane) => new(RiverX - 1, Row(lane));

    // A* over (cell, heading). Price a bend well below a step, prefer a
    // straight exit onto the bridge and use insertion order to resolve ties.
    static Cell[]? Route(Opening start, int lane, HashSet<Cell> walls)
    {
        Cell gate = start.Gate(lane), goal = Goal(lane);
        const int stride = Width * Height, step = 32;
        static int Index(Cell c, int dir) => dir * stride + c.Y * Width + c.X - HomeX;
        static Cell At(int key) => new(key % Width + HomeX, key % stride / Width);
        Span<int> parent = stackalloc int[stride * 4];
        Span<int> cost = stackalloc int[stride * 4];
        cost.Fill(int.MaxValue);
        PriorityQueue<int, (int Cost, int Order)> queue = new();
        int root = Index(gate, 0), order = 0;
        cost[root] = 0;
        queue.Enqueue(root, (0, order++));
        while (queue.TryDequeue(out int key, out _))
        {
            var c = At(key);
            if (c == goal)
            {
                List<Cell> path = [];
                for (; key != root; key = parent[key]) path.Add(At(key));
                path.Add(gate);
                path.Add(start.Fort(lane));
                path.Reverse();
                return [.. path];
            }
            for (int dir = 0; dir < 4; dir++)
            {
                var next = c.Shift(Shapes.Steps[dir]);
                if (!Inside(next) || next.X == RiverX - 1 && next != goal || walls.Contains(next)) continue;
                int index = Index(next, dir);
                int price = cost[key] + step + (dir == key / stride ? 0 : 1);
                if (price >= cost[index]) continue;
                cost[index] = price;
                parent[index] = key;
                queue.Enqueue(index, (price + Distance(next, goal) * step, order++));
            }
        }
        return null;
    }

    static readonly int[][] Orders = [[0,1,2], [2,1,0], [1,0,2], [1,2,0], [0,2,1], [2,0,1]];

    public static string? Solve(Opening start, HashSet<Cell> land, out Cell[][] paths)
    {
        paths = [];
        if (start.Turn is < 0 or > 3 || land.Any(c => !Inside(c) || c.X == RiverX - 1))
            return "Keep all plots on your bank, clear of the river.";
        if (start.North.Y >= start.Center.Y || start.Center.Y >= start.South.Y)
            return "Keep North above Center and Center above South.";
        HashSet<Cell> walls = [.. land];
        for (int lane = 0; lane < 3; lane++)
        {
            var fort = start.Fort(lane);
            var gate = start.Gate(lane);
            if (!Inside(fort) || gate.X >= RiverX - 1)
                return $"Leave room on your bank for the {Lanes[lane]} gate.";
            if (!walls.Add(fort) || !walls.Add(gate))
                return $"Leave the {Lanes[lane]} bastion and its forward gate clear.";
        }
        // Try each lane first. A committed road is a wall, including its
        // bends. Never route through another army's spawn or bridge socket.
        int best = int.MaxValue;
        foreach (var order in Orders)
        {
            var busy = new HashSet<Cell>(walls);
            var candidate = new Cell[3][];
            int total = 0;
            foreach (int i in order)
            {
                var path = Route(start, i, busy);
                if (path == null)
                {
                    if (total == 0) return $"Blocks the {Lanes[i]} lane. Leave an approach to its bridge.";
                    break;
                }
                candidate[i] = path;
                busy.UnionWith(path);
                total += path.Length;
            }
            if (candidate.Contains(null) || total >= best) continue;
            paths = candidate;
            best = total;
            // Each path reached its lower bound. No permutation can improve it.
            if (total == 3 + order.Sum(i => Distance(start.Fort(i), Goal(i)))) break;
        }
        return paths.Length == 0 ? "Blocks independent lanes. Make room for three separate roads." : null;
    }

    public static string? ValidateOpening(Opening start, out HashSet<Cell> land)
    {
        if (start.Turn is < 0 or > 3) { land = []; return "Use quarter turns for the starting land."; }
        land = start.Plots();
        if (Solve(start, land, out var paths) is { } error) return error;
        for (int i = 0; i < 3; i++)
        {
            int length = paths[i].Length - 1;
            if (length < MinOpening || length > MaxOpening)
                return $"{Lanes[i]} road is {length} tiles. Start with {MinOpening}–{MaxOpening} tiles.";
        }
        return null;
    }

    public static Cell[][] Paths(City city) => Solve(city.Starting, city.Land, out var paths) is { } error
        ? throw new InvalidDataException(error) : paths;

    public static string? Check(City city, Cell[] cells, out HashSet<Cell> next)
    {
        next = city.Land;
        if (!cells.All(Inside)) return "Keep the whole piece on your half.";
        if (cells.Any(next.Contains)) return "Choose empty ground, outside the raised plots.";
        if (!cells.Any(c => c.Touches(city.Land))) return "Join an edge of your raised territory.";
        next = [.. city.Land, .. cells];
        return Solve(city.Starting, next, out _);
    }

    public static IEnumerable<(Cell Pos, int Turn)> Fits(City city, string shape)
    {
        for (int turn = 0; turn < 4; turn++)
            for (int y = 0; y < Height; y++)
                for (int x = HomeX; x < RiverX; x++)
                    if (Check(city, Shapes.At(shape, turn, new(x, y)), out _) == null) yield return (new(x, y), turn);
    }
}
