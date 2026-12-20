using System.Collections.Immutable;
using System.Text.Json;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class FullMapTerrainTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static (TerrainTableRuntime Table, ProceduralTerritoryConfig Territory) DevTerrain()
    {
        var config = ConfigDocument.LoadConfig(GodotFixtureLoader.LoadManifest(RepoRoot).ConfigDocument.GetProperty("config"));
        var territory = Assert.IsType<TerritoryConfig.Procedural>(config.Config.Territory)!.Details;
        var table = TerrainTableRuntime.FromConfig(territory);
        return (table, territory);
    }

    private static FullMap ParseMap(JsonElement el) => new(
        el.GetProperty("version").GetString()!,
        el.GetProperty("seed").GetString()!,
        el.GetProperty("width").GetInt32(),
        el.GetProperty("height").GetInt32(),
        el.GetProperty("neutralWidth").GetInt32(),
        el.GetProperty("terrain").GetString()!,
        el.GetProperty("ownership").GetString()!,
        el.GetProperty("acquired").GetInt32());

    private static TerritoryState TerritoryWithMap(FullMap map, int startingTileCount) =>
        new(startingTileCount, ImmutableArray<Parcel>.Empty, map);

    private static List<Coord> Cells(params (int x, int y)[] xy) =>
        xy.Select(p => new Coord(p.x, p.y)).ToList();

    private static MapTile? FirstTile(FullMap map, Func<MapTile, bool> pred)
    {
        foreach (var tile in FullMapRuntime.MapTiles(map))
        {
            if (pred(tile)) return tile;
        }
        return null;
    }

    [Fact]
    public void DevelopmentConfig_ForestClearingCostsFiveGold()
    {
        var (table, _) = DevTerrain();
        Assert.Equal(5, table["forest"].Clearing.Cost);
    }

    [Fact]
    public void MapTileAt_RejectsInvalidTerrainCodes()
    {
        var (table, _) = DevTerrain();
        var fixture = GodotFixtureLoader.ParseFixture(
            "terrain/full-map-seed-1.json",
            StrictJsonParser.Parse(File.ReadAllText(Path.Combine(RepoRoot, "fixtures", "godot", "terrain", "full-map-seed-1.json"))));
        var map = ParseMap(fixture.Expected.GetProperty("map"));
        var owned = FirstTile(map, t => t.State == MapTileStateKind.Owned)
                    ?? throw new InvalidOperationException("Fixture map has no owned tile.");
        var stride = map.Width + map.NeutralWidth;
        var index = owned.Y * stride + owned.X;
        var corrupted = map with
        {
            Terrain = FullMapRuntime.ReplaceMapCode(map.Terrain, index, '9'),
        };
        Assert.Null(FullMapRuntime.MapTileAt(corrupted, new GridCoord(owned.X, owned.Y)));
        Assert.False(TerrainMovement.IsTraversable(table, "unknown-kind"));
        Assert.True(TerrainMovement.BlocksMovement(table, "unknown-kind"));
        Assert.Equal(0, TerrainMovement.MovementSpeedModifier(table, "unknown-kind"));
        Assert.True(TerrainRanged.RangedBlocks(table, "unknown-kind", RangedRoleKind.Intermediate));
    }

    [Fact]
    public void FullMapFixture_ConstructionRespectsOwnership()
    {
        var (table, _) = DevTerrain();
        var fixture = GodotFixtureLoader.ParseFixture(
            "terrain/full-map-seed-1.json",
            StrictJsonParser.Parse(File.ReadAllText(Path.Combine(RepoRoot, "fixtures", "godot", "terrain", "full-map-seed-1.json"))));
        var map = ParseMap(fixture.Expected.GetProperty("map"));
        var territory = TerritoryWithMap(map, fixture.Expected.GetProperty("startingTileCount").GetInt32());
        var index = TerritoryParcelGeometry.BuildOccupancyIndex(territory);

        var ownedGrass = FirstTile(map, t => t.State == MapTileStateKind.Owned && t.Terrain == "grass")
                         ?? throw new InvalidOperationException("No owned grass tile.");
        var locked = FirstTile(map, t => t.State == MapTileStateKind.Locked)
                     ?? throw new InvalidOperationException("No locked tile.");
        var neutral = FirstTile(map, t => t.State == MapTileStateKind.Neutral)
                      ?? throw new InvalidOperationException("No neutral tile.");

        Assert.Null(TerrainConstruction.ConstructionIssue(index, Cells((ownedGrass.X, ownedGrass.Y)), table));
        Assert.Equal(ConstructionIssueCode.NotOwned,
            TerrainConstruction.ConstructionIssue(index, Cells((locked.X, locked.Y)), table));
        Assert.Equal(ConstructionIssueCode.NotOwned,
            TerrainConstruction.ConstructionIssue(index, Cells((neutral.X, neutral.Y)), table));
    }

    [Fact]
    public void FullMapFixture_MixedTerrainFootprintRequiresClearing()
    {
        var (table, _) = DevTerrain();
        var fixture = GodotFixtureLoader.ParseFixture(
            "terrain/full-map-seed-1.json",
            StrictJsonParser.Parse(File.ReadAllText(Path.Combine(RepoRoot, "fixtures", "godot", "terrain", "full-map-seed-1.json"))));
        var map = ParseMap(fixture.Expected.GetProperty("map"));
        var territory = TerritoryWithMap(map, fixture.Expected.GetProperty("startingTileCount").GetInt32());
        var index = TerritoryParcelGeometry.BuildOccupancyIndex(territory);

        var grass = FirstTile(map, t => t.State == MapTileStateKind.Owned && t.Terrain == "grass")
                    ?? throw new InvalidOperationException("No owned grass tile.");
        var forest = FirstTile(map, t => t.State == MapTileStateKind.Owned && t.Terrain == "forest")
                     ?? throw new InvalidOperationException("No owned forest tile.");
        var hit = Assert.IsType<ConstructionCheck.Fail>(
            TerrainConstruction.CheckConstruction(index, Cells((grass.X, grass.Y), (forest.X, forest.Y)), table));
        Assert.Equal(ConstructionIssueCode.TerrainBlocked, hit.Code);
        Assert.Equal("forest", hit.Terrain);
        Assert.Equal(TerrainBlockReasonKind.RequiresClearing, hit.Reason);
    }

    [Fact]
    public void FullMapFixture_ClearingForestCostsFiveAndPreservesMap()
    {
        var (table, _) = DevTerrain();
        var fixture = GodotFixtureLoader.ParseFixture(
            "terrain/full-map-seed-1.json",
            StrictJsonParser.Parse(File.ReadAllText(Path.Combine(RepoRoot, "fixtures", "godot", "terrain", "full-map-seed-1.json"))));
        var map = ParseMap(fixture.Expected.GetProperty("map"));
        var starting = fixture.Expected.GetProperty("startingTileCount").GetInt32();
        var territory = TerritoryWithMap(map, starting);
        var forest = FirstTile(map, t => t.State == MapTileStateKind.Owned && t.Terrain == "forest")
                     ?? throw new InvalidOperationException("No owned forest tile.");

        var beforeTerrain = map.Terrain;
        var beforeOwnership = map.Ownership;
        var stride = map.Width + map.NeutralWidth;
        var index = forest.Y * stride + forest.X;

        var result = TerrainClearing.ClearTerrain(territory, forest.X, forest.Y, table);
        var ok = Assert.IsType<ClearingResult.Ok>(result);
        Assert.Equal(5, ok.Cost);

        var afterMap = ok.Territory.Map!;
        Assert.Equal(beforeOwnership, afterMap.Ownership);
        Assert.Equal(map.Acquired, afterMap.Acquired);
        Assert.Equal(map.Width, afterMap.Width);
        Assert.Equal(map.Height, afterMap.Height);
        Assert.Equal(map.NeutralWidth, afterMap.NeutralWidth);
        Assert.Equal(map.Seed, afterMap.Seed);
        Assert.Equal(map.Version, afterMap.Version);

        Assert.Equal(TerrainKinds.MapCodeFor("grass"), afterMap.Terrain[index]);
        Assert.Equal(beforeTerrain[..index], afterMap.Terrain[..index]);
        Assert.Equal(beforeTerrain[(index + 1)..], afterMap.Terrain[(index + 1)..]);
        Assert.Equal("grass", FullMapRuntime.MapTileAt(afterMap, new GridCoord(forest.X, forest.Y))!.Value.Terrain);
        Assert.Same(map, territory.Map);
    }
}