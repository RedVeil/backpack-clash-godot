using System.Text.Json;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BuildCommandRegressionTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static (GameConfigRoot Config, PreparedProceduralTerritory Prepared) Load()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var loaded = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        var procedural = (TerritoryConfig.Procedural)loaded.Config.Territory!;
        return (loaded.Config, ProceduralTerritoryRules.Prepare(procedural.Details, loaded.Config.Buildings));
    }

    [Fact]
    public void ShopCatalog_PreservesConfigDocumentKeyOrder()
    {
        var (config, _) = Load();
        var expected = config.Body.GetProperty("buildings").EnumerateObject()
            .Where(p => p.Value.TryGetProperty("base", out var b) && b.GetBoolean())
            .Select(p => p.Name)
            .ToList();
        Assert.Equal(expected, ShopCatalog.CatalogueShop(config).Kinds);
    }

    [Fact]
    public void UpgradePreview_NonMilitary_HasNullOutput()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:1");
        run = BuyGrassFrontierAndPlaceWall(run);
        var farmSpot = ReferenceFirstLegalPlacement(run, "farm");
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new PlaceBuildingCommand("farm", farmSpot.X, farmSpot.Y))).Run;
        var farm = run.City.Buildings[^1];
        var preview = GameplayCommands.Evaluate(
            run, new UpgradeBuildingCommand(farm.Id, "plantation"));
        Assert.Null(preview.Output);
    }

    [Fact]
    public void StalePrice_RejectionCode_IsExact()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:1");
        var grass = GrassFrontier(run);
        var quote = TileLand.LandPrice(run.City.Territory, prepared.Procedural.FullMap.Pricing, run.FreeLandUnlocks);
        var stale = GameplayCommands.Execute(run, new GameplayBuyTileCommand(grass.X, grass.Y, quote.Price + 1));
        var rejection = Assert.IsType<CommandResult.Rejection>(stale);
        Assert.Equal("stale-price", rejection.Code);
        Assert.Equal("stale-price", rejection.Preview.Code);
    }

    [Fact]
    public void FirstLegalFarm_MatchesReferenceSearchOrder()
    {
        var (config, prepared) = Load();
        var run = BuyGrassFrontierAndPlaceWall(RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:1"));
        var expected = ReferenceFirstLegalPlacement(run, "farm");
        var fixture = LoadLandFixture();
        var fromFixture = fixture.Expected.GetProperty("firstLegalFarm");
        Assert.Equal(fromFixture.GetProperty("x").GetInt32(), expected.X);
        Assert.Equal(fromFixture.GetProperty("y").GetInt32(), expected.Y);
        Assert.Equal(fromFixture.GetProperty("rot").GetInt32(), expected.Rot);
    }

    [Fact]
    public void LockedBuildingMove_ChargesMoveFee()
    {
        var (config, _) = Load();
        var run = BuyGrassFrontierAndPlaceWall(RunBootstrap.CreateProceduralRun(config, Load().Prepared, "mulberry32-1:1"));
        var wall = run.City.Buildings[^1];
        Assert.False(wall.Locked);
        var lockedCity = run.City with { Buildings = PlacementRuntime.LockAllBuildings(run.City.Buildings).ToList() };
        run = run with { City = lockedCity };
        wall = run.City.Buildings[^1];
        Assert.True(wall.Locked);
        var fee = PlacementRuntime.MoveFee(config, wall.Kind);
        Assert.True(fee > 0);
        var target = NeighborOwnedGrass(run, wall.Cells[0]);
        var preview = GameplayCommands.Evaluate(
            run, new MoveBuildingCommand(wall.Id, target.X, target.Y, wall.Rot));
        Assert.True(preview.Legal);
        Assert.Equal(-fee, preview.GoldDelta);
        var goldBefore = run.City.Gold;
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new MoveBuildingCommand(wall.Id, target.X, target.Y, wall.Rot))).Run;
        Assert.Equal(goldBefore - fee, run.City.Gold);
    }

    [Fact]
    public void UnlockedBuildingMove_IsFree()
    {
        var run = BuyGrassFrontierAndPlaceWall(RunBootstrap.CreateProceduralRun(Load().Config, Load().Prepared, "mulberry32-1:1"));
        var wall = run.City.Buildings[^1];
        var target = NeighborOwnedGrass(run, wall.Cells[0]);
        var preview = GameplayCommands.Evaluate(
            run, new MoveBuildingCommand(wall.Id, target.X, target.Y, wall.Rot));
        Assert.True(preview.Legal);
        Assert.Equal(0, preview.GoldDelta);
    }

    [Fact]
    public void IrregularFootprint_MovePreservesOccupiedCells()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        var spot = ReferenceFirstLegalPlacement(run, "academy");
        Assert.NotEqual((-1, -1), (spot.X, spot.Y));
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new PlaceBuildingCommand("academy", spot.X, spot.Y))).Run;
        var academy = run.City.Buildings[^1];
        Assert.True(academy.Cells.Count < academy.W * academy.H);
        (int X, int Y, int Rot)? move = null;
        var map = run.City.Territory.Map!;
        foreach (var tile in FullMapRuntime.MapTiles(map))
        {
            if (tile.State != MapTileStateKind.Owned) continue;
            foreach (var rot in new[] { 0, 1, 2, 3 })
            {
                if (tile.X == spot.X && tile.Y == spot.Y && rot == academy.Rot) continue;
                if (GameplayCommands.Evaluate(run, new MoveBuildingCommand(academy.Id, tile.X, tile.Y, rot)).Legal)
                {
                    move = (tile.X, tile.Y, rot);
                    break;
                }
            }
            if (move is not null) break;
        }
        Assert.NotNull(move);
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new MoveBuildingCommand(academy.Id, move.Value.X, move.Value.Y, move.Value.Rot))).Run;
        var moved = run.City.Buildings.First(b => b.Id == academy.Id);
        var expectedCells = PlacementRuntime.CellsFor(config, "academy", move.Value.X, move.Value.Y, move.Value.Rot);
        Assert.Equal(CellKeys(expectedCells), CellKeys(moved.Cells));
    }

    [Fact]
    public void MilitaryPlacement_BlockedOutput_RejectsWithCode()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:1");
        run = run with { City = run.City with { Gold = 500 } };
        var map = run.City.Territory.Map!;
        string? code = null;
        foreach (var tile in FullMapRuntime.MapTiles(map))
        {
            if (tile.State != MapTileStateKind.Owned) continue;
            for (var rot = 0; rot < 4; rot++)
            {
                for (var facing = 0; facing < 4; facing++)
                {
                    var preview = GameplayCommands.Evaluate(
                        run, new PlaceBuildingCommand("barracks", tile.X, tile.Y, rot, facing));
                    if (preview.Code is "output-blocked" or "output-out-of-bounds" or "output-impassable")
                    {
                        code = preview.Code;
                        break;
                    }
                }
                if (code is not null) break;
            }
            if (code is not null) break;
        }
        Assert.NotNull(code);
        Assert.False(code is "output-direction-fixed");
    }

    [Fact]
    public void Upgrade_Success_DeductsGold()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        run = run with { City = run.City with { Gold = 200 } };
        var spot = ReferenceFirstLegalPlacement(run, "barracks");
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new PlaceBuildingCommand("barracks", spot.X, spot.Y))).Run;
        var barracks = run.City.Buildings[^1];
        var into = BuildingUpgrade.UpgradeOptions(config, "barracks")[0].Into;
        var cost = BuildingUpgrade.UpgradeOptions(config, "barracks")[0].Cost;
        var goldBefore = run.City.Gold;
        var preview = GameplayCommands.Evaluate(run, new UpgradeBuildingCommand(barracks.Id, into));
        Assert.True(preview.Legal);
        Assert.Equal(-cost, preview.GoldDelta);
        Assert.NotNull(preview.Output);
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new UpgradeBuildingCommand(barracks.Id, into))).Run;
        Assert.Equal(goldBefore - cost, run.City.Gold);
        Assert.Equal(into, run.City.Buildings.First(b => b.Id == barracks.Id).Kind);
    }

    [Fact]
    public void Upgrade_InvalidAndUnaffordable_Reject()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        run = run with { City = run.City with { Gold = 200 } };
        var spot = ReferenceFirstLegalPlacement(run, "farm");
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new PlaceBuildingCommand("farm", spot.X, spot.Y))).Run;
        var farm = run.City.Buildings[^1];
        Assert.Equal("unknown-upgrade",
            GameplayCommands.Evaluate(run, new UpgradeBuildingCommand(farm.Id, "keep")).Code);
        var into = BuildingUpgrade.UpgradeOptions(config, "farm")[0].Into;
        var cost = BuildingUpgrade.UpgradeOptions(config, "farm")[0].Cost;
        run = run with { City = run.City with { Gold = cost - 1 } };
        Assert.Equal("insufficient-gold",
            GameplayCommands.Evaluate(run, new UpgradeBuildingCommand(farm.Id, into)).Code);
    }

    [Fact]
    public void ClearTerrain_Forest_DeductsGold()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        MapTile? forest = null;
        foreach (var mapTile in FullMapRuntime.MapTiles(run.City.Territory.Map!))
        {
            if (mapTile.State == MapTileStateKind.Owned && mapTile.Terrain == "forest")
            {
                forest = mapTile;
                break;
            }
        }
        Assert.NotNull(forest);
        var table = BackpackClash.Simulation.Terrain.TerrainTableRuntime.FromConfig(prepared.Procedural);
        var cost = table["forest"].Clearing.Cost;
        run = run with { City = run.City with { Gold = cost + 50 } };
        var preview = GameplayCommands.Evaluate(run, new GameplayClearTerrainCommand(forest!.Value.X, forest.Value.Y));
        Assert.True(preview.Legal);
        Assert.Equal(-cost, preview.GoldDelta);
        var goldBefore = run.City.Gold;
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new GameplayClearTerrainCommand(forest.Value.X, forest.Value.Y))).Run;
        Assert.Equal(goldBefore - cost, run.City.Gold);
        var cleared = FullMapRuntime.MapTileAt(run.City.Territory.Map!, new GridCoord(forest.Value.X, forest.Value.Y));
        Assert.Equal("grass", cleared!.Value.Terrain);
    }

    [Fact]
    public void FreeLandCredit_Execute_RedeemsAtZeroPrice()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:1")
                  with { FreeLandUnlocks = 1 };
        var grass = GrassFrontier(run);
        var goldBefore = run.City.Gold;
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new GameplayBuyTileCommand(grass.X, grass.Y, 0))).Run;
        Assert.Equal(goldBefore, run.City.Gold);
        Assert.Equal(0, run.FreeLandUnlocks);
        Assert.Equal(1, run.City.Territory.Map!.Acquired);
    }

    [Fact]
    public void AcquireAndPlaceSequence_MatchesCompleteCityState()
    {
        var a = ReplayAcquireAndPlace();
        var b = ReplayAcquireAndPlace();
        AssertCityEqual(a.City, b.City);
        Assert.Equal(a.FreeLandUnlocks, b.FreeLandUnlocks);
    }

    private static RunState ReplayAcquireAndPlace()
    {
        var (config, prepared) = Load();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:1");
        var grass = GrassFrontier(run);
        var quote = TileLand.LandPrice(run.City.Territory, prepared.Procedural.FullMap.Pricing, run.FreeLandUnlocks);
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new GameplayBuyTileCommand(grass.X, grass.Y, quote.Price))).Run;
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new PlaceBuildingCommand("wall", grass.X, grass.Y))).Run;
        return run;
    }

    private static RunState BuyGrassFrontierAndPlaceWall(RunState run)
    {
        var (_, prepared) = Load();
        var grass = GrassFrontier(run);
        var quote = TileLand.LandPrice(run.City.Territory, prepared.Procedural.FullMap.Pricing, run.FreeLandUnlocks);
        run = Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new GameplayBuyTileCommand(grass.X, grass.Y, quote.Price))).Run;
        return Assert.IsType<CommandResult.Success>(
            GameplayCommands.Execute(run, new PlaceBuildingCommand("wall", grass.X, grass.Y))).Run;
    }

    private static (int X, int Y, int Rot) GrassFrontier(RunState run)
    {
        var map = run.City.Territory.Map!;
        return FullMapRuntime.MapTiles(map)
            .Where(t => FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)))
            .Where(t => t.Terrain == "grass")
            .Select(t => (t.X, t.Y, 0))
            .First();
    }

    private static (int X, int Y, int Rot) ReferenceFirstLegalPlacement(RunState run, string kind)
    {
        var map = run.City.Territory.Map!;
        foreach (var tile in FullMapRuntime.MapTiles(map))
        {
            if (tile.State != MapTileStateKind.Owned) continue;
            var preview = GameplayCommands.Evaluate(run, new PlaceBuildingCommand(kind, tile.X, tile.Y));
            if (preview.Legal) return (tile.X, tile.Y, 0);
        }
        return (-1, -1, 0);
    }

    private static (int X, int Y) NeighborOwnedGrass(RunState run, FootprintCell from)
    {
        var map = run.City.Territory.Map!;
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            var x = from.X + dx;
            var y = from.Y + dy;
            var tile = FullMapRuntime.MapTileAt(map, new GridCoord(x, y));
            if (tile is { State: MapTileStateKind.Owned, Terrain: "grass" }) return (x, y);
        }
        throw new InvalidOperationException("No adjacent owned grass tile.");
    }

    private static GodotFixture LoadLandFixture()
    {
        var root = Path.Combine(RepoRoot, "fixtures", "godot", "land", "acquire-and-place-seed-1.json");
        return GodotFixtureLoader.ParseFixture(
            "land/acquire-and-place-seed-1.json",
            StrictJsonParser.Parse(File.ReadAllText(root)));
    }

    private static void AssertCityEqual(CityState a, CityState b)
    {
        Assert.Equal(a.Gold, b.Gold);
        Assert.Equal(a.NextId, b.NextId);
        Assert.Equal(a.Territory.Map!.Acquired, b.Territory.Map!.Acquired);
        Assert.Equal(a.Territory.Map.Ownership, b.Territory.Map.Ownership);
        Assert.Equal(a.Buildings.Count, b.Buildings.Count);
        for (var i = 0; i < a.Buildings.Count; i++)
        {
            Assert.Equal(a.Buildings[i].Id, b.Buildings[i].Id);
            Assert.Equal(a.Buildings[i].Kind, b.Buildings[i].Kind);
            Assert.Equal(CellKeys(a.Buildings[i].Cells), CellKeys(b.Buildings[i].Cells));
        }
    }

    private static string CellKeys(IReadOnlyList<FootprintCell> cells) =>
        string.Join("|", cells.OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => $"{c.X},{c.Y}"));
}