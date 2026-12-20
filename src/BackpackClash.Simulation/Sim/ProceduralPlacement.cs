using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public static class ProceduralPlacement
{
    /// <summary>Procedural footprint gate order from TypeScript <c>footprintIssue</c>: land, then overlap.</summary>
    public static string? FootprintIssue(
        IReadOnlyList<PlacedFootprintCells> buildings,
        IReadOnlyList<FootprintCell> cells,
        TerritoryState territory,
        string buildingKind,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config,
        string? ignoreId = null)
    {
        var index = TerritoryParcelGeometry.BuildOccupancyIndex(territory);
        var footprint = config.Buildings[buildingKind].Footprint;
        var origin = cells.Count > 0 ? cells[0] : new FootprintCell(0, 0);
        var rot = InferRotation(footprint, cells, origin);
        var check = BuildingTerrainPlacement.CheckPlacementForBuilding(
            index, footprint, origin.X, origin.Y, rot, buildingKind, prepared.Procedural);
        if (check is ConstructionCheck.Fail fail)
            return LandBlockCode(fail);
        foreach (var other in buildings)
        {
            if (other.Id == ignoreId) continue;
            if (BuildingPlacement.CellsOverlap(cells, other.Cells))
                return "overlap";
        }
        return null;
    }

    public static (bool Legal, string Code) EvaluatePlaceBuilding(
        IReadOnlyList<PlacedFootprintCells> buildings,
        TerritoryState territory,
        string buildingKind,
        int x,
        int y,
        int rot,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config)
    {
        var footprint = config.Buildings[buildingKind].Footprint;
        var cells = BuildingPlacement.CellsFor(footprint, x, y, rot);
        var blocked = FootprintIssue(buildings, cells, territory, buildingKind, prepared, config);
        return blocked is null ? (true, "") : (false, blocked);
    }

    public static IReadOnlyList<PlacedFootprintCells> AppendPlacement(
        IReadOnlyList<PlacedFootprintCells> buildings,
        TerritoryState territory,
        string buildingId,
        string buildingKind,
        int x,
        int y,
        int rot,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config)
    {
        var footprint = config.Buildings[buildingKind].Footprint;
        var cells = BuildingPlacement.CellsFor(footprint, x, y, rot);
        if (FootprintIssue(buildings, cells, territory, buildingKind, prepared, config) is not null)
            throw new InvalidOperationException($"Cannot place {buildingKind} at {x},{y}.");
        return buildings.Concat([new PlacedFootprintCells(buildingId, cells)]).ToList();
    }

    private static string LandBlockCode(ConstructionCheck.Fail fail) => fail.Code switch
    {
        ConstructionIssueCode.NotOwned => "not-owned",
        ConstructionIssueCode.TerrainBlocked when fail.Reason == TerrainBlockReasonKind.RequiresClearing => "needs-clearing",
        ConstructionIssueCode.TerrainBlocked when fail.Reason == TerrainBlockReasonKind.NotAllowed => "terrain-not-allowed",
        ConstructionIssueCode.TerrainBlocked => "terrain-blocked",
        ConstructionIssueCode.InsufficientMineral => "terrain-not-allowed",
        _ => "terrain-blocked",
    };

    private static int InferRotation(Footprint footprint, IReadOnlyList<FootprintCell> cells, FootprintCell origin)
    {
        foreach (var rot in FootprintGeometry.DistinctRotations(footprint))
        {
            var candidate = BuildingPlacement.CellsFor(footprint, origin.X, origin.Y, rot);
            if (CellKeys(candidate) == CellKeys(cells))
                return rot;
        }
        return 0;
    }

    private static string CellKeys(IReadOnlyList<FootprintCell> cells) =>
        string.Join("|", cells.OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => $"{c.X},{c.Y}"));
}