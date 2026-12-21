using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public static class PlacementRuntime
{
    public static IReadOnlyList<FootprintCell> CellsFor(
        GameConfigRoot config,
        string kind,
        int originX,
        int originY,
        int rot) =>
        BuildingPlacement.CellsFor(config.Buildings[kind].Footprint, originX, originY, rot);

    public static int MoveFee(GameConfigRoot config, string kind)
    {
        var cost = BuildingCatalog.RequireBuilding(config, kind).Cost;
        var priced = cost > 0 ? cost : SimConstants.ZeroCostMoveBasis;
        return (int)Math.Ceiling(priced * config.ShopMoveFeeFraction);
    }

    public static PlacedBuilding? BuildingAt(IReadOnlyList<PlacedBuilding> buildings, int x, int y)
    {
        for (var i = buildings.Count - 1; i >= 0; i--)
        {
            var b = buildings[i];
            if (b.Cells.Any(c => c.X == x && c.Y == y)) return b;
        }
        return null;
    }

    /// <summary>
    /// Bounds, procedural land, then overlap. Uses explicit placement origin and rotation — never infers rotation from cells.
    /// </summary>
    public static string? FootprintIssue(
        IReadOnlyList<PlacedBuilding> buildings,
        TerritoryState territory,
        string buildingKind,
        int originX,
        int originY,
        int rot,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config,
        string? ignoreId = null)
    {
        var cells = CellsFor(config, buildingKind, originX, originY, rot);
        return FootprintIssueCells(buildings, territory, buildingKind, cells, prepared, config, ignoreId);
    }

    public static string? FootprintIssueCells(
        IReadOnlyList<PlacedBuilding> buildings,
        TerritoryState territory,
        string buildingKind,
        IReadOnlyList<FootprintCell> cells,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config,
        string? ignoreId = null)
    {
        if (territory.Map is not null)
        {
            var block = LandCheck.ConstructionBlock(territory, buildingKind, cells, prepared, config);
            if (block is not null) return block;
        }
        else if (!BuildingPlacement.InBoundsCells(cells, config.Grid))
            return "bounds";

        foreach (var other in buildings)
        {
            if (other.Id == ignoreId) continue;
            if (BuildingPlacement.CellsOverlap(cells, other.Cells)) return "overlap";
        }
        return null;
    }

    public static IReadOnlyList<PlacedBuilding> LockAllBuildings(IReadOnlyList<PlacedBuilding> buildings) =>
        buildings.Select(b => b with { Locked = true }).ToList();
}