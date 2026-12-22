using System.Text;

namespace BackpackClash.Simulation.Saves;

public enum SaveFile { Active, Backup, Previous }

public interface IRunSaveStore
{
    string? Read(SaveFile file);
    void Replace(SaveFile file, string json, bool preserveDamaged = false);
}

/// <summary>Headless smoke hook. Fails active replacement while <see cref="FailActiveWrite"/> is set.</summary>
public sealed class ToggleFailingRunSaveStore(IRunSaveStore inner) : IRunSaveStore
{
    public bool FailActiveWrite;
    public string? Read(SaveFile file) => inner.Read(file);
    public void Replace(SaveFile file, string json, bool preserveDamaged = false)
    {
        if (FailActiveWrite && file == SaveFile.Active) throw new IOException("Disk full");
        inner.Replace(file, json);
    }
}

public sealed class MemoryRunSaveStore : IRunSaveStore
{
    private readonly Dictionary<SaveFile, string> _files = [];
    public string? Read(SaveFile file) => _files.GetValueOrDefault(file);
    public void Replace(SaveFile file, string json, bool preserveDamaged = false) => _files[file] = json;
}

public sealed class DirectoryRunSaveStore(string root) : IRunSaveStore
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private string PathFor(SaveFile file) => Path.Combine(root, file switch
    {
        SaveFile.Active => "active-run.json",
        SaveFile.Backup => "active-run.backup.json",
        SaveFile.Previous => "active-run.previous.json",
        _ => throw new ArgumentOutOfRangeException(nameof(file)),
    });

    public string? Read(SaveFile file)
    {
        try
        {
            using var stream = File.OpenRead(PathFor(file));
            if (stream.Length > RunSaveJson.MaxBytes) throw new InvalidDataException("Save exceeds size limit.");
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return Utf8.GetString(bytes);
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    public void Replace(SaveFile file, string json, bool preserveDamaged = false)
    {
        var bytes = Utf8.GetBytes(json);
        if (bytes.Length > RunSaveJson.MaxBytes) throw new InvalidDataException("Save exceeds size limit.");
        Directory.CreateDirectory(root);
        var path = PathFor(file);
        var pending = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            if (preserveDamaged && File.Exists(path))
                File.Replace(pending, path, path + ".damaged");
            else
                File.Move(pending, path, overwrite: true);
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
    }
}
