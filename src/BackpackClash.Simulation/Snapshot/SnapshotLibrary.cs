using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.Snapshot;

public enum SnapshotStatus { Compatible, Incompatible, Invalid }
public enum SnapshotOrigin { Player, Scripted }

public sealed record SnapshotOccurrence(string RunId, SnapshotOrigin Origin, int Round, int Wins, int Losses,
    string ContentId, string LayoutId, SnapshotRules Rules, int BuildingCount, double Gold)
{
    internal string Key() => KeyFor(RunId, Round);

    internal static string KeyFor(string runId, int round) =>
        "record-" + Sha256Hex.Hash(CanonicalJson.Encode(new { RunId = runId, Round = round }));

    internal static SnapshotOccurrence Create(RunState run, SnapshotOrigin origin, CitySnapshot city) =>
        new(run.InstanceId, origin, run.Round, run.Wins, run.Losses, city.ContentId(), city.LayoutId(),
            city.Rules, city.Buildings.Length, city.Gold);

    internal bool ValidFor(GameConfigRoot config) =>
        Round > 0 && Wins >= 0 && Losses >= 0 && Wins < config.WinsToEnd && Losses < config.LossesToEnd
        && Round == Wins + Losses + 1 && BuildingCount > 0 && SnapshotReconstruction.ValidGold(Gold);
}

public sealed class SnapshotLibrary
{
    private sealed record IndexRecord(int Version, SnapshotOccurrence Entry, string Checksum);
    private readonly ISnapshotStore _store;
    private readonly Dictionary<string, SnapshotOccurrence> _entries = new();
    private readonly Dictionary<string, CitySnapshot> _starters = new();
    private readonly HashSet<SnapshotOccurrence> _invalid = new();
    private readonly Action<string>? _report;

    public IReadOnlyCollection<SnapshotOccurrence> Entries => _entries.Values;
    public string? LastError { get; private set; }

    public SnapshotLibrary(ISnapshotStore store, Action<string>? report = null)
    {
        _store = store;
        _report = report;
        try
        {
            foreach (var key in store.OccurrenceKeys())
            {
                try
                {
                    var row = SnapshotJson.Read<IndexRecord>(store.Read(key));
                    var e = row.Entry;
                    if (row.Version != 1 || e is not { Origin: SnapshotOrigin.Player, Rules: not null }
                        || !Guid.TryParseExact(e.RunId, "N", out _) || e.Key() != key
                        || !ValidId(e.ContentId) || !ValidId(e.LayoutId)
                        || Sha256Hex.Hash(SnapshotJson.Write(e)) != row.Checksum)
                        throw new InvalidDataException("Invalid snapshot index or unsupported storage version.");
                    _entries.TryAdd(key, e);
                }
                catch (Exception ex) { Report($"Skipping {key}: {ex.Message}"); }
            }
        }
        catch (Exception ex) { Report($"Cannot open opponent index: {ex.Message}"); }
    }

    internal static bool ValidId(string id) => id is { Length: 64 } && id.All(char.IsAsciiHexDigitLower);

    internal void Report(string message)
    {
        LastError = message;
        _report?.Invoke(message);
    }

    public SnapshotStatus Status(SnapshotOccurrence e, GameConfigRoot config) =>
        e.Rules != SnapshotRules.For(config) ? SnapshotStatus.Incompatible :
        !e.ValidFor(config) || _invalid.Contains(e) ? SnapshotStatus.Invalid : SnapshotStatus.Compatible;

    internal bool AlreadyRecorded(RunState run) =>
        _entries.ContainsKey(SnapshotOccurrence.KeyFor(run.InstanceId, run.Round));

    public bool RecordCommit(RunState run)
    {
        if (run.Phase != GameplayPhase.Committed || run.Commitment is not { } commitment
            || !commitment.IsCurrent(run)) return false;
        try
        {
            return Add(run, SnapshotOrigin.Player);
        }
        catch (Exception ex)
        {
            Report($"Could not record round {run.Round}: {ex.Message}");
            return false;
        }
    }

    internal bool Add(RunState run, SnapshotOrigin origin)
    {
        var city = CitySnapshot.Capture(run.City, SnapshotRules.For(run.Config));
        var entry = SnapshotOccurrence.Create(run, origin, city);
        var key = entry.Key();
        if (_entries.ContainsKey(key)) return false;
        if (!entry.ValidFor(run.Config)) throw new SnapshotValidationException("Invalid round or resources.");
        if (origin == SnapshotOrigin.Scripted)
            _starters.TryAdd(entry.ContentId, city);
        else
        {
            _store.PutOnce("city-" + entry.ContentId, SnapshotJson.Write(city));
            var record = new IndexRecord(1, entry, Sha256Hex.Hash(SnapshotJson.Write(entry)));
            _store.PutOnce(key, SnapshotJson.Write(record));
        }
        _entries.Add(key, entry);
        return true;
    }

    public CityState? Load(SnapshotOccurrence entry, GameConfigRoot config, PreparedProceduralTerritory prepared)
    {
        if (entry.Rules != SnapshotRules.For(config) || !entry.ValidFor(config)) return null;
        try
        {
            var city = entry.Origin == SnapshotOrigin.Scripted ? _starters[entry.ContentId]
                : SnapshotJson.Read<CitySnapshot>(_store.Read("city-" + entry.ContentId));
            if (city.ContentId() != entry.ContentId || city.Rules != entry.Rules || city.Gold != entry.Gold
                || city.Buildings.Length != entry.BuildingCount || city.LayoutId() != entry.LayoutId)
                throw new SnapshotValidationException("City fingerprint or index mismatch.");
            var restored = SnapshotReconstruction.Restore(city, config, prepared);
            _invalid.Remove(entry);
            return restored;
        }
        catch (Exception ex)
        {
            _invalid.Add(entry);
            Report($"Invalid opponent {entry.ContentId}: {ex.Message}");
            return null;
        }
    }
}
