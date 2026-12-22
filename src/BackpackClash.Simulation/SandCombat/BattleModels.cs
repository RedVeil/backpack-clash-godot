using System.Collections.Immutable;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;

namespace BackpackClash.Simulation.SandCombat;

public sealed record BattleOptions(bool CollectReplay = false, bool Diagnostics = false, double? Duration = null,
    bool CollectDecisions = false);

public sealed record BattleResources(double PlayerGold, double EnemyGold);
public sealed record BuildingDeath(string Id, BattleSide Side, string Kind, int Tick);
public sealed record UnitDeath(int Id, BattleSide Side, string Kind, int Tick, GridCoord Cell);
public sealed record UnitSpawn(int Id, BattleSide Side, string Kind, string BuildingId, GridCoord Cell);

public sealed record BattleAttack(
    BattleSide Side, int? AttackerId, string? TowerId, int? UnitId, string? BuildingId,
    UnitAttackKind Kind, GridCoord From, GridCoord To, double Damage);

public sealed record BattleUnit(
    int Id, BattleSide Side, string Kind, ImmutableArray<GridCoord> Cells, double Hp, double MaxHp,
    double Cooldown, double MoveAcc, string Intent, string Target, string? TargetKey, double TargetX, double TargetY, bool Moved)
{
    public GridCoord Cell => Cells[0];
    public bool Alive => Hp > 0;
}

public sealed record BattleBuilding(
    string Id, BattleSide Side, string Kind, ImmutableArray<GridCoord> Cells, MilitaryOutput? Output,
    double Hp, double MaxHp, double Cycle, double SpawnCharge, int SpawnQueue)
{
    public bool Alive => Hp > 0;
}

/// <summary>Optional pre-move aim, ranked anchors and lane guidance with the actual landing cell.</summary>
public sealed record BattleDecision(
    int Id, BattleSide Side, GridCoord Origin, GridCoord Accepted, string Behavior,
    string? AimKey, GridCoord? Aggro, double AcquisitionRange, int AttackRange,
    ImmutableArray<GridCoord> Candidates, bool Moved, bool RepeatedFailures, bool Excluded,
    bool Centerward, bool BuildingFallback, string Bypass, int BandMin, int BandMax,
    string? BattlefieldRegion, bool? HqAttractionEligible, int? LaneMin, int? LaneMax, bool? LaneObjectiveSuppresses);

public sealed record BattleFrame(
    int Tick, double Time, int NavigationRevision, BattleResources Resources,
    ImmutableArray<BattleUnit> Units, ImmutableArray<BattleBuilding> Buildings,
    ImmutableArray<UnitSpawn> Spawns, ImmutableArray<UnitDeath> UnitDeaths,
    ImmutableArray<BuildingDeath> BuildingDeaths, ImmutableArray<BattleAttack> Attacks,
    string? Outcome, string? EndReason, ImmutableArray<BattleDecision> Decisions);

public sealed record SandReport(
    int SuccessfulSteps, int RejectedIntentions, int StationaryBlockers, int ContestedDestinations,
    int AlternativeMovements, int DependencyLinks, int ResolverPasses, int OccupancySafeguardActivations,
    int AtomicExecutionFailures, int TargetDeprioritizations, int TrappedExcluded,
    int ExcludedSpawns, int MissingForwardRoutes, int MaskRegenerations);

public sealed record BattleDiagnostics(int PeakLivingUnits, SandReport Sand);

public sealed record BattleResult(
    string Outcome, string EndReason, int Ticks, double Duration,
    double? PlayerKeepDestroyedAt, double? EnemyKeepDestroyedAt, int PlayerSpawned, int EnemySpawned,
    ImmutableArray<string> PlayerDestroyedIds, ImmutableArray<string> EnemyDestroyedIds,
    ImmutableArray<BuildingDeath> Deaths, ImmutableArray<UnitDeath> UnitDeaths,
    BattleResources Resources, double Loot, BattleDiagnostics? Diagnostics)
{
    public double PlayerEndGold => Resources.PlayerGold;
    public double EnemyEndGold => Resources.EnemyGold;
}
