using System.Text.Json;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Snapshot;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class ConfigValidationTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static JsonElement LoadBalance()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "schema1-balance.json");
        if (!File.Exists(path))
            path = Path.Combine(RepoRoot, "tests", "BackpackClash.Simulation.Tests", "Fixtures", "schema1-balance.json");
        return StrictJsonParser.Parse(File.ReadAllText(path));
    }

    [Fact]
    public void ShippedBalanceValidatesWithNoIssues()
    {
        var balance = LoadBalance();
        Assert.Empty(ConfigValidator.ValidateConfig(balance));
    }

    [Fact]
    public void ManifestConfigValidatesWithNoIssues()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var body = manifest.ConfigDocument.GetProperty("config");
        Assert.Empty(ConfigValidator.ValidateConfig(body));
    }

    [Fact]
    public void ManifestTypedCataloguePreservesDevelopmentFingerprint()
    {
        const string expected = "56d5c35bf8b78ef876a108f9ab58b99a607d6d5a35ebf9cac227fe5e2e0cdec1";
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var doc = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        Assert.Equal(expected, ConfigDocument.ConfigFingerprint(doc));
        Assert.True(doc.Config.Buildings.TryGetValue("keep", out var keep));
        Assert.True(keep.Footprint.W >= 4);
        Assert.Contains("guard", doc.Config.Units.Keys);
        var territory = Assert.IsType<TerritoryConfig.Procedural>(doc.Config.Territory);
        Assert.Equal("procedural-combat:full-map-v2-sand-movement-v3", territory.Details.Battlefield.CombatRules);
        Assert.True(territory.Details.Terrain.ContainsKey("grass"));
        Assert.Equal(0.05, doc.Config.Fight.Tick, 3);
        Assert.Equal(12, doc.Config.Stipend);
    }

    [Fact]
    public void SealedDocumentMatchesBalanceFingerprint()
    {
        var balance = LoadBalance();
        var doc = ConfigDocument.LoadConfig(balance);
        Assert.Equal(ConfigVersion.LegacySchemaVersion, doc.SchemaVersion);
        Assert.Equal(Fingerprint.BalanceConfigFingerprint(balance), ConfigDocument.ConfigFingerprint(doc));
    }

    [Fact]
    public void EnvelopeRoundTripPreservesCanonicalBody()
    {
        var doc = ConfigDocument.LoadConfig(LoadBalance());
        var text = ConfigDocument.SerializeConfig(doc);
        var restored = ConfigDocument.DeserializeConfig(text);
        Assert.Equal(ConfigDocument.SerializeConfig(restored), text);
        Assert.Equal(ConfigDocument.ConfigFingerprint(doc), ConfigDocument.ConfigFingerprint(restored));
    }

    [Fact]
    public void ReportsEveryMissingRootField()
    {
        var issues = ConfigValidator.ValidateConfig(JsonDocument.Parse("{}").RootElement);
        var paths = issues.Select(i => i.Path).OrderBy(p => p).ToArray();
        Assert.Contains("grid", paths);
        Assert.Contains("buildings", paths);
        Assert.Contains("fight", paths);
        Assert.All(issues.Where(i => paths.Contains(i.Path)), i => Assert.Equal("required", i.Code));
    }

    [Fact]
    public void RejectsSchemaMismatchEnvelope()
    {
        var balance = LoadBalance();
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var procedural = manifest.ConfigDocument.GetProperty("config");
        Assert.Throws<ConfigValidationException>(() =>
            ConfigDocument.DeserializeConfig(
                JsonSerializer.Serialize(new { schemaVersion = 1, config = procedural })));
        Assert.Throws<ConfigValidationException>(() =>
            ConfigDocument.DeserializeConfig(
                JsonSerializer.Serialize(new { schemaVersion = 2, config = balance })));
    }

    [Fact]
    public void LanePathAndMaxBreakCostMatchReference()
    {
        var balance = LoadBalance();
        var grid = balance.GetProperty("grid").GetInt32();
        var neutral = balance.GetProperty("fight").GetProperty("neutralTiles").GetInt32();
        Assert.Equal(68 * 30 - 1, ConfigValidator.LanePathSteps(grid, neutral));
        var cap = ConfigValidator.MaxBreakCost(grid, neutral);
        var steps = ConfigValidator.LanePathSteps(grid, neutral);
        Assert.False(ConfigValidator.AccumulatedExceeds(steps, cap, ConfigLimits.FlowUnreachable - 1));
        Assert.True(ConfigValidator.AccumulatedExceeds(steps, cap + 1, ConfigLimits.FlowUnreachable - 1));
    }

    [Fact]
    public void ProceduralDevelopmentRejectsReservedBuildableTooSmallForKeep()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = JsonSerializer.Deserialize<JsonElement>(manifest.ConfigDocument.GetProperty("config").GetRawText());
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in config.EnumerateObject())
            {
                if (prop.Name == "territory") continue;
                writer.WritePropertyName(prop.Name);
                prop.Value.WriteTo(writer);
            }
            var territory = config.GetProperty("territory");
            writer.WritePropertyName("territory");
            writer.WriteStartObject();
            foreach (var prop in territory.EnumerateObject())
            {
                if (prop.Name == "starting")
                {
                    writer.WritePropertyName("starting");
                    writer.WriteStartObject();
                    var starting = prop.Value;
                    foreach (var sp in starting.EnumerateObject())
                    {
                        if (sp.Name == "buildable")
                        {
                            writer.WritePropertyName("buildable");
                            writer.WriteStartObject();
                            writer.WriteNumber("minTiles", 40);
                            writer.WriteNumber("minRectWidth", 4);
                            writer.WriteNumber("minRectHeight", 4);
                            writer.WriteEndObject();
                            continue;
                        }
                        writer.WritePropertyName(sp.Name);
                        sp.Value.WriteTo(writer);
                    }
                    writer.WriteEndObject();
                    continue;
                }
                writer.WritePropertyName(prop.Name);
                prop.Value.WriteTo(writer);
            }
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        var edited = JsonDocument.Parse(stream.ToArray()).RootElement;
        var issues = ConfigValidator.ValidateConfig(edited);
        Assert.Contains(issues, i => i.Path == "territory.starting.buildable" && i.Code == "contradiction");
    }

    [Fact]
    public void TerritoryRejectsUnknownPricingTerrain()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        var config = manifest.ConfigDocument.GetProperty("config");
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in config.EnumerateObject())
            {
                if (prop.Name != "territory") { writer.WritePropertyName(prop.Name); prop.Value.WriteTo(writer); continue; }
                writer.WritePropertyName("territory");
                writer.WriteStartObject();
                foreach (var tp in prop.Value.EnumerateObject())
                {
                    if (tp.Name != "pricing") { writer.WritePropertyName(tp.Name); tp.Value.WriteTo(writer); continue; }
                    writer.WritePropertyName("pricing");
                    writer.WriteStartObject();
                    foreach (var pp in tp.Value.EnumerateObject())
                    {
                        if (pp.Name != "terrainModifiers")
                        {
                            writer.WritePropertyName(pp.Name);
                            pp.Value.WriteTo(writer);
                            continue;
                        }
                        writer.WritePropertyName("terrainModifiers");
                        writer.WriteStartObject();
                        foreach (var mod in pp.Value.EnumerateObject())
                        {
                            writer.WritePropertyName(mod.Name);
                            mod.Value.WriteTo(writer);
                        }
                        writer.WriteNumber("lava", 3);
                        writer.WriteEndObject();
                    }
                    writer.WriteEndObject();
                }
                writer.WriteEndObject();
            }
            writer.WriteEndObject();
        }
        var issues = ConfigValidator.ValidateConfig(JsonDocument.Parse(stream.ToArray()).RootElement);
        Assert.Contains(issues, i => i.Path == "territory.pricing.terrainModifiers.lava");
    }
}