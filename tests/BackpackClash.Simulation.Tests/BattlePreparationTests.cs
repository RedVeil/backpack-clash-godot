using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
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

    [Theory]
    [InlineData(0, "terrain")]
    [InlineData(1, "terrain")]
    [InlineData(0, "terrain-length")]
    [InlineData(1, "terrain-length")]
    [InlineData(0, "ownership-length")]
    [InlineData(1, "ownership-length")]
    [InlineData(0, "map-seed")]
    [InlineData(1, "map-seed")]
    [InlineData(0, "acquired")]
    [InlineData(1, "acquired")]
    [InlineData(0, "ownership-structure")]
    [InlineData(1, "ownership-structure")]
    [InlineData(0, "parcels")]
    [InlineData(1, "parcels")]
    public void MalformedCompleteMap_IsRejectedBeforeAssembly(int defectiveSide, string defect)
    {
        var fixture = G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json");
        var (config, prepared) = G07TestSupport.LoadDev();
        var player = G07TestSupport.LoadCity(fixture.Input.GetProperty("player"), config);
        var enemy = G07TestSupport.LoadCity(fixture.Input.GetProperty("enemy"), config);
        var playerBefore = G07TestSupport.CityFingerprint(player);
        var enemyBefore = G07TestSupport.CityFingerprint(enemy);
        var cities = new[] { player, enemy };
        var defective = cities[defectiveSide];
        var map = defective.Territory.Map!;
        defective = defect switch
        {
            "terrain" => defective with
            {
                Territory = defective.Territory with
                {
                    Map = map with { Terrain = '9' + map.Terrain[1..] },
                },
            },
            "terrain-length" => defective with
            {
                Territory = defective.Territory with
                {
                    Map = map with { Terrain = map.Terrain[..^1] },
                },
            },
            "ownership-length" => defective with
            {
                Territory = defective.Territory with
                {
                    Map = map with { Ownership = map.Ownership[..^1] },
                },
            },
            "map-seed" => defective with
            {
                Territory = defective.Territory with { Map = map with { Seed = "not-a-seed" } },
            },
            "acquired" => defective with
            {
                Territory = defective.Territory with { Map = map with { Acquired = map.Acquired + 1 } },
            },
            "ownership-structure" => defective with
            {
                Territory = defective.Territory with
                {
                    Map = DisconnectOwnedTile(map),
                },
            },
            "parcels" => defective with
            {
                Territory = defective.Territory with
                {
                    Parcels =
                    [
                        new Parcel("p1", [new ParcelTile(0, 0, "grass")], 0, 0, 0, ParcelStatusKind.Committed),
                    ],
                },
            },
            _ => throw new ArgumentOutOfRangeException(nameof(defect)),
        };
        cities[defectiveSide] = defective;

        AssertIncompatibleMaps(BattlePreparation.PrepareBattle(
            cities[0], cities[1], config, prepared, "mulberry32-1:23"));
        Assert.Equal(playerBefore, G07TestSupport.CityFingerprint(player));
        Assert.Equal(enemyBefore, G07TestSupport.CityFingerprint(enemy));
    }

    [Fact]
    public void ValidFixtureCities_StillPrepareSuccessfully()
    {
        var battle = G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json"));
        Assert.Equal(54, battle.Width);
        Assert.Equal(21, battle.Height);
    }

    private static FullMap DisconnectOwnedTile(FullMap map)
    {
        var ownership = map.Ownership.ToCharArray();
        var ownedIndex = Array.FindIndex(ownership, c => c == '2');
        if (ownedIndex < 0)
            ownedIndex = Array.FindIndex(ownership, c => c == '1');
        ownership[ownedIndex] = '0';
        return map with { Ownership = new string(ownership) };
    }

    private static void AssertIncompatibleMaps(BattlePreparationResult result)
    {
        var fail = Assert.IsType<BattlePreparationResult.Fail>(result);
        Assert.Equal("assembly-failed", fail.Code);
        Assert.Equal("incompatible-maps", fail.AssemblyCause?.Code);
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
