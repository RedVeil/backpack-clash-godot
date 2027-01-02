using System.IO.Compression;
using System.Text.Json;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Kingdoms;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;

namespace BackpackClash.Simulation.CityDefense;

public record Recording(string Source, string Name, City City, bool Local = false)
{
    public Recording Copy() => this with { City = City with { Land = [.. City.Land], Items = [.. City.Items], Shop = [.. City.Shop], Expansion = [.. City.Expansion] } };
    public void Validate()
    {
        if (Source.Length is < 6 or > 48 || !Source.All(char.IsAsciiLetterOrDigit) || Name.Length is < 1 or > 30 || City.Over)
            throw new InvalidDataException("Invalid A6 recording");
        ValidateCity(City);
    }

    internal static void ValidateCity(City p)
    {
        static void Check(bool ok) { if (!ok) throw new InvalidDataException("Invalid A6 city"); }
        Check(p.Wins is >= 0 and <= 5 && p.Losses is >= 0 and <= 3 && p.Gold >= 0 && p.Rolls >= 0 && p.Next > 0);
        var connected = Terrain.Start();
        Check(p.Land.IsSupersetOf(connected) && p.Land.Count <= connected.Count + 6 * (p.Round - 1));
        Check(p.Land.All(c => Terrain.Inside(c) && !Terrain.Fixed(c)));
        int count;
        do
        {
            count = connected.Count;
            foreach (var c in p.Land) if (c.Touches(connected)) connected.Add(c);
        } while (count != connected.Count);
        Check(connected.SetEquals(p.Land));
        Terrain.Paths(p.Land);
        HashSet<Cell> busy = [];
        HashSet<int> ids = [], hosts = [];
        foreach (var i in p.Items.Concat(p.Shop.Select(o => o.Item)))
        {
            Check(i.Id > 0 && i.Id < p.Next && ids.Add(i.Id) && Book.ByKey.ContainsKey(i.Key) &&
                (i.Paid == 0 || i.Paid == i.Def.Cost) && i.Turn is >= 0 and <= 3);
            Check(i.Def.Kind != Kind.Upgrade || i.Pos == null);
            Check(i.Host == 0 || hosts.Add(i.Host) && p.Find(i.Host) is { } target && i.Def.Fits(target.Def));
            Check(i.Cells.All(c => p.Land.Contains(c) && busy.Add(c)));
        }
        Check(p.Shop.Count(o => o.Free) is 0 or 3 && p.Shop.Count(o => !o.Free) <= 6 &&
            p.Shop.All(o => o.Item.Pos == null && o.Item.Host == 0 && (o.Free ? !o.Pin && o.Item.Paid == 0 : o.Item.Paid == o.Item.Def.Cost)));
        Check(p.Expansion.Length is 0 or 3 && p.Expansion.Distinct().Count() == p.Expansion.Length &&
            p.Expansion.All(s => Terrain.Pieces.Contains(s) && Terrain.Fits(p.Land, s).Any()));
    }
}

public sealed class Library
{
    public const string Pack = "docs/prototype-a6/starters-v6.pack";
    internal const string PreviousRules = "city-defense:v6.1:4cf4a847060c887674ef4f7c38a48c881def9f1d94a6ba57aadd471582e9da65";
    internal const string WideRules = "city-defense:v6.2:30384703d1889a6c25534911827f617e680a6dbde1e03267fa11f0a14007ca5d";
    public static readonly string Rules = "city-defense:v6.3:" + Sha256Hex.Hash(JsonSerializer.Serialize(new
    {
        Book.All,
        Book.Militia,
        Book.Budget,
        Book.Stipend,
        Book.Reroll,
        Terrain.Pieces,
        Terrain.Width,
        Terrain.HomeX,
        Terrain.Height,
        Battle.Limit,
        Battle.GateHp,
        Battle.BastionHp,
        Battle.Hz,
        Battle.MaxLanePointsPerSecond,
        Frontline.MaxShiftPerTick
    }));
    record Envelope<T>(string Version, T Data, string Checksum);
    internal static string Wrap<T>(T data) => JsonSerializer.Serialize(new Envelope<T>(Rules, data, Sha256Hex.Hash(JsonSerializer.Serialize(data))));
    internal static T Read<T>(string text)
    {
        var entry = JsonSerializer.Deserialize<Envelope<T>>(text)!;
        if ((entry.Version != Rules && entry.Version != WideRules && entry.Version != PreviousRules) || entry.Checksum != Sha256Hex.Hash(JsonSerializer.Serialize(entry.Data)))
            throw new InvalidDataException("Incompatible or damaged A6 data");
        if (entry.Version == PreviousRules)
        {
            // Only grant the new plots. Leave earlier expansions, items and the frozen matchup intact.
            var rear = Terrain.Start().Where(c => c.X < 0).ToArray();
            if (entry.Data is Recording recording) recording.City.Land.UnionWith(rear);
            if (entry.Data is Campaign run)
            {
                run.City.Land.UnionWith(rear);
                run.Rival.City.Land.UnionWith(rear);
                run.Player?.City.Land.UnionWith(rear);
            }
        }
        return entry.Data;
    }

