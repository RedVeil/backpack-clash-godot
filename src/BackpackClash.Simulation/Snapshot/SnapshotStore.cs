using System.Text;

namespace BackpackClash.Simulation.Snapshot;

public interface ISnapshotStore
{
    IEnumerable<string> OccurrenceKeys();
    string Read(string key);
    void PutOnce(string key, string json);
}

public sealed class MemorySnapshotStore : ISnapshotStore
{
    private readonly Dictionary<string, string> _data = new();
    public IEnumerable<string> OccurrenceKeys() => _data.Keys.Where(k => k.StartsWith("record-", StringComparison.Ordinal));
    public string Read(string key) => _data[key];
    public void PutOnce(string key, string json)
    {
        if (!_data.TryAdd(key, json) && Read(key) != json)
            throw new InvalidDataException($"Conflicting snapshot data for {key}.");
    }
}

/// <summary>Append only. An occurrence is the commit marker for an already durable city.</summary>
public sealed class DirectorySnapshotStore(string root) : ISnapshotStore
{
    private readonly string _directory = Path.Combine(root, "v1");

    public IEnumerable<string> OccurrenceKeys()
    {
        Directory.CreateDirectory(_directory);
        return Directory.EnumerateFiles(_directory, "record-*.json").Select(p => Path.GetFileNameWithoutExtension(p));
    }

    internal DateTime Created(string key) => File.GetLastWriteTimeUtc(FilePath(key));
    internal void Remove(string key) => File.Delete(FilePath(key));

    private string FilePath(string key)
    {
        if (key.Length > 80 || key.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            throw new InvalidDataException("Invalid snapshot key.");
        return Path.Combine(_directory, key + ".json");
    }

    public string Read(string key)
    {
        using var stream = File.OpenRead(FilePath(key));
        if (stream.Length > (key.StartsWith("record-", StringComparison.Ordinal) ? 8192 : 4_194_304))
            throw new InvalidDataException("Snapshot file exceeds the size limit.");
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true), false);
        return reader.ReadToEnd();
    }

    public void PutOnce(string key, string json)
    {
        Directory.CreateDirectory(_directory);
        var path = FilePath(key);
        if (!File.Exists(path))
        {
            var pending = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(Encoding.UTF8.GetBytes(json));
                    stream.Flush(flushToDisk: true);
                }
                File.Move(pending, path);
                return;
            }
            catch (IOException) when (File.Exists(path)) { /* Another writer published this key. */ }
            finally { File.Delete(pending); }
        }
        if (Read(key) != json) throw new InvalidDataException($"Conflicting snapshot data for {key}.");
    }
}
