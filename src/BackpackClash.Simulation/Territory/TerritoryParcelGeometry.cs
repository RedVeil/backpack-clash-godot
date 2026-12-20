using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Territory;

public static class TerritoryParcelGeometry
{
    public static bool IsCoordinate(int value) =>
        value is >= -TerrainKinds.MaxCoordinate and <= TerrainKinds.MaxCoordinate;

    public static List<ParcelTile> NormalizeShape(IReadOnlyList<ParcelTile> tiles)
    {
        if (tiles.Count == 0) return [];
        var coords = tiles.Select(t => new Coord(t.X, t.Y)).ToList();
        var rect = TerritoryGeometry.BoundingRect(coords)!.Value;
        return tiles
            .Select(t => new ParcelTile(t.X - rect.X, t.Y - rect.Y, t.Terrain))
            .OrderBy(t => t.Y).ThenBy(t => t.X)
            .ToList();
    }

    public static List<ParcelTile> RotateShape(IReadOnlyList<ParcelTile> tiles, int quarterTurns)
    {
        var turns = ((quarterTurns % 4) + 4) % 4;
        var current = tiles.ToList();
        for (var i = 0; i < turns; i++)
            current = current.Select(t => new ParcelTile(-t.Y, t.X, t.Terrain)).ToList();
        return NormalizeShape(current);
    }

    public static List<ParcelTile> TranslateShape(IReadOnlyList<ParcelTile> tiles, int dx, int dy) =>
        tiles.Select(t => new ParcelTile(t.X + dx, t.Y + dy, t.Terrain))
            .OrderBy(t => t.Y).ThenBy(t => t.X)
            .ToList();

    public static List<ParcelTile> ParcelTiles(Parcel parcel) =>
        TranslateShape(RotateShape(parcel.Tiles, parcel.Rot), parcel.X, parcel.Y);

    public static List<OwnedTile> OwnedTiles(TerritoryState territory)
    {
        if (territory.Map is { } map)
        {
            return FullMapRuntime.MapTiles(map)
                .Where(t => t.State == MapTileStateKind.Owned)
                .Select(t => new OwnedTile(t.X, t.Y, t.Terrain, ""))
                .OrderBy(t => t.Y).ThenBy(t => t.X)
                .ToList();
        }

        var outList = new List<OwnedTile>();
        foreach (var parcel in territory.Parcels)
        {
            foreach (var t in ParcelTiles(parcel))
                outList.Add(new OwnedTile(t.X, t.Y, t.Terrain, parcel.Id));
        }
        return outList.OrderBy(t => t.Y).ThenBy(t => t.X).ToList();
    }

    public static OccupancyIndex BuildOccupancyIndex(TerritoryState territory)
    {
        var map = new Dictionary<string, OwnedTile>();
        foreach (var t in OwnedTiles(territory))
            map[TerritoryGeometry.CoordKey(t.X, t.Y)] = t;
        return new OccupancyIndex(map);
    }
}

public sealed class OccupancyIndex
{
    private readonly Dictionary<string, OwnedTile> _tiles;

    internal OccupancyIndex(Dictionary<string, OwnedTile> tiles) => _tiles = tiles;

    public int Size => _tiles.Count;

    public OwnedTile? TileAt(int x, int y) =>
        _tiles.TryGetValue(TerritoryGeometry.CoordKey(x, y), out var tile) ? tile : null;

    public bool Owns(int x, int y) => _tiles.ContainsKey(TerritoryGeometry.CoordKey(x, y));
}