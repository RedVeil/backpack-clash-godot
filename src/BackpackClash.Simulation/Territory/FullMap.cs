using System.Text.RegularExpressions;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;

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
    private static readonly Regex SeedPattern = new(
        $"^{Regex.Escape(RngAlgorithm.Mulberry32V1)}:(0|[1-9][0-9]{{0,9}})$",
        RegexOptions.CultureInvariant);

    public static readonly GridCoord[] MapDirections =
    [
        new(-1, 0), new(1, 0), new(0, -1), new(0, 1),
    ];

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
        if (!TerrainKinds.TryFromMapCode(map.Terrain[index.Value], out var terrainKind)) return null;
        var state = cell.X >= map.Width
            ? MapTileStateKind.Neutral
            : map.Ownership[cell.Y * map.Width + cell.X] == '0'
                ? MapTileStateKind.Locked
                : MapTileStateKind.Owned;
        return new MapTile(cell.X, cell.Y, terrainKind, state);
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

    public static string ReplaceMapCode(string codes, int index, char value) =>
        codes[..index] + value + codes[(index + 1)..];

    public static bool IsPurchaseFrontier(FullMap map, GridCoord cell)
    {
        var tile = MapTileAt(map, cell);
        if (tile is not { } t || t.State != MapTileStateKind.Locked) return false;
        foreach (var step in MapDirections)
        {
            var neighbor = MapTileAt(map, new GridCoord(cell.X + step.X, cell.Y + step.Y));
            if (neighbor is { } n && n.State == MapTileStateKind.Owned) return true;
        }
        return false;
    }

    public static string? FullMapIssue(FullMap map, int startingCount)
    {
        if (!FullMapVersions.IsFullMapVersion(map.Version)
            || !SeedPattern.IsMatch(map.Seed)
            || !FullMapVersions.ValidFullMapDimensions(map.Width, map.Height, map.NeutralWidth))
            return "Invalid complete-map version, seed or dimensions.";
        if (!ulong.TryParse(map.Seed.AsSpan(RngAlgorithm.Mulberry32V1.Length + 1), out var seedValue)
            || seedValue > uint.MaxValue)
            return "Invalid complete-map version, seed or dimensions.";
        var stride = map.Width + map.NeutralWidth;
        if (map.Terrain.Length != stride * map.Height || map.Terrain.Any(c => c is < '0' or > '5')
            || map.Ownership.Length != map.Width * map.Height || map.Ownership.Any(c => c is not ('0' or '1' or '2')))
            return "Invalid complete-map terrain or ownership.";
        for (var y = 0; y < map.Height; y++)
        {
            var row = map.Terrain.AsSpan(y * stride + map.Width, map.NeutralWidth);
            if (row.IndexOfAny("45") >= 0)
                return "Neutral terrain cannot contain deposits or fertile soil.";
        }
        var starting = new List<Coord>();
        var acquired = new List<Coord>();
        for (var i = 0; i < map.Ownership.Length; i++)
        {
            var cell = new Coord(i % map.Width, i / map.Width);
            if (map.Ownership[i] == '1') starting.Add(cell);
            if (map.Ownership[i] == '2') acquired.Add(cell);
        }
        if (starting.Count == 0 || starting.Count != startingCount || acquired.Count != map.Acquired
            || !TerritoryGeometry.IsOrthogonallyConnected(starting)
            || !TerritoryGeometry.IsOrthogonallyConnected(starting.Concat(acquired).ToList()))
            return "Invalid complete-map starting or acquired ownership.";
        return null;
    }
}