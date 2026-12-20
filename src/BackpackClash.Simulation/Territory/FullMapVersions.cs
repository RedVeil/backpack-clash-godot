namespace BackpackClash.Simulation.Territory;

public static class FullMapVersions
{
    public const string V1 = "full-map:v1";
    public const string V2 = "full-map:v2";

    public static bool IsFullMapVersion(string? value) => value is V1 or V2;

    public static bool ValidFullMapDimensions(int width, int height, int neutralWidth) =>
        width is > 0 and <= TerrainKinds.MaxTerritoryDimension
        && height is > 0 and <= TerrainKinds.MaxTerritoryDimension
        && neutralWidth is > 0 and <= TerrainKinds.MaxNeutralHalfWidth;
}