using System.Collections.Immutable;
using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Terrain;

/// <summary>Runtime view of the six-kinds terrain property table (TypeScript <c>TerrainTable</c>).</summary>
public sealed class TerrainTableRuntime
{
    private readonly ImmutableDictionary<string, TerrainKindProperties> _kinds;

    public TerrainTableRuntime(ImmutableDictionary<string, TerrainKindProperties> kinds) =>
        _kinds = kinds;

    public TerrainKindProperties this[string kind] => _kinds[kind];

    public bool IsKnownKind(string? kind) => kind is not null && _kinds.ContainsKey(kind);

    public static TerrainTableRuntime FromConfig(ProceduralTerritoryConfig territory) =>
        new(territory.Terrain);

    public static TerrainTableRuntime Provisional { get; } = BuildProvisional();

    private static TerrainTableRuntime BuildProvisional()
    {
        static TerrainKindProperties Walkable(string kind, ConstructionRuleKind construction, TerrainRangedRule ranged,
            TerrainClearingRule clearing, double foodBonus = 0, double speed = 1) =>
            new(kind, construction,
                new TerrainMovementRule(false, speed),
                ranged, clearing, foodBonus);

        static TerrainKindProperties Blocked(string kind, TerrainRangedRule ranged) =>
            new(kind, ConstructionRuleKind.Blocked,
                new TerrainMovementRule(true, 0),
                ranged,
                new TerrainClearingRule(false, 0, null),
                0);

        var open = new TerrainRangedRule(false, false, false);
        var shut = new TerrainRangedRule(true, true, true);
        var noClear = new TerrainClearingRule(false, 0, null);
        var builder = ImmutableDictionary.CreateBuilder<string, TerrainKindProperties>(StringComparer.Ordinal);
        builder.Add("grass", Walkable("grass", ConstructionRuleKind.Allowed, open, noClear));
        builder.Add("forest", Walkable("forest", ConstructionRuleKind.RequiresClearing,
            new TerrainRangedRule(false, true, true),
            new TerrainClearingRule(true, 10, "grass"), speed: 0.5));
        builder.Add("rock", Blocked("rock", shut));
        builder.Add("water", Blocked("water", open));
        builder.Add("fertile", Walkable("fertile", ConstructionRuleKind.Allowed, open, noClear, foodBonus: 0.5));
        builder.Add("mineral", Walkable("mineral", ConstructionRuleKind.Allowed, open, noClear));
        return new TerrainTableRuntime(builder.ToImmutable());
    }

    public TerrainTableRuntime WithKind(string kind, TerrainKindProperties properties)
    {
        var builder = _kinds.ToBuilder();
        builder[kind] = properties;
        return new TerrainTableRuntime(builder.ToImmutable());
    }
}