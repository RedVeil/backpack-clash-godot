using System.Text;
using System.Text.Json;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.Saves;

public sealed class IncompatibleSaveException(string message) : Exception(message);

public static class RunSaveJson
{
    private sealed record Envelope(RunSave Run, string Checksum);
    public const int MaxBytes = 4 * 1024 * 1024;

    public static string Write(RunSave save) =>
        SnapshotJson.Write(new Envelope(save, Sha256Hex.Hash(SnapshotJson.Write(save))));

    public static RunSave Read(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxBytes) throw new InvalidDataException("Save exceeds size limit.");
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.GetProperty("Run").GetProperty("Schema").GetInt32() is not (RunSave.Version or RunSave.SnapshotVersion))
            throw new IncompatibleSaveException("Unsupported run save version.");
        var file = SnapshotJson.Read<Envelope>(json);
        if (Sha256Hex.Hash(SnapshotJson.Write(file.Run)) != file.Checksum)
            throw new InvalidDataException("Run checksum mismatch.");
        return file.Run;
    }
}
