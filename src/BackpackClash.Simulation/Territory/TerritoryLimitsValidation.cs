using System.Text.Json;

namespace BackpackClash.Simulation.Territory;

public readonly record struct TerritoryLimits(int MaxWidth, int MaxHeight, int? MinAttachmentTiles = null);

public static class TerritoryLimitsValidation
{
    public static (bool Ok, string? Message) ValidateLimits(TerritoryLimits limits)
    {
        bool Good(int n) => n is >= 1 and <= TerrainKinds.MaxTerritoryDimension;
        if (!Good(limits.MaxWidth) || !Good(limits.MaxHeight))
            return (false,
                $"maxWidth and maxHeight must be integers from 1 to {TerrainKinds.MaxTerritoryDimension}.");
        var min = limits.MinAttachmentTiles;
        if (min is not null && min < 1)
            return (false, "minAttachmentTiles must be a positive integer when set.");
        return (true, null);
    }

    public static (bool Ok, string? Message) ValidateLimits(JsonElement raw)
    {
        if (raw.ValueKind != JsonValueKind.Object)
            return (false, "limits must be an object.");
        if (!raw.TryGetProperty("maxWidth", out var w) || !w.TryGetInt32(out var maxWidth)
            || !raw.TryGetProperty("maxHeight", out var h) || !h.TryGetInt32(out var maxHeight))
            return (false, $"maxWidth and maxHeight must be integers from 1 to {TerrainKinds.MaxTerritoryDimension}.");
        int? minAttachment = null;
        if (raw.TryGetProperty("minAttachmentTiles", out var minEl) && minEl.TryGetInt32(out var minVal))
            minAttachment = minVal;
        return ValidateLimits(new TerritoryLimits(maxWidth, maxHeight, minAttachment));
    }
}