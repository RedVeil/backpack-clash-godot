using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.Saves;

public sealed record SavedEncounter(string Id, string RunId, int Round, int Wins, int Losses,
    string BattleSeed, CitySnapshot Player, CitySnapshot Enemy, OpponentInfo Opponent, string RecordingKey, int Tick);

public sealed record SavedResult(string Outcome, double GoldRemaining, double Loot, string ResultDigest);

public sealed record RunSave(int Schema, string InstanceId, string RunKey, string Seed,
    GameplayPhase Phase, int Round, int Wins, int Losses, bool Over, RunEnd? EndReason,
    CitySnapshot City, int FreeLandUnlocks, ShopState Shop, string[] Encountered,
    SavedEncounter? Battle, RoundSettlement? Settlement, SavedResult? Result)
{
    public const int Version = 1;
    public const int SnapshotVersion = 4;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Encounter[]? History { get; init; }

    public static RunSave Capture(RunState run)
    {
        var rules = SnapshotRules.For(run.Config);
        var city = CitySnapshot.Capture(run.City, rules);
        SavedEncounter? battle = null;
        SavedResult? result = null;
        if (run.Commitment is { } c)
        {
            battle = new(c.Id, c.RunId, c.Round, c.Wins, c.Losses, c.Combat.Seed,
                CitySnapshot.Capture(c.Prepared.Cities[0], rules), CitySnapshot.Capture(c.Prepared.Cities[1], rules),
                c.Opponent, SnapshotOccurrence.KeyFor(c.RunId, c.Round), c.Combat.Tick);
            if (run.Phase == GameplayPhase.Settled && c.Combat.Result is { } fight)
                result = new(fight.Outcome, fight.PlayerEndGold, fight.Loot, Sha256Hex.Hash(SnapshotJson.Write(fight)));
        }
        return new(run.Config.IsSnapshotRun ? SnapshotVersion : Version, run.InstanceId, run.RunKey, run.Seed, run.Phase, run.Round, run.Wins, run.Losses,
            run.Over, run.EndReason, city, run.FreeLandUnlocks, run.Shop, [.. run.Encountered.Order(StringComparer.Ordinal)],
            battle, run.Settlement, result) { History = run.Config.IsSnapshotRun ? [..run.History] : null };
    }
}
