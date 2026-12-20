using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using BackpackClash.Simulation.Territory.Generate;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class LandAcquisitionTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static (PreparedProceduralTerritory Prepared, GameConfigRoot Config, ProceduralRunStartCity City) RunStart(
        string runSeed)
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        var procedural = Assert.IsType<TerritoryConfig.Procedural>(config.Config.Territory)!.Details;
        var prepared = ProceduralTerritoryRules.Prepare(procedural, config.Config.Buildings);
        var city = ProceduralRunStart.CreateCity(config.Config, prepared, runSeed);
        return (prepared, config.Config, city);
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

        var (prepared, config, city) = RunStart(seed);
        Assert.Equal(startGold, city.StartGold);
        var procedural = prepared.Procedural;
        var map = city.Territory.Map!;
        Assert.Equal(seed, map.Seed);

        var frontierCount = FullMapRuntime.MapTiles(map)
            .Count(t => FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)));
        Assert.Equal(expected.GetProperty("frontierCount").GetInt32(), frontierCount);

        var grass = expected.GetProperty("grassFrontier");
        var gx = grass.GetProperty("x").GetInt32();
        var gy = grass.GetProperty("y").GetInt32();
        var grassTile = FullMapRuntime.MapTileAt(map, new GridCoord(gx, gy))
                        ?? throw new InvalidOperationException("Grass frontier tile is missing.");
        Assert.Equal(grass.GetProperty("terrain").GetString(), grassTile.Terrain);
        Assert.Equal(MapTileStateKind.Locked, grassTile.State);
        Assert.True(FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(gx, gy)));

        var priceBefore = expected.GetProperty("priceBefore");
        var quote = TileLand.LandPrice(city.Territory, procedural.FullMap.Pricing, 0);
        Assert.Equal(priceBefore.GetProperty("acquired").GetInt32(), quote.Acquired);
        Assert.Equal(priceBefore.GetProperty("price").GetInt32(), quote.Price);
        Assert.Equal(priceBefore.GetProperty("remaining").GetInt32(), quote.Remaining);
        Assert.Equal(priceBefore.GetProperty("freeUnlocks").GetInt32(), quote.FreeUnlocks);

        var lockedPlacement = expected.GetProperty("rejectedLockedPlacement");
        var lockedPreview = ProceduralPlacement.EvaluatePlaceBuilding(
            city.Buildings, city.Territory, "wall", gx, gy, 0, prepared, config);
        Assert.Equal(lockedPlacement.GetProperty("legal").GetBoolean(), lockedPreview.Legal);
        Assert.Equal(lockedPlacement.GetProperty("code").GetString(), lockedPreview.Code);

        var lockedInterior = FullMapRuntime.MapTiles(map)
            .First(t => t.State == MapTileStateKind.Locked
                        && !FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)));
        var rejectedFar = TileLand.BuyTile(
            city.Territory, city.StartGold, 0, procedural.FullMap.Pricing,
            new BuyTileCommand(lockedInterior.X, lockedInterior.Y, quote.Price));
        var nonAdjacent = expected.GetProperty("rejectedNonAdjacentPurchase");
        Assert.Equal(nonAdjacent.GetProperty("ok").GetBoolean(), rejectedFar is BuyTileOutcome.Ok);
        if (rejectedFar is BuyTileOutcome.Fail farFail)
            Assert.Equal(nonAdjacent.GetProperty("code").GetString(), farFail.Code);

        var stale = TileLand.BuyTile(
            city.Territory, city.StartGold, 0, procedural.FullMap.Pricing,
            new BuyTileCommand(gx, gy, quote.Price + 1));
        var staleExpected = expected.GetProperty("rejectedStalePrice");
        Assert.Equal(staleExpected.GetProperty("ok").GetBoolean(), stale is BuyTileOutcome.Ok);
        if (stale is BuyTileOutcome.Fail staleFail)
            Assert.Equal(staleExpected.GetProperty("code").GetString(), staleFail.Code);

        var bought = TileLand.BuyTile(
            city.Territory, city.StartGold, 0, procedural.FullMap.Pricing,
            new BuyTileCommand(gx, gy, quote.Price));
        var ok = Assert.IsType<BuyTileOutcome.Ok>(bought);
        var purchase = expected.GetProperty("purchase");
        Assert.Equal(purchase.GetProperty("gold").GetDouble(), ok.Gold);
        Assert.Equal(purchase.GetProperty("acquired").GetInt32(), ok.Territory.Map!.Acquired);
        Assert.Equal(purchase.GetProperty("ownership").GetString(), ok.Territory.Map.Ownership);

        var nextExpected = purchase.GetProperty("nextPrice");
        var nextQuote = TileLand.LandPrice(ok.Territory, procedural.FullMap.Pricing, ok.FreeLandUnlocks);
        Assert.Equal(nextExpected.GetProperty("acquired").GetInt32(), nextQuote.Acquired);
        Assert.Equal(nextExpected.GetProperty("price").GetInt32(), nextQuote.Price);
        Assert.Equal(nextExpected.GetProperty("remaining").GetInt32(), nextQuote.Remaining);
        Assert.Equal(nextExpected.GetProperty("freeUnlocks").GetInt32(), nextQuote.FreeUnlocks);

        var withWall = ProceduralPlacement.AppendPlacement(
            city.Buildings, ok.Territory, "wall-2", "wall", gx, gy, 0, prepared, config);
        var overlap = ProceduralPlacement.EvaluatePlaceBuilding(
            withWall, ok.Territory, "wall", gx, gy, 0, prepared, config);
        var overlapExpected = expected.GetProperty("rejectedOverlap");
        Assert.Equal(overlapExpected.GetProperty("legal").GetBoolean(), overlap.Legal);
        Assert.Equal(overlapExpected.GetProperty("code").GetString(), overlap.Code);
    }

    [Fact]
    public void LandPrice_EscalatesWithAcquisitions()
    {
        var (prepared, _, city) = RunStart("mulberry32-1:3");
        var procedural = prepared.Procedural;
        var pricing = procedural.FullMap.Pricing;
        var first = TileLand.LandPrice(city.Territory, pricing, 0).Price;
        var current = city.Territory;
        var g = city.StartGold;
        for (var i = 0; i < pricing.PriceIncreaseInterval; i++)
        {
            var frontier = FullMapRuntime.MapTiles(current.Map!)
                .First(t => FullMapRuntime.IsPurchaseFrontier(current.Map!, new GridCoord(t.X, t.Y)));
            var quote = TileLand.LandPrice(current, pricing, 0);
            var result = TileLand.BuyTile(current, g, 0, pricing,
                new BuyTileCommand(frontier.X, frontier.Y, quote.Price));
            current = Assert.IsType<BuyTileOutcome.Ok>(result).Territory;
            g = Assert.IsType<BuyTileOutcome.Ok>(result).Gold;
        }
        var escalated = TileLand.LandPrice(current, pricing, 0).Price;
        Assert.Equal(first + pricing.PriceIncreaseAmount, escalated);
    }

    [Fact]
    public void FreeUnlock_ReducesPriceToZero()
    {
        var (prepared, _, city) = RunStart("mulberry32-1:5");
        var procedural = prepared.Procedural;
        var quote = TileLand.LandPrice(city.Territory, procedural.FullMap.Pricing, 2);
        Assert.Equal(0, quote.Price);
        Assert.Equal(2, quote.FreeUnlocks);
    }
}