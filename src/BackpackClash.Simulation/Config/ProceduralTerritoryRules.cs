using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Config;

/// <summary>Prepares procedural territory slices the way <c>prepareTerritoryRules</c> does in TypeScript.</summary>
public static class ProceduralTerritoryRules
{
    public static PreparedProceduralTerritory Prepare(
        ProceduralTerritoryConfig procedural,
        IReadOnlyDictionary<string, BuildingDefinition> buildings)
    {
        var buildableTerrains = TerritoryRules.BuildableTerrainsFromTable(procedural.Terrain);
        var limits = procedural.Limits;
        var keep = buildings["keep"];
        var (hqW, hqH) = keep.Shape == BuildingShapeKind.Rect
            ? (keep.Footprint.W, keep.Footprint.H)
            : HeadquartersBounds(keep.Footprint);
        return new PreparedProceduralTerritory(procedural, procedural.Starting, buildableTerrains, limits, hqW, hqH);
    }

    private static (int W, int H) HeadquartersBounds(Footprint footprint)
    {
        var w = 0;
        var h = 0;
        foreach (var cell in footprint.Cells)
        {
            w = Math.Max(w, cell.X + 1);
            h = Math.Max(h, cell.Y + 1);
        }
        return (w, h);
    }
}

public sealed record PreparedProceduralTerritory(
    ProceduralTerritoryConfig Procedural,
    StartingTerritoryConfig Starting,
    IReadOnlyList<string> BuildableTerrains,
    TerritoryLimitsConfig Limits,
    int HeadquartersGrassWidth,
    int HeadquartersGrassHeight);