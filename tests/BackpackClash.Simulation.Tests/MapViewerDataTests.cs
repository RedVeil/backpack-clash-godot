using BackpackClash.Map;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class MapViewerDataTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    [Fact]
    public void RunStart_MatchesLandFixtureCounts()
    {
        var root = Path.Combine(RepoRoot, "fixtures", "godot", "land", "acquire-and-place-seed-1.json");
        var fixture = GodotFixtureLoader.ParseFixture("land/acquire-and-place-seed-1.json",
            BackpackClash.Simulation.Config.StrictJsonParser.Parse(File.ReadAllText(root)));
        const string seed = "mulberry32-1:1";
        var session = MapSession.Generate(RepoRoot, seed);
        var expectedFrontier = fixture.Expected.GetProperty("frontierCount").GetInt32();

        Assert.Equal(seed, session.Map.Seed);
        Assert.Equal(expectedFrontier, session.FrontierCount);
        Assert.NotEmpty(session.Buildings);
    }

    [Fact]
    public void RegeneratingSameSeed_ProducesIdenticalTerrainAndOwnership()
    {
        const string seed = "mulberry32-1:17";
        var a = MapSession.Generate(RepoRoot, seed);
        var b = MapSession.Generate(RepoRoot, seed);
        Assert.Equal(a.Territory.Map!.Terrain, b.Territory.Map!.Terrain);
        Assert.Equal(a.Territory.Map.Ownership, b.Territory.Map.Ownership);
        Assert.Equal(a.Territory.StartingTileCount, b.Territory.StartingTileCount);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(25, 0, true)]
    [InlineData(30, 0, false)]
    public void TileAt_RespectsMapBounds(int x, int y, bool expectTile)
    {
        var session = MapSession.Generate(RepoRoot, "mulberry32-1:1");
        var tile = session.TileAt(x, y);
        Assert.Equal(expectTile, tile is not null);
    }

    [Fact]
    public void OwnershipCodes_DistinguishStartingAcquiredAndLocked()
    {
        var session = MapSession.Generate(RepoRoot, "mulberry32-1:1");
        var map = session.Map;
        var hasStarting = false;
        var hasLocked = false;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var code = session.OwnershipCodeAt(x, y);
                if (code == '1') hasStarting = true;
                if (code == '0') hasLocked = true;
            }
        }

        Assert.True(hasStarting);
        Assert.True(hasLocked);
        Assert.Equal(0, map.Acquired);
    }
}