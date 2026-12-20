using System.Text.Json;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.Config;

public sealed record ValidatedConfig(int SchemaVersion, GameConfigRoot Config);

public static class ConfigDocument
{
    private static readonly string[] EnvelopeKeys = ["config", "schemaVersion"];

    public static int BodySchemaVersion(JsonElement body) =>
        JsonPlainObject.HasProperty(body, "territory") ? ConfigVersion.CurrentSchemaVersion : ConfigVersion.LegacySchemaVersion;

    public static ValidatedConfig LoadConfig(JsonElement value)
    {
        var issues = ConfigValidator.ValidateConfig(value);
        if (issues.Count > 0) throw new ConfigValidationException(issues);
        return Seal(value);
    }

    public static ValidatedConfig DeserializeConfig(string text)
    {
        var parsed = StrictJsonParser.Parse(text);
        return LoadDocument(parsed);
    }

    public static string SerializeConfig(ValidatedConfig doc)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", doc.SchemaVersion);
            writer.WritePropertyName("config");
            doc.Config.Body.WriteTo(writer);
            writer.WriteEndObject();
        }
        return CanonicalJson.Encode(JsonDocument.Parse(stream.ToArray()).RootElement);
    }

    public static string ConfigFingerprint(ValidatedConfig doc) =>
        Fingerprint.BalanceConfigFingerprint(doc.Config.Body);

    public static GameConfigRoot CloneConfig(ValidatedConfig doc)
    {
        var body = JsonDocument.Parse(doc.Config.Body.GetRawText()).RootElement.Clone();
        var schema2 = doc.SchemaVersion == ConfigVersion.CurrentSchemaVersion;
        return GameConfigMaterializer.Materialize(body, schema2);
    }

    public static EconomySettings EconomySettings(GameConfigRoot config) => new(
        config.StartGold,
        config.Stipend,
        config.ScarYield,
        config.ShopMoveFeeFraction);

    public static WorldSettings WorldSettings(GameConfigRoot config) => new(
        config.Grid,
        config.KeepOriginX,
        config.KeepOriginY,
        config.FightNeutralTiles,
        config.FightTowerNeutralReach);

    public static ProgressionSettings ProgressionSettings(GameConfigRoot config) => new(
        config.StartGold,
        config.Stipend,
        config.WinsToEnd,
        config.LossesToEnd);

    public static ValidatedConfig UpgradeToSchema2(ValidatedConfig doc)
    {
        if (doc.SchemaVersion == ConfigVersion.CurrentSchemaVersion) return doc;
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in doc.Config.Body.EnumerateObject())
            {
                writer.WritePropertyName(prop.Name);
                prop.Value.WriteTo(writer);
            }
            writer.WritePropertyName("territory");
            writer.WriteStartObject();
            writer.WriteString("mode", "legacy");
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        var upgraded = JsonDocument.Parse(stream.ToArray()).RootElement;
        return LoadConfig(upgraded);
    }

    private static ValidatedConfig LoadDocument(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw new ConfigValidationException([new ConfigIssue("type", "$", "Configuration must be a JSON object.")]);
        if (IsEnvelope(value)) return LoadEnvelope(value);
        return LoadConfig(value);
    }

    private static bool IsEnvelope(JsonElement value)
    {
        if (JsonPlainObject.HasProperty(value, "schemaVersion")) return true;
        return JsonPlainObject.HasProperty(value, "config")
               && !JsonPlainObject.HasProperty(value, "buildings")
               && !JsonPlainObject.HasProperty(value, "units");
    }

    private static ValidatedConfig LoadEnvelope(JsonElement envelope)
    {
        var issues = new List<ConfigIssue>();
        foreach (var prop in envelope.EnumerateObject())
        {
            if (!EnvelopeKeys.Contains(prop.Name))
                issues.Add(new ConfigIssue("unknown-field", prop.Name,
                    $"{prop.Name} is not part of a configuration document."));
        }

        var schemaAccepted = false;
        int declaredSchema = 0;
        if (!envelope.TryGetProperty("schemaVersion", out var schemaEl))
            issues.Add(new ConfigIssue("required", "schemaVersion", "schemaVersion is required."));
        else if (schemaEl.ValueKind != JsonValueKind.Number)
            issues.Add(new ConfigIssue("type", "schemaVersion", "schemaVersion must be a number."));
        else if (schemaEl.TryGetInt32(out var schema)
                 && schema is ConfigVersion.LegacySchemaVersion or ConfigVersion.CurrentSchemaVersion)
        {
            schemaAccepted = true;
            declaredSchema = schema;
        }
        else
            issues.Add(new ConfigIssue("schema", "schemaVersion",
                $"schemaVersion must be {ConfigVersion.LegacySchemaVersion} or {ConfigVersion.CurrentSchemaVersion}. This module does not migrate other versions."));

        if (!envelope.TryGetProperty("config", out var configEl))
            issues.Add(new ConfigIssue("required", "config", "config is required."));

        if (!schemaAccepted || !JsonPlainObject.HasProperty(envelope, "config"))
            throw new ConfigValidationException(issues);

        var innerIssues = ConfigValidator.ValidateConfig(configEl).ToList();
        var actual = BodySchemaVersion(configEl);
        if (declaredSchema != actual)
        {
            issues.Add(new ConfigIssue("schema", "schemaVersion",
                actual == ConfigVersion.CurrentSchemaVersion
                    ? "A body with a territory section is schema 2."
                    : "A schema 2 envelope requires a territory section. Use upgradeToSchema2 to convert a schema 1 body."));
        }
        issues.AddRange(innerIssues);
        if (issues.Count > 0) throw new ConfigValidationException(issues);
        return Seal(configEl);
    }

    private static ValidatedConfig Seal(JsonElement body)
    {
        var clone = body.Clone();
        var schema2 = BodySchemaVersion(clone) == ConfigVersion.CurrentSchemaVersion;
        return new(BodySchemaVersion(clone), GameConfigMaterializer.Materialize(clone, schema2));
    }
}

public sealed record EconomySettings(double StartGold, double Stipend, double ScarYield, double MoveFeeFraction);

public sealed record WorldSettings(int Grid, int KeepOriginX, int KeepOriginY, int NeutralTiles, int TowerNeutralReach);

public sealed record ProgressionSettings(double StartGold, double Stipend, int WinsToEnd, int LossesToEnd);