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

    public static double MoveFeeBasis(GameConfigRoot config, string kind)
    {
        var cost = BuildingCatalog.RequireBuilding(config, kind).Cost;
        return cost > 0 ? cost : SimConstants.ZeroCostMoveBasis;
    }

    public static int MoveFee(GameConfigRoot config, string kind) =>
        (int)Math.Ceiling(MoveFeeBasis(config, kind) * config.ShopMoveFeeFraction);

    /// <summary>Price for a changed layout. Only pre-existing locked conflicts qualify for free repair.</summary>
    public static int MoveFee(RunState run, PlacedBuilding source)
    {
        if (!source.Locked) return 0;
        if (run.Config.IsClash && DeploymentPreview.Inspect(run with
            { City = run.City with { Buildings = run.City.Buildings.Where(b => b.Locked).ToArray() } })
            .Any(w => w.BuildingId == source.Id && w.Risk == DeploymentRisk.Sealed)) return 0;
        // A fresh wall on a door, or a fresh producer pointing at a locked building,
        // must never turn a normal relocation into a free one.
        if (CoveredOutput(run, source.Id, source.Cells, lockedOnly: true) is not null) return 0;
        if (BuildingCatalog.IsMilitaryKind(run.Config, source.Kind))
        {
            var locked = run.City with { Buildings = run.City.Buildings.Where(b => b.Locked).ToArray() };
            if (BuildingFacing.FacingIssue(locked, source, source.Facing, run.Prepared, run.Config) is not null)
                return 0;
        }
        return MoveFee(run.Config, source.Kind);
    }

    internal static (PlacedBuilding Building, FootprintCell Cell, int Facing)? CoveredOutput(
        RunState run, string id, IReadOnlyList<FootprintCell> cells, bool lockedOnly = false)
    {
        foreach (var b in run.City.Buildings)
        {
            if (b.Id == id || (lockedOnly && !b.Locked) || !BuildingCatalog.IsMilitaryKind(run.Config, b.Kind))
                continue;
            if (BuildingFacing.ResolvedOutput(b, run.Config) is { } door && cells.Contains(door.Cell))
                return (b, door.Cell, door.Facing);
        }
        return null;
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