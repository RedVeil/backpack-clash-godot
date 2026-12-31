using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using static BackpackClash.Simulation.Kingdoms.Category;

namespace BackpackClash.Simulation.Kingdoms;

public record Snapshot5(string Rules, string Source, bool Local, Plan City, string Layout)
{
    [JsonIgnore] public string Name => (Local ? "Local " : "Fort ") + Source[..6].ToUpperInvariant();
    public static Snapshot5 Freeze(Plan p, string source, bool local = false) =>
        new(Archive.Rules, source, local, p.Copy(), LayoutOf(p));
    // Expanded inventory coordinates can be negative. Persist the same ASCII minus on every OS.
    static string LayoutOf(Plan p) => Sha256Hex.Hash(string.Join("|", p.Active.Select(i =>
        FormattableString.Invariant($"{i.Key}/({i.Pos!.Value.X},{i.Pos.Value.Y})/{i.Turn}")).Order(StringComparer.Ordinal)));
    public void Validate()
    {
        if (Rules != Archive.Rules || Source.Length < 6 || Source.Length > 64 || !Source.All(char.IsAsciiLetterOrDigit)
            || LayoutOf(City) != Layout) throw new InvalidDataException("Incompatible A5 snapshot");
        ValidatePlan(City);
    }
    public static void ValidatePlan(Plan p)
    {
        static void Check(bool ok) { if (!ok) throw new InvalidDataException("Invalid kingdom"); }
        Check(!p.Over && p.Wins >= 0 && p.Losses >= 0 && p.Gold >= 0 && p.Next > 0 && p.Rolls >= 0 && Enum.IsDefined(p.Leader) &&
            Enum.IsDefined(p.Race) && p.Fallback is >= -1 and <= 2);
        int start = p.Leader == Chief.Merchant ? 21 : 25;
        Check(p.Land.Count >= start && p.Land.Count <= start + (p.Round - 1) * 7);
        var reached = new HashSet<Cell> { new(0, 0) };
        while (true)
        {
            int n = reached.Count;
            foreach (var c in p.Land) if (c.Touches(reached)) reached.Add(c);
            if (reached.Count == n) break;
        }
        Check(reached.SetEquals(p.Land));
        for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++)
                if (p.Leader != Chief.Merchant || y < 4 || x == 0) Check(p.Land.Contains(new(x, y)));
        int choices = p.Race == PrototypeA.Race.Humans ? 4 : 3;
        Check(p.Expansions.Count < p.Round && p.Expansions.All(arr => arr.Length == choices && arr.Distinct().Count() == choices &&
            arr.All(s => (p.Leader == Chief.Architect ? Market.Large : Market.Small).Contains(s))));
        HashSet<int> ids = [];
        HashSet<Cell> busy = [];
        foreach (var i in p.Items.Concat(p.Shop.Select(o => o.Item)))
        {
            Check(i.Id > 0 && i.Id < p.Next && ids.Add(i.Id) && Catalogue.All.ContainsKey(i.Key) && i.Paid is >= 0 and <= 200
                && i.Level is >= 0 and <= 2 && i.Turn is >= 0 and <= 3 && i.Lane is >= 0 and <= 2);
            Check(Spatial.Words(i.Def).Contains(i.Word) && (i.Level == 0 || p.Race != PrototypeA.Race.Humans));
            if (i.Def.Kind == Overlay)
                Check(i.Pos == null && i.Level == 0 && i.Value == 0 && (i.Host == 0 || p.Find(i.Host) is { } owner && Spatial.Accepts(owner, i.Def)));
            else
            {
                Check(i.Host == 0 && i.Value >= Spatial.Base(i.Word) && i.Value <= Spatial.Base(i.Word) + 3);
                Check(i.Cells.All(c => p.Land.Contains(c) && busy.Add(c)));
                var gear = p.Gear(i.Id).ToArray();
                Check(gear.Length <= i.Slots(p.Leader) && gear.DistinctBy(g => g.Key).Count() == gear.Length);
            }
        }
        Check(p.Shop.Count(o => o.Free) is 0 or 4 && p.Shop.Count(o => !o.Free) <= choices + 5);
        foreach (var o in p.Shop) Check(!o.Item.Def.Crafted && o.Item.Pos == null && o.Item.Host == 0 && o.Item.Level == 0 &&
            (o.Free ? o.Item.Paid == 0 && !o.Pin : o.Item.Paid == Market.Price(o.Item.Def, p.Leader)));
        var stats = Spatial.Resolve(p);
        Check(p.Posts.DistinctBy(d => (d.Id, d.Copy)).Count() == p.Posts.Count &&
            p.Posts.DistinctBy(d => (d.Lane, d.Row, d.Column)).Count() == p.Posts.Count);
        foreach (var d in p.Posts) Check(d.Lane is >= 0 and <= 2 && stats.Sites.TryGetValue(d.Id, out var s)
            && d.Copy >= 0 && d.Copy < s.Copies && Post.Inside(s.Def, d.Column, d.Row));
    }
}

