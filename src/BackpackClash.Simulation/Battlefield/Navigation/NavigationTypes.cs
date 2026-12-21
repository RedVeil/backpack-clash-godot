using BackpackClash.Simulation.Sides;

namespace BackpackClash.Simulation.Battlefield.Navigation;

public static class NavigationConstants
{
    public const short NoOpeningDistance = -1;
}

public sealed record NavigationBuilding(
    BattleSide Side,
    IReadOnlyList<int> Cells,
    bool Alive = true);

public sealed record SideNavigationDiagnostics(
    bool ForwardRouteExists,
    int StartEdgeNavigable,
    int ForwardFrontierReachable,
    int DirectionalExclusionCount,
    int FriendlyBuildingBlockedCount,
    int SpawnExcludedCount);

public sealed record NavigationDiagnostics(
    IReadOnlyList<SideNavigationDiagnostics> BySide,
    int GeneralStrategicExclusionCount,
    int EnclosedPocketCount);

public sealed class SideNavigationLayer
{
    public required byte[] Navigable { get; init; }
    public required byte[] FriendlyBuildingBlocked { get; init; }
    public required byte[] DirectionalExclusion { get; init; }
    public required byte[] AdvancePermitted { get; init; }
    public required short[] OpeningDistanceUp { get; init; }
    public required short[] OpeningDistanceDown { get; init; }
}

public sealed class NavigationMaskLayers
{
    public required int Revision { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required byte[] PhysicalBlocked { get; init; }
    public required byte[] Enclosed { get; init; }
    public required byte[] GeneralStrategicExclusion { get; init; }
    public required byte[] GeneralNavigable { get; init; }
    public required SideNavigationLayer[] Sides { get; init; }
    public required NavigationDiagnostics Diagnostics { get; init; }
}
