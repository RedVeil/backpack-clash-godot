using System.Text.Json;

namespace BackpackClash.Simulation.Battlefield;

public static class NeutralTerrainValidation
{
    private static readonly string[] NeutralKinds = ["grass", "forest", "rock", "water"];

    public static (bool Ok, string? Message) ValidateNeutralTerrainParams(JsonElement paramsEl)
    {
        if (paramsEl.ValueKind != JsonValueKind.Object)
            return (false, "Invalid neutral terrain parameter: regions.");
        if (!paramsEl.TryGetProperty("regions", out var regions) || regions.ValueKind != JsonValueKind.Array)
            return (false, "Invalid neutral terrain parameter: regions.");
        var seen = new HashSet<string>();
        foreach (var r in regions.EnumerateArray())
        {
            var s = r.GetString();
            if (s is not ("central-neutral" or "extra-neutral") || !seen.Add(s!))
                return (false, "Invalid neutral terrain parameter: regions.");
        }
        if (!paramsEl.TryGetProperty("minRoutes", out var mr) || !mr.TryGetInt32(out var minRoutes)
            || minRoutes < 1 || minRoutes > BattlefieldLimits.MaxHeight)
            return (false, "Invalid neutral terrain parameter: minRoutes.");
        if (!paramsEl.TryGetProperty("maxAttempts", out var ma) || !ma.TryGetInt32(out var maxAttempts)
            || maxAttempts < 1 || maxAttempts > 8)
            return (false, "Invalid neutral terrain parameter: maxAttempts.");
        if (!paramsEl.TryGetProperty("minTraversableFraction", out var mtf) || !mtf.TryGetDouble(out var trav)
            || trav is < 0 or > 1)
            return (false, "Invalid neutral terrain parameter: minTraversableFraction.");
        if (!paramsEl.TryGetProperty("cluster", out var cluster) || cluster.ValueKind != JsonValueKind.Object
            || !cluster.TryGetProperty("probability", out var cp) || !cp.TryGetDouble(out var prob) || prob is < 0 or > 1
            || !cluster.TryGetProperty("minSize", out var cmin) || !cmin.TryGetInt32(out var cminV) || cminV < 1 || cminV > 256
            || !cluster.TryGetProperty("maxSize", out var cmax) || !cmax.TryGetInt32(out var cmaxV) || cmaxV < 1 || cmaxV > 256
            || cminV > cmaxV)
            return (false, "Invalid neutral terrain parameter: cluster.");

        var rules = new List<(double weight, double minFrac, double maxFrac)>();
        if (!paramsEl.TryGetProperty("terrain", out var terrain) || terrain.ValueKind != JsonValueKind.Object)
            return (false, "Invalid neutral terrain parameter: terrain.grass.");
        foreach (var kind in NeutralKinds)
        {
            if (!terrain.TryGetProperty(kind, out var rule) || rule.ValueKind != JsonValueKind.Object
                || !rule.TryGetProperty("weight", out var w) || !w.TryGetDouble(out var weight) || weight < 0 || weight > 1e9
                || !rule.TryGetProperty("minFraction", out var minF) || !minF.TryGetDouble(out var minFrac) || minFrac is < 0 or > 1
                || !rule.TryGetProperty("maxFraction", out var maxF) || !maxF.TryGetDouble(out var maxFrac) || maxFrac is < 0 or > 1
                || minFrac > maxFrac || (weight == 0 && minFrac > 0))
                return (false, $"Invalid neutral terrain parameter: terrain.{kind}.");
            rules.Add((weight, minFrac, maxFrac));
        }
        var maxima = rules.Select(r => r.weight > 0 ? r.maxFrac : 0.0).ToArray();
        var min = rules.Sum(r => r.minFrac);
        var max = maxima.Sum();
        var traversable = Math.Max(trav, rules[0].minFrac + rules[1].minFrac);
        const double tolerance = 1e-12;
        if (min > 1 + tolerance || max < 1 - tolerance
            || traversable > maxima[0] + maxima[1] + tolerance
            || traversable + rules[2].minFrac + rules[3].minFrac > 1 + tolerance)
            return (false, "Invalid neutral terrain parameter: terrain composition.");
        return (true, null);
    }
}