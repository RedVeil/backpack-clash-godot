namespace BackpackClash.Simulation.Territory;

public static class TerrainKinds
{
    public const int MaxCoordinate = 1 << 30;
    public const int MaxTerritoryDimension = 256;
    public const int MaxNeutralHalfWidth = 32;

    public static readonly IReadOnlyList<string> All =
    [
        "grass", "forest", "rock", "water", "fertile", "mineral",
    ];

    public static int IndexOf(string kind)
    {
        for (var i = 0; i < All.Count; i++)
            if (All[i] == kind) return i;
        return -1;
    }

    public static bool IsKind(string? kind) => kind is not null && IndexOf(kind) >= 0;
}