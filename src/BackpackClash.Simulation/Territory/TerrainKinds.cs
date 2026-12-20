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

    public static bool TryFromMapCode(char code, out string kind)
    {
        var idx = code - '0';
        if (idx >= 0 && idx < All.Count)
        {
            kind = All[idx];
            return true;
        }
        kind = "";
        return false;
    }

    public static char MapCodeFor(string kind)
    {
        var idx = IndexOf(kind);
        if (idx < 0) throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a terrain kind.");
        return (char)('0' + idx);
    }
}