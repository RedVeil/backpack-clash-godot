using System.Numerics;

namespace BackpackClash.Map;

public readonly record struct ViewportInsets(float Left, float Top, float Right, float Bottom)
{
    public static ViewportInsets Uniform(float margin) => new(margin, margin, margin, margin);
}

/// <summary>Pure camera math for cursor-anchored zoom (no Godot types).</summary>
public static class IsoCameraMath
{
    /// <summary>Fits an axis-aligned world bounds rect into the viewport minus <paramref name="insets"/>.</summary>
    public static (Vector2 CameraPosition, float Zoom) FrameFitToBounds(
        Vector2 worldMin,
        Vector2 worldMax,
        Vector2 viewportSize,
        ViewportInsets insets,
        float minZoom,
        float maxZoom)
    {
        var size = worldMax - worldMin;
        var centre = (worldMin + worldMax) * 0.5f;
        var availW = viewportSize.X - insets.Left - insets.Right;
        var availH = viewportSize.Y - insets.Top - insets.Bottom;
        var zoomX = availW / Math.Max(size.X, 1f);
        var zoomY = availH / Math.Max(size.Y, 1f);
        var zoom = Math.Clamp(Math.Min(zoomX, zoomY), minZoom, maxZoom);
        var screenShiftX = (insets.Left - insets.Right) * 0.5f;
        var screenShiftY = (insets.Top - insets.Bottom) * 0.5f;
        var position = new Vector2(
            centre.X - screenShiftX / zoom,
            centre.Y - screenShiftY / zoom);
        return (position, zoom);
    }
    /// <summary>
    /// Adjusts camera position so <paramref name="anchorWorld"/> stays fixed on screen when zoom changes.
    /// </summary>
    public static Vector2 CursorAnchoredCameraPosition(
        Vector2 cameraPosition,
        Vector2 anchorWorld,
        float oldZoom,
        float newZoom)
    {
        if (oldZoom <= 0f || newZoom <= 0f)
            throw new ArgumentOutOfRangeException(nameof(oldZoom), "Zoom must be positive.");
        var ratio = oldZoom / newZoom;
        return anchorWorld - (anchorWorld - cameraPosition) * ratio;
    }

    /// <summary>Screen-space offset from camera centre to world point (Godot Camera2D: no drag-offset term).</summary>
    public static Vector2 WorldToScreenOffset(Vector2 world, Vector2 cameraPosition, float zoom) =>
        (world - cameraPosition) * zoom;
}