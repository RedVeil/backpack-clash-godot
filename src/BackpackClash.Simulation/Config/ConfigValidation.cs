using System.Text.Json;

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
    public const int Legacy = 1;
    public const int Current = 2;
}

/// <summary>Envelope load and basic structural validation for G01 (full <c>validate.ts</c> port follows in G02).</summary>
public static class ConfigLoader
{
    private static readonly string[] RootKeys =
    [
        "buildings", "fight", "grid", "keepOrigin", "lossesToEnd", "scarYield", "shop",
        "startGold", "stipend", "territory", "units", "upgrades", "winsToEnd",
    ];

    private static readonly string[] EnvelopeKeys = ["config", "schemaVersion"];

    public static int BodySchemaVersion(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty("territory", out _)
            ? ConfigSchemaVersion.Current
            : ConfigSchemaVersion.Legacy;

    public static ValidatedConfigDocument LoadFromText(string text)
    {
        var parsed = StrictJsonParser.Parse(text);
        return LoadDocument(parsed);
    }

    public static ValidatedConfigDocument LoadConfigBody(JsonElement body)
    {
        var issues = BasicValidateConfig(body);
        if (issues.Count > 0)
            throw new ConfigValidationException(issues);
        return new ValidatedConfigDocument(BodySchemaVersion(body), body.Clone());
    }

    public static string ConfigFingerprint(JsonElement configBody) =>
        Snapshot.Fingerprint.BalanceConfigFingerprint(configBody);

    private static ValidatedConfigDocument LoadDocument(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw new ConfigValidationException([new ConfigIssue("type", "$", "Configuration must be a JSON object.")]);

        if (IsEnvelope(value))
            return LoadEnvelope(value);
        return LoadConfigBody(value);
    }

    private static bool IsEnvelope(JsonElement value)
    {
        if (value.TryGetProperty("schemaVersion", out _))
            return true;
        return value.TryGetProperty("config", out _)
               && !value.TryGetProperty("buildings", out _)
               && !value.TryGetProperty("units", out _);
    }

    private static ValidatedConfigDocument LoadEnvelope(JsonElement envelope)
    {
        var issues = new List<ConfigIssue>();
        foreach (var prop in envelope.EnumerateObject())
        {
            if (!EnvelopeKeys.Contains(prop.Name))
                issues.Add(new ConfigIssue("unknown-field", prop.Name,
                    $"{prop.Name} is not part of a configuration document."));
        }

        if (!envelope.TryGetProperty("schemaVersion", out var schemaEl))
            issues.Add(new ConfigIssue("required", "schemaVersion", "schemaVersion is required."));
        else if (schemaEl.TryGetInt32(out var schema) && schema is not (ConfigSchemaVersion.Legacy or ConfigSchemaVersion.Current))
            issues.Add(new ConfigIssue("schema", "schemaVersion",
                $"schemaVersion must be {ConfigSchemaVersion.Legacy} or {ConfigSchemaVersion.Current}."));
        else if (schemaEl.ValueKind != JsonValueKind.Number)
            issues.Add(new ConfigIssue("type", "schemaVersion", "schemaVersion must be a number."));

        if (!envelope.TryGetProperty("config", out var configEl))
        {
            issues.Add(new ConfigIssue("required", "config", "config is required."));
            if (issues.Count > 0)
                throw new ConfigValidationException(issues);
            throw new ConfigValidationException(issues);
        }

        var innerIssues = BasicValidateConfig(configEl);
        issues.AddRange(innerIssues);

        if (envelope.TryGetProperty("schemaVersion", out schemaEl) && schemaEl.TryGetInt32(out var declared))
        {
            var actual = BodySchemaVersion(configEl);
            if (declared != actual)
            {
                issues.Add(new ConfigIssue("schema", "schemaVersion",
                    actual == ConfigSchemaVersion.Current
                        ? "A body with a territory section is schema 2."
                        : "A schema 2 envelope requires a territory section."));
            }
        }

        if (issues.Count > 0)
            throw new ConfigValidationException(issues);

        return new ValidatedConfigDocument(BodySchemaVersion(configEl), configEl.Clone());
    }

  private static List<ConfigIssue> BasicValidateConfig(JsonElement value)
    {
        var issues = new List<ConfigIssue>();
        if (value.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ConfigIssue("type", "$", "Configuration must be an object."));
            return issues;
        }

        foreach (var prop in value.EnumerateObject())
        {
            if (!RootKeys.Contains(prop.Name))
                issues.Add(new ConfigIssue("unknown-field", prop.Name,
                    $"{prop.Name} is not part of the configuration schema."));
        }

        RequireInt(value, "grid", issues, min: 1, max: 128);
        RequireNumber(value, "startGold", issues, min: 0);
        RequireObject(value, "fight", issues);
        RequireObject(value, "buildings", issues);
        if (value.TryGetProperty("buildings", out var buildings) && buildings.ValueKind == JsonValueKind.Object
            && !buildings.TryGetProperty("keep", out _))
            issues.Add(new ConfigIssue("required", "buildings.keep", "buildings.keep is required."));

        RequireObject(value, "units", issues);
        RequireObject(value, "shop", issues);
        RequireObject(value, "keepOrigin", issues);

        if (BodySchemaVersion(value) == ConfigSchemaVersion.Current)
        {
            if (!value.TryGetProperty("territory", out var territory) || territory.ValueKind != JsonValueKind.Object)
                issues.Add(new ConfigIssue("required", "territory", "territory is required for schema 2."));
            else if (territory.TryGetProperty("mode", out var mode) && mode.GetString() != "procedural")
                issues.Add(new ConfigIssue("type", "territory.mode", "territory.mode must be \"procedural\" for this port."));
        }

        return issues;
    }

    private static void RequireObject(JsonElement parent, string key, List<ConfigIssue> issues)
    {
        if (!parent.TryGetProperty(key, out var el))
            issues.Add(new ConfigIssue("required", key, $"{key} is required."));
        else if (el.ValueKind != JsonValueKind.Object)
            issues.Add(new ConfigIssue("type", key, $"{key} must be an object."));
    }

    private static void RequireInt(JsonElement parent, string key, List<ConfigIssue> issues, int min, int max)
    {
        if (!parent.TryGetProperty(key, out var el))
        {
            issues.Add(new ConfigIssue("required", key, $"{key} is required."));
            return;
        }
        if (!el.TryGetInt32(out var n))
            issues.Add(new ConfigIssue("integer", key, $"{key} must be an integer."));
        else if (n < min || n > max)
            issues.Add(new ConfigIssue("range", key, $"{key} must be at least {min} and at most {max}."));
    }

    private static void RequireNumber(JsonElement parent, string key, List<ConfigIssue> issues, double min)
    {
        if (!parent.TryGetProperty(key, out var el))
        {
            issues.Add(new ConfigIssue("required", key, $"{key} is required."));
            return;
        }
        if (el.ValueKind != JsonValueKind.Number)
            issues.Add(new ConfigIssue("type", key, $"{key} must be a number."));
        else if (el.TryGetDouble(out var n) && n < min)
            issues.Add(new ConfigIssue("range", key, $"{key} must be at least {min}."));
    }
}

public sealed record ValidatedConfigDocument(int SchemaVersion, JsonElement Config);