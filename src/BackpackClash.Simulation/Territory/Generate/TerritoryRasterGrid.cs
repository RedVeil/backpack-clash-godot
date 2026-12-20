namespace BackpackClash.Simulation.Territory.Generate;

using Coord = Territory.Coord;
using Rect = Territory.Rect;

public sealed class TerritoryRaster
{
    public int X { get; init; }
    public int Y { get; init; }
    public int W { get; init; }
    public int H { get; init; }
    public byte[] Cells { get; init; } = [];
}

public static class TerritoryRasterGrid
{
    public static TerritoryRaster? Rasterize(IReadOnlyList<Coord> coords, Func<Coord, bool>? mark = null)
    {
        if (coords.Count == 0) return null;
        mark ??= _ => true;
        var minX = int.MaxValue;
        var minY = int.MaxValue;
        var maxX = int.MinValue;
        var maxY = int.MinValue;
        foreach (var t in coords)
        {
            if (t.X < minX) minX = t.X;
            if (t.Y < minY) minY = t.Y;
            if (t.X > maxX) maxX = t.X;
            if (t.Y > maxY) maxY = t.Y;
        }
        var w = maxX - minX + 1;
        var h = maxY - minY + 1;
        var cells = new byte[w * h];
        foreach (var t in coords)
            if (mark(t))
                cells[(t.Y - minY) * w + (t.X - minX)] = 1;
        return new TerritoryRaster { X = minX, Y = minY, W = w, H = h, Cells = cells };
    }

    public static TerritoryRaster? RasterizeTiles(
        IReadOnlyList<ParcelTerrainTile> tiles,
        Func<ParcelTerrainTile, bool>? mark = null) =>
        Rasterize(tiles.Select(t => new Coord(t.X, t.Y)).ToList(), c =>
        {
            var tile = tiles.First(t => t.X == c.X && t.Y == c.Y);
            return (mark ?? (_ => true))(tile);
        });

    public static Rect? LargestRectangle(TerritoryRaster grid)
    {
        var heights = new int[grid.W];
        Rect? best = null;
        var bestArea = 0;
        for (var row = 0; row < grid.H; row++)
        {
            for (var col = 0; col < grid.W; col++)
                heights[col] = grid.Cells[row * grid.W + col] != 0 ? heights[col] + 1 : 0;
            var stack = new List<int>();
            for (var col = 0; col <= grid.W; col++)
            {
                var current = col == grid.W ? 0 : heights[col];
                while (stack.Count > 0 && heights[stack[^1]] >= current)
                {
                    var height = heights[stack[^1]];
                    stack.RemoveAt(stack.Count - 1);
                    var left = stack.Count > 0 ? stack[^1] + 1 : 0;
                    var width = col - left;
                    if (height * width > bestArea)
                    {
                        bestArea = height * width;
                        best = new Rect(grid.X + left, grid.Y + row - height + 1, width, height);
                    }
                }
                stack.Add(col);
            }
        }
        return best;
    }

    public static List<Coord> RectanglePositions(TerritoryRaster grid, int rw, int rh)
    {
        var outList = new List<Coord>();
        if (rw > grid.W || rh > grid.H) return outList;
        var stride = grid.W + 1;
        var sums = new int[stride * (grid.H + 1)];
        for (var y = 0; y < grid.H; y++)
        {
            for (var x = 0; x < grid.W; x++)
            {
                sums[(y + 1) * stride + x + 1] =
                    grid.Cells[y * grid.W + x]
                    + sums[y * stride + x + 1]
                    + sums[(y + 1) * stride + x]
                    - sums[y * stride + x];
            }
        }
        for (var y = 0; y + rh <= grid.H; y++)
        {
            for (var x = 0; x + rw <= grid.W; x++)
            {
                var total = sums[(y + rh) * stride + x + rw]
                              - sums[y * stride + x + rw]
                              - sums[(y + rh) * stride + x]
                              + sums[y * stride + x];
                if (total == rw * rh)
                    outList.Add(new Coord(grid.X + x, grid.Y + y));
            }
        }
        return outList;
    }
}