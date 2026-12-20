using System.Text.Json;

namespace BackpackClash.Simulation.Config;

public static class UnitAttackValidation
{
    public static string? CombatRulesFromTerritory(JsonElement? territory)
    {
        if (territory is null || territory.Value.ValueKind != JsonValueKind.Object
            || territory.Value.TryGetProperty("mode", out var mode) == false || mode.GetString() != "procedural")
            return null;
        if (!territory.Value.TryGetProperty("battlefield", out var battlefield)
            || battlefield.ValueKind != JsonValueKind.Object)
            return null;
        return battlefield.TryGetProperty("combatRules", out var rules) && rules.ValueKind == JsonValueKind.String
            ? rules.GetString()
            : null;
    }

    public static bool TerritoryRequiresUnitAttackFields(JsonElement? territory) =>
        BattlefieldRulesValidation.IsUnitAttackRangesCombatRules(CombatRulesFromTerritory(territory));

    public static bool UnitAttackFieldsDeclared(JsonElement spec) =>
        JsonPlainObject.HasProperty(spec, "attackKind")
        && JsonPlainObject.HasProperty(spec, "attackRange")
        && JsonPlainObject.HasProperty(spec, "acquisitionRange");

    public static bool UnitAttackFieldsPartial(JsonElement spec)
    {
        var present = 0;
        foreach (var key in new[] { "attackKind", "attackRange", "acquisitionRange" })
            if (JsonPlainObject.HasProperty(spec, key)) present++;
        return present > 0 && present < 3;
    }
}