using System.Collections.Generic;
using Godot;

namespace BackpackClash.UI;

/// <summary>Anchor presets and runtime layout assertions for the G07a battlefield preview HUD.</summary>
public static class BattlefieldPreviewUiLayout
{
    public const int HudHeightPx = 48;
    public const float DebugToggleTopPx = HudHeightPx + 4;
    public const float DebugToggleWidthPx = 176f;
    public const float DebugToggleHeightPx = 28f;
    public const float DebugPanelTopPx = HudHeightPx + 36;
    public const float DebugPanelWidthPx = 320f;
    public const float DebugPanelHeightPx = 560f;
    public const float CameraMarginLeftPx = DebugPanelWidthPx + 16f;
    public const float CameraMarginTopPx = HudHeightPx + 12f;
    public const float CameraMarginRightPx = 16f;
    public const float CameraMarginBottomPx = 16f;

    public static readonly Vector2I[] ValidationViewports =
    [
        new(1280, 720),
        new(1920, 1080),
    ];

    public static void ApplyFullRect(Control control) =>
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    public static void ApplyTopWide(Control control, float heightPx)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        control.OffsetBottom = heightPx;
    }

    public static void ApplyTopLeftInset(Control control, float topPx, Vector2 size)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        control.OffsetLeft = 0;
        control.OffsetTop = topPx;
        control.OffsetRight = size.X;
        control.OffsetBottom = topPx + size.Y;
    }

    public static IReadOnlyList<string> Validate(BattlefieldPreviewUi ui, Vector2 viewportSize)
    {
        var errors = new List<string>();
        if (viewportSize.X < 1f || viewportSize.Y < 1f)
        {
            errors.Add($"Viewport size invalid: {viewportSize}");
            return errors;
        }

        var root = ui.GetNodeOrNull<Control>("UiRoot");
        if (root is null)
        {
            errors.Add("Missing UiRoot control under BattlefieldPreviewUi.");
            return errors;
        }

        var rootRect = root.GetGlobalRect();
        if (rootRect.Size.X < viewportSize.X * 0.98f || rootRect.Size.Y < viewportSize.Y * 0.98f)
            errors.Add($"Preview chrome does not fill viewport ({rootRect.Size} vs {viewportSize}).");

        var hud = Find(ui, "BattlefieldHud");
        if (hud is null)
            errors.Add("Missing BattlefieldHud.");
        else
            ValidateHud(ui, hud, viewportSize, errors);

        var toggle = Find(ui, "BattlefieldDebugToggle");
        if (toggle is null)
            errors.Add("Missing BattlefieldDebugToggle.");
        else
        {
            var rect = toggle.GetGlobalRect();
            if (rect.Size.X < 120f || rect.Size.Y < 24f)
                errors.Add($"Battlefield debug toggle collapsed to {rect.Size}.");
            if (hud is not null && RectanglesOverlap(hud.GetGlobalRect(), rect, 2f))
                errors.Add("Battlefield debug toggle overlaps the HUD.");
        }

        var panel = Find(ui, "BattlefieldDebugPanel");
        if (panel is null)
        {
            errors.Add("Missing BattlefieldDebugPanel.");
        }
        else if (panel.Visible)
        {
            ValidateDebugPanel(ui, panel, hud, viewportSize, errors);
        }

        return errors;
    }

    private static void ValidateHud(
        BattlefieldPreviewUi ui,
        Control hud,
        Vector2 viewportSize,
        List<string> errors)
    {
        var rect = hud.GetGlobalRect();
        if (rect.Size.Y < HudHeightPx - 6f || rect.Size.Y > HudHeightPx + 12f)
            errors.Add($"Battlefield HUD height expected ~{HudHeightPx}px, was {rect.Size.Y:F0}px.");
        if (rect.Size.X < viewportSize.X * 0.98f)
            errors.Add($"Battlefield HUD width {rect.Size.X:F0}px is too narrow for viewport {viewportSize.X:F0}px.");
        if (rect.Position.X > 2f)
            errors.Add($"Battlefield HUD should start at left edge (x={rect.Position.X:F0}).");

        foreach (var name in new[] { "BackButton", "ResetCameraButton" })
        {
            var control = Find(ui, name);
            if (control is null)
            {
                errors.Add($"Missing {name}.");
                continue;
            }

            var controlRect = control.GetGlobalRect();
            if (controlRect.Size.X < 80f || controlRect.Size.Y < 24f)
                errors.Add($"{name} collapsed to {controlRect.Size}.");
            if (!rect.Grow(2f).Encloses(controlRect))
                errors.Add($"{name} is outside the battlefield HUD.");
        }
    }

    private static void ValidateDebugPanel(
        BattlefieldPreviewUi ui,
        Control panel,
        Control? hud,
        Vector2 viewportSize,
        List<string> errors)
    {
        var rect = panel.GetGlobalRect();
        if (rect.Position.X < -1f || rect.Position.Y < -1f
            || rect.End.X > viewportSize.X + 1f || rect.End.Y > viewportSize.Y + 1f)
            errors.Add($"Battlefield debug panel extends outside viewport: {rect}.");
        if (rect.Size.X < 280f || rect.Size.Y < 320f)
            errors.Add($"Battlefield debug panel collapsed to {rect.Size}.");
        if (hud is not null && RectanglesOverlap(hud.GetGlobalRect(), rect, 2f))
            errors.Add("Battlefield debug panel overlaps the HUD.");

        foreach (var name in new[]
                 {
                     "OverlaySelector", "OverlaySideSelector", "OverlayLegendText",
                     "TileInspector", "DestroyBuildingsToggle", "ResetBuildingsButton",
                 })
        {
            var control = Find(ui, name);
            if (control is null)
            {
                errors.Add($"Missing {name}.");
                continue;
            }

            var controlRect = control.GetGlobalRect();
            var minimumHeight = name == "OverlayLegendText" ? 12f : 24f;
            if (controlRect.Size.X < 60f || controlRect.Size.Y < minimumHeight)
                errors.Add($"{name} collapsed to {controlRect.Size}.");
            if (controlRect.Position.X < rect.Position.X - 2f || controlRect.End.X > rect.End.X + 2f)
                errors.Add($"{name} is outside the battlefield debug panel horizontally.");
        }

        var selector = Find(ui, "OverlaySelector");
        if (selector is not null && selector.GetGlobalRect().Size.X < 240f)
            errors.Add($"OverlaySelector is too narrow ({selector.GetGlobalRect().Size.X:F0}px).");
        var sideSelector = Find(ui, "OverlaySideSelector");
        if (sideSelector is not null && sideSelector.GetGlobalRect().Size.X < 90f)
            errors.Add($"OverlaySideSelector is too narrow ({sideSelector.GetGlobalRect().Size.X:F0}px).");
        var legendText = Find(ui, "OverlayLegendText");
        if (legendText is not null && legendText.GetGlobalRect().Size.X < 120f)
            errors.Add($"OverlayLegendText is too narrow ({legendText.GetGlobalRect().Size.X:F0}px).");
        var tileInspector = Find(ui, "TileInspector");
        if (tileInspector is not null && tileInspector.GetGlobalRect().Size.Y < 100f)
            errors.Add($"TileInspector collapsed vertically ({tileInspector.GetGlobalRect().Size.Y:F0}px).");
    }

    private static Control? Find(Node root, string name) =>
        root.FindChild(name, recursive: true, owned: false) as Control;

    private static bool RectanglesOverlap(Rect2 a, Rect2 b, float tolerance)
    {
        var overlapX = Mathf.Min(a.End.X, b.End.X) - Mathf.Max(a.Position.X, b.Position.X);
        var overlapY = Mathf.Min(a.End.Y, b.End.Y) - Mathf.Max(a.Position.Y, b.Position.Y);
        return overlapX > tolerance && overlapY > tolerance;
    }
}
