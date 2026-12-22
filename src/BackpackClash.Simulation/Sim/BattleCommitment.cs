using System.Text.Encodings.Web;
using System.Text.Json;
using BackpackClash.Simulation.SandCombat;

namespace BackpackClash.Simulation.Sim;

public interface IOpponentProvider
{
    CityState SelectOpponent(CityState committedCity, string battleSeed);
}

/// <summary>G07 clones each city and reflects the opponent during projection.</summary>
public sealed class MirrorOpponentProvider : IOpponentProvider
{
    public CityState SelectOpponent(CityState committedCity, string battleSeed) => committedCity;
}

/// <summary>One prepared matchup owns exactly one live G09 combat session, even across retained run snapshots.</summary>
public sealed class BattleCommitment
{
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private int _phase = (int)GameplayPhase.Committed;

    internal BattleCommitment(RunState run, PreparedBattle prepared)
    {
        Id = IdFor(run);
        Round = run.Round;
        Seed = run.Seed;
        Prepared = prepared;
        Combat = new BattleSession(prepared);
    }

    public string Id { get; }
    public int Round { get; }
    public string Seed { get; }
    public PreparedBattle Prepared { get; }
    public BattleSession Combat { get; }

    internal static string IdFor(RunState run) =>
        JsonSerializer.Serialize(new object[] { run.RunKey, run.Seed, run.Round }, Json);

    internal bool IsCurrent(RunState run) =>
        Volatile.Read(ref _phase) == (int)run.Phase && Id == IdFor(run)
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
    IReadOnlyList<string> Recovered, int OwnedTiles);
