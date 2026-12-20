using System.Text.Json;

namespace BackpackClash.Simulation.Territory.Generate;

public static class TerrainParamsValidation
{
    public const double MaxWeight = 10_000;

    public static string? TerrainParamsIssue(JsonElement terrain, string label, double? assumedClustering = null)
    {
        if (terrain.ValueKind != JsonValueKind.Object)
            return $"{label} is required.";
        if (!terrain.TryGetProperty("weights", out var weights) || weights.ValueKind != JsonValueKind.Object)
            return $"{label}.weights is required.";
        var positive = false;
        foreach (var prop in weights.EnumerateObject())
        {
            if (Territory.TerrainKinds.IndexOf(prop.Name) < 0)
                return $"{label}.weights has unknown terrain \"{prop.Name}\".";
            if (prop.Value.ValueKind == JsonValueKind.Undefined) continue;
            if (!prop.Value.TryGetDouble(out var v) || v is < 0 or > MaxWeight)
                return $"{label}.weights.{prop.Name} must be a number from 0 to {MaxWeight}.";
            if (v > 0) positive = true;
        }
        if (!positive) return $"{label}.weights needs at least one positive weight.";
        if (terrain.TryGetProperty("clustering", out var clustering))
        {
            if (!clustering.TryGetDouble(out var c) || c is < 0 or > 1)
                return $"{label}.clustering must be a number from 0 to 1.";
        }
        else if (assumedClustering is null)
            return $"{label}.clustering must be a number from 0 to 1.";
        else if (assumedClustering is < 0 or > 1)
            return $"{label}.clustering must be a number from 0 to 1.";
        if (terrain.TryGetProperty("weightJitter", out var jitter)
            && (!jitter.TryGetDouble(out var j) || j is < 0 or > 1))
            return $"{label}.weightJitter must be a number from 0 to 1.";
        if (terrain.TryGetProperty("composition", out var comp))
            return CompositionSolver.CompositionIssue(comp, $"{label}.composition");
        return null;
    }
}