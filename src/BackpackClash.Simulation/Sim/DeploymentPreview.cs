using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public enum DeploymentRisk { Blocked, Sealed, Detour, Shared }

public sealed record DeploymentWarning(string BuildingId, FootprintCell? Exit, DeploymentRisk Risk, string Message);

/// <summary>Inspect the player's route to the first neutral column. No matchmaking or battle state.</summary>
public static class DeploymentPreview
{
    public static IReadOnlyList<DeploymentWarning> Inspect(RunState run)
    {
        if (run.Phase != GameplayPhase.Build || run.City.Territory.Map is not { } map) return [];
        var producers = run.City.Buildings.Where(b => BuildingCatalog.IsMilitaryKind(run.Config, b.Kind))
            .Select(b => (Building: b, Exit: BuildingFacing.BuildingOutput(b, run.Config))).ToArray();
        if (producers.Length == 0) return [];

        var terrain = TerrainTableRuntime.FromConfig(run.Procedural);
        var grid = NavigationGrid.Create(map.Width + 1, map.Height);
        var open = new byte[grid.Size];
        foreach (var tile in FullMapRuntime.MapTiles(map))
            if (tile.X <= map.Width && TerrainMovement.IsTraversable(terrain, tile.Terrain))
                open[tile.Y * grid.Width + tile.X] = 1;
        foreach (var building in run.City.Buildings)
        foreach (var cell in building.Cells)
            open[cell.Y * grid.Width + cell.X] = 0;

        // Forward lanes permit lateral movement. A positive flood distance means a
        // physical path exists but the unit must first retreat to reach such a lane.
        var lanes = NavigationMaskGenerator.ForwardAdvanceReachable(grid, open, BattleSide.Player);
        var distance = NavigationGrid.Distances(grid, open, lanes);
        var shared = producers.GroupBy(p => p.Exit).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var warnings = new List<DeploymentWarning>();
        foreach (var (b, exit) in producers)
        {
            if (BuildingFacing.FacingIssue(run.City, b, b.Facing, run.Prepared, run.Config) is { } issue)
            {
                warnings.Add(new(b.Id, exit, DeploymentRisk.Blocked, BuildingFacing.OutputProblem(issue).Message));
                continue;
            }
            if (exit is not { } door) continue;
            int steps = distance[door.Y * grid.Width + door.X];
            if (steps < 0)
                warnings.Add(new(b.Id, door, DeploymentRisk.Sealed, "No path to neutral ground. Move a building to open a lane."));
            else if (steps > 0)
                warnings.Add(new(b.Id, door, DeploymentRisk.Detour, "Units must backtrack to reach neutral ground."));
            if (shared.Contains(door))
                warnings.Add(new(b.Id, door, DeploymentRisk.Shared, "Shared exit. Units may wait to spawn."));
        }
        return warnings.OrderBy(w => w.Risk).ToArray();
    }
}
