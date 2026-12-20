using System.Collections.Immutable;
using System.Text.Json;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class TerrainTests
{
    private static TerrainTableRuntime T => TerrainTableRuntime.Provisional;

    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static TerritoryState TerritoryOf(string[][] rows)
    {
        var tiles = new List<ParcelTile>();
        for (var y = 0; y < rows.Length; y++)
        for (var x = 0; x < rows[y].Length; x++)
            tiles.Add(new ParcelTile(x, y, rows[y][x]));
        var parcel = new Parcel("p", tiles.ToImmutableArray(), 0, 0, 0, ParcelStatusKind.Committed);
        return new TerritoryState(tiles.Count, [parcel]);
    }

    private static List<Coord> Cells(params (int x, int y)[] xy) =>
        xy.Select(p => new Coord(p.x, p.y)).ToList();

    private static OccupancyIndex Idx(string[][] rows) =>
        TerritoryParcelGeometry.BuildOccupancyIndex(TerritoryOf(rows));

    private static TerrainTableRuntime With(string kind, Func<TerrainKindProperties, TerrainKindProperties> patch)
    {
        var current = T[kind];
        return T.WithKind(kind, patch(current));
    }

    [Fact]
    public void ProvisionalTable_IsCompleteAndValid()
    {
        foreach (var kind in TerrainKinds.All)
            Assert.True(T[kind].Kind == kind || T[kind].Kind.Length > 0);
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        Assert.IsType<TerritoryConfig.Procedural>(config.Config.Territory);
        var procedural = ((TerritoryConfig.Procedural)config.Config.Territory!).Details;
        var tableJson = manifest.ConfigDocument.GetProperty("config").GetProperty("territory").GetProperty("terrain");
        var check = TerrainTableValidation.ValidateTerrainTable(tableJson);
        Assert.True(check.Ok);
        Assert.True(ApprovedTerrainRules.ValidateApprovedTerrainRules(tableJson).Ok);
        _ = TerrainTableRuntime.FromConfig(procedural);
    }

    [Fact]
    public void Movement_RockAndWaterBlock_ForestSlower()
    {
        foreach (var kind in new[] { "rock", "water" })
        {
            Assert.False(TerrainMovement.IsTraversable(T, kind));
            Assert.True(TerrainMovement.BlocksMovement(T, kind));
            Assert.Equal(0, TerrainMovement.MovementSpeedModifier(T, kind));
        }
        foreach (var kind in new[] { "grass", "forest", "fertile", "mineral" })
        {
            Assert.True(TerrainMovement.IsTraversable(T, kind));
            Assert.False(TerrainMovement.BlocksMovement(T, kind));
        }
        Assert.Equal(1, TerrainMovement.MovementSpeedModifier(T, "grass"));
        Assert.InRange(TerrainMovement.MovementSpeedModifier(T, "forest"), 0.01, 0.99);
    }

    [Fact]
    public void Ranged_ForestDirectionalCases()
    {
        Assert.False(TerrainRanged.RangedBlocks(T, "forest", RangedRoleKind.Origin));
        Assert.True(TerrainRanged.RangedBlocks(T, "forest", RangedRoleKind.Target));
        Assert.Equal(new RangedShotEvaluation.Permitted(), TerrainRanged.EvaluateRangedShot(T, ["forest", "grass"]));
        var blocked = TerrainRanged.EvaluateRangedShot(T, ["grass", "forest", "grass"]);
        Assert.IsType<RangedShotEvaluation.Blocked>(blocked);
        Assert.Equal(new RangedShotEvaluation.Unresolved(RangedUnresolvedReason.ConsecutiveDirectional, 2),
            TerrainRanged.EvaluateRangedShot(T, ["grass", "forest", "forest", "grass"]));
    }

    [Fact]
    public void Construction_ValidatesFootprintTerrainAndMinerals()
    {
        const string G = "grass", F = "forest", R = "rock", W = "water", E = "fertile", M = "mineral";
        var index = Idx([
            [G, G, F, R],
            [E, M, W, G],
        ]);

        Assert.IsType<ConstructionCheck.Ok>(TerrainConstruction.CheckConstruction(index, Cells((0, 0), (1, 0), (0, 1), (1, 1)), T));
        Assert.Null(TerrainConstruction.ConstructionIssue(index, Cells((0, 0)), T));

        Assert.Equal(ConstructionIssueCode.NotOwned, TerrainConstruction.ConstructionIssue(index, Cells((0, 0), (4, 0)), T));
        var rockHit = TerrainConstruction.CheckConstruction(index, Cells((1, 0), (3, 0)), T);
        var fail = Assert.IsType<ConstructionCheck.Fail>(rockHit);
        Assert.Equal(ConstructionIssueCode.TerrainBlocked, fail.Code);
        Assert.Equal("rock", fail.Terrain);
        Assert.Equal(TerrainBlockReasonKind.Blocked, fail.Reason);

        var forestHit = Assert.IsType<ConstructionCheck.Fail>(TerrainConstruction.CheckConstruction(index, Cells((1, 0), (2, 0)), T));
        Assert.Equal("forest", forestHit.Terrain);
        Assert.Equal(TerrainBlockReasonKind.RequiresClearing, forestHit.Reason);

        var t = TerritoryOf([[F, G]]);
        var cleared = TerrainClearing.ClearTerrain(t, 0, 0, T);
        var okClear = Assert.IsType<ClearingResult.Ok>(cleared);
        Assert.Null(TerrainConstruction.ConstructionIssue(
            TerritoryParcelGeometry.BuildOccupancyIndex(okClear.Territory),
            Cells((0, 0), (1, 0)),
            T));

        var farm = new ConstructionRequirements(["grass", "fertile"]);
        Assert.IsType<ConstructionCheck.Ok>(TerrainConstruction.CheckConstruction(index, Cells((0, 1), (0, 0)), T, farm));
        Assert.Equal(ConstructionIssueCode.TerrainBlocked,
            TerrainConstruction.ConstructionIssue(index, Cells((1, 1)), T, farm));

        var idx2 = Idx([[M, M, G, G]]);
        List<Coord> Row(int n) => Cells(Enumerable.Range(0, n).Select(x => (x, 0)).ToArray());
        Assert.Null(TerrainConstruction.ConstructionIssue(idx2, Row(2), T, new ConstructionRequirements(Minerals: new MineralRequirement(2, null))));
        Assert.Equal(ConstructionIssueCode.InsufficientMineral,
            TerrainConstruction.ConstructionIssue(idx2, Row(4), T, new ConstructionRequirements(Minerals: new MineralRequirement(3, null))));
    }

    [Fact]
    public void FootprintProfile_CountsProportionsAndFoodBonus()
    {
        var index = Idx([["fertile", "grass", "grass", "grass", "mineral", "water"]]);
        var profile = TerrainFootprint.FootprintProfile(index, Cells((0, 0), (1, 0), (2, 0), (3, 0)));
        Assert.Equal(1, TerrainFootprint.TerrainTileCount(profile, "fertile"));
        Assert.Equal(3, TerrainFootprint.TerrainTileCount(profile, "grass"));
        Assert.Equal(0.25, TerrainFootprint.TerrainProportion(profile, "fertile"));

        var table = With("fertile", p => p with { FoodBonus = 0.8 });
        Assert.Equal(0.2, TerrainFootprint.FoodProductionBonus(table, profile), 3);
    }

    [Fact]
    public void Clearing_ForestToGrassPreservesParcels()
    {
        const string F = "forest", G = "grass";
        var before = TerritoryOf([[G, F, G]]);
        var snapshot = JsonSerializer.Serialize(before);
        var result = TerrainClearing.ClearTerrain(before, 1, 0, T);
        var ok = Assert.IsType<ClearingResult.Ok>(result);
        Assert.Equal(10, ok.Cost);
        Assert.Equal("p", ok.ParcelId);
        Assert.Equal([G, G, G], ok.Territory.Parcels[0].Tiles.Select(t => t.Terrain).ToArray());
        Assert.Equal(snapshot, JsonSerializer.Serialize(before));
    }

    [Fact]
    public void Clearing_RotationMapsLocalTiles()
    {
        const string F = "forest";
        var shape = new[]
        {
            new ParcelTile(0, 0, F), new ParcelTile(1, 0, F), new ParcelTile(2, 0, F),
            new ParcelTile(0, 1, F), new ParcelTile(0, 2, F),
        }.ToImmutableArray();
        for (var rot = 0; rot < 4; rot++)
        {
            var state = new TerritoryState(5, [new Parcel("q", shape, -2, 7, rot, ParcelStatusKind.New)]);
            foreach (var world in TerritoryParcelGeometry.ParcelTiles(state.Parcels[0]))
            {
                var r = TerrainClearing.ClearTerrain(state, world.X, world.Y, T);
                Assert.IsType<ClearingResult.Ok>(r);
            }
        }
    }

    [Fact]
    public void ManifestTerrain_MatchesMovementAndConstructionRuntime()
    {
        var config = ConfigDocument.LoadConfig(GodotFixtureLoader.LoadManifest(RepoRoot).ConfigDocument.GetProperty("config"));
        var details = ((TerritoryConfig.Procedural)config.Config.Territory!).Details;
        var runtime = TerrainTableRuntime.FromConfig(details);
        foreach (var kind in TerrainKinds.All)
        {
            var props = runtime[kind];
            Assert.True(TerrainKinds.IsKind(props.Kind));
            if (kind is "rock" or "water")
                Assert.True(TerrainMovement.BlocksMovement(runtime, kind));
            else
                Assert.True(TerrainMovement.IsTraversable(runtime, kind));
        }
        if (details.ConstructionRules.TryGetValue("farm", out var farmRule))
        {
            var index = Idx([["grass", "forest"]]);
            Assert.Null(TerrainConstruction.ConstructionIssue(
                index,
                Cells((0, 0)),
                runtime,
                new ConstructionRequirements(farmRule.AllowedTerrain.ToArray())));
        }
    }

    [Theory]
    [InlineData("rock", "allowed")]
    [InlineData("forest", "allowed")]
    public void ApprovedRules_RejectStructuralViolations(string kind, string construction)
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var table = manifest.ConfigDocument.GetProperty("config").GetProperty("territory").GetProperty("terrain");
        var obj = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(table.GetRawText())!;
        var entry = JsonSerializer.Deserialize<Dictionary<string, object>>(obj[kind].GetRawText())!;
        entry["construction"] = construction;
        obj[kind] = JsonSerializer.SerializeToElement(entry);
        var patched = JsonSerializer.SerializeToElement(obj);
        Assert.True(TerrainTableValidation.ValidateTerrainTable(patched).Ok);
        var approved = ApprovedTerrainRules.ValidateApprovedTerrainRules(patched);
        Assert.False(approved.Ok);
        Assert.Equal("approved-rule-violation", approved.Code);
    }
}