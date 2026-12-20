using System.Collections.Immutable;
using System.Text.Json;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Geometry;

public readonly record struct FootprintCell(int X, int Y);

public readonly record struct OutputAnchor(int X, int Y, int Facing);

public sealed class Footprint
{
    public ImmutableArray<FootprintCell> Cells { get; }
    public int W { get; }
    public int H { get; }
    public OutputAnchor? Output { get; }

    public Footprint(ImmutableArray<FootprintCell> cells, int w, int h, OutputAnchor? output)
    {
        Cells = cells;
        W = w;
        H = h;
        Output = output;
    }

    internal static Footprint FromCells(IEnumerable<FootprintCell> cells, int w, int h, OutputAnchor? output) =>
        new(cells.ToImmutableArray(), w, h, output);
}

public static class FootprintGeometry
{
    public const int MaxDimension = 16;
    public const int MaxTiles = 128;
    public const int OutputAnchorLimit = MaxDimension;

    private static readonly (int dx, int dy)[] Deltas = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    public static Footprint RectFootprint(int w, int h, OutputAnchor? output = null)
    {
        var cells = new List<FootprintCell>();
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            cells.Add(new FootprintCell(x, y));
        return FreezeFootprint(cells, output);
    }

    public static Footprint CellsFootprint(IReadOnlyList<FootprintCell> cells, OutputAnchor? output = null)
    {
        var coords = cells.Select(c => new Coord(c.X, c.Y)).ToList();
        var rect = TerritoryGeometry.BoundingRect(coords).GetValueOrDefault();
        var moved = coords.Select(c => new FootprintCell(c.X - rect.X, c.Y - rect.Y))
            .OrderBy(c => c.Y).ThenBy(c => c.X).ToList();
        OutputAnchor? shifted = output is null
            ? null
            : new OutputAnchor(output.Value.X - rect.X, output.Value.Y - rect.Y, output.Value.Facing);
        return FreezeFootprint(moved, shifted);
    }

    private static Footprint FreezeFootprint(List<FootprintCell> cells, OutputAnchor? output)
    {
        var coords = cells.Select(c => new Coord(c.X, c.Y)).ToList();
        var rect = TerritoryGeometry.BoundingRect(coords).GetValueOrDefault();
        return Footprint.FromCells(cells, rect.W, rect.H, output);
    }

    public static bool IsSolidRectangle(Footprint footprint) =>
        footprint.Cells.Length == footprint.W * footprint.H;

    public static bool SameFootprint(Footprint a, Footprint b)
    {
        if (a.Cells.Length != b.Cells.Length) return false;
        for (var i = 0; i < a.Cells.Length; i++)
        {
            if (a.Cells[i].X != b.Cells[i].X || a.Cells[i].Y != b.Cells[i].Y) return false;
        }
        if (a.Output is null || b.Output is null) return a.Output is null == (b.Output is null);
        return a.Output.Value.X == b.Output!.Value.X
               && a.Output.Value.Y == b.Output.Value.Y
               && a.Output.Value.Facing == b.Output.Value.Facing;
    }

    public sealed record FootprintProblem(string Code, string Message);

