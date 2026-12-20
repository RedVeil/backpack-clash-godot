using BackpackClash.Simulation.Rng;

namespace BackpackClash.Simulation.Territory.Generate;

public static class ClusterGrower
{
    public static void GrowCluster(
        Mulberry32Rng rng,
        int target,
        List<int> frontier,
        Func<int, bool> available,
        Action<int> claim)
    {
        for (var placed = 1; placed < target && frontier.Count > 0;)
        {
            var pick = TerrainGenerationRandom.RandomInt(rng, frontier.Count);
            var id = frontier[pick];
            frontier[pick] = frontier[^1];
            frontier.RemoveAt(frontier.Count - 1);
            if (!available(id)) continue;
            claim(id);
            placed++;
        }
    }
}