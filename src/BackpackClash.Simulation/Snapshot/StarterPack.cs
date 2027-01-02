using System.IO.Compression;
using System.Text;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.Snapshot;

/// <summary>One read-only archive. Only its occurrence table is parsed at startup.</summary>
public sealed class StarterPack : IDisposable
{
    public const string Filename = "starters-v4.pack";
    private readonly ZipArchive _zip;
    public SnapshotOccurrence[] Index { get; }

    public StarterPack(string path)
    {
        _zip = ZipFile.OpenRead(path);
        try
        {
            var json = Read("index");
            if (Sha256Hex.Hash(json) != Read("checksum")) throw new InvalidDataException("Bad starter index.");
            Index = SnapshotJson.Read<SnapshotOccurrence[]>(json);
        }
        catch { Dispose(); throw; }
    }

    private string Read(string id)
    {
        lock (_zip)
        {
            var file = _zip.GetEntry(id) ?? throw new InvalidDataException("Missing starter " + id);
            if (file.Length > (id == "index" ? 8388608 : 262144))
                throw new InvalidDataException("Oversized starter entry.");
            using var reader = new StreamReader(file.Open(), new UTF8Encoding(false, true));
            return reader.ReadToEnd();
        }
    }

    internal CitySnapshot Load(string id) => SnapshotJson.Read<CitySnapshot>(Read(id));
    public void Dispose() => _zip.Dispose();

    public sealed record Snapshot(SnapshotOccurrence Entry, CitySnapshot City);

    public static Snapshot Capture(RunState run)
    {
        if (!run.Config.IsSnapshotRun || run.Phase != GameplayPhase.Committed || run.Commitment?.IsCurrent(run) != true
            || !PrototypeA.ClashMatch.FromRun(run).Competitive) throw new InvalidDataException("Expected competitive commit.");
        var city = CitySnapshot.Capture(run.City, SnapshotRules.For(run.Config));
        var entry = SnapshotOccurrence.Create(run, SnapshotOrigin.Scripted, city);
        if (!entry.ValidFor(run.Config)) throw new InvalidDataException("Invalid generated record.");
        return new(entry, city);
    }

    public static void Write(string path, IEnumerable<Snapshot> commits)
    {
        using var output = File.Create(path);
        using var zip = new ZipArchive(output, ZipArchiveMode.Create);
        void Put(string name, string text)
        {
            var file = zip.CreateEntry(name, CompressionLevel.SmallestSize);
            file.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var writer = new StreamWriter(file.Open());
            writer.Write(text);
        }
        var index = new List<SnapshotOccurrence>();
        var cities = new HashSet<string>();
        foreach (var (entry, city) in commits)
        {
            if (cities.Add(entry.ContentId)) Put(entry.ContentId, SnapshotJson.Write(city));
            index.Add(entry);
        }
        string json = SnapshotJson.Write(index);
        Put("index", json);
        Put("checksum", Sha256Hex.Hash(json));
    }
}
