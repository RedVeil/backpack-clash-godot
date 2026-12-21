using System.Numerics;

namespace BackpackClash.Map;

/// <summary>Pure camera math for cursor-anchored zoom (no Godot types).</summary>
public static class IsoCameraMath
{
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

    public static Vector2 ScreenToWorld(
        Vector2 screen,
        Vector2 viewportSize,
        Vector2 cameraPosition,
        float zoom)
    {
        if (zoom <= 0f)
            throw new ArgumentOutOfRangeException(nameof(zoom), "Zoom must be positive.");
        return cameraPosition + (screen - viewportSize * 0.5f) / zoom;
    }

    /// <summary>Fits a world rectangle into a viewport safe area and centers it inside the margins.</summary>
    public static (Vector2 Position, float Zoom) FitBounds(
        Vector2 worldMin,
        Vector2 worldMax,
        Vector2 viewportSize,
        float marginLeft,
        float marginTop,
        float marginRight,
        float marginBottom,
        float minZoom,
        float maxZoom)
    {
        var size = worldMax - worldMin;
        var center = (worldMin + worldMax) * 0.5f;
        var availableWidth = MathF.Max(1f, viewportSize.X - marginLeft - marginRight);
        var availableHeight = MathF.Max(1f, viewportSize.Y - marginTop - marginBottom);
        var fitX = availableWidth / MathF.Max(size.X, 1f);
        var fitY = availableHeight / MathF.Max(size.Y, 1f);
        var zoom = Math.Clamp(MathF.Min(fitX, fitY), minZoom, maxZoom);
        var safeCenter = new Vector2(
            marginLeft + availableWidth * 0.5f,
            marginTop + availableHeight * 0.5f);
        var viewportCenter = viewportSize * 0.5f;
        var position = center - (safeCenter - viewportCenter) / zoom;
        return (position, zoom);
    }
}