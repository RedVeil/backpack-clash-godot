using System.Numerics;

namespace BackpackClash.Map;

/// <summary>2:1 diamond isometric projection. Simulation grid stays orthogonal; this is view math only.</summary>
public sealed class IsometricGrid
{
    public IsometricGrid(int tileWidth = 64, int tileHeight = 32)
    {
        if (tileWidth <= 0 || tileHeight <= 0 || tileWidth % 2 != 0 || tileHeight % 2 != 0)
            throw new ArgumentOutOfRangeException(nameof(tileWidth), "Tile width and height must be positive evens (2:1 ratio).");
        TileWidth = tileWidth;
        TileHeight = tileHeight;
        HalfW = tileWidth * 0.5f;
        HalfH = tileHeight * 0.5f;
    }

    public int TileWidth { get; }
    public int TileHeight { get; }
    public float HalfW { get; }
    public float HalfH { get; }

    public Vector2 GridToWorldCenter(int x, int y) =>
        new((x - y) * HalfW, (x + y) * HalfH);

    public (float X, float Y) WorldToGridFloat(float worldX, float worldY)
    {
        var gridX = worldX / HalfW + worldY / HalfH;
        var gridY = worldY / HalfH - worldX / HalfW;
        return (gridX * 0.5f, gridY * 0.5f);
    }

    public bool ContainsMapTile(int x, int y, int cityWidth, int mapHeight, int neutralWidth)
    {
        if (y < 0 || y >= mapHeight) return false;
        var stride = cityWidth + neutralWidth;
        return x >= 0 && x < stride;
    }

    public bool ContainsPointInTile(float worldX, float worldY, int gridX, int gridY)
    {
        var center = GridToWorldCenter(gridX, gridY);
        var normX = MathF.Abs(worldX - center.X) / HalfW;
        var normY = MathF.Abs(worldY - center.Y) / HalfH;
        return normX + normY <= 1.0001f;
    }

    public bool TryPickTile(
        float worldX,
        float worldY,
        int cityWidth,
        int mapHeight,
        int neutralWidth,
        out int tileX,
        out int tileY)
    {
        var (fx, fy) = WorldToGridFloat(worldX, worldY);
        var baseX = (int)MathF.Floor(fx);
        var baseY = (int)MathF.Floor(fy);

        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var cx = baseX + dx;
                var cy = baseY + dy;
                if (!ContainsMapTile(cx, cy, cityWidth, mapHeight, neutralWidth)) continue;
                if (!ContainsPointInTile(worldX, worldY, cx, cy)) continue;
                tileX = cx;
                tileY = cy;
                return true;
            }
        }

        tileX = tileY = 0;
        return false;
    }

    public void MapWorldBounds(int cityWidth, int mapHeight, int neutralWidth, out Vector2 min, out Vector2 max)
    {
        var corners = new (int X, int Y)[]
        {
            (0, 0),
            (cityWidth + neutralWidth - 1, 0),
            (0, mapHeight - 1),
            (cityWidth + neutralWidth - 1, mapHeight - 1),
        };

        min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (var (gx, gy) in corners)
        {
            var c = GridToWorldCenter(gx, gy);
            ExpandDiamondBounds(c, ref min, ref max);
        }
    }

    public void ExpandDiamondBounds(Vector2 center, ref Vector2 min, ref Vector2 max)
    {
        min = new Vector2(
            MathF.Min(min.X, center.X - HalfW),
            MathF.Min(min.Y, center.Y - HalfH));
        max = new Vector2(
            MathF.Max(max.X, center.X + HalfW),
            MathF.Max(max.Y, center.Y + HalfH));
    }

    public Vector2[] DiamondCorners(int x, int y)
    {
        var c = GridToWorldCenter(x, y);
        return
        [
            new(c.X, c.Y - HalfH),
            new(c.X + HalfW, c.Y),
            new(c.X, c.Y + HalfH),
            new(c.X - HalfW, c.Y),
        ];
    }

    /// <summary>Draw order from projected vertical position <c>x + y</c> (south over north), then <c>x</c>.</summary>
    public int DepthSortKey(int x, int y) => (x + y) * 10_000 + x;

    public int ProjectedVerticalPosition(int x, int y) => x + y;

    public Vector2[] ClosedDiamondOutline(int x, int y)
    {
        var c = GridToWorldCenter(x, y);
        return
        [
            new(c.X, c.Y - HalfH),
            new(c.X + HalfW, c.Y),
            new(c.X, c.Y + HalfH),
            new(c.X - HalfW, c.Y),
            new(c.X, c.Y - HalfH),
        ];
    }
}