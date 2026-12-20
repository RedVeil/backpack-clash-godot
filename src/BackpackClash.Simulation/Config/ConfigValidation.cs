using System.Text.Json;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.Config;

public sealed record ConfigIssue(string Code, string Path, string Message);

public sealed class ConfigValidationException : Exception
{
    public IReadOnlyList<ConfigIssue> Issues { get; }

    public ConfigValidationException(IReadOnlyList<ConfigIssue> issues)
        : base(string.Join("; ", issues.Select(i => $"{i.Path}: {i.Message}")))
    {
        Issues = issues;
    }
}

public static class ConfigSchemaVersion
{
    public const int Legacy = ConfigVersion.LegacySchemaVersion;
    public const int Current = ConfigVersion.CurrentSchemaVersion;
}

public static class ConfigLoader
{
    public static int BodySchemaVersion(JsonElement body) => ConfigDocument.BodySchemaVersion(body);

    public static ValidatedConfigDocument LoadFromText(string text)
    {
        var doc = ConfigDocument.DeserializeConfig(text);
        return ToDocument(doc);
    }

    public static ValidatedConfigDocument LoadConfigBody(JsonElement body)
    {
        var doc = ConfigDocument.LoadConfig(body);
        return ToDocument(doc);
    }

    public static string ConfigFingerprint(JsonElement configBody) =>
        Fingerprint.BalanceConfigFingerprint(configBody);

    private static ValidatedConfigDocument ToDocument(ValidatedConfig doc) =>
        new(doc.SchemaVersion, doc.Config.Body);
}

public sealed record ValidatedConfigDocument(int SchemaVersion, JsonElement Config);