using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Geometry;

/// <summary>Placement geometry shared with the TypeScript <c>placement.ts</c> module.</summary>
public static class BuildingPlacement
{
    public static IReadOnlyList<FootprintCell> CellsFor(
        Footprint footprint,
        int originX,
        int originY,
        int rot) =>
        FootprintGeometry.OccupiedCells(footprint, rot, originX, originY);

    public static Rect FootprintBounds(IReadOnlyList<FootprintCell> cells)
    {
        var coords = cells.Select(c => new Coord(c.X, c.Y)).ToList();
        var rect = TerritoryGeometry.BoundingRect(coords)
                   ?? throw new InvalidOperationException("A footprint needs at least one cell.");
        return rect;
    }

    public static (int W, int H) OrientedDimensions(Footprint footprint, bool turned) =>
        FootprintGeometry.RotateFootprint(footprint, turned ? 1 : 0) switch
        {
            var fp => (fp.W, fp.H),
        };

    public static int FacingAt(Footprint footprint, int rot, int requestedFacing)
    {
        if (footprint.Output is { } anchor)
            return FootprintGeometry.Quadrant(anchor.Facing + rot);
        return FootprintGeometry.Quadrant(requestedFacing);
    }

    public static bool RectsOverlap(Rect a, Rect b) =>
        a.X < b.X + b.W && a.X + a.W > b.X && a.Y < b.Y + b.H && a.Y + a.H > b.Y;

    public static bool CellsOverlap(IReadOnlyList<FootprintCell> a, IReadOnlyList<FootprintCell> b) =>
        FootprintGeometry.CellsIntersect(a, b);

    public static bool InBoundsCells(IReadOnlyList<FootprintCell> cells, int grid)
    {
        foreach (var cell in cells)
        {
            if (cell.X < 0 || cell.Y < 0 || cell.X >= grid || cell.Y >= grid) return false;
        }
        return true;
    }

    /// <summary>Legacy placement check: grid bounds then first overlapping building in array order.</summary>
    public static string? FootprintIssue(
        IReadOnlyList<PlacedFootprintCells> buildings,
        IReadOnlyList<FootprintCell> cells,
        int grid,
        string? ignoreId = null)
    {
        if (!InBoundsCells(cells, grid)) return "bounds";
        foreach (var other in buildings)
        {
            if (other.Id == ignoreId) continue;
            if (CellsOverlap(cells, other.Cells)) return "overlap";
        }
        return null;
    }
}

public readonly record struct PlacedFootprintCells(string Id, IReadOnlyList<FootprintCell> Cells);