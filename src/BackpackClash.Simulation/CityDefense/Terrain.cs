using BackpackClash.Simulation.Kingdoms;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;

namespace BackpackClash.Simulation.CityDefense;

/// <summary>Local coordinates keep the first rear column at zero. Extra space
/// extends away from the river so existing routes and saved layouts stay put. Each road has
/// its own flood-fill band, with a bank between bands. Keep the two fort cells
/// and the socket on the river fixed. Every tile supports three marching files.</summary>
public static class Terrain
{
    public const int HomeX = -2, RiverX = 12, Height = 13;
    public const int Width = RiverX - HomeX;
    public static readonly string[] Pieces = ["xx/x.", "xxx", "xx/xx", "xxx/.x.", "xx./.xx", "xxx/x..", "xxx/xx.", "x../xxx/..x", "xxx/xxx"];
    public static readonly string[] Lanes = ["North", "Center", "South"];
    public static int Row(int lane) => 2 + lane * 4;
    public static Cell World(int side, Cell c) => side == 0 ? c : new(2 * RiverX - 1 - c.X, c.Y);
    public static int Distance(Cell a, Cell b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
    public static bool Inside(Cell c) => c.X is >= HomeX and < RiverX && c.Y is >= 0 and < Height;
    public static bool Fixed(Cell c) => c.Y is 2 or 6 or 10 && c.X is 1 or 2 or (RiverX - 1);
    public static HashSet<Cell> Start()
    {
        HashSet<Cell> land = [];
        for (int y = 4; y <= 8; y++)
            for (int x = HomeX; x <= 0; x++) land.Add(new(x, y));
        foreach (int y in new[] { 3, 4, 8, 9 })
            for (int x = 1; x <= 5; x++) land.Add(new(x, y));
        return land;
    }
    public static Cell[]? Route(HashSet<Cell> land, int lane)
    {
        int y = Row(lane);
        Cell fort = new(1, y), gate = new(2, y), goal = new(RiverX - 1, y);
        if (land.Contains(fort) || land.Contains(gate)) return null;
        Queue<Cell> queue = new();
        Dictionary<Cell, Cell> parent = new() { [gate] = fort };
        queue.Enqueue(gate);
        while (queue.TryDequeue(out var here))
        {
            if (here == goal)
            {
                List<Cell> path = [here];
                while (here != fort) path.Add(here = parent[here]);
                path.Reverse();
                return [.. path];
            }
            foreach (var dir in Shapes.Steps)
            {
                var next = here.Shift(dir);
                if (next.X < 2 || !Inside(next) || Math.Abs(next.Y - y) > 1 &&
                    !(lane == 0 && next.Y == 0 || lane == 2 && next.Y == Height - 1)) continue;
                if (!land.Contains(next) && parent.TryAdd(next, here)) queue.Enqueue(next);
            }
        }
        return null;
    }
    public static Cell[][] Paths(HashSet<Cell> land) =>
        Enumerable.Range(0, 3).Select(i => Route(land, i) ?? throw new InvalidDataException("Blocked lane")).ToArray();

    public static string? Check(HashSet<Cell> land, Cell[] cells, out HashSet<Cell> next)
    {
        next = land;
        if (!cells.All(Inside)) return "Keep the whole piece on your half.";
        if (cells.Any(Fixed)) return "Leave the forts and river crossings open.";
        if (cells.Any(land.Contains)) return "Choose empty ground, outside the raised plots.";
        if (!cells.Any(c => c.Touches(land))) return "Join an edge of your raised territory.";
        next = [.. land, .. cells];
        for (int i = 0; i < 3; i++)
            if (Route(next, i) == null) return $"Blocks the {Lanes[i]} lane. Leave a route to its gate.";
        return null;
    }

    public static IEnumerable<(Cell Pos, int Turn)> Fits(HashSet<Cell> land, string shape)
    {
        for (int turn = 0; turn < 4; turn++)
            for (int y = 0; y < Height; y++)
                for (int x = HomeX; x < RiverX; x++)
                    if (Check(land, Shapes.At(shape, turn, new(x, y)), out _) == null) yield return (new(x, y), turn);
    }
}
