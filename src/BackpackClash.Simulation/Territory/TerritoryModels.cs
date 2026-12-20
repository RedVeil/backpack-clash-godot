using System.Collections.Immutable;

namespace BackpackClash.Simulation.Territory;

public enum ParcelStatusKind { New, Committed }

public readonly record struct ParcelTile(int X, int Y, string Terrain);

public sealed record Parcel(
    string Id,
    ImmutableArray<ParcelTile> Tiles,
    int X,
    int Y,
    int Rot,
    ParcelStatusKind Status);

public readonly record struct OwnedTile(int X, int Y, string Terrain, string ParcelId);

public sealed record TerritoryState(
    int StartingTileCount,
    ImmutableArray<Parcel> Parcels,
    FullMap? Map = null);