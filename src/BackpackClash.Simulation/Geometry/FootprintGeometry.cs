using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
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
    public const int InfluenceRadiusLimit = 32;
    public const int OutputAnchorLimit = MaxDimension;

    private static readonly (int dx, int dy)[] Deltas = [(1, 0), (0, 1), (-1, 0), (0, -1)];
    private static readonly ConditionalWeakTable<Footprint, RotatedFootprintCache> RotatedCache = new();

    public enum DistanceMetric
    {
        Chebyshev,
        Manhattan,
    }

    public readonly record struct ExposedEdge(int X, int Y, int Facing);

    public static int Quadrant(int value) => ((value % 4) + 4) % 4;

    public static (int dx, int dy) FacingDelta(int facing) => Deltas[Quadrant(facing)];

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

    public static Footprint RotateFootprint(Footprint footprint, int rot)
    {
        var turns = Quadrant(rot);
        if (turns == 0) return footprint;
        var cache = RotatedCache.GetOrCreateValue(footprint);
        return cache.GetOrAdd(turns, () => ComputeRotatedFootprint(footprint, turns));
    }

    private static Footprint ComputeRotatedFootprint(Footprint footprint, int turns)
    {
        var cells = footprint.Cells.Select(c => new FootprintCell(c.X, c.Y)).ToList();
        OutputAnchor? output = footprint.Output;
        for (var i = 0; i < turns; i++)
        {
            cells = cells.Select(c => new FootprintCell(-c.Y, c.X)).ToList();
            if (output is { } anchor)
                output = new OutputAnchor(-anchor.Y, anchor.X, Quadrant(anchor.Facing + 1));
        }
        var coords = cells.Select(c => new Coord(c.X, c.Y)).ToList();
        var rect = TerritoryGeometry.BoundingRect(coords).GetValueOrDefault();
        var normalized = cells.Select(c => new FootprintCell(c.X - rect.X, c.Y - rect.Y))
            .OrderBy(c => c.Y).ThenBy(c => c.X).ToList();
        OutputAnchor? shifted = output is null
            ? null
            : new OutputAnchor(output.Value.X - rect.X, output.Value.Y - rect.Y, output.Value.Facing);
        return FreezeFootprint(normalized, shifted);
    }

    public static Rect FootprintBounds(IReadOnlyList<FootprintCell> cells)
    {
        var coords = cells.Select(c => new Coord(c.X, c.Y)).ToList();
        var rect = TerritoryGeometry.BoundingRect(coords)
                   ?? throw new InvalidOperationException("A footprint needs at least one cell.");
        return rect;
    }

    public static List<FootprintCell> PlaceCells(IReadOnlyList<FootprintCell> cells, int originX, int originY) =>
        cells.Select(c => new FootprintCell(originX + c.X, originY + c.Y)).ToList();

    public static List<FootprintCell> OccupiedCells(Footprint footprint, int rot, int originX, int originY) =>
        PlaceCells(RotateFootprint(footprint, rot).Cells, originX, originY);

    public static (FootprintCell Cell, int Facing)? PlacedOutput(
        Footprint footprint,
        int rot,
        int originX,
        int originY)
    {
        var output = RotateFootprint(footprint, rot).Output;
        if (output is null) return null;
        return (new FootprintCell(originX + output.Value.X, originY + output.Value.Y), output.Value.Facing);
    }

    public static List<ExposedEdge> ExposedEdges(IReadOnlyList<FootprintCell> cells)
    {
        var occupied = new HashSet<string>();
        foreach (var cell in cells) occupied.Add(TerritoryGeometry.CoordKey(cell.X, cell.Y));
        var edges = new List<ExposedEdge>();
        foreach (var cell in cells)
        {
            for (var facing = 0; facing < 4; facing++)
            {
                var (dx, dy) = Deltas[facing];
                if (!occupied.Contains(TerritoryGeometry.CoordKey(cell.X + dx, cell.Y + dy)))
                    edges.Add(new ExposedEdge(cell.X, cell.Y, facing));
            }
        }
        return edges;
    }

    public static bool CellsIntersect(IReadOnlyList<FootprintCell> a, IReadOnlyList<FootprintCell> b)
    {
        var small = a.Count <= b.Count ? a : b;
        var large = ReferenceEquals(small, a) ? b : a;
        var set = new HashSet<string>();
        foreach (var cell in small) set.Add(TerritoryGeometry.CoordKey(cell.X, cell.Y));
        foreach (var cell in large)
        {
            if (set.Contains(TerritoryGeometry.CoordKey(cell.X, cell.Y))) return true;
        }
        return false;
    }

    public static double FootprintDistance(
        IReadOnlyList<FootprintCell> a,
        IReadOnlyList<FootprintCell> b,
        DistanceMetric metric = DistanceMetric.Chebyshev)
    {
        var best = double.PositiveInfinity;
        foreach (var p in a)
        {
            foreach (var q in b)
            {
                var dx = Math.Abs(p.X - q.X);
                var dy = Math.Abs(p.Y - q.Y);
                var d = metric == DistanceMetric.Chebyshev ? Math.Max(dx, dy) : dx + dy;
                if (d < best)
                {
                    best = d;
                    if (best == 0) return 0;
                }
            }
        }
        return best;
    }

    public static bool FootprintsAdjacent(IReadOnlyList<FootprintCell> a, IReadOnlyList<FootprintCell> b) =>
        !CellsIntersect(a, b) && FootprintDistance(a, b, DistanceMetric.Manhattan) == 1;

    public static List<FootprintCell> InfluenceArea(IReadOnlyList<FootprintCell> cells, int radius)
    {
        if (radius < 0 || radius > InfluenceRadiusLimit)
            throw new ArgumentOutOfRangeException(nameof(radius),
                $"Influence radius must be an integer from 0 to {InfluenceRadiusLimit}.");
        var seen = new Dictionary<string, FootprintCell>(StringComparer.Ordinal);
        foreach (var cell in cells)
        {
            for (var y = cell.Y - radius; y <= cell.Y + radius; y++)
            {
                for (var x = cell.X - radius; x <= cell.X + radius; x++)
                {
                    var key = TerritoryGeometry.CoordKey(x, y);
                    if (!seen.ContainsKey(key)) seen[key] = new FootprintCell(x, y);
                }
            }
        }
        return seen.Values.OrderBy(c => c.Y).ThenBy(c => c.X).ToList();
    }

    public static bool Influences(IReadOnlyList<FootprintCell> source, int radius, IReadOnlyList<FootprintCell> target)
    {
        if (radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius), "Influence radius must be a non-negative integer.");
        return FootprintDistance(source, target, DistanceMetric.Chebyshev) <= radius;
    }

    public static IReadOnlyList<int> DistinctRotations(Footprint footprint)
    {
        var rotations = new List<int>();
        var found = new List<Footprint>();
        for (var rot = 0; rot < 4; rot++)
        {
            var candidate = RotateFootprint(footprint, rot);
            if (found.Any(entry => SameFootprint(entry, candidate))) continue;
            found.Add(candidate);
            rotations.Add(rot);
        }
        return rotations;
    }

    public static int NextRotation(Footprint footprint, int rot)
    {
        var distinct = DistinctRotations(footprint);
        if (distinct.Count <= 1) return rot;
        var index = 0;
        for (var i = 0; i < distinct.Count; i++)
        {
            if (distinct[i] == rot)
            {
                index = i;
                break;
            }
        }

        return distinct[(index + 1) % distinct.Count];
    }

    private static JsonElement OutputJson(OutputAnchor anchor)
    {
        using var doc = JsonDocument.Parse(
            $$"""{"x":{{anchor.X}},"y":{{anchor.Y}},"facing":{{anchor.Facing}}}""");
        return doc.RootElement.Clone();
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

    public static FootprintProblem? OutputIssue(IReadOnlyList<FootprintCell> cells, OutputAnchor output) =>
        OutputIssue(cells, OutputJson(output));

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

    private sealed class RotatedFootprintCache
    {
        private readonly Footprint?[] _slots = new Footprint?[4];

        public Footprint GetOrAdd(int turns, Func<Footprint> factory)
        {
            var existing = Volatile.Read(ref _slots[turns]);
            if (existing is not null) return existing;
            var created = factory();
            var published = Interlocked.CompareExchange(ref _slots[turns], created, null);
            return published ?? created;
        }
    }
}