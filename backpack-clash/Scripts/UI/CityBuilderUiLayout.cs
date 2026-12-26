using System.Collections.Generic;
using Godot;

namespace BackpackClash.UI;

/// <summary>Anchor presets and runtime layout assertions for the city builder HUD.</summary>
public static class CityBuilderUiLayout
{
    public const int HudHeightPx = 48;
    public const float ShopButtonMinWidth = 230f;
    public const float ShopButtonMinHeight = 124f;
    public const float ShopCardPaddingPx = 6f;
    public const float ShopCardTopSectionHeightPx = 77f;
    public const float ShopCardDescriptionHeightPx = 30f;
    public const float ShopCardTopStretchRatio = 3f;
    public const float ShopCardBottomStretchRatio = 2f;
    /// <summary>Fallback draw area when layout has not resolved shop preview size yet.</summary>
    public const float ShopPreviewSize = 56f;
    public const float ShopIconSize = 28f;
    public const int LegendRowHeightPx = 36;
    public const int CategoryBarHeightPx = 44;
    /// <summary>Typical dock height when the shop row is expanded (layout checks only).</summary>
    public const int BottomToolbarExpandedHeightPx = 208;
    public const float MinHudSpanFraction = 0.85f;
    public const float MinToolbarWidthFraction = 0.85f;

    public static readonly Vector2I[] ValidationViewports =
    [
        new(1280, 720),
        new(1600, 900),
        new(1920, 1080),
    ];

