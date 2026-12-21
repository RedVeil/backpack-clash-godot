using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BuildingVisualsTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static (GameConfigRoot Config, PreparedProceduralTerritory Prepared) Load()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config")).Config;
        var prepared = ProceduralTerritoryRules.Prepare(
            ((TerritoryConfig.Procedural)config.Territory).Details, config.Buildings);
        return (config, prepared);
    }

    private static RunState PlaceFirstLegal(RunState run, string kind)
    {
        var map = run.City.Territory.Map!;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                if (!GameplayCommands.Evaluate(run, new PlaceBuildingCommand(kind, x, y)).Legal) continue;
                return ((CommandResult.Success)GameplayCommands.Execute(run, new PlaceBuildingCommand(kind, x, y))).Run;
            }
        }

        throw new InvalidOperationException($"No legal tile to place {kind}.");
    }

    [Fact]
    public void FacingScreenDirection_ProjectsFourDistinctIsometricDirections()
    {
        var grid = new IsometricGrid();
        const int x = 8;
        const int y = 6;
        var dirs = new List<System.Numerics.Vector2>();
        for (var facing = 0; facing < 4; facing++)
            dirs.Add(BuildingVisuals.FacingScreenDirection(grid, x, y, facing));

        Assert.Equal(4, dirs.DistinctBy(d => (MathF.Round(d.X, 4), MathF.Round(d.Y, 4))).Count());
        var east = BuildingVisuals.FacingScreenDirection(grid, x, y, 0);
        var south = BuildingVisuals.FacingScreenDirection(grid, x, y, 1);
        Assert.True(east.X > 0f && east.Y > 0f);
        Assert.True(south.X < 0f && south.Y > 0f);
        var expectedEast = System.Numerics.Vector2.Normalize(
            grid.GridToWorldCenter(x + 1, y) - grid.GridToWorldCenter(x, y));
        Assert.InRange(east.X, expectedEast.X - 0.001f, expectedEast.X + 0.001f);
        Assert.InRange(east.Y, expectedEast.Y - 0.001f, expectedEast.Y + 0.001f);
    }

    [Fact]
    public void IsMilitaryOutputBlocked_MatchesFacingIssueForPlacedBuilding()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        run = PlaceFirstLegal(run, "barracks");
        var building = run.City.Buildings.First(b => b.Kind == "barracks");
        var issue = BuildingFacing.FacingIssue(run.City, building, building.Facing, prepared, config);
        Assert.Equal(
            issue is not null,
            BuildingVisuals.IsMilitaryOutputBlocked(building, run.City, prepared, config));
    }

    [Fact]
    public void IsMilitaryOutputBlocked_ReportsBlockedFacing()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        run = PlaceFirstLegal(run, "barracks");
        var building = run.City.Buildings.First(b => b.Kind == "barracks");
        if (BuildingCatalog.HasAuthoredOutput(config, building.Kind))
        {
            for (var rot = 0; rot < 4; rot++)
            {
                var rotated = building with { Rot = rot };
                var issue = BuildingFacing.FacingIssue(run.City, rotated, rotated.Facing, prepared, config);
                if (issue is null) continue;
                Assert.True(BuildingVisuals.IsMilitaryOutputBlocked(rotated, run.City, prepared, config));
                return;
            }

            Assert.Fail("Expected at least one rotation with a blocked military output on seed 17.");
        }

        for (var facing = 0; facing < 4; facing++)
        {
            var probe = building with { Facing = facing };
            if (BuildingFacing.FacingIssue(run.City, probe, facing, prepared, config) is null) continue;
            Assert.True(BuildingVisuals.IsMilitaryOutputBlocked(probe, run.City, prepared, config));
            return;
        }

        Assert.Fail("Expected at least one facing with a blocked military output on seed 17.");
    }
}