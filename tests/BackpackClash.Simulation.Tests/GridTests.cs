using BackpackClash.Simulation.Geometry;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class GridTests
{
    [Fact]
    public void CellIndex_IsRowMajor()
    {
        Assert.Equal(0, GridIndex.CellIndex(10, 0, 0));
        Assert.Equal(1, GridIndex.CellIndex(10, 1, 0));
        Assert.Equal(10, GridIndex.CellIndex(10, 0, 1));
    }

    [Fact]
    public void InBounds_MatchesCityGridChecks()
    {
        Assert.True(GridIndex.InBounds(21, 20, 20));
        Assert.False(GridIndex.InBounds(21, 21, 0));
        Assert.False(GridIndex.InBounds(21, -1, 0));
    }
}