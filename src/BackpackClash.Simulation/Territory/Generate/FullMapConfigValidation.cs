using System.Text.Json;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Territory.Generate;

public static class FullMapConfigValidation
{
    public static string? FullMapConfigIssue(
        JsonElement? fullMap,
        JsonElement starting,
        IReadOnlyList<string> buildableTerrains,
        int keepW,
        int keepH)
    {
        if (fullMap is null || fullMap.Value.ValueKind != JsonValueKind.Object)
            return "Full-map settings must be an object.";
        var p = fullMap.Value;
        if (p.EnumerateObject().Count() != 9
            || !p.TryGetProperty("version", out var ver) || !FullMapVersions.IsFullMapVersion(ver.GetString())
            || !p.TryGetProperty("width", out var wEl) || !wEl.TryGetInt32(out var width)
            || !p.TryGetProperty("height", out var hEl) || !hEl.TryGetInt32(out var height)
            || !p.TryGetProperty("neutralWidth", out var nEl) || !nEl.TryGetInt32(out var neutralWidth)
            || !FullMapVersions.ValidFullMapDimensions(width, height, neutralWidth))
            return "Invalid full-map settings, version or dimensions.";
        if (!p.TryGetProperty("maxAttempts", out var ma) || !ma.TryGetInt32(out var maxAttempts) || maxAttempts is < 1 or > 1000)
            return "Invalid generation attempt limit.";
        if (!p.TryGetProperty("pricing", out var pricing) || pricing.ValueKind != JsonValueKind.Object
            || pricing.EnumerateObject().Count() != 3
            || !pricing.TryGetProperty("basePrice", out var bp) || !bp.TryGetInt32(out var basePrice) || basePrice < 0
            || !pricing.TryGetProperty("priceIncreaseAmount", out var pia) || !pia.TryGetInt32(out var piaV) || piaV < 0
            || !pricing.TryGetProperty("priceIncreaseInterval", out var pii) || !pii.TryGetInt32(out var piiV) || piiV < 1
            || !p.TryGetProperty("freeUnlocksPerReward", out var fur) || !fur.TryGetInt32(out var furV) || furV < 0)
            return "Invalid full-map pricing or free-unlock settings.";
        var stepped = basePrice + (int)Math.Floor(width * height / (double)piiV) * piaV;
        if (stepped < 0)
            return "Invalid full-map pricing or free-unlock settings.";

        var startLimits = new TerritoryLimits(width, height);
        var sizes = GenerationParamsValidation.FeasibleStartingSizes(starting, startLimits, buildableTerrains);
        if (sizes.Count == 0 || sizes[^1] >= width * height)
            return "The map must fit a starting territory and leave purchasable land.";

        var rw = starting.GetProperty("buildable").GetProperty("minRectWidth").GetInt32();
        var rh = starting.GetProperty("buildable").GetProperty("minRectHeight").GetInt32();
        foreach (var (label, region, regionWidth) in new[]
                 {
                     ("land", p.GetProperty("land"), width),
                     ("neutral", p.GetProperty("neutral"), neutralWidth),
                 })
        {
            if (region.ValueKind != JsonValueKind.Object) return $"Invalid {label} terrain groups.";
            var issue = TerrainParamsValidation.TerrainParamsIssue(region, label, assumedClustering: 1)
                        ?? CompositionIssueOrNull(region, $"{label}.composition");
            if (issue is not null) return issue;
            foreach (var prop in region.EnumerateObject())
            {
                if (prop.Name is "weights" or "weightJitter" or "composition" or "groups") continue;
                return $"Invalid {label} terrain groups.";
            }
            if (!region.TryGetProperty("groups", out var groups) || groups.ValueKind != JsonValueKind.Object)
                return $"Invalid {label} terrain groups.";
            if (label == "neutral" && (Weight(region, "fertile") > 0 || Weight(region, "mineral") > 0))
                return "Neutral terrain permits grass, forest, rock and water.";
            foreach (var prop in groups.EnumerateObject())
            {
                if (!TerrainKinds.All.Skip(1).Contains(prop.Name)) continue;
                if (prop.Value.ValueKind != JsonValueKind.Object
                    || !prop.Value.TryGetProperty("min", out var gmin) || !gmin.TryGetInt32(out var rmin) || rmin < 1
                    || !prop.Value.TryGetProperty("max", out var gmax) || !gmax.TryGetInt32(out var rmax)
                    || rmax < rmin || rmax > regionWidth * height)
                    return $"Invalid group size for {label} {prop.Name}.";
            }
            foreach (var kind in TerrainKinds.All.Skip(1))
            {
                if (Weight(region, kind) > 0 && !groups.TryGetProperty(kind, out _))
                    return $"Missing group sizes for {label} {kind}.";
            }
            BuildableNeed? need = null;
            if (label == "land")
            {
                var b = starting.GetProperty("buildable");
                need = new BuildableNeed
                {
                    Terrains = buildableTerrains,
                    MinTiles = Math.Max(b.GetProperty("minTiles").GetInt32(), rw * rh),
                    MinFraction = b.TryGetProperty("minFraction", out var mf) && mf.TryGetDouble(out var mfv) ? mfv : null,
                };
            }
            var counts = CompositionSolver.BuildCountConstraints(regionWidth * height, region, need);
            if (label == "land") counts.Lo[0] = Math.Max(counts.Lo[0], rw * rh);
            var solved = CompositionSolver.SolveCounts(
                counts,
                CompositionSolver.ExpectedCounts(region, counts.Total),
                (i, n) => i == 0 || GroupAllows(groups, TerrainKinds.All[i], n));
            if (!solved.Ok) return $"Invalid {label} terrain allocation: {solved.Reason}.";
        }
        return null;
    }

    private static string? CompositionIssueOrNull(JsonElement region, string label) =>
        region.TryGetProperty("composition", out var comp)
            ? CompositionSolver.CompositionIssue(comp, label)
            : null;

    private static bool GroupAllows(JsonElement groups, string kind, int count)
    {
        if (count == 0) return true;
        if (!groups.TryGetProperty(kind, out var range) || range.ValueKind != JsonValueKind.Object) return false;
        if (!range.TryGetProperty("min", out var min) || !min.TryGetInt32(out var rmin)) return false;
        if (!range.TryGetProperty("max", out var max) || !max.TryGetInt32(out var rmax)) return false;
        return Math.Ceiling(count / (double)rmax) * rmin <= count;
    }

    private static double Weight(JsonElement region, string kind) =>
        region.TryGetProperty("weights", out var w) && w.TryGetProperty(kind, out var v) && v.TryGetDouble(out var d) ? d : 0;
}