    readonly ISnapshotStore store;
    public readonly List<Recording> Entries = [];
    public int Skipped { get; private set; }
    public Library(ISnapshotStore storage, string? path = null)
    {
        store = storage;
        if (path != null)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);
            while (reader.ReadLine() is { } row)
            {
                var s = Read<Recording>(row);
                s.Validate();
                Entries.Add(s);
            }
        }
        foreach (var key in storage.OccurrenceKeys().Order(StringComparer.Ordinal))
        {
            try
            {
                var s = Read<Recording>(storage.Read(key));
                s.Validate();
                if (Key(s) != key || !s.Local) throw new InvalidDataException();
                Entries.Add(s);
            }
            catch (Exception) { Skipped++; }
        }
    }

    public static void WritePack(string path, IEnumerable<Recording> entries)
    {
        using var file = File.Create(path);
        using var gzip = new GZipStream(file, CompressionLevel.SmallestSize);
        using var writer = new StreamWriter(gzip) { NewLine = "\n" };
        foreach (var s in entries) { s.Validate(); writer.WriteLine(Wrap(s)); }
    }
    static string Key(Recording s) => $"record-{s.Source}-{s.City.Round}";
    public void Publish(Recording s)
    {
        s.Validate();
        if (!s.Local) throw new InvalidDataException();
        // A resumed battle may already have an append-only recording in the older format.
        var existing = Entries.FirstOrDefault(x => x.Local && Key(x) == Key(s));
        if (existing != null && Wrap(existing) == Wrap(s)) return;
        store.PutOnce(Key(s), Wrap(s));
        Entries.Add(s.Copy());
    }

    public Recording Select(City p, string source, IEnumerable<string> history)
    {
        var rng = p.Stream("rival");
        bool local = rng.NextFloat() < .5;
        var pool = Entries.Where(s => s.Source != source && s.City.Round == p.Round).OrderBy(s => s.Source, StringComparer.Ordinal);
        return pool.Select(s => (s, order: rng.NextUint32())).OrderBy(x => Math.Abs(x.s.City.Wins - p.Wins))
            .ThenBy(x => history.Contains(x.s.Source)).ThenBy(x => x.s.Local != local).ThenBy(x => x.order)
            .Select(x => x.s.Copy()).FirstOrDefault() ?? throw new InvalidDataException("Missing A6 opponents");
    }
}

public record Encounter(string Source, int Outcome);
public record Campaign(string Source, City City, Recording Rival, Encounter[] History,
    Recording? Player = null, int Tick = 0, Report? Result = null)
{
    public static Campaign Start(uint seed, string source, Library library)
    {
        var city = City.Start(seed);
        return new(source, city, library.Select(city, source, []), []);
    }

    public Campaign Commit()
    {
        if (Player != null || City.Over || Rival.Source == Source || City.Round != Rival.City.Round) throw new InvalidOperationException();
        var player = new Recording(Source, "Local " + Source[..6], City, true).Copy();
        player.Validate();
        Rival.Validate();
        return this with { Player = player, Rival = Rival.Copy() };
    }
    // Completed A6 reports replay with their original scoring. Pending fights
    // reconstruct all samples from tick zero under the current rules.
    public Battle Replay() => new(Player!.City, Rival.City, Result?.Territorial ?? true);
    public Battle Recover()
    {
        var b = Replay();
        while (b.Tick < Tick && b.Result == null) b.Step();
        if (b.Tick != Tick || b.Result != Result) throw new InvalidDataException("Invalid replay");
        return b;
    }
    public Campaign Settle(Battle battle)
    {
        if (Result != null || Player == null || battle.Result is not { } report ||
            battle.Home != Player.City || battle.Away != Rival.City) throw new InvalidOperationException();
        return this with
        {
            City = Player.City.Advance(report.Outcome, report.Home.Purse),
            Tick = report.Tick,
            Result = report,
            History = [.. History, new(Rival.Source, report.Outcome)]
        };
    }
    public Campaign Continue(Library library)
    {
        if (Result == null || City.Over) throw new InvalidOperationException();
        return new(Source, City, library.Select(City, Source, History.Select(h => h.Source)), History);
    }
}

public sealed class Checkpoint(IRunSaveStore store, Library library)
{
    public void Save(Campaign run)
    {
        string data = Library.Wrap(run);
        store.Replace(SaveFile.Active, data);
        store.Replace(SaveFile.Backup, data);
        if (run.Player != null && run.Tick == 0) library.Publish(run.Player);
    }
    public Campaign? Load()
    {
        Exception? error = null;
        foreach (var file in new[] { SaveFile.Active, SaveFile.Backup })
        {
            try
            {
                if (store.Read(file) is not { } text) continue;
                var r = Library.Read<Campaign>(text);
                Recording.ValidateCity(r.City);
                r.Rival.Validate();
                int round = r.City.Round - (r.Result == null ? 0 : 1);
                if (r.Source == r.Rival.Source || r.Rival.City.Round != round ||
                    r.History.Length != r.City.Round - 1 || r.History.Count(e => e.Outcome == 1) != r.City.Wins)
                    throw new InvalidDataException("Invalid history");
                if (r.Player is { } player)
                {
                    player.Validate();
                    if (player.Source != r.Source || player.City.Round != round) throw new InvalidDataException("Invalid pair");
                    var replay = r.Recover();
                    var before = new Campaign(r.Source, player.City, r.Rival, r.History.Take(round - 1).ToArray(), player);
                    var settled = r.Result == null ? before : before.Settle(replay);
                    if (JsonSerializer.Serialize(settled.City) != JsonSerializer.Serialize(r.City) || !settled.History.SequenceEqual(r.History))
                        throw new InvalidDataException("Settlement mismatch");
                    library.Publish(player);
                }
                else if (r.City.Over || r.Tick != 0 || r.Result != null) throw new InvalidDataException("Missing recording");
                return r;
            }
            catch (Exception e) { error = e; }
        }
        if (error != null) throw new InvalidDataException("Cannot restore this A6 save.", error);
        return null;
    }
}
