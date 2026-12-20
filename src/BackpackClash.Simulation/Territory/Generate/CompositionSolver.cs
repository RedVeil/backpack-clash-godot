using System.Text.Json;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Territory.Generate;

public sealed class BuildableNeed
{
    public required IReadOnlyList<string> Terrains { get; init; }
    public int MinTiles { get; init; }
    public double? MinFraction { get; init; }
}

public sealed class CountConstraints
{
    public required int[] Lo { get; init; }
    public required int[] Hi { get; init; }
    public required IReadOnlyList<CountGroup> Groups { get; init; }
    public int Total { get; init; }
}

public sealed record CountGroup(int[] Idx, int Lo, int Hi, string Label);

public sealed class SolveResult
{
    public bool Ok { get; init; }
    public int[]? Counts { get; init; }
    public string Reason { get; init; } = "";
    public bool Proven { get; init; }
}

public static class CompositionSolver
{
    private const double Epsilon = 1e-9;
    private const int NodeBudget = 20_000;

    public static int MinCount(double fraction, int total) =>
        Math.Max(0, (int)Math.Ceiling(fraction * total - Epsilon));

    public static int MaxCount(double fraction, int total) =>
        Math.Min(total, (int)Math.Floor(fraction * total + Epsilon));

    public static CountConstraints BuildCountConstraints(int total, JsonElement terrain, BuildableNeed? buildable = null)
    {
        var lo = Enumerable.Repeat(0, TerrainKinds.All.Count).ToArray();
        var hi = TerrainKinds.All.Select(kind => Weight(terrain, kind) > 0 ? total : 0).ToArray();
        var groups = new List<CountGroup>();
        if (terrain.TryGetProperty("composition", out var composition) && composition.ValueKind == JsonValueKind.Object)
        {
            for (var i = 0; i < TerrainKinds.All.Count; i++)
            {
                var kind = TerrainKinds.All[i];
                if (composition.TryGetProperty("min", out var minTable) && minTable.TryGetProperty(kind, out var minEl)
                    && minEl.TryGetDouble(out var minFrac))
                    lo[i] = Math.Max(lo[i], MinCount(minFrac, total));
                if (composition.TryGetProperty("max", out var maxTable) && maxTable.TryGetProperty(kind, out var maxEl)
                    && maxEl.TryGetDouble(out var maxFrac))
                    hi[i] = Math.Min(hi[i], MaxCount(maxFrac, total));
            }
            if (composition.TryGetProperty("groups", out var groupsEl) && groupsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var g in groupsEl.EnumerateArray())
                {
                    if (g.ValueKind != JsonValueKind.Object) continue;
                    var kinds = new List<int>();
                    if (g.TryGetProperty("kinds", out var kindsEl) && kindsEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var k in kindsEl.EnumerateArray())
                        {
                            var idx = TerrainKinds.IndexOf(k.GetString()!);
                            if (idx >= 0 && !kinds.Contains(idx)) kinds.Add(idx);
                        }
                    }
                    var gMin = g.TryGetProperty("min", out var gMinEl) && gMinEl.TryGetDouble(out var gMinV)
                        ? MinCount(gMinV, total) : 0;
                    var gMax = g.TryGetProperty("max", out var gMaxEl) && gMaxEl.TryGetDouble(out var gMaxV)
                        ? MaxCount(gMaxV, total) : total;
                    var label = g.TryGetProperty("kinds", out var kl) && kl.ValueKind == JsonValueKind.Array
                        ? string.Join('+', kl.EnumerateArray().Select(x => x.GetString()))
                        : "group";
                    groups.Add(new CountGroup(kinds.ToArray(), gMin, gMax, label ?? "group"));
                }
            }
        }
        if (buildable is not null)
        {
            var need = Math.Max(buildable.MinTiles,
                buildable.MinFraction is null or <= 0 ? 0 : MinCount(buildable.MinFraction.Value, total));
            var idx = buildable.Terrains.Select(TerrainKinds.IndexOf).Where(i => i >= 0).Distinct().ToArray();
            groups.Add(new CountGroup(idx, need, total, "buildable"));
        }
        return new CountConstraints { Lo = lo, Hi = hi, Groups = groups, Total = total };
    }

    public static double[] ExpectedCounts(JsonElement terrain, int total)
    {
        var weights = TerrainKinds.All.Select(k => Weight(terrain, k)).ToArray();
        var sum = weights.Sum();
        return weights.Select(w => sum == 0 ? 0 : (w / sum) * total).ToArray();
    }

    public static SolveResult SolveCounts(CountConstraints c, double[] target, Func<int, int, bool>? allowed = null)
    {
        var root = new Bounds { Lo = (int[])c.Lo.Clone(), Hi = (int[])c.Hi.Clone() };
        var rootIssue = Propagate(root, c.Groups, c.Total);
        if (rootIssue is not null) return new SolveResult { Ok = false, Reason = rootIssue, Proven = true };
        var nodes = 0;
        int[]? Dfs(Bounds b, int i)
        {
            if (i == TerrainKinds.All.Count) return (int[])b.Lo.Clone();
            foreach (var v in NearestFirst(target[i], b.Lo[i], b.Hi[i]))
            {
                if (++nodes > NodeBudget) return null;
                if (allowed is not null && !allowed(i, v)) continue;
                var next = new Bounds { Lo = (int[])b.Lo.Clone(), Hi = (int[])b.Hi.Clone() };
                next.Lo[i] = v;
                next.Hi[i] = v;
                if (Propagate(next, c.Groups, c.Total) is not null) continue;
                var found = Dfs(next, i + 1);
                if (found is not null) return found;
                if (nodes > NodeBudget) return null;
            }
            return null;
        }
        var counts = Dfs(root, 0);
        if (counts is not null) return new SolveResult { Ok = true, Counts = counts };
        return nodes > NodeBudget
            ? new SolveResult
            {
                Ok = false,
                Reason = $"the integer search budget of {NodeBudget} nodes ended before a composition was found",
                Proven = false,
            }
            : new SolveResult { Ok = false, Reason = "no integer composition satisfies every constraint", Proven = true };
    }

    public static string? CompositionIssue(JsonElement composition, string label)
    {
        if (composition.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) return null;
        var el = composition;
        if (el.ValueKind != JsonValueKind.Object)
            return $"{label} must be an object.";
        bool Fraction(JsonElement v) => v.TryGetDouble(out var d) && double.IsFinite(d) && d is >= 0 and <= 1;
        foreach (var side in new[] { "min", "max" })
        {
            if (!el.TryGetProperty(side, out var table)) continue;
            if (table.ValueKind != JsonValueKind.Object)
                return $"{label}.{side} must be an object of terrain fractions.";
            foreach (var prop in table.EnumerateObject())
            {
                if (!TerrainKinds.IsKind(prop.Name))
                    return $"{label}.{side} has unknown terrain \"{prop.Name}\".";
                if (prop.Value.ValueKind != JsonValueKind.Undefined && !Fraction(prop.Value))
                    return $"{label}.{side}.{prop.Name} must be a number from 0 to 1.";
            }
        }
        foreach (var kind in TerrainKinds.All)
        {
            double? min = null;
            double? max = null;
            if (el.TryGetProperty("min", out var minT) && minT.TryGetProperty(kind, out var minE) && minE.TryGetDouble(out var minV))
                min = minV;
            if (el.TryGetProperty("max", out var maxT) && maxT.TryGetProperty(kind, out var maxE) && maxE.TryGetDouble(out var maxV))
                max = maxV;
            if (min is not null && max is not null && min > max)
                return $"{label}: {kind} min {min} exceeds max {max}.";
        }
        if (el.TryGetProperty("groups", out var groups))
        {
            if (groups.ValueKind != JsonValueKind.Array) return $"{label}.groups must be an array.";
            var n = 0;
            foreach (var g in groups.EnumerateArray())
            {
                var at = $"{label}.groups[{n}]";
                if (g.ValueKind != JsonValueKind.Object) return $"{at} must be an object.";
                if (!g.TryGetProperty("kinds", out var kindsEl) || kindsEl.ValueKind != JsonValueKind.Array
                    || kindsEl.GetArrayLength() == 0)
                    return $"{at}.kinds must list at least one distinct known terrain kind.";
                var seen = new HashSet<string>();
                foreach (var k in kindsEl.EnumerateArray())
                {
                    var s = k.GetString();
                    if (!TerrainKinds.IsKind(s) || !seen.Add(s!))
                        return $"{at}.kinds must list at least one distinct known terrain kind.";
                }
                if (g.TryGetProperty("min", out var gMin) && gMin.ValueKind != JsonValueKind.Undefined && !Fraction(gMin))
                    return $"{at}.min must be a number from 0 to 1.";
                if (g.TryGetProperty("max", out var gMax) && gMax.ValueKind != JsonValueKind.Undefined && !Fraction(gMax))
                    return $"{at}.max must be a number from 0 to 1.";
                if (g.TryGetProperty("min", out gMin) && g.TryGetProperty("max", out gMax)
                    && gMin.TryGetDouble(out var gmin) && gMax.TryGetDouble(out var gmax) && gmin > gmax)
                    return $"{at}: min {gmin} exceeds max {gmax}.";
                n++;
            }
        }
        return null;
    }

    private static double Weight(JsonElement terrain, string kind) =>
        terrain.TryGetProperty("weights", out var w) && w.TryGetProperty(kind, out var v) && v.TryGetDouble(out var d) ? d : 0;

    private sealed class Bounds
    {
        public required int[] Lo { get; set; }
        public required int[] Hi { get; set; }
    }

    private static string? Propagate(Bounds b, IReadOnlyList<CountGroup> groups, int total)
    {
        var all = new CountGroup(
            Enumerable.Range(0, TerrainKinds.All.Count).ToArray(), total, total, "total tiles");
        var every = new List<CountGroup> { all };
        every.AddRange(groups);
        for (var pass = 0; pass < 1000; pass++)
        {
            var changed = false;
            for (var i = 0; i < TerrainKinds.All.Count; i++)
            {
                if (b.Lo[i] > b.Hi[i])
                    return $"{TerrainKinds.All[i]} needs at least {b.Lo[i]} tiles but allows at most {b.Hi[i]}";
            }
            foreach (var g in every)
            {
                var sumLo = g.Idx.Sum(i => b.Lo[i]);
                var sumHi = g.Idx.Sum(i => b.Hi[i]);
                if (sumLo > g.Hi)
                    return $"{g.Label} needs at least {sumLo} tiles but allows at most {g.Hi}";
                if (sumHi < g.Lo)
                    return $"{g.Label} can reach at most {sumHi} tiles but needs at least {g.Lo}";
                foreach (var i in g.Idx)
                {
                    var lo = Math.Max(b.Lo[i], g.Lo - (sumHi - b.Hi[i]));
                    var hi = Math.Min(b.Hi[i], g.Hi - (sumLo - b.Lo[i]));
                    if (lo != b.Lo[i] || hi != b.Hi[i])
                    {
                        b.Lo[i] = lo;
                        b.Hi[i] = hi;
                        changed = true;
                        if (lo > hi)
                            return $"{TerrainKinds.All[i]} needs at least {lo} tiles but allows at most {hi} ({g.Label})";
                    }
                }
            }
            if (!changed) return null;
        }
        return null;
    }

    private static IEnumerable<int> NearestFirst(double target, int lo, int hi)
    {
        var mid = Math.Min(hi, Math.Max(lo, (int)Math.Round(target)));
        yield return mid;
        for (var d = 1; mid - d >= lo || mid + d <= hi; d++)
        {
            var up = target >= mid;
            if (up && mid + d <= hi) yield return mid + d;
            if (mid - d >= lo) yield return mid - d;
            if (!up && mid + d <= hi) yield return mid + d;
        }
    }
}