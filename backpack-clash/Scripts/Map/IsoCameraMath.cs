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
}