using System.Text.Json;
using BackpackClash.Simulation.Battlefield;

namespace BackpackClash.Simulation.Config;

public static class BattlefieldRulesValidation
{
    public const string FullMapCombatRules = "procedural-combat:full-map-v1";
    public const string FullMapCombatRulesV2 = "procedural-combat:full-map-v2";
    public const string UnitAttackRangesCombatRules = "procedural-combat:unit-attack-ranges-v1";
    public const string FullMapV2AttackRangesCombatRules = "procedural-combat:full-map-v2-attack-ranges-v1";
    public const string SandMovementCombatRules = "procedural-combat:full-map-v2-sand-movement-v1";
    public const string SandMovementCombatRulesV2 = "procedural-combat:full-map-v2-sand-movement-v2";
    public const string SandMovementCombatRulesV3 = "procedural-combat:full-map-v2-sand-movement-v3";
    public const string SandMovementCombatRulesV4 = "procedural-combat:full-map-v2-sand-movement-v4";
    public const string SandMovementCombatRulesV5 = "procedural-combat:full-map-v2-sand-movement-v5";

    public static bool IsFullMapCombatRules(string? value) =>
        value is FullMapCombatRules or FullMapCombatRulesV2;

    public static bool IsUnitAttackRangesCombatRules(string? value) =>
        value is UnitAttackRangesCombatRules or FullMapV2AttackRangesCombatRules;

    public static bool IsSandMovementCombatRules(string? value) =>
        value is SandMovementCombatRules or SandMovementCombatRulesV2 or SandMovementCombatRulesV3
            or SandMovementCombatRulesV4 or SandMovementCombatRulesV5 or PrototypeA.ClashRules.Version or PrototypeA.ClashRules.Buildcraft or PrototypeA.ArmyCatalogue.Version or PrototypeA.ArmyCatalogue.SnapshotVersion;

    public static bool SupportedCombatRulesValue(string? value) =>
        value is "procedural-combat:v1"
        || IsFullMapCombatRules(value)
        || IsUnitAttackRangesCombatRules(value)
        || IsSandMovementCombatRules(value);

    public static void ValidateBattlefieldSection(JsonElement value, List<ConfigIssue> issues)
    {
        const string path = "territory.battlefield";
        var section = ConfigValidatorReading.Object(value, [
            "combatRules", "separation", "minHeight", "maxWidth", "maxHeight", "neutral",
        ], path, issues);
        if (section is null) return;
        if (JsonPlainObject.HasProperty(section.Value, "combatRules")
            && section.Value.TryGetProperty("combatRules", out var cr)
            && !SupportedCombatRulesValue(cr.GetString()))
            issues.Add(new ConfigIssue("type", $"{path}.combatRules", "Unsupported procedural combat rules."));
        var width = ConfigValidatorReading.Integer(section.Value.GetProperty("maxWidth"), 2, BattlefieldLimits.MaxWidth,
            $"{path}.maxWidth", issues);
        var height = ConfigValidatorReading.Integer(section.Value.GetProperty("maxHeight"), 1, BattlefieldLimits.MaxHeight,
            $"{path}.maxHeight", issues);
        ConfigValidatorReading.Integer(section.Value.GetProperty("minHeight"), 1, height ?? BattlefieldLimits.MaxHeight,
            $"{path}.minHeight", issues);
        if (section.Value.TryGetProperty("separation", out var separation))
        {
            const string separationPath = $"{path}.separation";
            var sep = ConfigValidatorReading.Object(separation, ["min", "max"], separationPath, issues);
            if (sep is not null)
            {
                var max = ConfigValidatorReading.Integer(sep.Value.GetProperty("max"), 0, (width ?? BattlefieldLimits.MaxWidth) - 2,
                    $"{separationPath}.max", issues);
                ConfigValidatorReading.Integer(sep.Value.GetProperty("min"), 0, max ?? BattlefieldLimits.MaxWidth - 2,
                    $"{separationPath}.min", issues);
            }
        }
        if (!section.Value.TryGetProperty("neutral", out var neutral)) return;
        var neutralPath = $"{path}.neutral";
        var neutralObj = ConfigValidatorReading.Object(neutral, [
            "regions", "terrain", "cluster", "minTraversableFraction", "minRoutes", "maxAttempts",
        ], neutralPath, issues);
        if (neutralObj is null) return;
        if (neutralObj.Value.TryGetProperty("cluster", out var cluster))
            ConfigValidatorReading.Object(cluster, ["probability", "minSize", "maxSize"], $"{neutralPath}.cluster", issues);
        if (neutralObj.Value.TryGetProperty("terrain", out var terrain))
        {
            var terrainObj = ConfigValidatorReading.Object(terrain, ["grass", "forest", "rock", "water"], $"{neutralPath}.terrain",
                issues);
            if (terrainObj is not null)
            {
                foreach (var kind in new[] { "grass", "forest", "rock", "water" })
                {
                    if (terrainObj.Value.TryGetProperty(kind, out var rule))
                        ConfigValidatorReading.Object(rule, ["weight", "minFraction", "maxFraction"],
                            $"{neutralPath}.terrain.{kind}", issues);
                }
            }
        }
        var result = NeutralTerrainValidation.ValidateNeutralTerrainParams(neutralObj.Value);
        if (!result.Ok)
            issues.Add(new ConfigIssue("range", neutralPath, result.Message!));
        else if (height is not null && neutralObj.Value.TryGetProperty("minRoutes", out var minRoutes)
                 && minRoutes.TryGetInt32(out var mr) && mr > height)
            issues.Add(new ConfigIssue("contradiction", $"{neutralPath}.minRoutes",
                "Route redundancy cannot exceed the maximum battlefield height."));
    }
}