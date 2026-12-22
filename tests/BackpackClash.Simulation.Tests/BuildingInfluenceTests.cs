using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Influence;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using Xunit.Abstractions;

namespace BackpackClash.Simulation.Tests;

public class BuildingInfluenceTests(ITestOutputHelper output)
{
    private static readonly GameConfigRoot Original = G07TestSupport.LoadDev().Config;

    private static SpatialBuilding At(string id, int x, int y, string kind = "wall") =>
        new(id, kind, Original.Buildings[kind].Category, [new(x, y)]);

    [Theory]
    [InlineData(2, 0, 1)]
    [InlineData(2, 2, 2)]
    [InlineData(3, 0, 2)]
    [InlineData(4, 3, 5)]
    public void MinimumDistanceAndInclusiveQueries(int x, int y, int distance)
    {
        var a = At("a", 0, 0) with { Cells = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)] };
        var b = At("b", x, y);
        var space = new BuildingSpace([b, a]);
        Assert.Equal(distance, BuildingSpace.Distance(a, b));
        Assert.Equal(distance == 1, BuildingSpace.Adjacent(b, a));
        Assert.Empty(space.Within(a, distance - 1));
        Assert.Same(b, Assert.Single(space.Within(a, distance)));
        Assert.Same(a, Assert.Single(space.Within(a, 0, includeSelf: true)));
        Assert.Equal(space.Within(a, distance).Any(), BuildingSpace.AffectedCells(a, distance, 6, 6).Contains(b.Cells[0]));
    }

    [Fact]
    public void ConcaveCornerAndClippedDiamondsDoNotFillBoundsOrDuplicateCells()
    {
        var shape = At("L", 0, 0) with { Cells = [new(0, 0), new(0, 1), new(0, 2), new(1, 2), new(2, 2)] };
        Assert.Equal(2, BuildingSpace.Distance(shape, At("corner", 2, 0)));
        Assert.Equal(new GridCoord[] { new(1, 0), new(1, 1), new(2, 1) },
            BuildingSpace.AffectedCells(shape, 1, 3, 3));
        Assert.Equal(4, BuildingSpace.AffectedCells(shape, 2, 3, 3).Length);
        Assert.Throws<ArgumentException>(() => new BuildingSpace([shape, shape]));
    }

    [Fact]
    public void RigidRotationUsesRealCellsAndNeverTheOutput()
    {
        var target = At("edge", 4, 2);
        var archery = PlacedBuilding.Make(Original, "archery", "range", 1, 1, 0);
        var rotated = PlacedBuilding.Make(Original, "archery", "range", 1, 1, 1);
        Assert.Equal(1, BuildingSpace.Distance(SpatialBuilding.From(archery, Original), target));
        Assert.Equal(0, BuildingSpace.Distance(SpatialBuilding.From(rotated, Original), target));
        var outputCell = BuildingFacing.BuildingOutput(archery, Original)!.Value;
        Assert.Equal(1, BuildingSpace.Distance(SpatialBuilding.From(archery, Original), At("door", outputCell.X, outputCell.Y)));
    }

    [Fact]
    public void ObstaclesOwnershipAndMultipleContactsDoNotAffectProviderQueries()
    {
        var provider = At("a", 0, 0, "farm") with { Cells = [new(0, 0), new(0, 1)] };
        var target = At("b", 4, 0, "barracks") with { Cells = [new(4, 0), new(4, 1)] };
        var space = new BuildingSpace([target, At("wall", 1, 0), provider, At("market", 2, 2, "market")]);
        Assert.Same(target, Assert.Single(space.Within(provider, 4, category: BuildingCategory.Military)));
        Assert.Same(provider, Assert.Single(space.Affecting(target, b => b.Kind == "farm" ? 4 : null)));
        Assert.Empty(space.Affecting(target, _ => 3, kind: "farm"));
        var run = InfluenceDemo.Create(Original);
        var map = run.City.Territory.Map!;
        var painted = G07TestSupport.PaintFullMap(map.Width, map.Height, map.NeutralWidth, map.Seed,
            (x, _) => x == 3 ? "water" : "rock") with { Ownership = new string('0', map.Ownership.Length) };
        var city = run.City with
        {
            Territory = run.City.Territory with { Map = painted },
            Buildings = [PlacedBuilding.Make(run.Config, "farm", "a", 0, 0, 0),
                PlacedBuilding.Make(run.Config, "wall", "wall", 4, 0, 0),
                PlacedBuilding.Make(run.Config, "barracks", "b", 5, 0, 0)]
        };
        Assert.Equal(2, BuildingInfluence.ForCity(run.Config, city).Value("b")!.Final);
    }

    private static JsonObject Rule(string id = "Bonus", string policy = "additive", double magnitude = 1, string source = "wall") =>
        new()
        {
            ["id"] = id, ["source"] = source, ["relationship"] = "adjacent", ["range"] = 1,
            ["targetKinds"] = new JsonArray("farm"), ["stat"] = "goldPulse", ["magnitude"] = magnitude, ["stacking"] = policy
        };

    private static GameConfigRoot Config(params JsonObject[] rules)
    {
        var body = JsonNode.Parse(Original.Body.GetRawText())!;
        body["influences"] = new JsonArray(rules);
        return ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
    }

    [Theory]
    [InlineData("source", "\"missing\"")]
    [InlineData("targetKinds", "[\"missing\"]")]
    [InlineData("targetKinds", "[\"wall\"]")]
    [InlineData("targetKinds", "[]")]
    [InlineData("targetCategories", "[\"foo\"]")]
    [InlineData("targetCategories", "[\"military\"]")]
    [InlineData("relationship", "\"diagonal\"")]
    [InlineData("range", "0")]
    [InlineData("range", "2")]
    [InlineData("range", "1.5")]
    [InlineData("magnitude", "-1")]
    [InlineData("stat", "\"hp\"")]
    [InlineData("stacking", "\"random\"")]
    [InlineData("id", "\"bad id\"")]
    [InlineData("friendly", "false")]
    public void RejectsInvalidRows(string key, string json)
    {
        var row = Rule();
        row[key] = JsonNode.Parse(json);
        var ex = Assert.Throws<ConfigValidationException>(() => Config(row));
        Assert.Contains(ex.Issues, i => i.Path.StartsWith("influences[0]"));
    }

    [Fact]
    public void DuplicateIdsAndExcessiveRangeAreInvalid()
    {
        Assert.Throws<ConfigValidationException>(() => Config(Rule(), Rule()));
        var row = Rule();
        row["relationship"] = "withinRange";
        row["range"] = 33;
        Assert.Throws<ConfigValidationException>(() => Config(row));
    }

    [Fact]
    public void ExtremeAdditiveModifiersCapEachGoldPulse()
    {
        var config = Config(Rule("W0", magnitude: 1_000_000_000), Rule("W1", magnitude: 1_000_000_000),
            Rule("W2", magnitude: 1_000_000_000));
        var farm = At("farm", 2, 2, "farm");
        var layout = new BuildingInfluence(config, new([
            At("w0", 1, 2), At("w1", 2, 2), At("w2", 2, 3), farm,
        ]));
        Assert.Equal(ConfigLimits.Gold.Max, layout.Value("farm")!.Final);
    }

    [Fact]
    public void AllPoliciesComposeFromBaseWithStableWinnersEvenAfterRemoval()
    {
        var config = Config(Rule("Flat"), Rule("Factor", "multiplicative", 1.5), Rule("Unique", "unique", 2),
            Rule("Small", "strongest", 3), Rule("Big", "strongest", 4, "market"));
        var a = At("a", 0, 1);
        var b = At("b", 1, 0);
        var market = At("market", 2, 1, "market");
        var farm = At("farm", 1, 1, "farm");
        ProductionValue Resolve(params SpatialBuilding[] list) => new BuildingInfluence(config, new(list)).Value("farm")!;
        var all = Resolve(a, b, farm, market);
        Assert.Equal(6, all.Base);
        Assert.Equal((6 + 2 + 2 + 4) * 1.5 * 1.5, all.Final);
        Assert.Equal(6, all.Modifiers.Count(m => m.Applied));
        Assert.Equal("a", Assert.Single(all.Modifiers.Where(m => m.Applied && m.Effect.Id == "Unique")).SourceId);
        Assert.Equal(JsonSerializer.Serialize(all), JsonSerializer.Serialize(Resolve(market, farm, b, a)));
        Assert.Equal((6 + 1 + 2 + 3) * 1.5, Resolve(b, farm).Final);
        Assert.Equal(6, Resolve(farm).Final);
        Assert.Equal(6, config.Buildings["farm"].GoldPulse);
    }

    [Fact]
    public void MutualEffectsNeverReapplyAndKindPlusCategoryIsOneContact()
    {
        var row = Rule(source: "farm");
        row["targetCategories"] = new JsonArray("economy");
        var config = Config(row);
        var a = At("a", 0, 0, "farm") with { Cells = [new(0, 0), new(1, 0)] };
        var b = At("b", 0, 1, "farm") with { Cells = [new(0, 1), new(1, 1)] };
        var layout = new BuildingInfluence(config, new([b, a]));
        for (int i = 0; i < 10; i++)
        {
            var view = layout.Preview(a, 5, 5);
            Assert.Equal(7, view.Incoming!.Final);
            Assert.Equal(7, Assert.Single(view.Outgoing).Final);
            Assert.Single(view.Incoming.Modifiers);
        }
        Assert.Equal(7, layout.Value("b")!.Final);
    }

    [Fact]
    public void MovingUniqueWinnerDoesNotSuppressAnAlternativeAtTheNewSite()
    {
        var config = Config(Rule(policy: "unique"));
        var winner = At("a", 0, 1);
        var other = At("b", 1, 0);
        var farm = At("farm", 1, 1, "farm");
        var layout = new BuildingInfluence(config, new([winner, other, farm]));
        var after = layout.Preview(At("a", 2, 1), 4, 4).Outgoing.Single();
        Assert.Equal(2, after.Modifiers.Length);
        Assert.Equal(7, after.Final);
        Assert.Equal("a", after.Modifiers.Single(m => m.Applied).SourceId);
        var moved = new BuildingInfluence(config, new([At("a", 3, 3), other, farm]));
        Assert.Equal("b", moved.Value("farm")!.Modifiers.Single(m => m.Applied).SourceId);
        Assert.Equal(7, moved.Value("farm")!.Final);
    }

    [Fact]
    public void OneSourceCanProvideDifferentStatsWithDifferentRadii()
    {
        var units = Rule("Units", "multiplicative", 2.5);
        units["targetKinds"] = new JsonArray("barracks");
        units["relationship"] = "withinRange";
        units["range"] = 2;
        units["stat"] = "spawnCount";
        var config = Config(units, Rule());
        var layout = new BuildingInfluence(config, new([At("wall", 1, 1), At("a", 1, 2, "farm"),
            At("b", 2, 2, "barracks"), At("c", 2, 0, "farm"), At("d", 3, 2, "barracks")]));
        Assert.Equal(7, layout.Value("a")!.Final);
        Assert.Equal(2, layout.Value("b")!.Final);
        Assert.Equal(6, layout.Value("c")!.Final);
        Assert.Equal(1, layout.Value("d")!.Final);
        Assert.Equal(2, layout.Inspect("wall", 4, 4).Outgoing.Length);
        var doc = ConfigDocument.DeserializeConfig(config.Body.GetRawText());
        Assert.Equal(SnapshotRules.For(config), SnapshotRules.For(ConfigDocument.CloneConfig(doc)));
    }

    [Fact]
    public void DensePlacementBenchmark()
    {
        var config = Config(Rule());
        var buildings = (from y in Enumerable.Range(0, 24)
                         from x in Enumerable.Range(0, 24)
                         where x % 4 == 0 || y % 4 == 0 || x % 4 == 1 && y % 4 == 1
                         let kind = x % 4 == 1 && y % 4 == 1 ? "farm" : "wall"
                         select SpatialBuilding.From(PlacedBuilding.Make(config, kind, $"{x}-{y}", x, y, 0), config)).ToArray();
        var space = new BuildingSpace(buildings);
        var queries = buildings.Where(b => b.Kind == "wall").ToArray();
        const int count = 2000;
        var times = new List<double>();
        var builds = new List<double>();
        for (int i = 0; i < 6; i++)
        {
            long start = Stopwatch.GetTimestamp();
            var layout = new BuildingInfluence(config, space);
            double build = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            start = Stopwatch.GetTimestamp();
            int contacts = 0;
            for (int n = 0; n < count; n++)
                contacts += layout.Preview(queries[n % queries.Length], 24, 24).Outgoing.Length;
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Assert.True(contacts > 0);
            if (i == 0) continue;
            times.Add(elapsed);
            builds.Add(build);
        }
        output.WriteLine($"{buildings.Length} buildings, median build {builds.Order().ElementAt(2):F2} ms, " +
            $"{count} previews {times.Order().ElementAt(2):F2} ms");
    }
}