    public static void ApplyFullRect(Control control)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    public static void ApplyTopWide(Control control, float heightPx)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        control.OffsetBottom = heightPx;
    }

    public static void ApplyBottomWide(Control control, float heightPx)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        control.OffsetTop = -heightPx;
    }

    public static void ApplyCenterRightPanel(Control control, float widthPx, float topInsetPx, float bottomInsetPx)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.RightWide);
        control.OffsetLeft = -widthPx;
        control.OffsetTop = topInsetPx;
        control.OffsetBottom = bottomInsetPx;
        control.CustomMinimumSize = new Vector2(widthPx, 0);
    }

    public static void ApplyTopLeftInset(Control control, float topPx, Vector2 size)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        control.OffsetLeft = 0;
        control.OffsetTop = topPx;
        control.OffsetRight = size.X;
        control.OffsetBottom = topPx + size.Y;
    }

    public static void ApplyTopRightInset(Control control, float topPx, Vector2 size)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        control.OffsetRight = 0;
        control.OffsetTop = topPx;
        control.OffsetLeft = -size.X;
        control.OffsetBottom = topPx + size.Y;
    }

    public static void ApplyBottomLeftInset(Control control, float marginFromBottom, Vector2 size)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        control.OffsetLeft = 0;
        control.OffsetRight = size.X;
        control.OffsetBottom = marginFromBottom;
        control.OffsetTop = marginFromBottom - size.Y;
    }

    public static void ApplyTopCenterInset(Control control, float topPx, Vector2 size)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        control.OffsetTop = topPx;
        control.OffsetBottom = topPx + size.Y;
        var half = size.X * 0.5f;
        control.OffsetLeft = -half;
        control.OffsetRight = half;
        control.GrowHorizontal = Control.GrowDirection.Both;
        control.CustomMinimumSize = new Vector2(size.X, size.Y);
    }

    public static void ApplyBottomCenterInset(Control control, float marginFromBottom, Vector2 size)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        control.OffsetBottom = -marginFromBottom;
        control.OffsetTop = -marginFromBottom - size.Y;
        var half = size.X * 0.5f;
        control.OffsetLeft = -half;
        control.OffsetRight = half;
        control.GrowHorizontal = Control.GrowDirection.Both;
        control.CustomMinimumSize = new Vector2(size.X, size.Y);
    }

    public static IReadOnlyList<string> Validate(CityBuilderUi ui, Vector2 viewportSize)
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
            errors.Add("Missing UiRoot control under CityBuilderUi.");
            return errors;
        }

        var chrome = root.GetNodeOrNull<Control>("ChromeColumn");
        if (chrome is null)
        {
            errors.Add("Missing ChromeColumn layout root.");
            return errors;
        }

        var rootRect = chrome.GetGlobalRect();
        if (rootRect.Size.X < viewportSize.X * 0.98f || rootRect.Size.Y < viewportSize.Y * 0.98f)
            errors.Add($"Chrome column does not fill viewport ({rootRect.Size} vs {viewportSize}).");

        var hud = chrome.FindChild("HudBar", recursive: true, owned: false) as Control;
        if (hud is null)
            errors.Add("Missing HudBar.");
        else
            ValidateHud(hud, viewportSize, errors);

        var dock = chrome.FindChild("BottomDock", recursive: true, owned: false) as Control;
        if (dock is null)
            errors.Add("Missing BottomDock.");
        else
            ValidateBottomDock(dock, viewportSize, errors);

        if (chrome.FindChild("SelectionActionRow", recursive: true, owned: false) is null)
            errors.Add("Missing SelectionActionRow.");

        var legend = dock?.FindChild("LegendToggle", recursive: true, owned: false) as Control;
        if (legend is null)
            errors.Add("Missing LegendToggle.");
        else
        {
            var shop = dock?.FindChild("ShopRow", recursive: true, owned: false) as Control;
            if (shop is not null && legend.GetGlobalRect().End.Y > shop.GetGlobalRect().Position.Y + 2f)
                errors.Add("Legend toggle should sit above the shop row.");
        }

        if (hud is not null && dock is not null && RectanglesOverlap(hud.GetGlobalRect(), dock.GetGlobalRect(), 4f))
            errors.Add("HUD and bottom toolbar overlap.");

        ValidateShopButtons(ui, dock, errors);
        return errors;
    }

    private static void ValidateHud(Control hud, Vector2 viewportSize, List<string> errors)
    {
        var rect = hud.GetGlobalRect();
        if (rect.Size.Y < HudHeightPx - 6f || rect.Size.Y > HudHeightPx + 12f)
            errors.Add($"HUD height expected ~{HudHeightPx}px, was {rect.Size.Y:F0}px.");
        if (rect.Size.X < viewportSize.X * MinHudSpanFraction)
            errors.Add($"HUD width {rect.Size.X:F0}px is too narrow for viewport {viewportSize.X:F0}px.");
        if (rect.Position.X > 2f)
            errors.Add($"HUD should start at left edge (x={rect.Position.X:F0}).");
    }

    private static void ValidateBottomDock(Control dock, Vector2 viewportSize, List<string> errors)
    {
        var rect = dock.GetGlobalRect();
        if (rect.Size.X < viewportSize.X * MinToolbarWidthFraction)
            errors.Add($"Bottom dock width {rect.Size.X:F0}px too narrow.");
        var bottomGap = viewportSize.Y - rect.End.Y;
        if (bottomGap > 6f)
            errors.Add($"Bottom dock not anchored to viewport bottom (gap {bottomGap:F0}px).");
        var category = dock.FindChild("CategoryRow", recursive: true, owned: false) as Control;
        if (category is null)
            errors.Add("Missing CategoryRow.");
        else
        {
            var catRect = category.GetGlobalRect();
            if (dock.GetGlobalRect().End.Y - catRect.End.Y > 8f)
                errors.Add("Category row should sit on the bottom edge of the bottom dock.");
        }
    }

    private static void ValidateShopButtons(CityBuilderUi ui, Control? dock, List<string> errors)
    {
        var shopRow = dock?.FindChild("ShopRow", recursive: true, owned: false) as HBoxContainer;
        if (shopRow is null)
        {
            errors.Add("Missing ShopRow.");
            return;
        }

        foreach (var child in shopRow.GetChildren())
        {
            if (child is not Button btn) continue;
            var size = btn.GetGlobalRect().Size;
            if (size.X < ShopButtonMinWidth - 4f)
                errors.Add($"Shop button '{btn.Name}' width {size.X:F0}px below minimum {ShopButtonMinWidth}.");
            if (size.Y < ShopButtonMinHeight - 8f)
                errors.Add($"Shop button '{btn.Name}' height {size.Y:F0}px below minimum {ShopButtonMinHeight}.");
            if (size.Y > ShopButtonMinHeight + 40f)
                errors.Add($"Shop button '{btn.Name}' height {size.Y:F0}px appears vertically stretched.");

            foreach (var label in btn.FindChildren("*", "Label", true, false))
            {
                if (label is not Label lbl || string.IsNullOrEmpty(lbl.Text)) continue;
                if (lbl.Text.Length <= 1) continue;
                var labelRect = lbl.GetGlobalRect();
                if (labelRect.Size.X >= 8f) continue;
                errors.Add($"Shop label on '{btn.Name}' collapsed to {labelRect.Size.X:F0}px width (character wrapping).");
            }
        }
    }

    private static bool RectanglesOverlap(Rect2 a, Rect2 b, float tolerance)
    {
        var overlapX = Mathf.Min(a.End.X, b.End.X) - Mathf.Max(a.Position.X, b.Position.X);
        var overlapY = Mathf.Min(a.End.Y, b.End.Y) - Mathf.Max(a.Position.Y, b.Position.Y);
        return overlapX > tolerance && overlapY > tolerance;
    }
}