using System.Text.Json;

namespace BackpackClash.Simulation.Territory.Generate;

public sealed record ParcelRectRequirement(int MinParcelTiles, int Width, int Height);

public static class ParcelConstraints
{
    public static bool ParcelIsConstrained(JsonElement paramsEl) =>
        (paramsEl.TryGetProperty("terrain", out var t) && t.TryGetProperty("composition", out _))
        || paramsEl.TryGetProperty("buildable", out _);

    public static ParcelRectRequirement? ParcelRectFor(JsonElement paramsEl, int n)
    {
        if (!paramsEl.TryGetProperty("buildable", out var b) || b.ValueKind != JsonValueKind.Object
            || !b.TryGetProperty("rects", out var rects) || rects.ValueKind != JsonValueKind.Array)
            return null;
        ParcelRectRequirement? best = null;
        foreach (var r in rects.EnumerateArray())
        {
            if (r.ValueKind != JsonValueKind.Object
                || !r.TryGetProperty("minParcelTiles", out var minEl) || !minEl.TryGetInt32(out var minParcelTiles)
                || !r.TryGetProperty("width", out var wEl) || !wEl.TryGetInt32(out var width)
                || !r.TryGetProperty("height", out var hEl) || !hEl.TryGetInt32(out var height))
                continue;
            if (minParcelTiles <= n && (best is null || minParcelTiles > best.MinParcelTiles))
                best = new ParcelRectRequirement(minParcelTiles, width, height);
        }
        return best;
    }

    public static BuildableNeed? ParcelBuildableNeed(JsonElement paramsEl, int n, IReadOnlyList<string> terrains)
    {
        if (!paramsEl.TryGetProperty("buildable", out var b) || b.ValueKind != JsonValueKind.Object)
            return null;
        var minTiles = b.TryGetProperty("minTiles", out var mt) && mt.TryGetInt32(out var mtv) ? mtv : 0;
        var rect = ParcelRectFor(paramsEl, n);
        double? minFraction = null;
        if (b.TryGetProperty("minFraction", out var mf) && mf.TryGetDouble(out var mfv)) minFraction = mfv;
        return new BuildableNeed
        {
            Terrains = terrains,
            MinTiles = Math.Max(minTiles, rect is not null ? rect.Width * rect.Height : 0),
            MinFraction = minFraction,
        };
    }

    public static string? ParcelCountIssue(JsonElement paramsEl, int n, IReadOnlyList<string> buildableTerrains)
    {
        if (!ParcelIsConstrained(paramsEl)) return null;
        var maxWidth = paramsEl.GetProperty("maxWidth").GetInt32();
        var maxHeight = paramsEl.GetProperty("maxHeight").GetInt32();
        var rect = ParcelRectFor(paramsEl, n);
        if (rect is not null)
        {
            var r = rect;
            if (r.Width * r.Height > n)
                return $"{n} tiles cannot hold a {r.Width}x{r.Height} buildable rectangle";
            var fits = (r.Width <= maxWidth && r.Height <= maxHeight)
                       || (r.Height <= maxWidth && r.Width <= maxHeight);
            if (!fits)
                return $"a {r.Width}x{r.Height} buildable rectangle does not fit within {maxWidth}x{maxHeight}";
        }
        var terrain = paramsEl.GetProperty("terrain");
        var need = ParcelBuildableNeed(paramsEl, n, buildableTerrains);
        var solved = CompositionSolver.SolveCounts(
            CompositionSolver.BuildCountConstraints(n, terrain, need),
            CompositionSolver.ExpectedCounts(terrain, n));
        return !solved.Ok && solved.Proven ? $"{n} tiles: {solved.Reason}" : null;
    }

    public static bool ParcelCountOk(JsonElement paramsEl, int n, IReadOnlyList<string> buildableTerrains) =>
        ParcelCountIssue(paramsEl, n, buildableTerrains) is null;
}