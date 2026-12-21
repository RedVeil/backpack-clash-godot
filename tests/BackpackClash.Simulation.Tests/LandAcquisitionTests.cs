using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using BackpackClash.Simulation.Territory.Generate;
using System.Text.Json;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class LandAcquisitionTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static (PreparedProceduralTerritory Prepared, GameConfigRoot Config, RunState Run) RunStart(string runSeed)
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        var procedural = Assert.IsType<TerritoryConfig.Procedural>(config.Config.Territory)!.Details;
        var prepared = ProceduralTerritoryRules.Prepare(procedural, config.Config.Buildings);
        var run = RunBootstrap.CreateProceduralRun(config.Config, prepared, runSeed);
        return (prepared, config.Config, run);
    }

    [Fact]
    public void AcquireAndPlaceFixture_LandParity()
    {
        var root = Path.Combine(RepoRoot, "fixtures", "godot", "land", "acquire-and-place-seed-1.json");
        var fixture = GodotFixtureLoader.ParseFixture("land/acquire-and-place-seed-1.json",
            StrictJsonParser.Parse(File.ReadAllText(root)));
        var seed = fixture.Input.GetProperty("seed").GetString()!;
        var startGold = fixture.Input.GetProperty("startGold").GetDouble();
        var expected = fixture.Expected;

        var (prepared, config, run) = RunStart(seed);
        Assert.Equal(startGold, run.City.Gold);
        var map = run.City.Territory.Map!;
        Assert.Equal(seed, map.Seed);

        var frontierCount = FullMapRuntime.MapTiles(map)
            .Count(t => FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)));
        Assert.Equal(expected.GetProperty("frontierCount").GetInt32(), frontierCount);

        var keepExpected = expected.GetProperty("buildingsAfterPlacement")[0];
        var keep = run.City.Buildings[0];
        AssertBuildingMatches(keepExpected, keep);

        var grass = expected.GetProperty("grassFrontier");
        var gx = grass.GetProperty("x").GetInt32();
        var gy = grass.GetProperty("y").GetInt32();
        var grassTile = FullMapRuntime.MapTileAt(map, new GridCoord(gx, gy))
                        ?? throw new InvalidOperationException("Grass frontier tile is missing.");
        Assert.Equal(grass.GetProperty("terrain").GetString(), grassTile.Terrain);
        Assert.Equal(MapTileStateKind.Locked, grassTile.State);
        Assert.True(FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(gx, gy)));

        var priceBefore = expected.GetProperty("priceBefore");
        var quote = TileLand.LandPrice(run.City.Territory, prepared.Procedural.FullMap.Pricing, run.FreeLandUnlocks);
        Assert.Equal(priceBefore.GetProperty("acquired").GetInt32(), quote.Acquired);
        Assert.Equal(priceBefore.GetProperty("price").GetInt32(), quote.Price);
        Assert.Equal(priceBefore.GetProperty("remaining").GetInt32(), quote.Remaining);
        Assert.Equal(priceBefore.GetProperty("freeUnlocks").GetInt32(), quote.FreeUnlocks);

        var lockedPlacement = expected.GetProperty("rejectedLockedPlacement");
        var lockedPreview = GameplayCommands.Evaluate(
            run, new PlaceBuildingCommand("wall", gx, gy));
        Assert.Equal(lockedPlacement.GetProperty("legal").GetBoolean(), lockedPreview.Legal);
        Assert.Equal(lockedPlacement.GetProperty("code").GetString(), lockedPreview.Code);

        var lockedInterior = FullMapRuntime.MapTiles(map)
            .First(t => t.State == MapTileStateKind.Locked
                        && !FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)));
        var rejectedFar = GameplayCommands.Execute(
            run, new GameplayBuyTileCommand(lockedInterior.X, lockedInterior.Y, quote.Price));
        var nonAdjacent = expected.GetProperty("rejectedNonAdjacentPurchase");
        Assert.IsType<CommandResult.Rejection>(rejectedFar);
        Assert.Equal(nonAdjacent.GetProperty("code").GetString(), ((CommandResult.Rejection)rejectedFar).Code);

        var stale = GameplayCommands.Execute(run, new GameplayBuyTileCommand(gx, gy, quote.Price + 1));
        var staleExpected = expected.GetProperty("rejectedStalePrice");
        var staleReject = Assert.IsType<CommandResult.Rejection>(stale);
        Assert.Equal(staleExpected.GetProperty("code").GetString(), staleReject.Code);

        var buyOk = GameplayCommands.Execute(run, new GameplayBuyTileCommand(gx, gy, quote.Price));
        var purchase = expected.GetProperty("purchase");
        run = Assert.IsType<CommandResult.Success>(buyOk).Run;
        Assert.Equal(purchase.GetProperty("gold").GetDouble(), run.City.Gold);
        Assert.Equal(purchase.GetProperty("acquired").GetInt32(), run.City.Territory.Map!.Acquired);
        Assert.Equal(purchase.GetProperty("ownership").GetString(), run.City.Territory.Map.Ownership);

        var nextExpected = purchase.GetProperty("nextPrice");
        var nextQuote = TileLand.LandPrice(run.City.Territory, prepared.Procedural.FullMap.Pricing, run.FreeLandUnlocks);
        Assert.Equal(nextExpected.GetProperty("acquired").GetInt32(), nextQuote.Acquired);
        Assert.Equal(nextExpected.GetProperty("price").GetInt32(), nextQuote.Price);
        Assert.Equal(nextExpected.GetProperty("remaining").GetInt32(), nextQuote.Remaining);
        Assert.Equal(nextExpected.GetProperty("freeUnlocks").GetInt32(), nextQuote.FreeUnlocks);

        var placeWall = GameplayCommands.Execute(run, new PlaceBuildingCommand("wall", gx, gy));
        run = Assert.IsType<CommandResult.Success>(placeWall).Run;
        var wall = run.City.Buildings[^1];
        Assert.Equal("wall-2", wall.Id);

        var overlapPreview = GameplayCommands.Evaluate(run, new PlaceBuildingCommand("wall", gx, gy));
        var overlapExpected = expected.GetProperty("rejectedOverlap");
        Assert.Equal(overlapExpected.GetProperty("legal").GetBoolean(), overlapPreview.Legal);
        Assert.Equal(overlapExpected.GetProperty("code").GetString(), overlapPreview.Code);

        var buildingsExpected = expected.GetProperty("buildingsAfterPlacement");
        Assert.Equal(2, run.City.Buildings.Count);
        AssertBuildingMatches(buildingsExpected[0], run.City.Buildings[0]);
        AssertBuildingMatches(buildingsExpected[1], run.City.Buildings[1]);

        var farm = expected.GetProperty("firstLegalFarm");
        var farmCmd = new PlaceBuildingCommand(
            "farm",
            farm.GetProperty("x").GetInt32(),
            farm.GetProperty("y").GetInt32(),
            farm.GetProperty("rot").GetInt32());
        var farmPreview = GameplayCommands.Evaluate(run, farmCmd);
        Assert.True(farmPreview.Legal);
        Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, farmCmd));
    }

    [Fact]
    public void LandPrice_EscalatesWithAcquisitions()
    {
        var (prepared, _, run) = RunStart("mulberry32-1:3");
        var pricing = prepared.Procedural.FullMap.Pricing;
        var first = TileLand.LandPrice(run.City.Territory, pricing, 0).Price;
        for (var i = 0; i < pricing.PriceIncreaseInterval; i++)
        {
            var frontier = FullMapRuntime.MapTiles(run.City.Territory.Map!)
                .First(t => FullMapRuntime.IsPurchaseFrontier(run.City.Territory.Map!, new GridCoord(t.X, t.Y)));
            var quote = TileLand.LandPrice(run.City.Territory, pricing, run.FreeLandUnlocks);
            var result = GameplayCommands.Execute(run, new GameplayBuyTileCommand(frontier.X, frontier.Y, quote.Price));
            run = Assert.IsType<CommandResult.Success>(result).Run;
        }
        var escalated = TileLand.LandPrice(run.City.Territory, pricing, run.FreeLandUnlocks).Price;
        Assert.Equal(first + pricing.PriceIncreaseAmount, escalated);
    }

    [Fact]
    public void FreeUnlock_ReducesPriceToZero()
    {
        var (prepared, _, run) = RunStart("mulberry32-1:5");
        run = run with { FreeLandUnlocks = 2 };
        var quote = TileLand.LandPrice(run.City.Territory, prepared.Procedural.FullMap.Pricing, run.FreeLandUnlocks);
        Assert.Equal(0, quote.Price);
        Assert.Equal(2, quote.FreeUnlocks);
    }

    private static void AssertBuildingMatches(JsonElement expected, PlacedBuilding actual)
    {
        Assert.Equal(expected.GetProperty("id").GetString(), actual.Id);
        Assert.Equal(expected.GetProperty("kind").GetString(), actual.Kind);
        Assert.Equal(expected.GetProperty("x").GetInt32(), actual.X);
        Assert.Equal(expected.GetProperty("y").GetInt32(), actual.Y);
        Assert.Equal(expected.GetProperty("rot").GetInt32(), actual.Rot);
        Assert.Equal(expected.GetProperty("facing").GetInt32(), actual.Facing);
        var cells = expected.GetProperty("cells");
        Assert.Equal(cells.GetArrayLength(), actual.Cells.Count);
        for (var i = 0; i < cells.GetArrayLength(); i++)
        {
            Assert.Equal(cells[i].GetProperty("x").GetInt32(), actual.Cells[i].X);
            Assert.Equal(cells[i].GetProperty("y").GetInt32(), actual.Cells[i].Y);
        }
    }
}