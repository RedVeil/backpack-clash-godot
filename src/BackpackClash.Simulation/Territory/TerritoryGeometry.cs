namespace BackpackClash.Simulation.Territory;

public readonly record struct Coord(int X, int Y);

public readonly record struct Rect(int X, int Y, int W, int H);

public static class TerritoryGeometry
{
    public static string CoordKey(int x, int y) => $"{x},{y}";

    public static int CompareCoords(Coord a, Coord b) =>
        a.Y != b.Y ? a.Y - b.Y : a.X - b.X;

    public static Rect? BoundingRect(IReadOnlyList<Coord> tiles)
    {
        if (tiles.Count == 0) return null;
        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = int.MinValue;
        var maxY = int.MinValue;
        foreach (var t in tiles)
        {
            if (t.X < minX) minX = t.X;
            if (t.Y < minY) minY = t.Y;
            if (t.X > maxX) maxX = t.X;
            if (t.Y > maxY) maxY = t.Y;
        }
        return new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    public static List<Coord> NormalizeShape(IReadOnlyList<Coord> tiles)
    {
        var rect = BoundingRect(tiles);
        if (rect is null) return [];
        return tiles
            .Select(t => new Coord(t.X - rect.Value.X, t.Y - rect.Value.Y))
            .OrderBy(t => t.Y).ThenBy(t => t.X)
            .ToList();
    }

    public static bool IsOrthogonallyConnected(IReadOnlyList<Coord> tiles)
    {
        if (tiles.Count == 0) return true;
        var set = new HashSet<string>();
        foreach (var t in tiles) set.Add(CoordKey(t.X, t.Y));
        var visited = new HashSet<string>();
        var stack = new Stack<Coord>();
        stack.Push(tiles[0]);
        visited.Add(CoordKey(tiles[0].X, tiles[0].Y));
        ReadOnlySpan<(int dx, int dy)> deltas = [(1, 0), (0, 1), (-1, 0), (0, -1)];
        while (stack.Count > 0)
        {
            var cell = stack.Pop();
            foreach (var (dx, dy) in deltas)
            {
                var key = CoordKey(cell.X + dx, cell.Y + dy);
                if (!set.Contains(key) || visited.Contains(key)) continue;
                visited.Add(key);
                stack.Push(new Coord(cell.X + dx, cell.Y + dy));
            }
        }
        return visited.Count == set.Count;
    }
}