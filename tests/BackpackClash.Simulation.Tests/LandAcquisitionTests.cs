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

    private static (PreparedProceduralTerritory Prepared, TerritoryState Territory, double Gold) Scenario(string runSeed, double startGold)
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        var procedural = Assert.IsType<TerritoryConfig.Procedural>(config.Config.Territory)!.Details;
        var prepared = ProceduralTerritoryRules.Prepare(procedural, config.Config.Buildings);
        var generated = FullMapGenerator.GenerateForRunSeed(
            prepared.Procedural.FullMap,
            prepared.Starting,
            prepared.BuildableTerrains,
            prepared.Limits,
            runSeed);
        return (prepared, generated.Territory, startGold);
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

        var (prepared, territory, gold) = Scenario(seed, startGold);
        var procedural = prepared.Procedural;
        var map = territory.Map!;

        var before = expected.GetProperty("priceBefore");
        var quote = TileLand.LandPrice(territory, procedural.FullMap.Pricing, 0);
        Assert.Equal(before.GetProperty("acquired").GetInt32(), quote.Acquired);
        Assert.Equal(before.GetProperty("price").GetInt32(), quote.Price);
        Assert.Equal(before.GetProperty("remaining").GetInt32(), quote.Remaining);

        var grass = expected.GetProperty("grassFrontier");
        var grassCell = new GridCoord(grass.GetProperty("x").GetInt32(), grass.GetProperty("y").GetInt32());
        var purchaseCell = FullMapRuntime.IsPurchaseFrontier(map, grassCell)
            ? grassCell
            : FullMapRuntime.MapTiles(map)
                .Where(t => FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)))
                .Select(t => new GridCoord(t.X, t.Y))
                .First();
        var beforeTerrain = map.Terrain;
        var beforeOwnership = map.Ownership;
        var outcome = TileLand.BuyTile(
            territory, gold, 0, procedural.FullMap.Pricing,
            new BuyTileCommand(purchaseCell.X, purchaseCell.Y, quote.Price));
        var ok = Assert.IsType<BuyTileOutcome.Ok>(outcome);

        Assert.Equal(1, ok.Territory.Map!.Acquired);
        Assert.Equal(gold - quote.Price, ok.Gold);
        Assert.Equal(beforeTerrain, ok.Territory.Map.Terrain);
        Assert.NotEqual(beforeOwnership, ok.Territory.Map.Ownership);
        Assert.Same(territory.Map, map);
        Assert.Equal('2', ok.Territory.Map.Ownership[purchaseCell.Y * map.Width + purchaseCell.X]);

        var nextQuote = TileLand.LandPrice(ok.Territory, procedural.FullMap.Pricing, ok.FreeLandUnlocks);
        Assert.Equal(quote.Price, nextQuote.Price);
        Assert.Equal(quote.Remaining - 1, nextQuote.Remaining);

        var stale = TileLand.BuyTile(
            territory, gold, 0, procedural.FullMap.Pricing,
            new BuyTileCommand(purchaseCell.X, purchaseCell.Y, quote.Price + 1));
        Assert.Equal("stale-price", Assert.IsType<BuyTileOutcome.Fail>(stale).Code);

        var lockedInterior = FullMapRuntime.MapTiles(map)
            .First(t => t is { State: MapTileStateKind.Locked }
                        && !FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)));
        var nonAdjacent = TileLand.BuyTile(
            territory, gold, 0, procedural.FullMap.Pricing,
            new BuyTileCommand(lockedInterior.X, lockedInterior.Y, quote.Price));
        Assert.Equal("not-adjacent", Assert.IsType<BuyTileOutcome.Fail>(nonAdjacent).Code);
    }

    [Fact]
    public void LandPrice_EscalatesWithAcquisitions()
    {
        var (prepared, territory, gold) = Scenario("mulberry32-1:3", 10_000);
        var procedural = prepared.Procedural;
        var pricing = procedural.FullMap.Pricing;
        var first = TileLand.LandPrice(territory, pricing, 0).Price;
        var current = territory;
        var g = gold;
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
        var (prepared, territory, _) = Scenario("mulberry32-1:5", 100);
        var procedural = prepared.Procedural;
        var quote = TileLand.LandPrice(territory, procedural.FullMap.Pricing, 2);
        Assert.Equal(0, quote.Price);
        Assert.Equal(2, quote.FreeUnlocks);
    }
}