    public static FootprintProblem? FirstFootprintIssue(IReadOnlyList<JsonElement> cells)
    {
        if (cells.Count == 0)
            return new FootprintProblem("empty", "A footprint needs at least one cell.");
        var typed = new List<Coord>();
        for (var index = 0; index < cells.Count; index++)
        {
            var cell = cells[index];
            if (cell.ValueKind != JsonValueKind.Object
                || !cell.TryGetProperty("x", out var xEl) || !cell.TryGetProperty("y", out var yEl)
                || !xEl.TryGetInt32(out var x) || !yEl.TryGetInt32(out var y))
                return new FootprintProblem("coordinate", $"Cell {index} must have integer x and y.");
            typed.Add(new Coord(x, y));
        }
        if (typed.Count > MaxTiles)
            return new FootprintProblem("limit",
                $"A footprint has at most {MaxTiles} cells; this one has {typed.Count}.");
        var seen = new HashSet<string>();
        foreach (var cell in typed)
        {
            var key = TerritoryGeometry.CoordKey(cell.X, cell.Y);
            if (seen.Contains(key))
                return new FootprintProblem("duplicate", $"Cell {key} is listed twice.");
            seen.Add(key);
        }
        var rect = TerritoryGeometry.BoundingRect(typed).GetValueOrDefault();
        if (rect.X != 0 || rect.Y != 0)
            return new FootprintProblem("origin",
                $"Cells must start at 0,0; the smallest x is {rect.X} and the smallest y is {rect.Y}.");
        if (rect.W > MaxDimension || rect.H > MaxDimension)
            return new FootprintProblem("limit",
                $"A footprint spans at most {MaxDimension} tiles on each axis; this one spans {rect.W}x{rect.H}.");
        var reached = Reachable(typed[0], key => seen.Contains(key), 0, 0, rect.W, rect.H);
        if (reached != typed.Count)
            return new FootprintProblem("disconnected",
                "Cells must be orthogonally connected; diagonal contact does not connect them.");
        var emptyCount = 0;
        for (var y = -1; y <= rect.H; y++)
        for (var x = -1; x <= rect.W; x++)
            if (!seen.Contains(TerritoryGeometry.CoordKey(x, y))) emptyCount++;
        if (Reachable(new Coord(-1, -1), key => !seen.Contains(key), -1, -1, rect.W + 2, rect.H + 2) != emptyCount)
            return new FootprintProblem("hole",
                "A footprint may not enclose an empty tile; every empty tile inside it must reach the outside orthogonally.");
        return null;
    }

    public static FootprintProblem? OutputIssue(IReadOnlyList<FootprintCell> cells, JsonElement output)
    {
        if (output.ValueKind != JsonValueKind.Object)
            return new FootprintProblem("output", "An output needs x, y and facing.");
        if (!output.TryGetProperty("x", out var xEl) || !output.TryGetProperty("y", out var yEl)
            || !xEl.TryGetInt32(out var x) || !yEl.TryGetInt32(out var y))
            return new FootprintProblem("output", "An output needs integer x and y.");
        if (!output.TryGetProperty("facing", out var fEl) || !fEl.TryGetInt32(out var facing)
            || facing is < 0 or > 3)
            return new FootprintProblem("output",
                "An output facing must be 0 (east), 1 (south), 2 (west) or 3 (north).");
        if (Math.Abs(x) > OutputAnchorLimit || Math.Abs(y) > OutputAnchorLimit)
            return new FootprintProblem("output",
                $"An output lies within {OutputAnchorLimit} tiles of the footprint origin.");
        var occupied = new HashSet<string>();
        foreach (var c in cells) occupied.Add(TerritoryGeometry.CoordKey(c.X, c.Y));
        if (occupied.Contains(TerritoryGeometry.CoordKey(x, y)))
            return new FootprintProblem("output", "The output tile must lie outside the occupied cells.");
        var (dx, dy) = Deltas[facing];
        if (!occupied.Contains(TerritoryGeometry.CoordKey(x - dx, y - dy)))
            return new FootprintProblem("output",
                "The output tile must be adjacent to an exposed edge: the tile behind it, opposite its facing, must be an occupied cell.");
        return null;
    }

    private static int Reachable(Coord start, Func<string, bool> isMember, int minX, int minY, int w, int h)
    {
        var visited = new HashSet<string> { TerritoryGeometry.CoordKey(start.X, start.Y) };
        var stack = new Stack<Coord>();
        stack.Push(start);
        while (stack.Count > 0)
        {
            var cell = stack.Pop();
            foreach (var (dx, dy) in Deltas)
            {
                var nx = cell.X + dx;
                var ny = cell.Y + dy;
                if (nx < minX || ny < minY || nx >= minX + w || ny >= minY + h) continue;
                var key = TerritoryGeometry.CoordKey(nx, ny);
                if (visited.Contains(key) || !isMember(key)) continue;
                visited.Add(key);
                stack.Push(new Coord(nx, ny));
            }
        }
        return visited.Count;
    }
}