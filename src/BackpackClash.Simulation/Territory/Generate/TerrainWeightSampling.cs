using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;

namespace BackpackClash.Simulation.Territory.Generate;

public static class TerrainWeightSampling
{
    public static double[] BaseWeights(IReadOnlyDictionary<string, double> weights) =>
        TerrainKinds.All.Select(k => weights.TryGetValue(k, out var w) ? w : 0).ToArray();

    public static double[] BaseWeights(MapClusterTerrainRegion region) => BaseWeights(region.Weights);

    public static double[] BaseWeights(TerrainGenerationParams terrain) => BaseWeights(terrain.Weights);

    public static double[] ResolveWeights(Mulberry32Rng rng, TerrainGenerationParams terrain)
    {
        var baseW = BaseWeights(terrain);
        var jitter = terrain.WeightJitter ?? 0;
        if (jitter == 0) return baseW;
        var scaled = baseW.Select(w => w * (1 + jitter * (2 * rng.NextFloat() - 1))).ToArray();
        return scaled.Any(w => w > 0) ? scaled : baseW;
    }

    public static double[] ResolveWeights(Mulberry32Rng rng, MapClusterTerrainRegion region)
    {
        var baseW = BaseWeights(region);
        var jitter = region.WeightJitter ?? 0;
        if (jitter == 0) return baseW;
        var scaled = baseW.Select(w => w * (1 + jitter * (2 * rng.NextFloat() - 1))).ToArray();
        return scaled.Any(w => w > 0) ? scaled : baseW;
    }

    public static string DrawTerrain(Mulberry32Rng rng, IReadOnlyList<double> weights) =>
        TerrainKinds.All[TerrainGenerationRandom.PickWeighted(rng, weights)];
}