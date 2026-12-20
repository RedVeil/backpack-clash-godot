using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;

namespace BackpackClash.Simulation.Territory.Generate;

public static class CompositionSolverRegions
{
    public static CountConstraints BuildCountConstraints(
        int total,
        MapClusterTerrainRegion region,
        BuildableNeed? buildable = null) =>
        BuildCountConstraints(total, region.Weights, region.Composition, buildable);

    public static CountConstraints BuildCountConstraints(
        int total,
        TerrainGenerationParams terrain,
        BuildableNeed? buildable = null) =>
        BuildCountConstraints(total, terrain.Weights, terrain.Composition, buildable);

    private static CountConstraints BuildCountConstraints(
        int total,
        IReadOnlyDictionary<string, double> weights,
        CompositionConstraints? composition,
        BuildableNeed? buildable)
    {
        var lo = new int[TerrainKinds.All.Count];
        var hi = TerrainKinds.All.Select(k => weights.TryGetValue(k, out var w) && w > 0 ? total : 0).ToArray();
        var groups = new List<CountGroup>();
        if (composition is not null)
        {
            for (var i = 0; i < TerrainKinds.All.Count; i++)
            {
                var kind = TerrainKinds.All[i];
                if (composition.Min.TryGetValue(kind, out var minFrac))
                    lo[i] = Math.Max(lo[i], CompositionSolver.MinCount(minFrac, total));
                if (composition.Max.TryGetValue(kind, out var maxFrac))
                    hi[i] = Math.Min(hi[i], CompositionSolver.MaxCount(maxFrac, total));
            }
            foreach (var g in composition.Groups)
            {
                var kinds = g.Kinds.Select(TerrainKinds.IndexOf).Where(idx => idx >= 0).Distinct().ToArray();
                var gMin = g.Min is null ? 0 : CompositionSolver.MinCount(g.Min.Value, total);
                var gMax = g.Max is null ? total : CompositionSolver.MaxCount(g.Max.Value, total);
                groups.Add(new CountGroup(kinds, gMin, gMax, string.Join('+', g.Kinds)));
            }
        }
        if (buildable is not null)
        {
            var need = Math.Max(buildable.MinTiles,
                buildable.MinFraction is null or <= 0 ? 0 : CompositionSolver.MinCount(buildable.MinFraction.Value, total));
            var idx = buildable.Terrains.Select(TerrainKinds.IndexOf).Where(i => i >= 0).Distinct().ToArray();
            groups.Add(new CountGroup(idx, need, total, "buildable"));
        }
        return new CountConstraints { Lo = lo, Hi = hi, Groups = groups, Total = total };
    }

    public static double[] ExpectedCounts(MapClusterTerrainRegion region, int total) =>
        ExpectedCounts(region.Weights, total);

    public static double[] ExpectedCounts(TerrainGenerationParams terrain, int total) =>
        ExpectedCounts(terrain.Weights, total);

    private static double[] ExpectedCounts(IReadOnlyDictionary<string, double> weights, int total)
    {
        var w = TerrainKinds.All.Select(k => weights.TryGetValue(k, out var v) ? v : 0).ToArray();
        var sum = w.Sum();
        return w.Select(v => sum == 0 ? 0 : (v / sum) * total).ToArray();
    }

    public static int[] SampleTargetCounts(Mulberry32Rng rng, MapClusterTerrainRegion region, int total)
    {
        var weights = TerrainWeightSampling.ResolveWeights(rng, region);
        var counts = new int[TerrainKinds.All.Count];
        for (var t = 0; t < total; t++)
            counts[TerrainGenerationRandom.PickWeighted(rng, weights)]++;
        return counts;
    }

    public static int[] SampleTargetCounts(Mulberry32Rng rng, TerrainGenerationParams terrain, int total)
    {
        var weights = TerrainWeightSampling.ResolveWeights(rng, terrain);
        var counts = new int[TerrainKinds.All.Count];
        for (var t = 0; t < total; t++)
            counts[TerrainGenerationRandom.PickWeighted(rng, weights)]++;
        return counts;
    }

    public static SolveResult SolveCounts(CountConstraints c, double[] target, Func<int, int, bool>? allowed = null) =>
        CompositionSolver.SolveCounts(c, target, allowed);

    public static List<string> CompositionViolations(IReadOnlyList<ParcelTerrainTile> tiles, CountConstraints c)
    {
        var counts = new int[TerrainKinds.All.Count];
        foreach (var t in tiles)
            counts[TerrainKinds.IndexOf(t.Terrain)]++;
        var outList = new List<string>();
        if (tiles.Count != c.Total) outList.Add($"{tiles.Count} tiles, expected {c.Total}");
        for (var i = 0; i < TerrainKinds.All.Count; i++)
        {
            if (counts[i] < c.Lo[i] || counts[i] > c.Hi[i])
                outList.Add($"{TerrainKinds.All[i]} has {counts[i]} tiles, allowed {c.Lo[i]}..{c.Hi[i]}");
        }
        foreach (var g in c.Groups)
        {
            var sum = g.Idx.Sum(i => counts[i]);
            if (sum < g.Lo || sum > g.Hi)
                outList.Add($"{g.Label} has {sum} tiles, allowed {g.Lo}..{g.Hi}");
        }
        return outList;
    }
}