using BackpackClash.Simulation.Rng;

namespace BackpackClash.Simulation.Territory.Generate;

public static class TerrainGenerationRandom
{
    public static int RandomInt(Mulberry32Rng rng, int n) => (int)(rng.NextFloat() * n);

    public static void Shuffle<T>(Mulberry32Rng rng, IList<T> items)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = RandomInt(rng, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    public static int PickWeighted(Mulberry32Rng rng, IReadOnlyList<double> weights)
    {
        var total = 0.0;
        foreach (var w in weights) total += w;
        var target = rng.NextFloat() * total;
        var acc = 0.0;
        var last = -1;
        for (var i = 0; i < weights.Count; i++)
        {
            if (weights[i] <= 0) continue;
            last = i;
            acc += weights[i];
            if (target < acc) return i;
        }
        if (last < 0) throw new InvalidOperationException("pickWeighted needs at least one positive weight.");
        return last;
    }
}