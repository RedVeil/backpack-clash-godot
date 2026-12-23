using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Config.ConfigValidatorReading;

namespace BackpackClash.Simulation.Config;

public enum FoodPriority { Normal, High, Low }

public sealed record FoodSource(double Capacity, int Range);

/// <summary>Absence of the entire section selects the frozen gold-upkeep economy.</summary>
public sealed record FoodRules(FoodPriority DefaultPriority,
    ImmutableDictionary<string, FoodSource> Producers, ImmutableDictionary<string, double> Demands)
{
    public const string Version = "spatial-food-v1";

    public static GameConfigRoot NormalGame(JsonElement prototype)
    {
        var body = JsonNode.Parse(prototype.GetRawText())!;
        body["territory"]!["battlefield"]!["combatRules"] = BattlefieldRulesValidation.SandMovementCombatRulesV4;
        body["economy"] = JsonNode.Parse("""
            {
              "version": "spatial-food-v1", "defaultPriority": "normal",
              "producers": {
                "farm": {"capacity":6,"range":4}, "plantation": {"capacity":9,"range":4},
                "ranch": {"capacity":8,"range":5}, "supplyDepot": {"capacity":6,"range":6},
                "market": {"capacity":2,"range":3}, "merchantGuild": {"capacity":2,"range":3},
                "tradingPost": {"capacity":2,"range":4}, "treasury": {"capacity":0,"range":0}
              },
              "demands": {
                "barracks":4, "guardhouse":4, "pikemenCamp":4, "raiderCamp":4,
                "archery":4, "crossbowmen":4, "longbowmen":4, "skirmishers":4,
                "stables":6, "heavyCavalry":6, "lightCavalry":6, "mountedArchers":6,
                "workshop":6, "batteringRam":6, "catapultWorks":6, "siegeBallista":6
              }
            }
            """);
        return ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
    }

    internal static FoodRules? Read(JsonElement body, List<ConfigIssue> issues)
    {
        if (!body.TryGetProperty("economy", out var section)) return null;
        if (Object(section, ["version", "defaultPriority", "producers", "demands"], "economy", issues) == null)
            return null;
        if (!body.TryGetProperty("territory", out var territory) || territory.ValueKind != JsonValueKind.Object
            || !territory.TryGetProperty("terrain", out var terrain))
            issues.Add(new("schema", "economy", "Food requires a procedural terrain table."));
        else if (terrain.ValueKind == JsonValueKind.Object)
        {
            foreach (var tile in terrain.EnumerateObject())
                if (tile.Value.ValueKind == JsonValueKind.Object && tile.Value.TryGetProperty("foodBonus", out var bonus))
                    ReadNumber(bonus, $"territory.terrain.{tile.Name}.foodBonus", issues,
                        new NumRule { Min = 0, Max = ConfigLimits.Stat.Max - 1 });
        }
        if (!section.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.String
            || version.GetString() != Version)
            issues.Add(new("version", "economy.version", $"Expected {Version}."));
        var priority = FoodPriority.Normal;
        if (section.TryGetProperty("defaultPriority", out var value))
        {
            priority = value.ValueKind == JsonValueKind.String ? value.GetString() switch
            {
                "normal" => FoodPriority.Normal, "high" => FoodPriority.High, "low" => FoodPriority.Low,
                _ => (FoodPriority)(-1)
            } : (FoodPriority)(-1);
            if (!Enum.IsDefined(priority))
                issues.Add(new("type", "economy.defaultPriority", "Expected high, normal or low."));
        }

        if (!body.TryGetProperty("buildings", out var buildings) || buildings.ValueKind != JsonValueKind.Object)
            return null;
        void Check(string kind, string field, string path)
        {
            if (!buildings.TryGetProperty(kind, out var spec) || spec.ValueKind != JsonValueKind.Object
                || !spec.TryGetProperty(field, out _))
                issues.Add(new("reference", path, $"Expected a catalogue kind with {field}."));
        }

        var sources = ImmutableDictionary.CreateBuilder<string, FoodSource>(StringComparer.Ordinal);
        var demands = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.Ordinal);
        var amount = new NumRule { Min = 0, Max = ConfigLimits.Stat.Max, Integer = true };
        var radius = new NumRule { Min = 0, Max = FootprintGeometry.InfluenceRadiusLimit, Integer = true };
        if (RequireObject(section, "producers", issues, "economy") is { } producers)
        foreach (var item in producers.EnumerateObject())
        {
            var path = "economy.producers." + item.Name;
            Check(item.Name, "goldPulse", path);
            if (Object(item.Value, ["capacity", "range"], path, issues) == null) continue;
            var capacity = RequireNumber(item.Value, "capacity", issues, amount, path);
            var range = RequireNumber(item.Value, "range", issues, radius, path);
            if (capacity.HasValue && range.HasValue) sources[item.Name] = new(capacity.Value, (int)range.Value);
        }
        if (RequireObject(section, "demands", issues, "economy") is { } consumers)
        foreach (var item in consumers.EnumerateObject())
        {
            var path = "economy.demands." + item.Name;
            Check(item.Name, "spawns", path);
            if (ReadNumber(item.Value, path, issues, amount) is double demand) demands[item.Name] = demand;
        }
        foreach (var spec in buildings.EnumerateObject())
            if (spec.Value.ValueKind == JsonValueKind.Object && spec.Value.TryGetProperty("spawns", out _)
                && !demands.ContainsKey(spec.Name))
                issues.Add(new("required", "economy.demands." + spec.Name, "Specify military demand, including zero."));
        return new(priority, sources.ToImmutable(), demands.ToImmutable());
    }
}
