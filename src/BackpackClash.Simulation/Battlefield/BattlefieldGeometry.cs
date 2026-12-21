using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Battlefield;

public sealed record CityRegion(
    BattleSide Side,
    Rect LocalBounds,
    Rect WorldBounds);

public readonly record struct MilitaryOutput(GridCoord Cell, int Facing);

/// <summary>Battlefield projection and reflection. Port of <c>src/battlefield/geometry.ts</c>.</summary>
public static class BattlefieldGeometry
{
    public static int ReflectCell(int x, int width) => width - 1 - x;

    public static double ReflectPoint(double x, double width) => width - x;

    /// <summary>East and west swap. South and north stay the same.</summary>
    public static int ReflectFacing(int facing) =>
        facing == 0 ? 2 : facing == 2 ? 0 : FootprintGeometry.Quadrant(facing);

    public static int TransformFacing(CityRegion city, int facing) =>
        city.Side == BattleSide.Player ? FootprintGeometry.Quadrant(facing) : ReflectFacing(facing);

    /// <summary>Affine transforms also apply outside the source rectangle.</summary>
    public static GridCoord LocalToWorldCell(CityRegion city, GridCoord cell)
    {
        var x = cell.X - city.LocalBounds.X;
        return new GridCoord(
            city.WorldBounds.X + (city.Side == BattleSide.Player ? x : ReflectCell(x, city.LocalBounds.W)),
            city.WorldBounds.Y + (cell.Y - city.LocalBounds.Y));
    }

    public static GridCoord WorldToLocalCell(CityRegion city, GridCoord cell)
    {
        var x = cell.X - city.WorldBounds.X;
        return new GridCoord(
            city.LocalBounds.X + (city.Side == BattleSide.Player ? x : ReflectCell(x, city.LocalBounds.W)),
            city.LocalBounds.Y + (cell.Y - city.WorldBounds.Y));
    }

    public static (double X, double Y) LocalToWorldPoint(CityRegion city, double x, double y)
    {
        var localX = x - city.LocalBounds.X;
        return (
            city.WorldBounds.X + (city.Side == BattleSide.Player ? localX : ReflectPoint(localX, city.LocalBounds.W)),
            city.WorldBounds.Y + (y - city.LocalBounds.Y));
    }

    public static (double X, double Y) WorldToLocalPoint(CityRegion city, double x, double y)
    {
        var worldX = x - city.WorldBounds.X;
        return (
            city.LocalBounds.X + (city.Side == BattleSide.Player ? worldX : ReflectPoint(worldX, city.LocalBounds.W)),
            city.LocalBounds.Y + (y - city.WorldBounds.Y));
    }

    /// <summary>Transform occupied cells of a placed footprint, preserving input order.</summary>
    public static (Rect Bounds, IReadOnlyList<GridCoord> Cells) LocalToWorldBuilding(
        CityRegion city,
        IReadOnlyList<FootprintCell> occupied)
    {
        var cells = occupied.Select(cell => LocalToWorldCell(city, new GridCoord(cell.X, cell.Y))).ToList();
        var bounds = FootprintGeometry.FootprintBounds(cells.Select(c => new FootprintCell(c.X, c.Y)).ToList());
        return (bounds, cells);
    }

    /// <summary>Transform an output already resolved in city space, including its facing.</summary>
    public static MilitaryOutput? LocalToWorldOutput(CityRegion city, MilitaryOutput? output)
    {
        if (output is null) return null;
        return new MilitaryOutput(
            LocalToWorldCell(city, output.Value.Cell),
            TransformFacing(city, output.Value.Facing));
    }
}
