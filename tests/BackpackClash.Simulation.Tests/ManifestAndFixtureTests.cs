using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Migration;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class ManifestAndFixtureTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    [Fact]
    public void ManifestFingerprintMatchesReference()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        Assert.Equal("56d5c35bf8b78ef876a108f9ab58b99a607d6d5a35ebf9cac227fe5e2e0cdec1", manifest.ConfigFingerprint);
        Assert.Equal(MigrationReference.FixtureFormatVersion, manifest.FixtureFormatVersion);
        Assert.Equal(MigrationReference.RngAlgorithm, manifest.Rng);
    }

    [Fact]
    public void AllCommittedFixturesLoadWithMetadata()
    {
        var fixtures = GodotFixtureLoader.LoadAllFixtures(RepoRoot);
        Assert.True(fixtures.Count >= 20, $"Expected many fixture files, got {fixtures.Count}.");
        Assert.Contains(fixtures, f => f.Category == "terrain");
        Assert.All(fixtures, f => Assert.False(string.IsNullOrWhiteSpace(f.Id)));
    }
}