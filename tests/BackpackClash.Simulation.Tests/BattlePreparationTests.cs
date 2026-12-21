using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BattlePreparationTests
{
    [Fact]
    public void PrepareBattle_IsDeterministicForTheSameInputs()
    {
        var fixture = G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json");
        var first = G07TestSupport.PrepareFixture(fixture);
        var second = G07TestSupport.PrepareFixture(fixture);
        Assert.Equal(first.Seed, second.Seed);
        Assert.Equal(first.Width, second.Width);
        Assert.Equal(first.Neutral.Connectivity.RoutesFound, second.Neutral.Connectivity.RoutesFound);
        Assert.Equal(
            first.Buildings[0].Select(b => (b.Id, b.Output?.Cell, b.Output?.Facing, string.Join(",", b.Cells))),
            second.Buildings[0].Select(b => (b.Id, b.Output?.Cell, b.Output?.Facing, string.Join(",", b.Cells))));
        Assert.Equal(
            first.Buildings[1].Select(b => (b.Id, b.Output?.Cell, b.Output?.Facing, string.Join(",", b.Cells))),
            second.Buildings[1].Select(b => (b.Id, b.Output?.Cell, b.Output?.Facing, string.Join(",", b.Cells))));
    }

    [Fact]
    public void PreparedBuildings_KeepOwnershipIdentityAndResolvedOutputs()
    {
        var battle = G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json"));
        Assert.Equal(battle.Cities[0].Buildings.Count, battle.Buildings[0].Count);
        Assert.Equal(battle.Cities[1].Buildings.Count, battle.Buildings[1].Count);
        for (var side = 0; side < 2; side++)
        {
            for (var i = 0; i < battle.Buildings[side].Count; i++)
            {
                var source = battle.Cities[side].Buildings[i];
                var projected = battle.Buildings[side][i];
                Assert.Equal(source.Id, projected.Id);
                Assert.Equal(source.Cells.Count, projected.Cells.Count);
                foreach (var cell in projected.Cells)
                    Assert.Equal((BattleSide)side, battle.Battlefield.CellAt(cell)!.OwnerSide);
            }
        }

        var barracks = battle.Cities[0].Buildings.Single(b => b.Kind == "barracks");
        var local = BuildingFacing.ResolvedOutput(barracks, battle.Config);
        Assert.NotNull(local);
        var world = battle.Buildings[0].Single(b => b.Id == barracks.Id).Output;
        Assert.NotNull(world);
        Assert.Equal(
            BattlefieldGeometry.LocalToWorldCell(battle.Battlefield.Cities[0], new GridCoord(local.Value.Cell.X, local.Value.Cell.Y)),
            world.Value.Cell);
        Assert.Equal(local.Value.Facing, world.Value.Facing);
    }

    [Fact]
    public void MissingHeadquarters_IsRejected()
    {
        var fixture = G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json");
        var (config, prepared) = G07TestSupport.LoadDev();
        var player = G07TestSupport.LoadCity(fixture.Input.GetProperty("player"), config);
        var enemy = G07TestSupport.LoadCity(fixture.Input.GetProperty("enemy"), config);
        player = player with { Buildings = player.Buildings.Where(b => b.Kind != "keep").ToList() };
        var fail = Assert.IsType<BattlePreparationResult.Fail>(
            BattlePreparation.PrepareBattle(player, enemy, config, prepared, "mulberry32-1:23"));
        Assert.Equal("invalid-headquarters", fail.Code);
        Assert.Equal(BattleSide.Player, fail.Side);
    }
}
