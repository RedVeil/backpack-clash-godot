namespace BackpackClash.Simulation.Territory.Generate;

using Coord = Territory.Coord;

public sealed class ConstructionSpec
{
    public required IReadOnlyList<string> Terrains { get; init; }
    public int MinTiles { get; init; }
    public double? MinFraction { get; init; }
    public required IReadOnlyList<(int Width, int Height)> Rects { get; init; }
}

public readonly record struct ParcelTerrainTile(int X, int Y, string Terrain);

public static class ConstructionVerify
{
    public static List<string> ConstructionProblems(IReadOnlyList<ParcelTerrainTile> tiles, ConstructionSpec spec)
    {
        var kinds = new HashSet<string>(spec.Terrains);
        var outList = new List<string>();
        var buildable = tiles.Where(t => kinds.Contains(t.Terrain)).ToList();
        if (buildable.Count < spec.MinTiles)
            outList.Add($"{buildable.Count} buildable tiles, need {spec.MinTiles}");
        if (spec.MinFraction is not null && buildable.Count < spec.MinFraction.Value * tiles.Count - 1e-9)
            outList.Add($"{buildable.Count}/{tiles.Count} buildable tiles is below fraction {spec.MinFraction}");
        var grid = TerritoryRasterGrid.RasterizeTiles(tiles, t => kinds.Contains(t.Terrain));
        foreach (var (width, height) in spec.Rects)
        {
            var found = grid is not null
                        && (TerritoryRasterGrid.RectanglePositions(grid, width, height).Count > 0
                            || TerritoryRasterGrid.RectanglePositions(grid, height, width).Count > 0);
            if (!found)
                outList.Add($"no contiguous {width}x{height} buildable rectangle");
        }
        return outList;
    }
}