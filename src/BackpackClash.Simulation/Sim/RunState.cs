using System.Collections.Immutable;
using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Sim;

public enum GameplayPhase
{
    Build,
    Committed,
    Battle,
    Settled,
}

public sealed record ShopState(IReadOnlyList<string> Kinds);

public sealed record RunState(
    CityState City,
    GameConfigRoot Config,
    PreparedProceduralTerritory Prepared,
    string Seed,
    string RunKey,
    GameplayPhase Phase,
    bool Over,
    ShopState Shop,
    int FreeLandUnlocks,
    int Round = 1,
    int Wins = 0,
    int Losses = 0,
    BattleCommitment? Commitment = null,
    RunEnd? EndReason = null,
    RoundSettlement? Settlement = null)
{
    public string InstanceId { get; init; } = Guid.NewGuid().ToString("N");
    public ImmutableHashSet<string> Encountered { get; init; } = ImmutableHashSet<string>.Empty;
    public ProceduralTerritoryConfig Procedural => Prepared.Procedural;
}
