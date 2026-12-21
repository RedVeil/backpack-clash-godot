using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.Battlefield;

public static class BattlefieldPalette
{
    public static Color TeamOutline(BattleSide side) => side == BattleSide.Player
        ? new Color(0.26f, 0.62f, 1.0f, 0.9f)
        : new Color(1.0f, 0.36f, 0.26f, 0.9f);

    public static Color TeamTerritoryTint(BattleSide side) => side == BattleSide.Player
        ? new Color(0.18f, 0.5f, 1.0f, 0.14f)
        : new Color(1.0f, 0.28f, 0.2f, 0.14f);

    public static Color CellTint(BattlefieldCell cell) => cell switch
    {
        BattlefieldCell.OwnedCity owned => TeamTerritoryTint(owned.Owner),
        BattlefieldCell.LockedCity => new Color(0.18f, 0.18f, 0.22f, 0.28f),
        BattlefieldCell.CityGap => Colors.Transparent,
        BattlefieldCell.CentralNeutral => Map.MapPalette.NeutralTint,
        BattlefieldCell.ExtraNeutral => Map.MapPalette.NeutralTint,
        _ => Colors.Transparent,
    };

    public static Color OverlayColor(
        BattlefieldOverlayKind kind,
        BattlefieldOverlaySample sample,
        short maxOpeningDistance)
    {
        return kind switch
        {
            BattlefieldOverlayKind.PhysicalBlockers => new Color(0.55f, 0.05f, 0.08f, 0.56f),
            BattlefieldOverlayKind.EnclosedAreas => new Color(0.55f, 0.2f, 0.75f, 0.52f),
            BattlefieldOverlayKind.GeneralStrategicExclusion => new Color(0.95f, 0.5f, 0.1f, 0.46f),
            BattlefieldOverlayKind.GeneralNavigable => new Color(0.2f, 0.65f, 0.95f, 0.36f),
            BattlefieldOverlayKind.FriendlyBuildingBlockers => new Color(0.88f, 0.14f, 0.14f, 0.52f),
            BattlefieldOverlayKind.DirectionalExclusion => new Color(0.95f, 0.55f, 0.12f, 0.5f),
            BattlefieldOverlayKind.AdvancePermitted => new Color(0.15f, 0.78f, 0.3f, 0.46f),
            BattlefieldOverlayKind.OpeningDistanceUp or BattlefieldOverlayKind.OpeningDistanceDown =>
                OpeningColor(sample.Distance, maxOpeningDistance),
            _ => Colors.Transparent,
        };
    }

    public static Color OpeningColor(short distance, short maxDistance)
    {
        if (distance < 0) return Colors.Transparent;
        var max = Math.Max(1, (int)maxDistance);
        var t = Math.Clamp(distance / (float)max, 0f, 1f);
        var near = new Color(0.15f, 0.8f, 0.35f, 0.58f);
        var mid = new Color(0.95f, 0.85f, 0.15f, 0.58f);
        var far = new Color(0.9f, 0.18f, 0.12f, 0.58f);
        return t < 0.5f
            ? near.Lerp(mid, t * 2f)
            : mid.Lerp(far, (t - 0.5f) * 2f);
    }
}
