using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;

namespace BackpackClash.Simulation.Sim;

public static class RunBootstrap
{
    public static RunState CreateProceduralRun(
        GameConfigRoot config,
        PreparedProceduralTerritory prepared,
        string? seed = null,
        string? runKey = null)
    {
        var canonicalSeed = Mulberry32Rng.FormatSeed(
            Mulberry32Rng.ParseSeedState(seed ?? Mulberry32Rng.DefaultRunSeed));
        var key = runKey ?? canonicalSeed;
        if (!IsRunKey(key))
            throw new InvalidOperationException("Run key must be a non-empty string without control characters.");
        var start = ProceduralRunStart.CreateCity(config, prepared, canonicalSeed);
        var city = start.City;
        return new RunState(
            city,
            config,
            prepared,
            canonicalSeed,
            key,
            GameplayPhase.Build,
            Over: false,
            ShopCatalog.CatalogueShop(config),
            FreeLandUnlocks: 0);
    }

    private static bool IsRunKey(string value) =>
        value.Length > 0 && value.Length <= 200 && !value.Any(c => c < 0x20);
}