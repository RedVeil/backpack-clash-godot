using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Territory;
using BackpackClash.Simulation.Territory.Generate;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class FullMapGenerationTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static PreparedProceduralTerritory Dev()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        var procedural = Assert.IsType<TerritoryConfig.Procedural>(config.Config.Territory)!.Details;
        return ProceduralTerritoryRules.Prepare(procedural, config.Config.Buildings);
    }

    private static FullMapGenerationResult Generate(string runSeed)
    {
        var prepared = Dev();
        return FullMapGenerator.GenerateForRunSeed(
            prepared.Procedural.FullMap,
            prepared.Starting,
            prepared.BuildableTerrains,
            prepared.Limits,
            runSeed);
    }

    [Theory]
    [InlineData("terrain/full-map-seed-1.json")]
    [InlineData("terrain/full-map-seed-17.json")]
    public void Fixture_GenerationMatchesExpected(string fixturePath)
    {
        var root = Path.Combine(RepoRoot, "fixtures", "godot");
        var fixture = GodotFixtureLoader.ParseFixture(fixturePath,
            StrictJsonParser.Parse(File.ReadAllText(Path.Combine(root, fixturePath))));
        var seed = fixture.Input.GetProperty("seed").GetString()!;
        var generated = Generate(seed);
        var expected = fixture.Expected;

        Assert.Equal(expected.GetProperty("attempts").GetInt32(), generated.Attempts);
        Assert.Equal(expected.GetProperty("startingTileCount").GetInt32(), generated.Territory.StartingTileCount);
        var map = generated.Territory.Map!;
        var expMap = expected.GetProperty("map");
        Assert.Equal(expMap.GetProperty("terrain").GetString(), map.Terrain);
        Assert.Equal(expMap.GetProperty("ownership").GetString(), map.Ownership);
        Assert.Equal(expMap.GetProperty("acquired").GetInt32(), map.Acquired);
        Assert.Null(FullMapRuntime.FullMapIssue(map, generated.Territory.StartingTileCount));
    }

    [Fact]
    public void RepeatedGeneration_IsDeterministic()
    {
        const string seed = "mulberry32-1:42";
        var a = Generate(seed);
        var b = Generate(seed);
        Assert.Equal(a.Attempts, b.Attempts);
        Assert.Equal(a.Territory.Map!.Terrain, b.Territory.Map!.Terrain);
        Assert.Equal(a.Territory.Map.Ownership, b.Territory.Map.Ownership);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(99)]
    [InlineData(256)]
    public void BatchSeeds_ProduceValidMaps(int state)
    {
        var seed = Mulberry32Rng.FormatSeed((uint)state);
        var generated = Generate(seed);
        var map = generated.Territory.Map!;
        Assert.Null(FullMapRuntime.FullMapIssue(map, generated.Territory.StartingTileCount));
        Assert.True(generated.Territory.StartingTileCount >= 108);
        Assert.True(generated.Territory.StartingTileCount <= 144);
    }

    [Fact]
    public void InvalidMap_IsRejected()
    {
        var prepared = Dev();
        var buildable = prepared.BuildableTerrains;
        var generated = Generate("mulberry32-1:1");
        var map = generated.Territory.Map!;
        var bad = map with { Ownership = map.Ownership[..^1] + "x" };
        Assert.NotNull(FullMapRuntime.FullMapIssue(bad, generated.Territory.StartingTileCount));
    }

    [Fact]
    public void DevelopmentConfig_StartingTerritoryHasBuildableRectangle()
    {
        var generated = Generate("mulberry32-1:1");
        var map = generated.Territory.Map!;
        var ownedGrass = FullMapRuntime.MapTiles(map)
            .FirstOrDefault(t => t is { State: MapTileStateKind.Owned, Terrain: "grass" });
        Assert.NotEqual(default, ownedGrass);
        var prepared = Dev();
        var buildable = prepared.BuildableTerrains;
        var grid = TerritoryRasterGrid.RasterizeTiles(
            FullMapRuntime.MapTiles(map)
                .Where(t => t.State == MapTileStateKind.Owned)
                .Select(t => new ParcelTerrainTile(t.X, t.Y, t.Terrain))
                .ToList(),
            t => buildable.Contains(t.Terrain));
        Assert.NotNull(grid);
        var spots = TerritoryRasterGrid.RectanglePositions(grid, prepared.Starting.Buildable.MinRectWidth,
            prepared.Starting.Buildable.MinRectHeight);
        Assert.NotEmpty(spots);
    }
}