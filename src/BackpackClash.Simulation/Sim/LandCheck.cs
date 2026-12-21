using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public static class LandCheck
{
    public static string? ConstructionBlock(
        TerritoryState territory,
        string kind,
        IReadOnlyList<FootprintCell> cells,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config)
    {
        var index = TerritoryParcelGeometry.BuildOccupancyIndex(territory);
        var coords = cells.Select(c => new Coord(c.X, c.Y)).ToList();
        var table = TerrainTableRuntime.FromConfig(prepared.Procedural);
        var requirements = TerrainConstruction.RequirementsForBuilding(kind, prepared.Procedural, null);
        var check = TerrainConstruction.CheckConstruction(index, coords, table, requirements);
        if (check is ConstructionCheck.Ok) return null;
        if (check is ConstructionCheck.Fail fail) return LandBlockCode(fail);
        return "terrain-blocked";
    }

    public static string? OutputLandIssue(
        TerritoryState territory,
        FootprintCell probe,
        PreparedProceduralTerritory prepared)
    {
        var index = TerritoryParcelGeometry.BuildOccupancyIndex(territory);
        var tile = index.TileAt(probe.X, probe.Y);
        if (tile is not { } owned) return "unowned";
        var table = TerrainTableRuntime.FromConfig(prepared.Procedural);
        return TerrainMovement.IsTraversable(table, owned.Terrain) ? null : "impassable";
    }

    public static LegalityCheck BuildingsStayLegal(
        IReadOnlyList<PlacedBuilding> buildings,
        TerritoryState territory,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config)
    {
        foreach (var building in buildings)
        {
            var block = ConstructionBlock(territory, building.Kind, building.Cells, prepared, config);
            if (block is not null)
                return new LegalityCheck.Fail($"{building.Id} would no longer be legal: {LandBlockMessage(block)}.");
            if (!BuildingCatalog.IsMilitaryKind(config, building.Kind)) continue;
            var probe = BuildingFacing.BuildingOutput(building, config);
            if (probe is null) continue;
            if (OutputLandIssue(territory, probe.Value, prepared) is not null)
                return new LegalityCheck.Fail(
                    $"The output tile of {building.Id} would no longer be on owned, walkable land.");
        }
        return LegalityCheck.Ok.Instance;
    }

    public static string LandBlockMessage(string code) => code switch
    {
        "not-owned" => "The footprint covers land you do not own.",
        "needs-clearing" => "The footprint covers forest that must be cleared first.",
        "terrain-blocked" => "The footprint covers terrain that cannot be built on.",
        "terrain-not-allowed" => "This building cannot be built on that terrain.",
        _ => "The footprint covers terrain that cannot be built on.",
    };

    private static string LandBlockCode(ConstructionCheck.Fail fail) => fail.Code switch
    {
        ConstructionIssueCode.NotOwned => "not-owned",
        ConstructionIssueCode.TerrainBlocked when fail.Reason == TerrainBlockReasonKind.RequiresClearing => "needs-clearing",
        ConstructionIssueCode.TerrainBlocked when fail.Reason == TerrainBlockReasonKind.NotAllowed => "terrain-not-allowed",
        ConstructionIssueCode.TerrainBlocked => "terrain-blocked",
        ConstructionIssueCode.InsufficientMineral => "terrain-not-allowed",
        _ => "terrain-blocked",
    };
}

public abstract record LegalityCheck
{
    public sealed record Ok : LegalityCheck
    {
        public static readonly Ok Instance = new();
        private Ok() { }
    }

    public sealed record Fail(string Message) : LegalityCheck;
}