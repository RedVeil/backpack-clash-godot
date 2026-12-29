using System.Text.Encodings.Web;
using System.Text.Json;
using BackpackClash.Simulation.SandCombat;

namespace BackpackClash.Simulation.Sim;

/// <summary>One prepared matchup owns exactly one live G09 combat session, even across retained run snapshots.</summary>
public sealed class BattleCommitment
{
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private int _phase = (int)GameplayPhase.Committed;

    internal BattleCommitment(RunState run, PreparedBattle prepared, OpponentInfo opponent)
    {
        Id = IdFor(run);
        RunId = run.InstanceId;
        Round = run.Round;
        Wins = run.Wins;
        Losses = run.Losses;
        Seed = run.Seed;
        Opponent = opponent;
        Prepared = prepared;
        Combat = new BattleSession(prepared);
    }

    public string Id { get; }
    public string RunId { get; }
    public int Round { get; }
    public int Wins { get; }
    public int Losses { get; }
    public string Seed { get; }
    public OpponentInfo Opponent { get; }
    public PreparedBattle Prepared { get; }
    public BattleSession Combat { get; }

    internal static string IdFor(RunState run) =>
        JsonSerializer.Serialize(new object[] { run.RunKey, run.Seed, run.Round }, Json);

    internal bool IsCurrent(RunState run) =>
        Volatile.Read(ref _phase) == (int)run.Phase && RunId == run.InstanceId && Id == IdFor(run)
        && ReferenceEquals(run.City, Prepared.Cities[0]) && ReferenceEquals(run.Config, Prepared.Config)
        && ReferenceEquals(run.Prepared, Prepared.Prepared);

    internal bool TryAdvance(GameplayPhase from)
    {
        var next = from == GameplayPhase.Committed ? GameplayPhase.Battle : GameplayPhase.Settled;
        return Interlocked.CompareExchange(ref _phase, (int)next, (int)from) == (int)from;
    }
}

public enum RunEnd { WinCap, LossCap }

public sealed record RoundSettlement(
    int Round, double Stipend, double NextGold, IReadOnlyList<string> NewlyScarred,
    IReadOnlyList<string> Recovered, int OwnedTiles)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? PriorCredits { get; init; }
}
