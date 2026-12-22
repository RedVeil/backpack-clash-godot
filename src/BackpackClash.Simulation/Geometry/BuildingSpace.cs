using System.Collections.Immutable;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.Geometry;

public sealed record SpatialBuilding(string Id, string Kind, BuildingCategory Category, ImmutableArray<GridCoord> Cells)
{
    public static SpatialBuilding From(PlacedBuilding building, GameConfigRoot config) =>
        new(building.Id, building.Kind, config.Buildings[building.Kind].Category,
            [.. building.Cells.Select(c => new GridCoord(c.X, c.Y))]);
}

/// <summary>One friendly layout. Occupied cells only, in a single coordinate system.</summary>
public sealed class BuildingSpace
{
    public ImmutableArray<SpatialBuilding> Buildings { get; }

    public BuildingSpace(IEnumerable<SpatialBuilding> buildings)
    {
        Buildings = [.. buildings.OrderBy(b => b.Id, StringComparer.Ordinal)];
        for (int i = 0; i < Buildings.Length; i++)
            if (Buildings[i].Cells.IsDefaultOrEmpty || (i > 0 && Buildings[i - 1].Id == Buildings[i].Id))
                throw new ArgumentException("Buildings require unique IDs and occupied cells.", nameof(buildings));
    }

    public static int Distance(SpatialBuilding a, SpatialBuilding b)
    {
        int min = int.MaxValue;
        foreach (var p in a.Cells)
        foreach (var q in b.Cells)
            min = Math.Min(min, Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y));
        return min;
    }

    public static bool Adjacent(SpatialBuilding a, SpatialBuilding b) => Distance(a, b) == 1;

    public IEnumerable<SpatialBuilding> Within(SpatialBuilding source, int range,
        string? kind = null, BuildingCategory? category = null, bool includeSelf = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(range);
        return Affecting(source, _ => range, kind, category, includeSelf);
    }

    /// <summary>A null radius skips the provider. The caller owns supply, eligibility and allocation.</summary>
    public IEnumerable<SpatialBuilding> Affecting(SpatialBuilding target, Func<SpatialBuilding, int?> radius,
        string? kind = null, BuildingCategory? category = null, bool includeSelf = false)
    {
        foreach (var provider in Buildings)
        {
            if (!includeSelf && provider.Id == target.Id || kind != null && kind != provider.Kind ||
                category != null && category != provider.Category || radius(provider) is not int range) continue;
            ArgumentOutOfRangeException.ThrowIfNegative(range);
            if (Distance(provider, target) <= range) yield return provider;
        }
    }

    public static ImmutableArray<GridCoord> AffectedCells(SpatialBuilding source, int range, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(range);
        var cells = new HashSet<GridCoord>();
        foreach (var p in source.Cells)
        for (int y = Math.Max(0, p.Y - range); y <= Math.Min(height - 1, p.Y + range); y++)
        {
            int dx = range - Math.Abs(p.Y - y);
            for (int x = Math.Max(0, p.X - dx); x <= Math.Min(width - 1, p.X + dx); x++)
                cells.Add(new(x, y));
        }
        cells.ExceptWith(source.Cells);
        return [.. cells.OrderBy(c => c.Y).ThenBy(c => c.X)];
    }
}
