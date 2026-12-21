using BackpackClash.Map;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class IsometricGridTests
{
    private readonly IsometricGrid _grid = new(64, 32);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 3)]
    [InlineData(26, 20)]
    public void GridToWorld_AndBack_MatchCenter(int x, int y)
    {
        var world = _grid.GridToWorldCenter(x, y);
        var (fx, fy) = _grid.WorldToGridFloat(world.X, world.Y);
        Assert.InRange(fx, x - 0.001f, x + 0.001f);
        Assert.InRange(fy, y - 0.001f, y + 0.001f);
    }

    [Fact]
    public void PickTile_FindsTileAcrossSharedEdge()
    {
        const int cityWidth = 21;
        const int height = 21;
        const int neutral = 6;

        var center = _grid.GridToWorldCenter(4, 4);
        var topCorner = new System.Numerics.Vector2(center.X, center.Y - _grid.HalfH + 0.5f);
        Assert.True(_grid.TryPickTile(topCorner.X, topCorner.Y, cityWidth, height, neutral, out var x, out var y));
        Assert.True(x == 3 && y == 4 || x == 4 && y == 3 || x == 4 && y == 4);
    }

    [Fact]
    public void PickTile_RejectsOutsideMap()
    {
        Assert.False(_grid.TryPickTile(-500f, -500f, 21, 21, 6, out _, out _));
    }

    [Fact]
    public void PickTile_WorksOnCombinedBattlefieldWidth()
    {
        const int battlefieldWidth = 54;
        const int height = 21;
        var center = _grid.GridToWorldCenter(30, 8);
        Assert.True(_grid.TryPickTile(center.X, center.Y, battlefieldWidth, height, neutralWidth: 0, out var x, out var y));
        Assert.Equal(30, x);
        Assert.Equal(8, y);
    }

    [Fact]
    public void PickTile_CornerBetweenFourTiles_ResolvesToOneValidTile()
    {
        var a = _grid.GridToWorldCenter(2, 2);
        var b = _grid.GridToWorldCenter(3, 2);
        var mid = new System.Numerics.Vector2((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
        Assert.True(_grid.TryPickTile(mid.X, mid.Y, 21, 21, 6, out var x, out var y));
        Assert.InRange(x, 2, 3);
        Assert.InRange(y, 2, 3);
    }

    [Fact]
    public void DepthSortKey_OrdersByProjectedVerticalThenX()
    {
        Assert.True(_grid.DepthSortKey(1, 2) < _grid.DepthSortKey(2, 2));
        Assert.Equal(_grid.ProjectedVerticalPosition(2, 3), _grid.ProjectedVerticalPosition(3, 2));
        Assert.True(_grid.DepthSortKey(2, 3) < _grid.DepthSortKey(3, 2));
    }

    [Fact]
    public void ClosedDiamondOutline_RepeatsFirstVertex()
    {
        var outline = _grid.ClosedDiamondOutline(4, 5);
        Assert.Equal(5, outline.Length);
        Assert.Equal(outline[0].X, outline[4].X, 3);
        Assert.Equal(outline[0].Y, outline[4].Y, 3);
    }
}