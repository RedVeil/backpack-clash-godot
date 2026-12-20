using System.Text.Json;

namespace BackpackClash.Simulation.Config;

public static class TerritoryRules
{
    public const string StartingParcelId = "starting";
    public const string MarketParcelPlaceholderId = "market";

    public static IReadOnlyList<string> BuildableTerrains(JsonElement terrainTable)
    {
        var list = new List<string>();
        foreach (var kind in Territory.TerrainKinds.All)
        {
            if (terrainTable.TryGetProperty(kind, out var def)
                && def.TryGetProperty("construction", out var c)
                && c.GetString() == "allowed")
                list.Add(kind);
        }
        return list;
    }

    public static IReadOnlyList<string> BuildableTerrainsFromTable(
        IReadOnlyDictionary<string, TerrainKindProperties> terrain) =>
        Territory.TerrainKinds.All.Where(k =>
            terrain.TryGetValue(k, out var props)
            && props.Construction == ConstructionRuleKind.Allowed).ToList();
}