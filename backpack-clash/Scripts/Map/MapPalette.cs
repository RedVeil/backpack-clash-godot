using Godot;

namespace BackpackClash.Map;

public static class MapPalette
{
    public static Color Terrain(string kind) => kind switch
    {
        "grass" => new Color(0.32f, 0.62f, 0.28f),
        "forest" => new Color(0.14f, 0.42f, 0.18f),
        "rock" => new Color(0.45f, 0.45f, 0.48f),
        "water" => new Color(0.22f, 0.42f, 0.82f),
        "fertile" => new Color(0.55f, 0.42f, 0.22f),
        "mineral" => new Color(0.62f, 0.52f, 0.68f),
        _ => new Color(0.9f, 0.1f, 0.9f),
    };

    public static readonly Color HeadquartersFill = new(0.72f, 0.58f, 0.18f);
    public static readonly Color HeadquartersOutline = new(0.35f, 0.25f, 0.05f);

    public static Color OwnershipTint(char ownershipCode, bool frontier)
    {
        return ownershipCode switch
        {
            '1' => new Color(0.2f, 0.55f, 1.0f, 0.22f),
            '2' => new Color(0.1f, 0.85f, 0.55f, 0.22f),
            '0' when frontier => new Color(1.0f, 0.85f, 0.15f, 0.35f),
            '0' => new Color(0.25f, 0.25f, 0.3f, 0.18f),
            _ => Colors.Transparent,
        };
    }

    public static readonly Color NeutralTint = new(0.85f, 0.75f, 0.65f, 0.2f);
    public static readonly Color HoverOutline = new(1f, 1f, 1f, 0.95f);
    public static readonly Color SelectionOutline = new(1f, 0.85f, 0.2f, 1f);
    public static readonly Color GridLine = new(0f, 0f, 0f, 0.25f);

    public static Color BuildingFill(string kind) => kind switch
    {
        "keep" => HeadquartersFill,
        "farm" or "mill" or "market" => new Color(0.45f, 0.72f, 0.38f),
        "barracks" or "range" or "stable" => new Color(0.72f, 0.35f, 0.28f),
        "wall" or "tower" => new Color(0.55f, 0.58f, 0.65f),
        _ => new Color(0.5f, 0.55f, 0.62f),
    };

    public static readonly Color BuildingOutline = new(0.1f, 0.1f, 0.12f, 0.95f);
    public static readonly Color PreviewValid = new(0.2f, 0.95f, 0.35f, 0.45f);
    public static readonly Color PreviewInvalid = new(0.95f, 0.2f, 0.2f, 0.45f);
    public static readonly Color PreviewOutlineValid = new(0.1f, 0.85f, 0.2f, 1f);
    public static readonly Color PreviewOutlineInvalid = new(0.9f, 0.15f, 0.15f, 1f);
    public static readonly Color OutputMarker = new(1f, 0.35f, 0.1f, 0.95f);
    public static readonly Color MoveSourceTint = new(0.55f, 0.55f, 0.65f, 0.35f);
    public static readonly Color FrontierBuyHighlight = new(1f, 0.9f, 0.2f, 0.55f);
    public static readonly Color ClearableHighlight = new(0.85f, 0.65f, 0.2f, 0.35f);
}