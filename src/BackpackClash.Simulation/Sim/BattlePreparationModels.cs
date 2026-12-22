using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public sealed record PreparedBuilding(
    string Id,
    Rect Bounds,
    IReadOnlyList<GridCoord> Cells,
    (double X, double Y) Centroid,
    MilitaryOutput? Output);

public sealed record DeploymentIssue(
    BattleSide Side,
    string BuildingId,
    string Issue,
    GridCoord? LocalCell,
    GridCoord? WorldCell);

public sealed record PreparedNeutralTerrain(
    string Version,
    string Seed,
    NeutralBattlefieldConfig Params,
    int Attempts,
    int ReservedTiles,
    NeutralTerrainComposition Composition,
    RouteDiagnostics Connectivity,
    IReadOnlyList<GridCoord> HeadquartersApproaches);

public sealed record TacticalDeployment(
    RouteDiagnostics Routes,
    IReadOnlyList<BattleSide> HeadquartersWithoutApproach,
    IReadOnlyList<string> Warnings);

public sealed record PreparedBattle(
    IReadOnlyList<CityState> Cities,
    GameConfigRoot Config,
    PreparedProceduralTerritory Prepared,
    string Seed,
    AssembledBattlefield Battlefield,
    int Width,
    int Height,
    IReadOnlyList<IReadOnlyList<PreparedBuilding>> Buildings,
    PreparedNeutralTerrain Neutral,
    TacticalDeployment Deployment)
{
    public FoodNetwork Food(BattleSide side) => FoodNetwork.ForCity(Config, Cities[(int)side]);
}

public abstract record BattlePreparationResult
{
    public sealed record Ok(PreparedBattle Context) : BattlePreparationResult;

    public sealed record Fail(
        string Code,
        string Message,
        BattleSide? Side = null,
        string? BuildingId = null,
        GridCoord? Cell = null,
        BattlefieldAssemblyResult.Fail? AssemblyCause = null,
        IReadOnlyList<DeploymentIssue>? Issues = null,
        IReadOnlyList<BattleSide>? HeadquartersWithoutApproach = null,
        RouteDiagnostics? Connectivity = null,
        NeutralRouteCheckResult.Fail? RouteCause = null) : BattlePreparationResult;
}
