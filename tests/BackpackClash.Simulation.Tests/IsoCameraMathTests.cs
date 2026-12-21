using System.Numerics;
using BackpackClash.Map;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class IsoCameraMathTests
{
    [Theory]
    [InlineData(0f, 0f, 100f, 50f, 1f, 2f)]
    [InlineData(20f, 30f, 140f, 90f, 0.5f, 1.5f)]
    [InlineData(-15f, 25f, 60f, 80f, 1f, 0.75f)]
    public void CursorAnchoredZoom_KeepsWorldPointUnderCursor(
        float camX,
        float camY,
        float worldX,
        float worldY,
        float oldZoom,
        float newZoom)
    {
        var camera = new Vector2(camX, camY);
        var anchor = new Vector2(worldX, worldY);
        var offsetBefore = IsoCameraMath.WorldToScreenOffset(anchor, camera, oldZoom);
        var nextCamera = IsoCameraMath.CursorAnchoredCameraPosition(camera, anchor, oldZoom, newZoom);
        var offsetAfter = IsoCameraMath.WorldToScreenOffset(anchor, nextCamera, newZoom);
        Assert.InRange(offsetAfter.X, offsetBefore.X - 0.001f, offsetBefore.X + 0.001f);
        Assert.InRange(offsetAfter.Y, offsetBefore.Y - 0.001f, offsetBefore.Y + 0.001f);
    }

    [Fact]
    public void CursorAnchoredZoom_UsesOldOverNewRatio()
    {
        var camera = new Vector2(10f, 10f);
        var anchor = new Vector2(30f, 30f);
        var expected = anchor - (anchor - camera) * (1f / 2f);
        var result = IsoCameraMath.CursorAnchoredCameraPosition(camera, anchor, 1f, 2f);
        Assert.Equal(expected.X, result.X, 3);
        Assert.Equal(expected.Y, result.Y, 3);
    }

    [Fact]
    public void FrameFitToBounds_AsymmetricRightInset_ShiftsCameraRightOfMapCentre()
    {
        var worldMin = new Vector2(-500f, -200f);
        var worldMax = new Vector2(500f, 200f);
        var viewport = new Vector2(1280f, 720f);
        var symmetric = IsoCameraMath.FrameFitToBounds(
            worldMin,
            worldMax,
            viewport,
            ViewportInsets.Uniform(48f),
            minZoom: 0.1f,
            maxZoom: 10f);
        var panelAware = IsoCameraMath.FrameFitToBounds(
            worldMin,
            worldMax,
            viewport,
            new ViewportInsets(48f, 48f, 336f, 48f),
            minZoom: 0.1f,
            maxZoom: 10f);

        Assert.Equal(0f, symmetric.CameraPosition.X, 3);
        Assert.True(panelAware.CameraPosition.X > symmetric.CameraPosition.X);
        Assert.True(panelAware.Zoom <= symmetric.Zoom);
    }
}