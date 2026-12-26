using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.SandMovement;

/// <summary>Fixture names and numeric battle ids are distinct, even when their text matches.</summary>
public readonly record struct SandUnitId
{
    private readonly double _number;
    public string? Name { get; }
    public double? Number => Name == null ? _number : null;

    private SandUnitId(string name) => Name = name;
    private SandUnitId(double number) => _number = number;

    public static implicit operator SandUnitId(string name) => new(name);
    public static implicit operator SandUnitId(double number) => new(number);
    public override string ToString() => Name ?? CanonicalJson.Encode(_number);
}

public sealed record SandMovementCandidate(IReadOnlyList<GridCoord> DestinationCells, double MovementCost);

public sealed record SandMovementIntention(
    SandUnitId Id,
    BattleSide Side,
    GridCoord Anchor,
    IReadOnlyList<GridCoord> OccupiedCells,
    double MovementBudget,
    IReadOnlyList<SandMovementCandidate> Candidates);

public readonly record struct SandNavigationMover(
    SandUnitId Id,
    BattleSide Side,
    IReadOnlyList<GridCoord> Origin,
    IReadOnlyList<GridCoord> Destination);

public sealed record SandBattlefield(
    int Width,
    int Height,
    int Tick,
    Func<GridCoord, SandNavigationMover, bool> IsNavigable);

public sealed record SandResolvedMove(
    SandUnitId Id,
    int CandidateIndex,
    IReadOnlyList<GridCoord> FromCells,
    IReadOnlyList<GridCoord> ToCells,
    double MovementCost);

public readonly record struct SandRemainStationaryContext(
    SandMovementIntention Unit,
    SandMovementIntention LostContestTo,
    SandMovementCandidate LostCandidate,
    GridCoord WinnerProjectedAnchor);

public sealed record SandResolverOptions(
    int MaxPasses = SandMovementResolver.DefaultMaxPasses,
    bool Diagnostics = false,
    Func<SandRemainStationaryContext, bool>? ShouldRemainStationary = null,
    bool SideRelativePriority = false);

public sealed record SandResolutionResult(
    IReadOnlyList<SandResolvedMove> Accepted,
    int OccupancySafeguardActivations,
    string? InvalidReason = null,
    SandResolutionCounts? Counts = null,
    SandResolutionDiagnostics? Diagnostics = null);

public sealed record SandResolutionCounts(int PassCount, int Rejected, int StationaryBlockers, int Contested);

public sealed record SandRejectedMove(SandUnitId Id, int CandidateIndex, string Reason, string? Detail = null);
public sealed record SandContestedDestination(GridCoord Cell, SandUnitId WinnerId, SandUnitId LoserId);
public sealed record SandDependencyFailure(SandUnitId Id, SandUnitId BlockedBy);
public sealed record SandStationaryBlocker(SandUnitId Id, GridCoord Cell, SandUnitId BlockerId);
public sealed record SandCycle(IReadOnlyList<SandUnitId> Ids);
public sealed record SandAlternativeAttempt(SandUnitId Id, int CandidateIndex);

public sealed class SandResolutionDiagnostics(IReadOnlyList<SandMovementIntention> submitted)
{
    public int PassCount { get; internal set; }
    public IReadOnlyList<SandMovementIntention> Submitted { get; } = submitted;
    public IReadOnlyList<SandResolvedMove> Accepted { get; internal set; } = [];
    public List<SandRejectedMove> Rejected { get; } = [];
    public List<SandContestedDestination> Contested { get; } = [];
    public List<SandDependencyFailure> DependencyFailures { get; } = [];
    public List<SandStationaryBlocker> StationaryBlockers { get; } = [];
    public List<SandCycle> Cycles { get; } = [];
    public List<SandAlternativeAttempt> AlternativeAttempts { get; } = [];
    public List<SandUnitId> CouldNotMove { get; } = [];
}
