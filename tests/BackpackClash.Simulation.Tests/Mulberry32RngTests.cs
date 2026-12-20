using BackpackClash.Simulation.Rng;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class Mulberry32RngTests
{
    [Theory]
    [InlineData(1u, "2693262067,11749833,2265367787")]
    [InlineData(2u, "3153583793,1395857638,1225337227")]
    [InlineData(4u, "3966987260,1430421160,952056385")]
    [InlineData(5u, "2962560684,3318907087,943874942")]
    [InlineData(7u, "50271532,266108690,4195786334")]
    public void MatchesTypeScriptReferenceSequence(uint seed, string expectedCsv)
    {
        var expected = expectedCsv.Split(',').Select(uint.Parse).ToArray();
        var rng = new Mulberry32Rng(Mulberry32Rng.FormatSeed(seed));
        var actual = new[] { rng.NextUint32(), rng.NextUint32(), rng.NextUint32() };
        Assert.Equal(expected, actual);
        Assert.Equal(Mulberry32Rng.FormatSeed(seed), rng.Seed);
    }

    [Fact]
    public void DerivesChildWithoutAdvancingParent()
    {
        var parent = new Mulberry32Rng(Mulberry32Rng.FormatSeed(7));
        var child = parent.Derive("terrain");
        var drawn = parent.NextUint32();
        var sibling = new Mulberry32Rng(Mulberry32Rng.FormatSeed(7));
        Assert.Equal(sibling.NextUint32(), drawn);
        Assert.Equal("mulberry32-1:254311075", Mulberry32Rng.DeriveSeed(Mulberry32Rng.FormatSeed(7), "terrain"));
        Assert.Equal(3575167555u, child.NextUint32());
    }

    [Fact]
    public void CanonicalizesSeedText()
    {
        Assert.Equal(1u, Mulberry32Rng.ParseSeedState("mulberry32-1:01"));
        Assert.Equal("mulberry32-1:1", new Mulberry32Rng("mulberry32-1:01").Seed);
        Assert.NotEqual(Mulberry32Rng.BattleSeed(Mulberry32Rng.FormatSeed(1), 1),
            Mulberry32Rng.BattleSeed(Mulberry32Rng.FormatSeed(1), 2));
    }
}