public sealed class Archive
{
    public const string Pack = "docs/prototype-a5/starters-v5.pack";
    public static readonly string Rules = "inventory-kingdoms:v5.2:" + Sha256Hex.Hash(JsonSerializer.Serialize(new
    {
        Catalogue.All,
        Catalogue.Recipes,
        Catalogue.Kits,
        Catalogue.Tradeoffs,
        Market.Mix,
        Market.Small,
        Market.Large,
        Market.Stipend,
        Market.Budget,
        Market.Reroll,
        Battle.Hp,
        Battle.Length,
        Battle.Interval,
        Battle.Limit,
        Keywords = Enum.GetValues<Pattern>().Select(Spatial.Base)
    }));
    record Envelope<T>(T Data, string Hash);
    record Record(string Hash);
    internal static string Wrap<T>(T data) => JsonSerializer.Serialize(new Envelope<T>(data, Sha256Hex.Hash(JsonSerializer.Serialize(data))));
    internal static T Read<T>(string text)
    {
        var e = JsonSerializer.Deserialize<Envelope<T>>(text)!;
        if (e.Hash != Sha256Hex.Hash(JsonSerializer.Serialize(e.Data))) throw new InvalidDataException("Damaged A5 data");
        return e.Data;
    }
    readonly ISnapshotStore store;
    public readonly List<Snapshot5> Entries = [];
    public readonly List<string> Errors = [];
    public Archive(ISnapshotStore storage, string? path = null)
    {
        store = storage;
        if (path != null)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);
            while (reader.ReadLine() is { } row)
            {
                var snapshot = Read<Snapshot5>(row);
                snapshot.Validate();
                Entries.Add(snapshot);
            }
        }
        foreach (var key in store.OccurrenceKeys().Order(StringComparer.Ordinal))
        {
            try
            {
                var hash = Read<Record>(store.Read(key)).Hash;
                var text = store.Read("city-" + hash);
                var s = Read<Snapshot5>(text);
                if (hash != Sha256Hex.Hash(text) || !s.Local || key != Key(s)) throw new InvalidDataException("Bad occurrence");
                s.Validate();
                Entries.Add(s);
            }
            catch (Exception e) { Errors.Add($"{key} {e.Message}"); }
        }
    }
    public static void Write(string path, IEnumerable<Snapshot5> entries)
    {
        using var file = File.Create(path);
        using var gzip = new GZipStream(file, CompressionLevel.SmallestSize);
        using var writer = new StreamWriter(gzip) { NewLine = "\n" };
        foreach (var s in entries) { s.Validate(); writer.WriteLine(Wrap(s)); }
    }
    static string Key(Snapshot5 s) => $"record-{s.Source}-{s.City.Round}";
    public void Publish(Snapshot5 s)
    {
        s.Validate();
        if (!s.Local) throw new InvalidDataException();
        string text = Wrap(s), hash = Sha256Hex.Hash(text);
        store.PutOnce("city-" + hash, text);
        store.PutOnce(Key(s), Wrap(new Record(hash)));
        if (!Entries.Any(x => Key(x) == Key(s))) Entries.Add(s);
    }
    public Snapshot5 Select(Plan p, string source, List<Encounter> history)
    {
        var rng = p.Stream("opponent");
        bool local = rng.NextFloat() < .5;
        return Entries.Where(s => s.Rules == Rules && s.Source != source && s.City.Round == p.Round)
            .OrderBy(x => x.Source, StringComparer.Ordinal)
            .Select(s => (s, order: rng.NextUint32()))
            .OrderBy(x => Math.Abs(x.s.City.Wins - p.Wins))
            .ThenBy(x => history.Any(h => h.Source == x.s.Source))
            .ThenBy(x => history.Any(h => h.Layout == x.s.Layout))
            .ThenBy(x => x.s.Local != local).ThenBy(x => x.order).Select(x => x.s)
            .FirstOrDefault() ?? throw new InvalidOperationException("No compatible opponent at this stage");
    }
}

