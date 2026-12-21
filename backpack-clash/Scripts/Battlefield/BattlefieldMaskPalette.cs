using BackpackClash.Simulation.Battlefield.Navigation;
using Godot;

namespace BackpackClash.Battlefield;

public static class BattlefieldMaskPalette
{
    public static readonly Color PhysicalBlocked = new(0.55f, 0.05f, 0.05f, 0.45f);
    public static readonly Color Enclosed = new(0.55f, 0.2f, 0.75f, 0.45f);
    public static readonly Color GeneralStrategicExclusion = new(0.95f, 0.5f, 0.1f, 0.4f);
    public static readonly Color GeneralNavigable = new(0.15f, 0.75f, 0.35f, 0.25f);
    public static readonly Color FriendlyBuildingBlocked = new(0.9f, 0.15f, 0.15f, 0.42f);
    public static readonly Color DirectionalExclusion = new(0.95f, 0.55f, 0.1f, 0.4f);
    public static readonly Color AdvancePermitted = new(0.15f, 0.85f, 0.25f, 0.38f);

    public static Color OpeningDistance(short distance, short maxDistance)
    {
        if (distance == NavigationConstants.NoOpeningDistance)
            return Colors.Transparent;
        var t = maxDistance <= 0 ? 0.5f : distance / (float)maxDistance;
        return new Color(0.2f + t * 0.3f, 0.45f + t * 0.35f, 0.95f - t * 0.35f, 0.35f + t * 0.2f);
    }

    public static string OverlayLabel(BattlefieldOverlayKind kind) => kind switch
    {
        BattlefieldOverlayKind.None => "None",
        BattlefieldOverlayKind.PhysicalBlocked => "Physical blockers",
        BattlefieldOverlayKind.Enclosed => "Enclosed areas",
        BattlefieldOverlayKind.GeneralStrategicExclusion => "General strategic exclusion",
        BattlefieldOverlayKind.GeneralNavigable => "General navigable",
        BattlefieldOverlayKind.FriendlyBuildingBlocked => "Friendly building blockers",
        BattlefieldOverlayKind.DirectionalExclusion => "Directional exclusion",
        BattlefieldOverlayKind.AdvancePermitted => "Advance permitted",
        BattlefieldOverlayKind.OpeningDistanceUp => "Opening distance up",
        BattlefieldOverlayKind.OpeningDistanceDown => "Opening distance down",
        _ => kind.ToString(),
    };

    public static bool OverlayUsesSide(BattlefieldOverlayKind kind) => kind switch
    {
        BattlefieldOverlayKind.FriendlyBuildingBlocked => true,
        BattlefieldOverlayKind.DirectionalExclusion => true,
        BattlefieldOverlayKind.AdvancePermitted => true,
        BattlefieldOverlayKind.OpeningDistanceUp => true,
        BattlefieldOverlayKind.OpeningDistanceDown => true,
        _ => false,
    };
}