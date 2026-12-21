using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

/// <summary>Thin compatibility helpers for tests and map tooling. Prefer <see cref="PlacementRuntime"/> and commands.</summary>
public static class ProceduralPlacement
{
    public static string? FootprintIssue(
        IReadOnlyList<PlacedBuilding> buildings,
        IReadOnlyList<FootprintCell> cells,
        TerritoryState territory,
        string buildingKind,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config,
        string? ignoreId = null) =>
        PlacementRuntime.FootprintIssueCells(
            buildings, territory, buildingKind, cells, prepared, config, ignoreId);

    public static (bool Legal, string Code) EvaluatePlaceBuilding(
        IReadOnlyList<PlacedBuilding> buildings,
        TerritoryState territory,
        string buildingKind,
        int x,
        int y,
        int rot,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config)
    {
        var blocked = PlacementRuntime.FootprintIssue(
            buildings, territory, buildingKind, x, y, rot, prepared, config);
        return blocked is null ? (true, "") : (false, blocked);
    }

    public static IReadOnlyList<PlacedBuilding> AppendPlacement(
        IReadOnlyList<PlacedBuilding> buildings,
        TerritoryState territory,
        string buildingId,
        string buildingKind,
        int x,
        int y,
        int rot,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config)
    {
        var blocked = PlacementRuntime.FootprintIssue(
            buildings, territory, buildingKind, x, y, rot, prepared, config);
        if (blocked is not null)
            throw new InvalidOperationException($"Cannot place {buildingKind} at {x},{y}.");
        var placed = PlacedBuilding.Make(config, buildingKind, buildingId, x, y, rot);
        return buildings.Append(placed).ToList();
    }
}