using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Geometry;

/// <summary>Row-major grid indexing (matches <c>cellIndex</c> in sand combat geometry).</summary>
public static class GridIndex
{
    public static int CellIndex(int width, int x, int y) => y * width + x;

    public static int CellIndex(int width, GridCoord cell) => CellIndex(width, cell.X, cell.Y);

    public static bool InBounds(int width, int height, int x, int y) =>
        x >= 0 && y >= 0 && x < width && y < height;

    public static bool InBounds(int width, int height, GridCoord cell) =>
        InBounds(width, height, cell.X, cell.Y);

    public static bool InBounds(int gridSide, int x, int y) =>
        InBounds(gridSide, gridSide, x, y);

    public static bool InBounds(int gridSide, IEnumerable<GridCoord> cells) =>
        cells.All(c => InBounds(gridSide, c.X, c.Y));
}