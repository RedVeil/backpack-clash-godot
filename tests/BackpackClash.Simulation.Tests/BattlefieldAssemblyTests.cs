using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BattlefieldAssemblyTests
{
    [Fact]
    public void FullMapAssembly_UsesConfiguredCityAndNeutralHalves()
    {
        var fixture = G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json");
        var battle = G07TestSupport.PrepareFixture(fixture);
        var (config, prepared) = G07TestSupport.LoadDev();
        var full = prepared.Procedural.FullMap;
        Assert.Equal(2 * (full.Width + full.NeutralWidth), battle.Width);
        Assert.Equal(full.Height, battle.Height);
        Assert.Equal(54, battle.Width);
        Assert.Equal(21, battle.Height);
        Assert.Equal(new Rect(0, 0, full.Width, full.Height), battle.Battlefield.Cities[0].WorldBounds);
        Assert.Equal(full.Width, battle.Battlefield.Neutral.X);
        Assert.Equal(2 * full.NeutralWidth, battle.Battlefield.Neutral.W);
        Assert.Equal(full.Width + 2 * full.NeutralWidth, battle.Battlefield.Cities[1].WorldBounds.X);
        Assert.Equal(full.Width, battle.Battlefield.Cities[1].WorldBounds.W);

        var playerMap = battle.Cities[0].Territory.Map!;
        var enemyMap = battle.Cities[1].Territory.Map!;
        for (var y = 0; y < battle.Height; y++)
        {
            var left = FullMapRuntime.MapTileAt(playerMap, new GridCoord(0, y))!.Value;
            var rightLocal = BattlefieldGeometry.WorldToLocalCell(
                battle.Battlefield.Cities[1], new GridCoord(battle.Width - 1, y));
            var right = FullMapRuntime.MapTileAt(enemyMap, rightLocal)!.Value;
            Assert.Equal(left.State == MapTileStateKind.Owned ? "owned-city" : "locked-city",
                battle.Battlefield.CellAt(new GridCoord(0, y))!.Region);
            Assert.Equal("central-neutral", battle.Battlefield.CellAt(new GridCoord(full.Width, y))!.Region);
            Assert.Equal("central-neutral", battle.Battlefield.CellAt(new GridCoord(full.Width + 2 * full.NeutralWidth - 1, y))!.Region);
            Assert.Equal(right.State == MapTileStateKind.Owned ? "owned-city" : "locked-city",
                battle.Battlefield.CellAt(new GridCoord(battle.Width - 1, y))!.Region);
        }

        _ = config;
    }

    [Fact]
    public void TerrainAssembly_CopiesBothMapsWithoutMutatingInputs()
    {
        var fixture = G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json");
        var (config, prepared) = G07TestSupport.LoadDev();
        var player = G07TestSupport.LoadCity(fixture.Input.GetProperty("player"), config);
        var enemy = G07TestSupport.LoadCity(fixture.Input.GetProperty("enemy"), config);
        var playerBefore = G07TestSupport.CityFingerprint(player);
        var enemyBefore = G07TestSupport.CityFingerprint(enemy);
        var battle = Assert.IsType<BattlePreparationResult.Ok>(
            BattlePreparation.PrepareBattle(player, enemy, config, prepared, fixture.Input.GetProperty("battleSeed").GetString()!)).Context;

        Assert.Equal(playerBefore, G07TestSupport.CityFingerprint(player));
        Assert.Equal(enemyBefore, G07TestSupport.CityFingerprint(enemy));

        foreach (var tile in FullMapRuntime.MapTiles(player.Territory.Map!))
        {
            var world = BattlefieldGeometry.LocalToWorldCell(battle.Battlefield.Cities[0], new GridCoord(tile.X, tile.Y));
            Assert.Equal(tile.Terrain, battle.Battlefield.CellAt(world)!.Terrain);
        }

        foreach (var tile in FullMapRuntime.MapTiles(enemy.Territory.Map!))
        {
            var world = BattlefieldGeometry.LocalToWorldCell(battle.Battlefield.Cities[1], new GridCoord(tile.X, tile.Y));
            Assert.Equal(tile.Terrain, battle.Battlefield.CellAt(world)!.Terrain);
        }
    }

    [Fact]
    public void CoordinateConversion_RoundTripsBothCitiesIncludingNeutralHalves()
    {
        var battle = G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json"));
        foreach (var side in new[] { BattleSide.Player, BattleSide.Enemy })
        {
            var city = battle.Battlefield.Cities[(int)side];
            var map = battle.Cities[(int)side].Territory.Map!;
            var stride = map.Width + map.NeutralWidth;
            for (var y = 0; y < map.Height; y++)
            for (var x = 0; x < stride; x++)
            {
                var local = new GridCoord(x, y);
                var world = BattlefieldGeometry.LocalToWorldCell(city, local);
                Assert.Equal(local, BattlefieldGeometry.WorldToLocalCell(city, world));
            }
        }
    }

    [Fact]
    public void EnemyCity_IsMirroredAndKeepsHeadquartersIdentity()
    {
        var battle = G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json"));
        var enemyKeep = battle.Cities[1].Buildings.Single(b => b.Kind == "keep");
        var projected = battle.Buildings[1].Single(b => b.Id == enemyKeep.Id);
        var region = battle.Battlefield.Cities[1];
        foreach (var cell in enemyKeep.Cells)
        {
            var world = BattlefieldGeometry.LocalToWorldCell(region, new GridCoord(cell.X, cell.Y));
            Assert.Contains(world, projected.Cells);
            Assert.Equal(BattleSide.Enemy, battle.Battlefield.CellAt(world)!.OwnerSide);
        }

        Assert.Equal(enemyKeep.Cells.Count, projected.Cells.Count);
        Assert.Equal("keep-1", projected.Id);
        var playerKeep = battle.Buildings[0].Single(b => BuildingCatalog.IsHeadquartersKind(
            battle.Cities[0].Buildings.Single(src => src.Id == b.Id).Kind));
        Assert.True(playerKeep.Bounds.X < projected.Bounds.X);
    }

    [Fact]
    public void IncompatibleMaps_AreRejectedWithoutThrowing()
    {
        var fixture = G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json");
        var (config, prepared) = G07TestSupport.LoadDev();
        var player = G07TestSupport.LoadCity(fixture.Input.GetProperty("player"), config);
        var enemy = G07TestSupport.LoadCity(fixture.Input.GetProperty("enemy"), config);
        var broken = enemy with
        {
            Territory = enemy.Territory with
            {
                Map = enemy.Territory.Map! with { Width = enemy.Territory.Map!.Width - 1 },
            },
        };
        var result = BattlePreparation.PrepareBattle(player, broken, config, prepared, "mulberry32-1:23");
        var fail = Assert.IsType<BattlePreparationResult.Fail>(result);
        Assert.Equal("assembly-failed", fail.Code);
        Assert.Equal("incompatible-maps", fail.AssemblyCause?.Code);
    }

    [Fact]
    public void InvalidSeed_IsRejected()
    {
        var fixture = G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json");
        var (config, prepared) = G07TestSupport.LoadDev();
        var player = G07TestSupport.LoadCity(fixture.Input.GetProperty("player"), config);
        var enemy = G07TestSupport.LoadCity(fixture.Input.GetProperty("enemy"), config);
        var fail = Assert.IsType<BattlePreparationResult.Fail>(
            BattlePreparation.PrepareBattle(player, enemy, config, prepared, "not-a-seed"));
        Assert.Equal("invalid-seed", fail.Code);
    }
}
