using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Sides;

namespace BackpackClash.Battlefield;

public enum BattlefieldOverlayKind
{
    None,
    PhysicalBlockers,
    EnclosedAreas,
    GeneralStrategicExclusion,
    GeneralNavigable,
    FriendlyBuildingBlockers,
    DirectionalExclusion,
    AdvancePermitted,
    OpeningDistanceUp,
    OpeningDistanceDown,
}

public readonly record struct BattlefieldOverlaySample(bool Active, short Distance = 0);

/// <summary>Reads navigation masks directly; never derives or overrides navigation rules.</summary>
public static class BattlefieldOverlayMasks
{
    public static readonly IReadOnlyList<BattlefieldOverlayKind> AllKinds =
        Enum.GetValues<BattlefieldOverlayKind>();

    public static bool IsSideSpecific(BattlefieldOverlayKind kind) => kind is
        BattlefieldOverlayKind.FriendlyBuildingBlockers
        or BattlefieldOverlayKind.DirectionalExclusion
        or BattlefieldOverlayKind.AdvancePermitted
        or BattlefieldOverlayKind.OpeningDistanceUp
        or BattlefieldOverlayKind.OpeningDistanceDown;

    public static string Label(BattlefieldOverlayKind kind) => kind switch
    {
        BattlefieldOverlayKind.None => "None",
        BattlefieldOverlayKind.PhysicalBlockers => "Physical blockers",
        BattlefieldOverlayKind.EnclosedAreas => "Enclosed areas",
        BattlefieldOverlayKind.GeneralStrategicExclusion => "General strategic exclusion",
        BattlefieldOverlayKind.GeneralNavigable => "General navigable",
        BattlefieldOverlayKind.FriendlyBuildingBlockers => "Friendly building blockers",
        BattlefieldOverlayKind.DirectionalExclusion => "Directional exclusion",
        BattlefieldOverlayKind.AdvancePermitted => "Advance permitted",
        BattlefieldOverlayKind.OpeningDistanceUp => "Opening distance up",
        BattlefieldOverlayKind.OpeningDistanceDown => "Opening distance down",
        _ => kind.ToString(),
    };

    public static BattlefieldOverlaySample Sample(
        NavigationMaskLayers masks,
        BattlefieldOverlayKind kind,
        BattleSide side,
        int index)
    {
        if (index < 0 || index >= masks.Width * masks.Height)
            return new BattlefieldOverlaySample(false);

        return kind switch
        {
            BattlefieldOverlayKind.None => new BattlefieldOverlaySample(false),
            BattlefieldOverlayKind.PhysicalBlockers =>
                new(masks.PhysicalBlocked[index] != 0),
            BattlefieldOverlayKind.EnclosedAreas =>
                new(masks.Enclosed[index] != 0),
            BattlefieldOverlayKind.GeneralStrategicExclusion =>
                new(masks.GeneralStrategicExclusion[index] != 0),
            BattlefieldOverlayKind.GeneralNavigable =>
                new(masks.GeneralNavigable[index] != 0),
            BattlefieldOverlayKind.FriendlyBuildingBlockers =>
                new(masks.Sides[(int)side].FriendlyBuildingBlocked[index] != 0),
            BattlefieldOverlayKind.DirectionalExclusion =>
                new(masks.Sides[(int)side].DirectionalExclusion[index] != 0),
            BattlefieldOverlayKind.AdvancePermitted =>
                new(masks.Sides[(int)side].AdvancePermitted[index] != 0),
            BattlefieldOverlayKind.OpeningDistanceUp => OpeningSample(
                masks.Sides[(int)side].OpeningDistanceUp[index]),
            BattlefieldOverlayKind.OpeningDistanceDown => OpeningSample(
                masks.Sides[(int)side].OpeningDistanceDown[index]),
            _ => new BattlefieldOverlaySample(false),
        };
    }

    public static short MaxOpeningDistance(
        NavigationMaskLayers masks,
        BattlefieldOverlayKind kind,
        BattleSide side)
    {
        if (kind is not (BattlefieldOverlayKind.OpeningDistanceUp or BattlefieldOverlayKind.OpeningDistanceDown))
            return 0;
        var layer = masks.Sides[(int)side];
        var values = kind == BattlefieldOverlayKind.OpeningDistanceUp
            ? layer.OpeningDistanceUp
            : layer.OpeningDistanceDown;
        short max = 0;
        foreach (var value in values)
        {
            if (value > max) max = value;
        }
        return max;
    }

    private static BattlefieldOverlaySample OpeningSample(short distance) =>
        new(distance >= 0, distance);
}

public sealed class BattlefieldOverlaySelection
{
    public BattlefieldOverlayKind Kind { get; private set; } = BattlefieldOverlayKind.None;
    public BattleSide Side { get; private set; } = BattleSide.Player;
    public bool SideSpecific => BattlefieldOverlayMasks.IsSideSpecific(Kind);

    public bool SetKind(BattlefieldOverlayKind kind)
    {
        if (Kind == kind) return false;
        Kind = kind;
        return true;
    }

    public bool SetSide(BattleSide side)
    {
        if (Side == side) return false;
        Side = side;
        return true;
    }

    public BattlefieldOverlaySample Sample(BattlefieldPreviewSession session, int worldX, int worldY)
    {
        var index = session.Battlefield.IndexOf(worldX, worldY);
        if (index is null) return new BattlefieldOverlaySample(false);
        return BattlefieldOverlayMasks.Sample(session.Masks, Kind, Side, index.Value);
    }

    public short MaxOpeningDistance(BattlefieldPreviewSession session) =>
        BattlefieldOverlayMasks.MaxOpeningDistance(session.Masks, Kind, Side);

    public string LegendText(BattlefieldPreviewSession session)
    {
        var side = Side == BattleSide.Player ? "Player" : "Enemy";
        return Kind switch
        {
            BattlefieldOverlayKind.None => "No navigation overlay. Select one to inspect G07 masks.",
            BattlefieldOverlayKind.PhysicalBlockers =>
                "Physical blockers: terrain that blocks movement (dark red).",
            BattlefieldOverlayKind.EnclosedAreas =>
                "Enclosed areas: physical pockets disconnected from the map edge (purple).",
            BattlefieldOverlayKind.GeneralStrategicExclusion =>
                "General strategic exclusion: neither march direction can reach its frontier (orange).",
            BattlefieldOverlayKind.GeneralNavigable =>
                "General navigable: physical open, edge-connected, usable by at least one direction (blue).",
            BattlefieldOverlayKind.FriendlyBuildingBlockers =>
                $"Friendly building blockers ({side}): friendly footprints on navigable terrain (red).",
            BattlefieldOverlayKind.DirectionalExclusion =>
                $"Directional exclusion ({side}): navigable cells with no forward route (orange).",
            BattlefieldOverlayKind.AdvancePermitted =>
                $"Advance permitted ({side}): ordinary advance authority from the forward edge (green).",
            BattlefieldOverlayKind.OpeningDistanceUp =>
                $"Opening distance up ({side}): nearest opening above in the same column (green near → red far).",
            BattlefieldOverlayKind.OpeningDistanceDown =>
                $"Opening distance down ({side}): nearest opening below in the same column (green near → red far).",
            _ => "",
        };
    }
}
