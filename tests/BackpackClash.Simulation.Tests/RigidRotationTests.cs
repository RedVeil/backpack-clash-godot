using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class RigidRotationTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static GameConfigRoot LoadConfig()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        return ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config")).Config;
    }

    [Fact]
    public void SquareMilitaryMaterialized_SupportsFourDistinctRotations()
    {
        var fp = MilitaryFootprintMaterializer.EnsureRotationZeroOutput(
            FootprintGeometry.RectFootprint(2, 2), isMilitary: true);
        Assert.NotNull(fp.Output);
        Assert.Equal([0, 1, 2, 3], FootprintGeometry.DistinctRotations(fp));
    }

    [Fact]
    public void RectangularMilitaryMaterialized_SupportsFourDistinctRotations()
    {
        var config = LoadConfig();
        var archery = config.Buildings["archery"].Footprint;
        Assert.NotNull(archery.Output);
        Assert.Equal(4, FootprintGeometry.DistinctRotations(archery).Count);
    }

    [Fact]
    public void IrregularBarracks_OutputRotatesWithFootprint()
    {
        var config = LoadConfig();
        var footprint = config.Buildings["barracks"].Footprint;
        var origin = (4, 5);
        var initial = BuildingOutputResolution.PlacedOutput(config, "barracks", origin.Item1, origin.Item2, 0);
        var rotated = BuildingOutputResolution.PlacedOutput(config, "barracks", origin.Item1, origin.Item2, 1);
        Assert.NotNull(initial);
        Assert.NotNull(rotated);
        Assert.NotEqual((initial.Value.Cell.X, initial.Value.Cell.Y), (rotated.Value.Cell.X, rotated.Value.Cell.Y));
        Assert.Equal(FootprintGeometry.Quadrant(initial.Value.Facing + 1), rotated.Value.Facing);
    }

    [Fact]
    public void FourQuarterRotations_RestoreMaterializedSquareMilitary()
    {
        var fp = MilitaryFootprintMaterializer.EnsureRotationZeroOutput(
            FootprintGeometry.RectFootprint(2, 2), isMilitary: true);
        var turned = fp;
        for (var i = 0; i < 4; i++) turned = FootprintGeometry.RotateFootprint(turned, 1);
        Assert.True(FootprintGeometry.SameFootprint(turned, fp));
    }

    [Fact]
    public void NextRotation_CyclesDistinctOrientationsOnly()
    {
        var fp = MilitaryFootprintMaterializer.EnsureRotationZeroOutput(
            FootprintGeometry.RectFootprint(2, 2), isMilitary: true);
        var seen = new HashSet<int>();
        var rot = 0;
        for (var i = 0; i < 8; i++)
        {
            seen.Add(rot);
            rot = FootprintGeometry.NextRotation(fp, rot);
        }

        Assert.Equal(4, seen.Count);
    }

    [Fact]
    public void PlacementPreview_OutputMatchesExecutedBuilding()
    {
        var config = LoadConfig();
        var prepared = ProceduralTerritoryRules.Prepare(
            ((TerritoryConfig.Procedural)config.Territory).Details, config.Buildings);
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        run = run with { City = run.City with { Gold = 500 } };
        var session = new CityBuilderInteraction(run);
        for (var y = 0; y < run.City.Territory.Map!.Height; y++)
        {
            for (var x = 0; x < run.City.Territory.Map.Width; x++)
            {
                session.BeginPlace("archery");
                session.SetHover(x, y);
                var preview = session.ActivePreview;
                if (preview is null || !preview.Legal) continue;

                Assert.True(session.TryExecuteAt(x, y, keepModeAfterSuccess: false));
                var placed = session.Run.City.Buildings[^1];
                var resolved = BuildingFacing.ResolvedOutput(placed, config);
                Assert.NotNull(resolved);
                Assert.Equal(preview.Output, resolved.Value.Cell);
                Assert.Equal(
                    BuildingOutputResolution.FacingForPlacement(config, "archery", placed.Rot),
                    resolved.Value.Facing);
                return;
            }
        }

        Assert.Fail("No legal archery placement found.");
    }

    [Fact]
    public void Upgrade_PreservesRotatedOutputGeometry()
    {
        var config = LoadConfig();
        var prepared = ProceduralTerritoryRules.Prepare(
            ((TerritoryConfig.Procedural)config.Territory).Details, config.Buildings);
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        run = run with { City = run.City with { Gold = 500 } };
        var session = new CityBuilderInteraction(run);
        (int X, int Y)? spot = null;
        var map = run.City.Territory.Map!;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                if (GameplayCommands.Evaluate(run, new PlaceBuildingCommand("barracks", x, y, 1)).Legal)
                {
                    spot = (x, y);
                    break;
                }
            }

            if (spot is not null) break;
        }

        Assert.NotNull(spot);
        session.BeginPlace("barracks");
        session.RotatePlacement();
        Assert.True(session.TryExecuteAt(spot.Value.X, spot.Value.Y, keepModeAfterSuccess: false));
        var barracks = session.Run.City.Buildings[^1];
        var before = BuildingFacing.ResolvedOutput(barracks, config);
        session.SelectBuilding(barracks.Id);
        var into = BuildingUpgrade.UpgradeOptions(config, "barracks")[0].Into;
        Assert.True(session.TryUpgradeSelected(into));
        var upgraded = session.Run.City.Buildings.First(b => b.Id == barracks.Id);
        var after = BuildingFacing.ResolvedOutput(upgraded, config);
        Assert.Equal(before, after);
    }

    [Fact]
    public void SetOutputDirection_AlwaysRejectedForMilitary()
    {
        var config = LoadConfig();
        var prepared = ProceduralTerritoryRules.Prepare(
            ((TerritoryConfig.Procedural)config.Territory).Details, config.Buildings);
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:1");
        run = run with { City = run.City with { Gold = 500 } };
        (int X, int Y)? spot = null;
        var map = run.City.Territory.Map!;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                if (GameplayCommands.Evaluate(run, new PlaceBuildingCommand("barracks", x, y)).Legal)
                {
                    spot = (x, y);
                    break;
                }
            }

            if (spot is not null) break;
        }

        Assert.NotNull(spot);
        var placed = GameplayCommands.Execute(run, new PlaceBuildingCommand("barracks", spot.Value.X, spot.Value.Y));
        Assert.IsType<CommandResult.Success>(placed);
        run = ((CommandResult.Success)placed).Run;
        var id = run.City.Buildings[^1].Id;
        var preview = GameplayCommands.Evaluate(run, new SetOutputDirectionCommand(id, 2));
        Assert.False(preview.Legal);
        Assert.Equal("output-direction-fixed", preview.Code);
    }
}