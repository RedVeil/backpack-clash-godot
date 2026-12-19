namespace BackpackClash.Simulation.Geometry;

/// <summary>Integer tile in grid space (matches TypeScript <c>Coord</c> / <c>Cell</c>).</summary>
public readonly record struct GridCoord(int X, int Y)
{
    public override string ToString() => $"({X},{Y})";
}