public record Encounter(string Source, string Name, string Layout, int Outcome, int Ticks, int Income);
public record Frozen(Snapshot5 Player, Snapshot5 Rival, int Tick = 0, Report? Result = null);
public record Campaign(string Source, Plan City, List<Encounter> History, Frozen? Fight = null)
{
    public Campaign Commit(Snapshot5 opponent)
    {
        if (Fight != null || City.Over || Source == opponent.Source || City.Round != opponent.City.Round) throw new InvalidOperationException();
        opponent.Validate();
        var player = Snapshot5.Freeze(City, Source, true);
        player.Validate();
        return this with { Fight = new(player, opponent with { City = opponent.City.Copy() }) };
    }
    public Battle Recover()
    {
        var f = Fight!;
        var b = new Battle(f.Player.City, f.Rival.City);
        while (b.Tick < f.Tick && b.Result == null) b.Step();
        if (b.Tick != f.Tick) throw new InvalidDataException("Invalid battle position");
        return b;
    }
    public Campaign Settle(Battle battle)
    {
        if (Fight is not { Result: null } f || battle.Plans[0] != f.Player.City || battle.Plans[1] != f.Rival.City ||
            battle.Result is not { } report) throw new InvalidOperationException("Expected active completed commitment");
        var p = f.Player.City.Copy();
        if (report.Outcome == 1) p.Wins++; else p.Losses++;
        int income = battle.Stats[0].Gold + (p.Over ? 0 : Market.Stipend);
        p.Gold += income;
        if (!p.Over) { Market.Expand(p); Market.Refresh(p); }
        var entry = new Encounter(f.Rival.Source, f.Rival.Name, f.Rival.Layout, report.Outcome, battle.Tick, income);
        return new(Source, p, [.. History, entry], f with { Tick = battle.Tick, Result = report });
    }
    public Campaign Continue() => Fight?.Result != null && !City.Over ? this with { Fight = null } : throw new InvalidOperationException();
}

/// <summary>Persist a frozen pair before publishing. Retrying publication uses the same occurrence key.</summary>
public sealed class Checkpoint(IRunSaveStore store, Archive library)
{
    record Save(string Rules, Campaign Run);
    public void Write(Campaign run)
    {
        string text = Archive.Wrap(new Save(Archive.Rules, run));
        store.Replace(SaveFile.Active, text);
        store.Replace(SaveFile.Backup, text);
        if (run.Fight is { Result: null, Tick: 0 } f) library.Publish(f.Player);
    }
    public Campaign? Load()
    {
        Exception? error = null;
        foreach (var file in new[] { SaveFile.Active, SaveFile.Backup })
        {
            if (store.Read(file) is not { } text) continue;
            try
            {
                var save = Archive.Read<Save>(text);
                var r = save.Run;
                if (save.Rules != Archive.Rules || r.History.Count != r.City.Wins + r.City.Losses ||
                    r.History.Count(h => h.Outcome == 1) != r.City.Wins) throw new InvalidDataException("Incompatible run");
                if (r.History.Any(h => h.Source == r.Source || h.Ticks < 1 || h.Ticks > Battle.Limit || h.Outcome is < -1 or > 1))
                    throw new InvalidDataException("Invalid encounter history");
                if (!r.City.Over) Snapshot5.ValidatePlan(r.City);
                if (r.Fight is { } f)
                {
                    f.Player.Validate(); f.Rival.Validate();
                    if (f.Player.Source != r.Source || f.Rival.Source == r.Source || f.Player.City.Round != f.Rival.City.Round ||
                        r.City.Round != f.Player.City.Round + (f.Result == null ? 0 : 1)) throw new InvalidDataException("Bad pair");
                    var replay = r.Recover();
                    if (JsonSerializer.Serialize(replay.Result) != JsonSerializer.Serialize(f.Result)) throw new InvalidDataException("Battle mismatch");
                    var before = new Campaign(r.Source, f.Player.City, [.. r.History.Take(f.Player.City.Round - 1)], f with { Result = null });
                    var expected = f.Result == null ? before : before.Settle(replay);
                    if (JsonSerializer.Serialize(expected.City) != JsonSerializer.Serialize(r.City) || !expected.History.SequenceEqual(r.History))
                        throw new InvalidDataException("Settlement mismatch");
                    library.Publish(f.Player);
                }
                else if (r.City.Over) throw new InvalidDataException("Missing terminal report");
                return r;
            }
            catch (Exception e) { error = e; }
        }
        if (error != null) throw new InvalidDataException("A5 save unavailable", error);
        return null;
    }
}
