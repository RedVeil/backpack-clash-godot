using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Geometry;

/// <summary>Combines G03 placement cells with G04 terrain construction validation.</summary>
public static class BuildingTerrainPlacement
{
    public static ConstructionCheck CheckPlacement(
        OccupancyIndex index,
        Footprint footprint,
        int originX,
        int originY,
        int rot,
        TerrainTableRuntime table,
        ConstructionRequirements? requirements = null)
    {
        var cells = BuildingPlacement.CellsFor(footprint, originX, originY, rot)
            .Select(c => new Coord(c.X, c.Y))
            .ToList();
        return TerrainConstruction.CheckConstruction(index, cells, table, requirements);
    }

    public static ConstructionCheck CheckPlacementForBuilding(
        OccupancyIndex index,
        Footprint footprint,
        int originX,
        int originY,
        int rot,
        string buildingId,
        ProceduralTerritoryConfig territory,
        MineralRequirement? mineRequirement = null)
    {
        var table = TerrainTableRuntime.FromConfig(territory);
        var requirements = TerrainConstruction.RequirementsForBuilding(buildingId, territory, mineRequirement);
        return CheckPlacement(index, footprint, originX, originY, rot, table, requirements);
    }
}