using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Battlefield;

public abstract record BattlefieldCell(string Terrain)
{
    public sealed record OwnedCity(BattleSide Owner, string Terrain) : BattlefieldCell(Terrain);
    public sealed record LockedCity(BattleSide City, string Terrain) : BattlefieldCell(Terrain);
    public sealed record CityGap(BattleSide City) : BattlefieldCell("grass");
    public sealed record CentralNeutral(string Terrain) : BattlefieldCell(Terrain);
    public sealed record ExtraNeutral(BattleSide City, string Terrain) : BattlefieldCell(Terrain);

    public string Region => this switch
    {
        OwnedCity => "owned-city",
        LockedCity => "locked-city",
        CityGap => "city-gap",
        CentralNeutral => "central-neutral",
        ExtraNeutral => "extra-neutral",
        _ => throw new InvalidOperationException("Unknown battlefield cell."),
    };

    public BattleSide? OwnerSide => this is OwnedCity owned ? owned.Owner : null;

    public BattleSide? CitySide => this switch
    {
        OwnedCity owned => owned.Owner,
        LockedCity locked => locked.City,
        CityGap gap => gap.City,
        ExtraNeutral extra => extra.City,
        _ => null,
    };
}

public readonly record struct WorldOwnedCell(int X, int Y, string Terrain);

public readonly record struct NeutralTerrainAssignment(int Index, string Terrain);

public abstract record NeutralTerrainResult
{
    public sealed record Ok(AssembledBattlefield Battlefield) : NeutralTerrainResult;
    public sealed record Fail(int Index, string Message) : NeutralTerrainResult;
}

public abstract record BattlefieldAssemblyResult
{
    public sealed record Ok(AssembledBattlefield Battlefield) : BattlefieldAssemblyResult;
    public sealed record Fail(string Code, string Message) : BattlefieldAssemblyResult;
}

/// <summary>Immutable per-battle geometry and terrain, independent of dynamic occupancy.</summary>
public sealed class AssembledBattlefield
{
    private static readonly HashSet<string> NeutralTerrainKinds = ["grass", "forest", "rock", "water"];

    private readonly byte[] _codes;
    private readonly byte[]? _owned;

    public int Width { get; }
    public int Height { get; }
    public IReadOnlyList<CityRegion> Cities { get; }
    public Rect Neutral { get; }

    internal AssembledBattlefield(
        int width,
        int height,
        IReadOnlyList<CityRegion> cities,
        Rect neutral,
        byte[] codes,
        byte[]? owned)
    {
        Width = width;
        Height = height;
        Cities = cities;
        Neutral = neutral;
        _codes = codes;
        _owned = owned;
    }

    public int Size => Width * Height;

    public int? IndexOf(GridCoord cell)
    {
        if (cell.X < 0 || cell.Y < 0 || cell.X >= Width || cell.Y >= Height) return null;
        return cell.Y * Width + cell.X;
    }

    public int? IndexOf(int x, int y) => IndexOf(new GridCoord(x, y));

    public GridCoord? CoordinateAt(int index)
    {
        if (index < 0 || index >= _codes.Length) return null;
        return new GridCoord(index % Width, index / Width);
    }

    public string? TerrainAtIndex(int index)
    {
        if (index < 0 || index >= _codes.Length) return null;
        return TerrainFromCode(_codes[index]);
    }

    public BattlefieldCell? CellAt(GridCoord cell)
    {
        var index = IndexOf(cell);
        if (index is null) return null;
        var code = _codes[index.Value];
        var rightX = Cities[1].WorldBounds.X;
        if (cell.X >= Neutral.X && cell.X < rightX)
            return new BattlefieldCell.CentralNeutral(AsNeutral(TerrainFromCode(code)));

        var city = cell.X < Neutral.X ? BattleSide.Player : BattleSide.Enemy;
        var rect = Cities[(int)city].WorldBounds;
        if (cell.Y < rect.Y || cell.Y >= rect.Y + rect.H)
            return new BattlefieldCell.ExtraNeutral(city, AsNeutral(TerrainFromCode(code)));
        if (_owned is not null && _owned[index.Value] == 0)
            return new BattlefieldCell.LockedCity(city, TerrainFromCode(code));
        return code != 0
            ? new BattlefieldCell.OwnedCity(city, TerrainFromCode(code))
            : new BattlefieldCell.CityGap(city);
    }

    public IEnumerable<WorldOwnedCell> OwnedCells(BattleSide side)
    {
        var rect = Cities[(int)side].WorldBounds;
        for (var y = rect.Y; y < rect.Y + rect.H; y++)
        {
            for (var x = rect.X; x < rect.X + rect.W; x++)
            {
                var index = y * Width + x;
                var code = _codes[index];
                if (_owned is not null ? _owned[index] != 0 : code != 0)
                    yield return new WorldOwnedCell(x, y, TerrainFromCode(code));
            }
        }
    }

    public NeutralTerrainResult WithNeutralTerrain(IEnumerable<NeutralTerrainAssignment> assignments)
    {
        byte[]? next = null;
        foreach (var assignment in assignments)
        {
            var cell = CoordinateAt(assignment.Index);
            var region = cell is { } coord ? CellAt(coord)?.Region : null;
            if (_owned is not null
                || (region is not ("central-neutral" or "extra-neutral"))
                || !NeutralTerrainKinds.Contains(assignment.Terrain))
            {
                return new NeutralTerrainResult.Fail(
                    assignment.Index,
                    _owned is not null
                        ? "Persistent neutral terrain cannot be repainted."
                        : "Neutral assignments require a central or extra neutral cell and a neutral terrain kind.");
            }

            next ??= (byte[])_codes.Clone();
            next[assignment.Index] = (byte)(TerrainKinds.IndexOf(assignment.Terrain) + 1);
        }

        return new NeutralTerrainResult.Ok(
            next is null ? this : new AssembledBattlefield(Width, Height, Cities, Neutral, next, _owned));
    }

    private static string TerrainFromCode(byte code) =>
        code >= 1 && code <= TerrainKinds.All.Count ? TerrainKinds.All[code - 1] : "grass";

    private static string AsNeutral(string terrain) =>
        NeutralTerrainKinds.Contains(terrain) ? terrain : "grass";
}
