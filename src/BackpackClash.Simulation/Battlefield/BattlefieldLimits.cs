using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Battlefield;

public static class BattlefieldLimits
{
    public const int MaxWidth = 2 * TerrainKinds.MaxTerritoryDimension + 64;
    public const int MaxHeight = TerrainKinds.MaxTerritoryDimension;
}