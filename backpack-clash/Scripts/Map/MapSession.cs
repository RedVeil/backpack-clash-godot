using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using RngAlgorithm = BackpackClash.Simulation.Rng.RngAlgorithm;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Map;

public sealed class MapSession
{
    public MapSession(
        string runSeed,
        GameConfigRoot config,
        PreparedProceduralTerritory prepared,
        ProceduralRunStartCity city)
    {
        RunSeed = runSeed;
        Config = config;
        Prepared = prepared;
        Territory = city.City.Territory;
        Buildings = city.City.Buildings;
        Map = city.City.Territory.Map ?? throw new InvalidOperationException("Run start city has no full map.");
    }

    public string RunSeed { get; }
    public GameConfigRoot Config { get; }
    public PreparedProceduralTerritory Prepared { get; }
    public TerritoryState Territory { get; }
    public IReadOnlyList<PlacedBuilding> Buildings { get; }
    public FullMap Map { get; }

    public int StartingTileCount => Territory.StartingTileCount;

    public int FrontierCount => TileLand.CountPurchaseFrontier(Map);

    public char OwnershipCodeAt(int x, int y)
    {
        if (x >= Map.Width) return '\0';
        return Map.Ownership[y * Map.Width + x];
    }

    public bool IsPurchaseFrontier(int x, int y) =>
        FullMapRuntime.IsPurchaseFrontier(Map, new GridCoord(x, y));

    public MapTile? TileAt(int x, int y) =>
        FullMapRuntime.MapTileAt(Map, new GridCoord(x, y));

    public static MapSession Generate(string repoRoot, string runSeed)
    {
        var manifest = GodotFixtureLoader.LoadManifest(repoRoot);
        var config = ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config"));
        var procedural = config.Config.Territory as TerritoryConfig.Procedural
                         ?? throw new InvalidOperationException("Development config must use procedural territory.");
        var prepared = ProceduralTerritoryRules.Prepare(procedural.Details, config.Config.Buildings);
        var city = ProceduralRunStart.CreateCity(config.Config, prepared, runSeed);
        return new MapSession(runSeed, config.Config, prepared, city);
    }

    public static string NormalizeSeedInput(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0) return Mulberry32Rng.DefaultRunSeed;
        if (trimmed.StartsWith(RngAlgorithm.Mulberry32V1, StringComparison.Ordinal)) return trimmed;
        if (uint.TryParse(trimmed, out var numeric))
            return Mulberry32Rng.FormatSeed(numeric);
        throw new FormatException($"Seed must be numeric or {RngAlgorithm.Mulberry32V1}:<number>.");
    }
}