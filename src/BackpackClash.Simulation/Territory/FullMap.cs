using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Territory;

public enum MapTileStateKind { Owned, Locked, Neutral }

public readonly record struct MapTile(int X, int Y, string Terrain, MapTileStateKind State);

/// <summary>Row-major terrain codes indexing <see cref="TerrainKinds.All"/>; ownership only on the city rectangle.</summary>
public sealed record FullMap(
    string Version,
    string Seed,
    int Width,
    int Height,
    int NeutralWidth,
    string Terrain,
    string Ownership,
    int Acquired);

public static class FullMapRuntime
{
    public static int? MapIndex(int width, int height, GridCoord cell)
    {
        if (cell.X < 0 || cell.Y < 0 || cell.X >= width || cell.Y >= height) return null;
        return cell.Y * width + cell.X;
    }

    public static MapTile? MapTileAt(FullMap map, GridCoord cell)
    {
        var stride = map.Width + map.NeutralWidth;
        var index = MapIndex(stride, map.Height, cell);
        if (index is null) return null;
        var state = cell.X >= map.Width
            ? MapTileStateKind.Neutral
            : map.Ownership[cell.Y * map.Width + cell.X] == '0'
                ? MapTileStateKind.Locked
                : MapTileStateKind.Owned;
        var terrainIdx = map.Terrain[index.Value] - '0';
        var terrain = terrainIdx >= 0 && terrainIdx < TerrainKinds.All.Count
            ? TerrainKinds.All[terrainIdx]
            : TerrainKinds.All[0];
        return new MapTile(cell.X, cell.Y, terrain, state);
    }

    public static IEnumerable<MapTile> MapTiles(FullMap map)
    {
        var stride = map.Width + map.NeutralWidth;
        for (var i = 0; i < map.Terrain.Length; i++)
        {
            var tile = MapTileAt(map, new GridCoord(i % stride, i / stride));
            if (tile is { } t) yield return t;
        }
    }

    public static string ReplaceMapCode(string codes, int index, string value) =>
        codes[..index] + value + codes[(index + 1)..];
}