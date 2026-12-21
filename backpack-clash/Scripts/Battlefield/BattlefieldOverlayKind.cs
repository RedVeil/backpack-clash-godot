namespace BackpackClash.Battlefield;

/// <summary>Navigation mask visualization modes for the battlefield preview.</summary>
public enum BattlefieldOverlayKind
{
    None,
    PhysicalBlocked,
    Enclosed,
    GeneralStrategicExclusion,
    GeneralNavigable,
    FriendlyBuildingBlocked,
    DirectionalExclusion,
    AdvancePermitted,
    OpeningDistanceUp,
    OpeningDistanceDown,
}