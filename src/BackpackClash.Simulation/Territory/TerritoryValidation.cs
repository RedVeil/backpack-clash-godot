using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Territory;

/// <summary>Runtime territory checks aligned with <c>validateTerritory</c> for full-map cities.</summary>
public static class TerritoryValidation
{
    /// <summary>
    /// Returns whether the territory is a valid complete-map city for battle preparation:
    /// no parcels, valid encoding, ownership connectivity, limits, and configured dimensions.
    /// </summary>
    public static bool IsCompleteMapCityValid(
        TerritoryState territory,
        TerritoryLimitsConfig limits,
        FullMapTerritoryConfig expectedMap)
    {
        var map = territory.Map;
        if (map is null || territory.Parcels.Length > 0)
            return false;

        if (FullMapRuntime.FullMapIssue(map, territory.StartingTileCount) is not null)
            return false;

        if (map.Width != expectedMap.Width
            || map.Height != expectedMap.Height
            || map.NeutralWidth != expectedMap.NeutralWidth
            || map.Version != expectedMap.Version)
            return false;

        if (map.Width > limits.MaxWidth || map.Height > limits.MaxHeight)
            return false;

        return true;
    }
}