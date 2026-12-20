using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Terrain;

public sealed class FootprintProfile
{
    public Dictionary<string, int> Counts { get; } = new(StringComparer.Ordinal);
    public int Unowned { get; set; }
    public int Total { get; set; }
}

public sealed record MineralRequirement(int? MinTiles, double? MinProportion);

public sealed record MineralEligibility(bool Eligible, int Tiles, double Proportion);

public static class TerrainFootprint
{
    public static FootprintProfile FootprintProfile(OccupancyIndex index, IReadOnlyList<Coord> cells)
    {
        var profile = new FootprintProfile();
        foreach (var kind in TerrainKinds.All)
            profile.Counts[kind] = 0;
        foreach (var c in cells)
        {
            var tile = index.TileAt(c.X, c.Y);
            if (tile is null) profile.Unowned++;
            else profile.Counts[tile.Value.Terrain]++;
        }
        profile.Total = cells.Count;
        return profile;
    }

    public static int TerrainTileCount(FootprintProfile profile, string kind) => profile.Counts[kind];

    public static double TerrainProportion(FootprintProfile profile, string kind) =>
        profile.Total == 0 ? 0 : profile.Counts[kind] / (double)profile.Total;

    public static double FoodProductionBonus(TerrainTableRuntime table, FootprintProfile profile)
    {
        var bonus = 0.0;
        foreach (var kind in TerrainKinds.All)
            bonus += TerrainProportion(profile, kind) * table[kind].FoodBonus;
        return bonus;
    }

    public static MineralEligibility MineralEligibility(FootprintProfile profile, MineralRequirement req)
    {
        var tiles = profile.Counts["mineral"];
        var proportion = TerrainProportion(profile, "mineral");
        var eligible = (req.MinTiles is null || tiles >= req.MinTiles)
                       && (req.MinProportion is null || proportion >= req.MinProportion);
        return new MineralEligibility(eligible, tiles, proportion);
    }

    public static string? MineralRequirementProblem(MineralRequirement? req)
    {
        if (req is null) return null;
        if (req.MinTiles is null && req.MinProportion is null)
            return "minerals needs minTiles or minProportion";
        if (req.MinTiles is < 1)
            return "minTiles must be an integer >= 1";
        if (req.MinProportion is { } prop
            && (prop <= 0 || prop > 1 || double.IsNaN(prop) || double.IsInfinity(prop)))
            return "minProportion must be a finite number in (0, 1]";
        return null;
    }
}