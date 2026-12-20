using System.Collections.Immutable;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Terrain;

public enum ClearingRejectionCode
{
    InvalidCoordinate,
    NotOwned,
    NotClearable,
    InvalidTable,
}

public abstract record ClearingResult
{
    public sealed record Ok(
        TerritoryState Territory,
        double Cost,
        string ParcelId,
        GridCoord At) : ClearingResult;

    public sealed record Fail(ClearingRejectionCode Code, string Message, GridCoord? At = null) : ClearingResult;
}

public static class TerrainClearing
{
    public static ClearingResult ClearTerrain(
        TerritoryState territory,
        int x,
        int y,
        TerrainTableRuntime table,
        OccupancyIndex? index = null)
    {
        if (!TerritoryParcelGeometry.IsCoordinate(x) || !TerritoryParcelGeometry.IsCoordinate(y))
            return new ClearingResult.Fail(ClearingRejectionCode.InvalidCoordinate, "coordinate must be an integer within range");

        var at = new GridCoord(x, y);
        var map = territory.Map;
        MapTile? mapTile = map is not null ? FullMapRuntime.MapTileAt(map, at) : null;
        var found = map is not null ? null : Locate(territory, x, y, index?.TileAt(x, y)?.ParcelId);

        if (found is null && mapTile?.State != MapTileStateKind.Owned)
            return new ClearingResult.Fail(ClearingRejectionCode.NotOwned, $"tile {x},{y} is not owned", at);

        var parcel = found is not null ? territory.Parcels[found.Value.ParcelIdx] : null;
        var terrainKind = parcel is not null && found is not null
            ? parcel.Tiles[found.Value.Local].Terrain
            : mapTile!.Value.Terrain;

        var rule = table[terrainKind].Clearing;
        if (!rule.Clearable)
            return new ClearingResult.Fail(ClearingRejectionCode.NotClearable, $"tile {x},{y} is {terrainKind}, which cannot be cleared", at);
        if (double.IsNaN(rule.Cost) || double.IsInfinity(rule.Cost) || rule.Cost < 0)
            return new ClearingResult.Fail(ClearingRejectionCode.InvalidTable, $"clearing cost for {terrainKind} is invalid", at);
        if (rule.Becomes is null || !TerrainKinds.IsKind(rule.Becomes))
            return new ClearingResult.Fail(ClearingRejectionCode.InvalidTable, $"clearing result for {terrainKind} is invalid", at);

        if (map is not null)
        {
            var stride = map.Width + map.NeutralWidth;
            var idx = FullMapRuntime.MapIndex(stride, map.Height, at);
            if (idx is null) throw new InvalidOperationException("Owned map tile must have an index.");
            var code = TerrainKinds.IndexOf(rule.Becomes).ToString();
            var nextMap = map with
            {
                Terrain = FullMapRuntime.ReplaceMapCode(map.Terrain, idx.Value, code),
            };
            return new ClearingResult.Ok(
                territory with { Map = nextMap },
                rule.Cost,
                "",
                at);
        }

        if (parcel is null || found is null)
            throw new InvalidOperationException("Owned terrain has no parcel.");

        var tiles = parcel.Tiles.Select((t, i) =>
            i == found.Value.Local ? t with { Terrain = rule.Becomes! } : t).ToImmutableArray();
        var parcels = territory.Parcels.Select((p, i) =>
            i == found.Value.ParcelIdx ? parcel with { Tiles = tiles } : p).ToImmutableArray();
        return new ClearingResult.Ok(
            territory with { Parcels = parcels },
            rule.Cost,
            parcel.Id,
            at);
    }

    private static (int ParcelIdx, int Local)? Locate(TerritoryState territory, int x, int y, string? hint)
    {
        var order = Enumerable.Range(0, territory.Parcels.Length).ToList();
        var hinted = hint is null ? -1 : Array.FindIndex(territory.Parcels.ToArray(), p => p.Id == hint);
        if (hinted > 0)
        {
            order.Remove(hinted);
            order.Insert(0, hinted);
        }
        foreach (var parcelIdx in order)
        {
            var local = LocalTileIndex(territory.Parcels[parcelIdx], x, y);
            if (local >= 0) return (parcelIdx, local);
        }
        return null;
    }

    private static int LocalTileIndex(Parcel parcel, int x, int y)
    {
        var tagged = parcel.Tiles.Select((t, i) => (t.X, t.Y, i)).ToList();
        var placed = PlaceTagged(tagged, parcel.Rot, parcel.X, parcel.Y);
        foreach (var tile in placed)
        {
            if (tile.X == x && tile.Y == y) return tile.i;
        }
        return -1;
    }

    private static List<(int X, int Y, int i)> PlaceTagged(
        IReadOnlyList<(int X, int Y, int i)> tiles,
        int rot,
        int dx,
        int dy)
    {
        var current = tiles.Select(t => (t.X, t.Y, t.i)).ToList();
        var turns = ((rot % 4) + 4) % 4;
        for (var q = 0; q < turns; q++)
            current = current.Select(t => (-t.Y, t.X, t.i)).ToList();
        var coords = current.Select(t => new Coord(t.X, t.Y)).ToList();
        var rect = TerritoryGeometry.BoundingRect(coords)!.Value;
        current = current
            .Select(t => (t.X - rect.X, t.Y - rect.Y, t.i))
            .OrderBy(t => t.Item2).ThenBy(t => t.Item1)
            .Select(t => (t.Item1, t.Item2, t.i))
            .ToList();
        return current.Select(t => (t.Item1 + dx, t.Item2 + dy, t.i)).ToList();
    }
}