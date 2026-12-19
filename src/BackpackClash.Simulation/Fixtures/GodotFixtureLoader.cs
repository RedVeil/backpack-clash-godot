using System.Text.Json;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Migration;

namespace BackpackClash.Simulation.Fixtures;

public sealed record GodotManifest(
    int FixtureFormatVersion,
    string ConfigFingerprint,
    JsonElement ConfigDocument,
    string SourceCommit,
    string ImplementationCommit,
    string RulesVersion,
    string CombatRules,
    string Rng);

public sealed record GodotFixture(
    string RelativePath,
    int FixtureFormatVersion,
    string Id,
    string Category,
    JsonElement Source,
    JsonElement Input,
    JsonElement Expected);

public static class GodotFixturePaths
{
    public static string ResolveRepositoryRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = start;
            for (var i = 0; i < 10 && !string.IsNullOrEmpty(dir); i++)
            {
                var manifest = Path.Combine(dir, "fixtures", "godot", "manifest.json");
                if (File.Exists(manifest))
                    return dir;
                dir = Path.GetDirectoryName(dir)!;
            }
        }

        throw new FileNotFoundException("Could not locate fixtures/godot/manifest.json from test output or cwd.");
    }

    public static string FixturesRoot(string repoRoot) => Path.Combine(repoRoot, "fixtures", "godot");
}

public static class GodotFixtureLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        AllowTrailingCommas = false,
    };

    public static GodotManifest LoadManifest(string repoRoot)
    {
        var path = Path.Combine(GodotFixturePaths.FixturesRoot(repoRoot), "manifest.json");
        var text = File.ReadAllText(path);
        var root = StrictJsonParser.Parse(text);
        ValidateManifest(root);

        var configDoc = root.GetProperty("configDocument");
        var configBody = configDoc.GetProperty("config");
        var fingerprint = root.GetProperty("configFingerprint").GetString()!;
        var computed = ConfigLoader.ConfigFingerprint(configBody);
        if (!string.Equals(computed, fingerprint, StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"Manifest config fingerprint mismatch. Expected {fingerprint}, computed {computed}.");

        ConfigLoader.LoadConfigBody(configBody);

        return new GodotManifest(
            root.GetProperty("fixtureFormatVersion").GetInt32(),
            fingerprint,
            configDoc.Clone(),
            root.GetProperty("sourceCommit").GetString()!,
            root.GetProperty("implementationCommit").GetString()!,
            root.GetProperty("rulesVersion").GetString()!,
            root.GetProperty("combatRules").GetString()!,
            root.GetProperty("rng").GetString()!);
    }

    public static IReadOnlyList<GodotFixture> LoadAllFixtures(string repoRoot)
    {
        var root = GodotFixturePaths.FixturesRoot(repoRoot);
        var files = Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories)
            .Where(p => !string.Equals(Path.GetFileName(p), "manifest.json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        var list = new List<GodotFixture>();
        foreach (var file in files)
        {
            var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
            var element = StrictJsonParser.Parse(File.ReadAllText(file));
            list.Add(ParseFixture(rel, element));
        }
        return list;
    }

    public static GodotFixture ParseFixture(string relativePath, JsonElement root)
    {
        var format = root.GetProperty("fixtureFormatVersion").GetInt32();
        if (format != MigrationReference.FixtureFormatVersion)
            throw new InvalidOperationException($"Fixture {relativePath} has unsupported format version {format}.");

        var source = root.GetProperty("source");
        ValidateFixtureSource(source);

        return new GodotFixture(
            relativePath,
            format,
            root.GetProperty("id").GetString()!,
            root.GetProperty("category").GetString()!,
            source.Clone(),
            root.GetProperty("input").Clone(),
            root.GetProperty("expected").Clone());
    }

    private static void ValidateManifest(JsonElement root)
    {
        ExpectInt(root, "fixtureFormatVersion", MigrationReference.FixtureFormatVersion);
        ExpectString(root, "rng", MigrationReference.RngAlgorithm);
        ExpectString(root, "sourceCommit", MigrationReference.ApprovedSourceCommit);
        ExpectString(root, "implementationCommit", MigrationReference.ApprovedImplementationCommit);
        ExpectString(root, "rulesVersion", MigrationReference.RulesVersion);
        ExpectString(root, "combatRules", MigrationReference.CombatRules);
    }

    private static void ValidateFixtureSource(JsonElement source)
    {
        ExpectInt(source, "fixtureFormatVersion", MigrationReference.FixtureFormatVersion);
        ExpectString(source, "sourceCommit", MigrationReference.ApprovedSourceCommit);
        ExpectString(source, "implementationCommit", MigrationReference.ApprovedImplementationCommit);
        ExpectString(source, "rulesVersion", MigrationReference.RulesVersion);
        ExpectString(source, "combatRules", MigrationReference.CombatRules);
        ExpectString(source, "rng", MigrationReference.RngAlgorithm);
    }

    private static void ExpectString(JsonElement parent, string key, string expected)
    {
        if (!parent.TryGetProperty(key, out var el) || el.GetString() != expected)
            throw new InvalidOperationException($"Expected {key}={JsonSerializer.Serialize(expected)} in fixture metadata.");
    }

    private static void ExpectInt(JsonElement parent, string key, int expected)
    {
        if (!parent.TryGetProperty(key, out var el) || !el.TryGetInt32(out var value) || value != expected)
            throw new InvalidOperationException($"Expected {key}={expected} in fixture metadata.");
    }
}