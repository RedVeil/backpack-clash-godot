using System.Text.Json;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Market;

public static class MarketConstants
{
    public const int MaxOfferCount = 64;
    public const int MaxGenerationAttempts = 10_000;
}

public static class MarketValidation
{
    private static bool NonNegative(JsonElement v) =>
        v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && double.IsFinite(d) && d >= 0;

    public static (bool Ok, string? Message) ValidatePricing(JsonElement p)
    {
        if (p.ValueKind != JsonValueKind.Object)
            return (false, "baseTilePrice must be a finite number of at least 0.");
        if (!p.TryGetProperty("baseTilePrice", out var basePrice) || !NonNegative(basePrice))
            return (false, "baseTilePrice must be a finite number of at least 0.");
        if (!p.TryGetProperty("expansionRate", out var rate) || !NonNegative(rate))
            return (false, "expansionRate must be a finite number of at least 0.");
        foreach (var kind in TerrainKinds.All)
        {
            if (!p.TryGetProperty("terrainModifiers", out var mods) || mods.ValueKind != JsonValueKind.Object
                || !mods.TryGetProperty(kind, out var mod) || !NonNegative(mod))
                return (false, $"terrainModifiers.{kind} must be a finite number of at least 0.");
        }
        return (true, null);
    }

    public static (bool Ok, string? Message) ValidateMarketConfig(JsonElement raw)
    {
        static bool IntInRange(JsonElement v, int lo, int hi) =>
            v.TryGetInt32(out var n) && n >= lo && n <= hi;

        if (raw.ValueKind != JsonValueKind.Object)
            return (false, $"offerCount must be an integer from 0 to {MarketConstants.MaxOfferCount}.");
        if (!raw.TryGetProperty("offerCount", out var offer) || !IntInRange(offer, 0, MarketConstants.MaxOfferCount))
            return (false, $"offerCount must be an integer from 0 to {MarketConstants.MaxOfferCount}.");
        if (!raw.TryGetProperty("maxGenerationAttempts", out var attempts)
            || !IntInRange(attempts, 1, MarketConstants.MaxGenerationAttempts))
            return (false,
                $"maxGenerationAttempts must be an integer from 1 to {MarketConstants.MaxGenerationAttempts}.");
        if (raw.TryGetProperty("reroll", out var reroll))
        {
            if (reroll.ValueKind != JsonValueKind.Object
                || !reroll.TryGetProperty("cost", out var cost)
                || !cost.TryGetInt32(out var c) || c < 0)
                return (false, "reroll.cost must be a non-negative integer.");
        }
        return (true, null);
    }
}