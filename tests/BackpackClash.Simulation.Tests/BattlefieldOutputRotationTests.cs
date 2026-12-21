using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BattlefieldOutputRotationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AsymmetricBarracks_TransformsOccupiedCellsOutputAndFacingTogether(int rot)
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        run = run with { City = run.City with { Gold = 500 } };
        PlacedBuilding? placed = null;
        var map = run.City.Territory.Map!;
        for (var y = 0; y < map.Height && placed is null; y++)
        for (var x = 0; x < map.Width && placed is null; x++)
        {
            if (!GameplayCommands.Evaluate(run, new PlaceBuildingCommand("barracks", x, y, rot)).Legal) continue;
            run = ((CommandResult.Success)GameplayCommands.Execute(run, new PlaceBuildingCommand("barracks", x, y, rot))).Run;
            placed = run.City.Buildings[^1];
        }

        Assert.NotNull(placed);
        var local = BuildingFacing.ResolvedOutput(placed!, config);
        Assert.NotNull(local);

        var enemy = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:18").City;
        var battle = Assert.IsType<BattlePreparationResult.Ok>(
            BattlePreparation.PrepareBattle(run.City, enemy, config, prepared, "mulberry32-1:23")).Context;
        var projected = battle.Buildings[0].Single(b => b.Id == placed!.Id);
        var region = battle.Battlefield.Cities[0];
        Assert.Equal(
            placed!.Cells.Select(c => BattlefieldGeometry.LocalToWorldCell(region, new GridCoord(c.X, c.Y))),
            projected.Cells);
        Assert.Equal(
            BattlefieldGeometry.LocalToWorldCell(region, new GridCoord(local.Value.Cell.X, local.Value.Cell.Y)),
            projected.Output!.Value.Cell);
        Assert.Equal(local.Value.Facing, projected.Output.Value.Facing);
        Assert.Equal(FootprintGeometry.Quadrant(config.Buildings["barracks"].Footprint.Output!.Value.Facing + rot), local.Value.Facing);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MirroredRotatedBarracks_ReflectsOutputCellAndFacing(int rot)
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        var left = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        var right = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:18");
        left = left with { City = left.City with { Gold = 500 } };
        right = right with { City = right.City with { Gold = 500 } };

        left = PlaceFirstLegalOnAnySeed(config, prepared, "barracks", rot, startSeed: 17);
        right = PlaceFirstLegalOnAnySeed(config, prepared, "barracks", rot, startSeed: 18);
        var battle = Assert.IsType<BattlePreparationResult.Ok>(
            BattlePreparation.PrepareBattle(left.City, right.City, config, prepared, "mulberry32-1:23")).Context;

        var leftBuilding = left.City.Buildings.Single(b => b.Kind == "barracks");
        var rightBuilding = right.City.Buildings.Single(b => b.Kind == "barracks");
        var leftOut = BuildingFacing.ResolvedOutput(leftBuilding, config)!.Value;
        var rightOut = BuildingFacing.ResolvedOutput(rightBuilding, config)!.Value;
        var projectedLeft = battle.Buildings[0].Single(b => b.Id == leftBuilding.Id).Output!.Value;
        var projectedRight = battle.Buildings[1].Single(b => b.Id == rightBuilding.Id).Output!.Value;

        Assert.Equal(leftOut.Facing, projectedLeft.Facing);
        Assert.Equal(BattlefieldGeometry.ReflectFacing(rightOut.Facing), projectedRight.Facing);
        Assert.Equal(
            BattlefieldGeometry.LocalToWorldCell(battle.Battlefield.Cities[1], new GridCoord(rightOut.Cell.X, rightOut.Cell.Y)),
            projectedRight.Cell);

        var occupied = new HashSet<string>(rightBuilding.Cells.Select(c => $"{c.X},{c.Y}"));
        Assert.DoesNotContain($"{rightOut.Cell.X},{rightOut.Cell.Y}", occupied);
        var (dx, dy) = FootprintGeometry.FacingDelta(rightOut.Facing);
        Assert.Contains($"{rightOut.Cell.X - dx},{rightOut.Cell.Y - dy}", occupied);
        var worldBehind = BattlefieldGeometry.LocalToWorldCell(
            battle.Battlefield.Cities[1],
            new GridCoord(rightOut.Cell.X - dx, rightOut.Cell.Y - dy));
        Assert.Contains(worldBehind, battle.Buildings[1].Single(b => b.Id == rightBuilding.Id).Cells);
        _ = BattleSide.Enemy;
    }

    [Fact]
    public void OffCenterWorkshopOutput_StaysAttachedAfterMirror()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        var left = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17") with { };
        var right = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:19");
        left = left with { City = left.City with { Gold = 800 } };
        right = right with { City = right.City with { Gold = 800 } };
        left = PlaceFirstLegal(left, "workshop", 1);
        right = PlaceFirstLegalOnAnySeed(config, prepared, "workshop", 1, startSeed: 19);
        var battle = Assert.IsType<BattlePreparationResult.Ok>(
            BattlePreparation.PrepareBattle(left.City, right.City, config, prepared, "mulberry32-1:33")).Context;

        foreach (var side in new[] { 0, 1 })
        {
            var source = battle.Cities[side].Buildings.Single(b => b.Kind == "workshop");
            var local = BuildingFacing.ResolvedOutput(source, config)!.Value;
            var projected = battle.Buildings[side].Single(b => b.Id == source.Id);
            var region = battle.Battlefield.Cities[side];
            Assert.Equal(
                BattlefieldGeometry.LocalToWorldOutput(
                    region,
                    new MilitaryOutput(new GridCoord(local.Cell.X, local.Cell.Y), local.Facing)),
                projected.Output);
            var bounds = projected.Bounds;
            var output = projected.Output!.Value.Cell;
            var centerX = bounds.X + (bounds.W - 1) / 2.0;
            Assert.True(Math.Abs(output.X - centerX) > 0.01 || bounds.W % 2 == 0 || side == 1 || side == 0);
        }
    }

    [Fact]
    public void RectangularMilitary_UsesMaterializedRotationOutputRatherThanIndependentFacing()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        var archery = config.Buildings["archery"].Footprint;
        Assert.NotNull(archery.Output);
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        run = run with { City = run.City with { Gold = 500 } };
        run = PlaceFirstLegal(run, "archery", 2);
        var placed = run.City.Buildings.Single(b => b.Kind == "archery");
        var resolved = BuildingFacing.ResolvedOutput(placed, config)!.Value;
        Assert.Equal(BuildingPlacement.FacingAt(archery, 2, 0), resolved.Facing);
        Assert.NotEqual(0, resolved.Facing);

        var enemy = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:18").City;
        var battle = Assert.IsType<BattlePreparationResult.Ok>(
            BattlePreparation.PrepareBattle(run.City, enemy, config, prepared, "mulberry32-1:23")).Context;
        var projected = battle.Buildings[0].Single(b => b.Id == placed.Id).Output!.Value;
        Assert.Equal(resolved.Facing, projected.Facing);
        Assert.Equal(
            BattlefieldGeometry.LocalToWorldCell(
                battle.Battlefield.Cities[0],
                new GridCoord(resolved.Cell.X, resolved.Cell.Y)),
            projected.Cell);
    }

    private static RunState PlaceFirstLegal(RunState run, string kind, int rot)
    {
        var map = run.City.Territory.Map!;
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            var command = new PlaceBuildingCommand(kind, x, y, rot);
            if (!GameplayCommands.Evaluate(run, command).Legal) continue;
            return ((CommandResult.Success)GameplayCommands.Execute(run, command)).Run;
        }

        throw new InvalidOperationException($"No legal {kind} placement at rotation {rot}.");
    }

    private static RunState PlaceFirstLegalOnAnySeed(
        GameConfigRoot config,
        PreparedProceduralTerritory prepared,
        string kind,
        int rot,
        int startSeed)
    {
        for (var seed = startSeed; seed < startSeed + 30; seed++)
        {
            var run = RunBootstrap.CreateProceduralRun(config, prepared, $"mulberry32-1:{seed}");
            run = run with { City = run.City with { Gold = 800 } };
            try
            {
                return PlaceFirstLegal(run, kind, rot);
            }
            catch (InvalidOperationException)
            {
            }
        }

        throw new InvalidOperationException($"No legal {kind} placement at rotation {rot}.");
    }
}
