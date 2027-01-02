using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.Sim;

public enum OpponentSource { Mirror, Scripted, Recorded }
public sealed record OpponentInfo(OpponentSource Source, string? ContentId, string Diagnostic)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SnapshotOccurrence? Entry { get; init; }
}
public sealed record OpponentMatch(BattlePreparationResult Result, OpponentInfo Info);

public sealed record MatchmakingContext(CityState Player, string RunId, int Round, int Wins, int Losses,
    string BattleSeed, GameConfigRoot Config, PreparedProceduralTerritory Prepared,
    SnapshotRules Rules, IReadOnlySet<string> Encountered)
{
    public IReadOnlyList<Encounter> History { get; init; } = [];
    public static MatchmakingContext FromRun(RunState run) =>
        new(run.City with { Buildings = PlacementRuntime.LockAllBuildings(run.City.Buildings) },
            run.InstanceId, run.Round, run.Wins, run.Losses, Mulberry32Rng.BattleSeed(run.Seed, run.Round),
            run.Config, run.Prepared, SnapshotRules.For(run.Config), run.Encountered) { History = run.History };

    public OpponentMatch Prepare(CityState opponent, OpponentInfo info) =>
        new(BattlePreparation.PrepareBattle(Player, opponent, Config, Prepared, BattleSeed), info);
}

public interface IOpponentProvider
{
    OpponentMatch SelectOpponent(MatchmakingContext context);
}

public sealed class MirrorOpponentProvider : IOpponentProvider
{
    public OpponentMatch SelectOpponent(MatchmakingContext context) =>
        context.Prepare(context.Player, new(OpponentSource.Mirror, null, "Mirror match"));
}

public sealed class LocalOpponentProvider(SnapshotLibrary library, double recordedShare = .5) : IOpponentProvider
{
    private const int AttemptsPerPool = 8;

    public OpponentMatch SelectOpponent(MatchmakingContext context) => Select(context, null);

    private OpponentMatch SelectStage(MatchmakingContext c, OpponentSource? force)
    {
        var rng = new Mulberry32Rng(c.BattleSeed).Derive("snapshot-match:v4");
        var seen = c.History.Select(h => h.Snapshot).OfType<SnapshotOccurrence>().ToArray();
        var candidates = library.Entries.Where(e => e.Round == c.Round && e.RunId != c.RunId
            && e.Rules == c.Rules && e.ValidFor(c.Config))
            .OrderBy(e => e.RunId, StringComparer.Ordinal)
            .GroupBy(e => (Distance: Math.Abs(e.Wins - c.Wins),
                Repeat: seen.Any(s => s.RunId == e.RunId) || c.Encountered.Contains(e.ContentId),
                Layout: seen.Any(s => s.LayoutId == e.LayoutId)))
            .OrderBy(g => g.Key);
        int skipped = 0;
        foreach (var tier in candidates)
        {
            var preferred = rng.NextFloat() < recordedShare ? OpponentSource.Recorded : OpponentSource.Scripted;
            foreach (var e in tier.OrderBy(e => (e.Origin == SnapshotOrigin.Player) != (preferred == OpponentSource.Recorded))
                         .ThenBy(_ => rng.NextUint32()))
            {
                var source = e.Origin == SnapshotOrigin.Player ? OpponentSource.Recorded : OpponentSource.Scripted;
                if (force.HasValue && force != source) continue;
                if (library.Load(e, c.Config, c.Prepared) is { } city)
                {
                    var match = c.Prepare(city, new(source, e.ContentId, $"Offline · skipped {skipped}") { Entry = e });
                    if (match.Result is not BattlePreparationResult.Fail fail || fail.Side == BattleSide.Player ||
                        fail.Issues?.Any(i => i.Side == BattleSide.Player) == true) return match;
                    library.Report($"Cannot prepare {e.ContentId}: {fail.Code}");
                }
                skipped++;
            }
        }
        return new(new BattlePreparationResult.Fail("no-opponent", "No compatible city this round. Check the offline library."),
            new(OpponentSource.Scripted, null, $"No opponent · skipped {skipped}"));
    }

    // Source overrides are only exposed to the sandbox. Never use them for a run commitment.
    public OpponentMatch Select(MatchmakingContext context, OpponentSource? force)
    {
        if (context.Config.IsSnapshotRun) return SelectStage(context, force);
        var rng = new Mulberry32Rng(context.BattleSeed).Derive("opponent-selection:v1");
        var self = CitySnapshot.Capture(context.Player, context.Rules).ContentId();
        var reasons = new List<string>();
        var pools = new[]
        {
            (OpponentSource.Recorded, context.Round),
            (OpponentSource.Scripted, context.Round),
            (OpponentSource.Recorded, context.Round - 1),
        };
        // Only use immutable metadata here. A prior preview discovering a bad file must
        // not change the RNG sequence on the next attempt with the same library.
        var eligible = library.Entries.Where(e => e.RunId != context.RunId && e.Rules == context.Rules
            && e.Round >= context.Round - 1 && e.Round <= context.Round && e.ValidFor(context.Config))
            .ToLookup(e => (e.Origin == SnapshotOrigin.Player ? OpponentSource.Recorded : OpponentSource.Scripted, e.Round));
        var tried = new HashSet<(OpponentSource, string)>();
        // Defer repeats and exact self copies until every fresh pool has been tried.
        foreach (var deferred in new[] { false, true })
        foreach (var pool in pools)
        {
            var (source, round) = pool;
            if (round < 1 || force.HasValue && force != source) continue;
            var candidates = eligible[pool]
                .Where(e => (e.ContentId == self || context.Encountered.Contains(e.ContentId)) == deferred
                    && !tried.Contains((source, e.ContentId)))
                .OrderBy(e => e.ContentId, StringComparer.Ordinal).ThenBy(e => e.RunId, StringComparer.Ordinal)
                .DistinctBy(e => e.ContentId).ToArray();
            if (candidates.Length == 0 && !deferred) reasons.Add($"No fresh {source} R{round}");
            // Partial Fisher-Yates: no replacement and no body reads for unselected cities.
            for (int i = 0; i < Math.Min(AttemptsPerPool, candidates.Length); i++)
            {
                int j = i + (int)(rng.NextFloat() * (candidates.Length - i));
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                var entry = candidates[i];
                tried.Add((source, entry.ContentId));
                var city = library.Load(entry, context.Config, context.Prepared);
                if (city is null)
                {
                    reasons.Add($"Invalid {source} R{round}");
                    continue;
                }
                var match = context.Prepare(city, new(source, entry.ContentId, string.Join(" · ", reasons)));
                if (match.Result is not BattlePreparationResult.Fail fail) return match;
                if (fail.Side == BattleSide.Player || fail.Issues?.Any(x => x.Side == BattleSide.Player) == true)
                    return match;
                var reason = fail.Side == BattleSide.Enemy || fail.Issues?.Count > 0 ? "Invalid opponent" : "Incompatible field";
                reasons.Add($"{reason} R{round} ({fail.Code})");
            }
        }
        return context.Prepare(context.Player, new(OpponentSource.Mirror, null, string.Join(" · ", reasons)));
    }
}
