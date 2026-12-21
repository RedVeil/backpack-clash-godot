using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public static class BuildingFacing
{
    public static FootprintCell? OutputCell(IReadOnlyList<FootprintCell> cells, int facing)
    {
        var (dx, dy) = FootprintGeometry.FacingDelta(facing);
        var owned = new HashSet<string>();
        foreach (var cell in cells) owned.Add(TerritoryGeometry.CoordKey(cell.X, cell.Y));
        var candidates = new List<FootprintCell>();
        foreach (var cell in cells)
        {
            var nx = cell.X + dx;
            var ny = cell.Y + dy;
            if (owned.Contains(TerritoryGeometry.CoordKey(nx, ny))) continue;
            candidates.Add(new FootprintCell(nx, ny));
        }
        if (candidates.Count == 0) return null;
        candidates.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
        return candidates[candidates.Count / 2];
    }

    public static (FootprintCell Cell, int Facing)? AuthoredOutput(PlacedBuilding building, GameConfigRoot config)
    {
        if (!config.Buildings.TryGetValue(building.Kind, out _)) return null;
        var footprint = config.Buildings[building.Kind].Footprint;
        if (footprint.Output is null) return null;
        var origin = BuildingPlacement.FootprintBounds(building.Cells);
        var placed = FootprintGeometry.PlacedOutput(footprint, building.Rot, origin.X, origin.Y);
        return placed is null ? null : placed;
    }

    public static FootprintCell? BuildingOutput(PlacedBuilding building, GameConfigRoot config) =>
        ResolvedOutput(building, config)?.Cell;

    public static (FootprintCell Cell, int Facing)? ResolvedOutput(PlacedBuilding building, GameConfigRoot config)
    {
        var authored = AuthoredOutput(building, config);
        if (authored is not null) return authored;
        var cell = OutputCell(building.Cells, building.Facing);
        return cell is null ? null : (cell.Value, building.Facing);
    }

    public static string? FacingIssue(
        CityState city,
        PlacedBuilding building,
        int facing,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config)
    {
        var authored = AuthoredOutput(building, config);
        var probe = authored?.Cell ?? OutputCell(building.Cells, facing);
        if (probe is null) return "bounds";
        if (city.Territory.Map is not null)
        {
            var land = LandCheck.OutputLandIssue(city.Territory, probe.Value, prepared);
            if (land == "unowned") return "unowned";
            if (land == "impassable") return "impassable";
        }
        else if (!BuildingPlacement.InBoundsCells([probe.Value], config.Grid))
            return "bounds";
        if (PlacementRuntime.BuildingAt(city.Buildings, probe.Value.X, probe.Value.Y) is not null)
            return "occupied";
        return null;
    }

    public static (string Code, string Message) OutputProblem(string issue) => issue switch
    {
        "occupied" => ("output-blocked", "The output tile is occupied."),
        "impassable" => ("output-impassable", "The output tile is terrain units cannot walk on."),
        "unowned" => ("output-out-of-bounds", "The output tile is outside your territory."),
        _ => ("output-out-of-bounds", "The output tile is out of bounds."),
    };
}