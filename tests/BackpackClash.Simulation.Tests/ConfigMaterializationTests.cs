using System.Collections;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class ConfigMaterializationTests
{
    private static ProceduralTerritoryConfig DevTerritory()
    {
        var repoRoot = GodotFixturePaths.ResolveRepositoryRoot();
        var manifest = GodotFixtureLoader.LoadManifest(repoRoot);
        var doc = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        return Assert.IsType<TerritoryConfig.Procedural>(doc.Config.Territory)!.Details;
    }

    [Fact]
    public void FrozenDevelopmentConfigMaterializesProceduralTerritoryValues()
    {
        var t = DevTerritory();
        Assert.Equal(32, t.Limits.MaxWidth);
        Assert.Equal(3, t.Limits.MinAttachmentTiles);
        Assert.Equal(2, t.Pricing.BaseTilePrice, 3);
        Assert.Equal(0.01, t.Pricing.ExpansionRate, 4);
        Assert.Equal(1.5, t.Pricing.TerrainModifiers["fertile"], 3);
        Assert.Equal(3, t.Market.OfferCount);
        Assert.Equal(60, t.Market.MaxGenerationAttempts);
        Assert.Equal("each-build-phase", t.Market.Refresh);

        Assert.Equal(0.7, t.Starting.Shape.MinFillRatio, 3);
        Assert.Equal(108, t.Starting.TileRange!.Min);
        Assert.Equal(144, t.Starting.TileRange.Max);
        Assert.Equal(0.6, t.Starting.Terrain.Clustering, 3);
        Assert.Equal(62, t.Starting.Terrain.Weights["grass"]);
        var startGroup = t.Starting.Terrain.Composition!.Groups[0];
        Assert.Equal(0.15, startGroup.Max!.Value, 3);
        Assert.Equal("rock", startGroup.Kinds[0]);
        Assert.Equal("water", startGroup.Kinds[1]);

        Assert.Equal(6, t.Parcel.MinTiles);
        Assert.Equal(24, t.Parcel.MaxTiles);
        Assert.Equal(3, t.Parcel.Shape.Weights.Rectangle);
        Assert.Equal(3, t.Parcel.Buildable!.Rects.Length);
        Assert.Equal(6, t.Parcel.Buildable.Rects[0].MinParcelTiles);

        Assert.Equal("procedural-combat:full-map-v2-sand-movement-v3", t.Battlefield.CombatRules);
        Assert.Equal(8, t.Battlefield.Separation.Min);
        Assert.Equal(0.75, t.Battlefield.Neutral.Cluster.Probability, 3);
        Assert.Equal(7, t.Battlefield.Neutral.Cluster.MaxSize);
        Assert.Equal(8, t.Battlefield.Neutral.MaxAttempts);
        Assert.Equal(55, t.Battlefield.Neutral.Terrain["grass"].Weight);

        Assert.Equal(21, t.FullMap.Width);
        Assert.Equal(6, t.FullMap.NeutralWidth);
        Assert.Equal("full-map:v2", t.FullMap.Version);
        Assert.Equal(128, t.FullMap.MaxAttempts);
        Assert.Equal(2, t.FullMap.Pricing.BasePrice);
        Assert.Equal(12, t.FullMap.Pricing.PriceIncreaseInterval);
        Assert.Equal(62, t.FullMap.Land.Weights["grass"]);
        Assert.Equal(7, t.FullMap.Land.Groups["fertile"].Min);
        Assert.Equal(75, t.FullMap.Neutral.Weights["grass"]);
        Assert.Null(t.FullMap.Neutral.WeightJitter);
    }

    [Fact]
    public void MaterializedCatalogueExposesUnitsAndFootprints()
    {
        var repoRoot = GodotFixturePaths.ResolveRepositoryRoot();
        var doc = ConfigDocument.LoadConfig(GodotFixtureLoader.LoadManifest(repoRoot).ConfigDocument.GetProperty("config"));
        Assert.True(doc.Config.Units.TryGetValue("guard", out var guard));
        Assert.Equal(UnitRoleKind.Hq, guard.Role);
        Assert.Equal(UnitAttackKind.Melee, guard.AttackKind);
        Assert.Equal(1, guard.AttackRange);
        var keep = doc.Config.Buildings["keep"];
        Assert.True(keep.Footprint.W >= 4);
        Assert.True(keep.Footprint.Cells.Length >= 1);
        Assert.NotNull(doc.Config.Buildings["archery"].Footprint.Output);
    }

    [Fact]
    public void ValidatedCollectionsAreStructurallyImmutable()
    {
        var repoRoot = GodotFixturePaths.ResolveRepositoryRoot();
        var doc = ConfigDocument.LoadConfig(GodotFixtureLoader.LoadManifest(repoRoot).ConfigDocument.GetProperty("config"));
        Assert.Throws<NotSupportedException>(() =>
            ((IDictionary)doc.Config.Buildings).Add("x", null!));
        Assert.Throws<NotSupportedException>(() =>
            ((IList)doc.Config.Upgrades["farm"]).Add(new UpgradeOption("x", 1)));

        var keep = doc.Config.Buildings["keep"];
        Assert.Throws<NotSupportedException>(() => ((IList)keep.Footprint.Cells).Clear());
        var t = DevTerritory();
        Assert.Throws<NotSupportedException>(() =>
            ((IDictionary)t.Pricing.TerrainModifiers).Add("lava", 1));
        Assert.Throws<NotSupportedException>(() =>
            ((IList)t.Starting.Terrain.Composition!.Groups[0].Kinds).Add("lava"));
    }

    [Fact]
    public void UnsupportedSchemaVersionReturnsOnlySchemaIssue()
    {
        var ex = Assert.Throws<ConfigValidationException>(() =>
            ConfigDocument.DeserializeConfig("""{"schemaVersion":3,"config":{}}"""));
        Assert.All(ex.Issues, i => Assert.Equal("schemaVersion", i.Path));
        Assert.Single(ex.Issues);
        Assert.Equal("schema", ex.Issues[0].Code);
    }
}