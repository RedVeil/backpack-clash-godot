using System.Collections.Immutable;
using System.Text.Json;
using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Config.ConfigValidatorReading;

namespace BackpackClash.Simulation.Config;

public enum BuildingCategory { Economy, Military, Defense, Headquarters, Support }
public enum Relationship { Adjacent, WithinRange }
public enum ProductionStat { GoldPulse, SpawnCount }
public enum Stacking { Additive, Multiplicative, Strongest, Unique }

public sealed record InfluenceDefinition(
    string Id, string Source, Relationship Relationship, int Range,
    ImmutableArray<string> TargetKinds, ImmutableArray<BuildingCategory> TargetCategories,
    ProductionStat Stat, double Magnitude, Stacking Stacking);

internal static class InfluenceConfig
{
    private static readonly string[] Fields =
        ["id", "source", "relationship", "range", "targetKinds", "targetCategories", "stat", "magnitude", "stacking"];

    // The validator and materializer share the exact same wire format.
    internal static ImmutableArray<InfluenceDefinition> Read(JsonElement body, List<ConfigIssue> issues)
    {
        if (!body.TryGetProperty("influences", out var rows)) return [];
        if (!body.TryGetProperty("territory", out _))
            issues.Add(new("schema", "influences", "Building influence requires schema 2."));
        if (rows.ValueKind != JsonValueKind.Array)
        {
            issues.Add(new("type", "influences", "Expected an array of definitions."));
            return [];
        }
        var result = ImmutableArray.CreateBuilder<InfluenceDefinition>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        body.TryGetProperty("buildings", out var buildings);
        bool Known(string kind) => buildings.ValueKind == JsonValueKind.Object && buildings.TryGetProperty(kind, out _);
        int index = 0;
        foreach (var row in rows.EnumerateArray())
        {
            var path = $"influences[{index++}]";
            var before = issues.Count;
            if (Object(row, Fields, path, issues) == null) continue;
            var id = RequireIdent(row, "id", issues, path);
            if (id != null && !ids.Add(id)) issues.Add(new("duplicate", path + ".id", "Duplicate effect ID."));
            var source = RequireIdent(row, "source", issues, path);
            if (source != null && !Known(source)) issues.Add(new("reference", path + ".source", $"Unknown source {source}."));
            var relationship = Choice<Relationship>(row, "relationship", path, issues);
            var stat = Choice<ProductionStat>(row, "stat", path, issues);
            var stacking = Choice<Stacking>(row, "stacking", path, issues);
            var range = RequireNumber(row, "range", issues, new NumRule
            {
                Min = 1, Max = relationship == Relationship.Adjacent ? 1 : FootprintGeometry.InfluenceRadiusLimit, Integer = true
            }, path);
            var magnitude = RequireNumber(row, "magnitude", issues,
                new NumRule { Min = 0, ExclusiveMin = true, Max = ConfigLimits.Stat.Max }, path);
            var kinds = ReadTargets(row, "targetKinds", path, issues);
            var categories = ReadTargets(row, "targetCategories", path, issues);
            if (kinds.Length + categories.Length == 0)
                issues.Add(new("required", path, "Specify target kinds or categories."));
            var marker = stat == ProductionStat.GoldPulse ? "goldPulse" : "spawns";
            foreach (var kind in kinds)
            {
                if (!Known(kind)) issues.Add(new("reference", path + ".targetKinds", $"Unknown target {kind}."));
                else if (buildings.GetProperty(kind) is { ValueKind: JsonValueKind.Object } spec && !spec.TryGetProperty(marker, out _))
                    issues.Add(new("contradiction", path + ".targetKinds", $"{kind} cannot produce {stat}."));
            }
            var expected = stat == ProductionStat.GoldPulse ? BuildingCategory.Economy : BuildingCategory.Military;
            if (categories.Any(c => c != Wire(expected)))
                issues.Add(new("contradiction", path + ".targetCategories", $"{stat} requires {Wire(expected)} targets."));
            if (before == issues.Count)
                result.Add(new(id!, source!, relationship, (int)range!.Value, kinds,
                    categories.IsEmpty ? [] : [expected], stat, magnitude!.Value, stacking));
        }
        return result.ToImmutable();
    }

    private static string Wire<T>(T value) where T : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    private static T Choice<T>(JsonElement row, string key, string path, List<ConfigIssue> issues) where T : struct, Enum
    {
        var values = Enum.GetValues<T>();
        if (row.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.String)
            foreach (var value in values)
                if (item.GetString() == Wire(value)) return value;
        issues.Add(new("type", $"{path}.{key}", $"Expected one of {string.Join(", ", values.Select(Wire))}."));
        return default;
    }

    private static ImmutableArray<string> ReadTargets(JsonElement row, string key, string path, List<ConfigIssue> issues)
    {
        if (!row.TryGetProperty(key, out var items)) return [];
        var field = $"{path}.{key}";
        if (items.ValueKind != JsonValueKind.Array)
        {
            issues.Add(new("type", field, "Expected an array of identifiers."));
            return [];
        }
        var targets = ImmutableArray.CreateBuilder<string>();
        foreach (var item in items.EnumerateArray())
        {
            var parsed = ReadMaybeIdent(item, field, issues);
            if (parsed.Status != MaybeStatus.Ok) continue;
            if (targets.Contains(parsed.Value!)) issues.Add(new("duplicate", field, "Repeated target."));
            else targets.Add(parsed.Value!);
        }
        return targets.ToImmutable();
    }
}
