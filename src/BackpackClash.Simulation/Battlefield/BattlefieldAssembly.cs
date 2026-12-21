using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Battlefield;

public static class BattlefieldAssembly
{
    /// <summary>Project persistent full-map terrain and its independent ownership layer.</summary>
    public static BattlefieldAssemblyResult AssembleFullMapBattlefield(
        FullMap left,
        FullMap right,
        int maxWidth,
        int maxHeight)
    {
        if (left.Width != right.Width || left.Height != right.Height || left.NeutralWidth != right.NeutralWidth)
        {
            return new BattlefieldAssemblyResult.Fail(
                "incompatible-maps",
                "Complete maps must use the same dimensions.");
        }

        var height = left.Height;
        var halfWidth = left.Width + left.NeutralWidth;
        var width = 2 * halfWidth;
        if (width > maxWidth || height > maxHeight)
        {
            return new BattlefieldAssemblyResult.Fail(
                "dimensions-exceeded",
                $"Battlefield {width}×{height} exceeds the {maxWidth}×{maxHeight} limit.");
        }

        var cities = new CityRegion[]
        {
            CityRegionFor(BattleSide.Player, new Rect(0, 0, left.Width, height), 0, height),
            CityRegionFor(BattleSide.Enemy, new Rect(0, 0, right.Width, height), right.Width + 2 * right.NeutralWidth, height),
        };
        var neutral = new Rect(left.Width, 0, 2 * left.NeutralWidth, height);
        var terrain = new byte[width * height];
        var owned = new byte[terrain.Length];
        foreach (var (side, map) in new[] { (BattleSide.Player, left), (BattleSide.Enemy, right) })
        {
            foreach (var tile in FullMapRuntime.MapTiles(map))
            {
                var point = BattlefieldGeometry.LocalToWorldCell(cities[(int)side], new GridCoord(tile.X, tile.Y));
                var index = point.Y * width + point.X;
                terrain[index] = (byte)(TerrainKinds.IndexOf(tile.Terrain) + 1);
                owned[index] = (byte)(tile.State == MapTileStateKind.Owned ? 1 : 0);
            }
        }

        return new BattlefieldAssemblyResult.Ok(
            new AssembledBattlefield(width, height, cities, neutral, terrain, owned));
    }

    private static CityRegion CityRegionFor(BattleSide side, Rect bounds, int x, int height)
    {
        var y = (height - bounds.H) / 2;
        return new CityRegion(side, bounds, new Rect(x, y, bounds.W, bounds.H));
    }
}
