using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Migration;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Snapshot;

public sealed record SnapshotRules(int Schema, string Config, string Simulation, string Combat, string Map)
{
    private static readonly ConditionalWeakTable<GameConfigRoot, SnapshotRules> Cache = new();

    public static SnapshotRules For(GameConfigRoot config) => Cache.GetValue(config, c =>
    {
        var territory = ((TerritoryConfig.Procedural)c.Territory!).Details;
        var version = territory.Battlefield.CombatRules switch
        {
            PrototypeA.ArmyCatalogue.Version => ":prototype-a3-replay-v1",
            PrototypeA.ClashRules.Buildcraft => ":prototype-a2-replay-v1",
            PrototypeA.ClashRules.Version => ":prototype-a-replay-v1",
            BattlefieldRulesValidation.SandMovementCombatRulesV5 => ":godot-deployment-v1",
            _ when c.Food == null => ":godot-g10-v1",
            BattlefieldRulesValidation.SandMovementCombatRulesV4 => ":godot-g14b-v1",
            _ => ":godot-g14-v1",
        };
        var simulation = MigrationReference.RulesVersion + version;
        return new(1, Fingerprint.BalanceConfigFingerprint(c.Body), simulation,
            territory.Battlefield.CombatRules, territory.FullMap.Version);
    });
}

public sealed record SnapshotBuilding(string Id, string Kind, int X, int Y, int Rotation, bool Scarred, bool Locked,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] FoodPriority Priority = FoodPriority.Normal);

/// <summary>Only the committed city determines identity. Placement order controls G09 pulse order.</summary>
public sealed record CitySnapshot(SnapshotRules Rules, double Gold, int NextId, int StartingTileCount,
    FullMap Map, ImmutableArray<SnapshotBuilding> Buildings)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PrototypeA.Loadout? Kit { get; init; }

    public static CitySnapshot Capture(CityState city, SnapshotRules rules) =>
        new(rules, city.Gold, city.NextId, city.Territory.StartingTileCount,
            city.Territory.Map ?? throw new SnapshotValidationException("A full map is required."),
            [.. city.Buildings.Select(b => new SnapshotBuilding(b.Id, b.Kind, b.X, b.Y, b.Rot, b.Scarred, b.Locked, b.Priority))]) { Kit = city.Kit };

    public string ContentId() => Fingerprint.ContentFingerprint(JsonSerializer.SerializeToElement(this));

    public string LayoutId() => Sha256Hex.Hash(CanonicalJson.Encode(new
    {
        Map.Terrain, Map.Ownership, Map.Width, Map.Height,
        Buildings = Buildings.Select(b => new { b.Kind, b.X, b.Y, b.Rotation }).OrderBy(b => b.Y).ThenBy(b => b.X)
            .ThenBy(b => b.Kind, StringComparer.Ordinal).ThenBy(b => b.Rotation),
    }));
}

public static class SnapshotJson
{
    public static string Write<T>(T value) => CanonicalJson.Encode(value);

    // V1 writes canonical JSON only. This also rejects duplicate, extra and missing fields.
    public static T Read<T>(string text) where T : class
    {
        var result = JsonSerializer.Deserialize<T>(text);
        if (result is null || Write(result) != text)
            throw new SnapshotValidationException("Malformed or noncanonical snapshot record.");
        return result;
    }
}

public static class SnapshotReconstruction
{
    public static CityState Restore(CitySnapshot snapshot, GameConfigRoot config, PreparedProceduralTerritory prepared) =>
        Restore(snapshot, config, prepared, buildPhase: false);

    internal static CityState Restore(CitySnapshot snapshot, GameConfigRoot config, PreparedProceduralTerritory prepared, bool buildPhase)
    {
        if (snapshot.Rules != SnapshotRules.For(config)
            || !CombatRulesFeatures.Supported(snapshot.Rules.Combat))
            throw new SnapshotValidationException("Incompatible snapshot rules.");
        if (!ValidGold(snapshot.Gold) || snapshot.Buildings.IsDefaultOrEmpty
            || snapshot.NextId <= snapshot.Buildings.Length)
            throw new SnapshotValidationException("Invalid resources or building sequence.");

        var map = snapshot.Map;
        var territory = new TerritoryState(snapshot.StartingTileCount, [], map);
        if (map is not { Terrain: not null, Ownership: not null, Seed: not null }
            || !TerritoryValidation.IsCompleteMapCityValid(territory, prepared.Limits, prepared.Procedural.FullMap)
            || snapshot.Buildings.Length > map.Width * map.Height
            || prepared.Starting.TileRange is { } range &&
                (snapshot.StartingTileCount < range.Min || snapshot.StartingTileCount > range.Max))
            throw new SnapshotValidationException("Invalid city territory.");

        var buildings = new List<PlacedBuilding>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in snapshot.Buildings)
        {
            if (b is null || string.IsNullOrWhiteSpace(b.Id) || b.Id.Length > 200 || b.Id.Any(char.IsControl)
                || !ids.Add(b.Id) || b.Kind is null || !config.Buildings.TryGetValue(b.Kind, out var spec)
                || b.Rotation is < 0 or > 3 || b.X < 0 || b.X >= map.Width || b.Y < 0 || b.Y >= map.Height
                || !Enum.IsDefined(b.Priority) || b.Priority != FoodPriority.Normal && (config.Food == null || !spec.IsMilitary)
                || !buildPhase && !b.Locked || b.Scarred && !spec.Scars)
                throw new SnapshotValidationException("Invalid city building.");
            var placed = PlacedBuilding.Make(config, b.Kind, b.Id, b.X, b.Y, b.Rotation,
                scarred: b.Scarred, locked: b.Locked, priority: b.Priority);
            if (PlacementRuntime.FootprintIssueCells(buildings, territory, b.Kind, placed.Cells, prepared, config) is { } issue)
                throw new SnapshotValidationException($"{b.Id} — {issue}");
            buildings.Add(placed);
        }
        if (buildings.Count(b => BuildingCatalog.IsHeadquartersKind(b.Kind)) != 1)
            throw new SnapshotValidationException("The city needs exactly one headquarters.");
        var city = new CityState(snapshot.Gold, buildings, snapshot.NextId, territory) { Kit = snapshot.Kit };
        if (config.IsBuildcraft != (city.Kit != null) || config.IsBuildcraft && !PrototypeA.SectorLand.Valid(map))
            throw new SnapshotValidationException("Invalid equipment rules or sectors.");
        city.Kit?.Validate(config, city);
        FoodNetwork.ForCity(config, city);
        if (buildPhase) return city; // G06 permits temporary blocked outputs until commitment.
        foreach (var b in buildings.Where(b => BuildingCatalog.IsMilitaryKind(config, b.Kind)))
            if (BuildingFacing.FacingIssue(city, b, b.Facing, prepared, config) is { } issue)
                throw new SnapshotValidationException($"{b.Id} output — {issue}");
        return city;
    }

    internal static bool ValidGold(double gold) => double.IsFinite(gold) && gold >= 0 && gold <= ConfigLimits.Gold.Max;
}
