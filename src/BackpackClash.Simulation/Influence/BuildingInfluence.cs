using System.Collections.Immutable;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.Influence;

public sealed record Modifier(string SourceId, InfluenceDefinition Effect, bool Applied = true);
public sealed record ProductionValue(string TargetId, ProductionStat Stat, double Base, double Final,
    ImmutableArray<Modifier> Modifiers);

public sealed record InfluenceInspection(SpatialBuilding Focus, ImmutableArray<GridCoord> Area,
    ProductionValue? Incoming, ImmutableArray<ProductionValue> Outgoing);

/// <summary>Derived from one layout, never serialized. A candidate replaces its ID for this query only.</summary>
public sealed class BuildingInfluence
{
    private readonly GameConfigRoot _config;
    private readonly ILookup<string, InfluenceDefinition> _effects;
    private readonly Dictionary<string, ProductionValue> _values = new(StringComparer.Ordinal);
    public BuildingSpace Space { get; }

    public static BuildingInfluence ForCity(GameConfigRoot config, CityState city) =>
        new(config, new(city.Buildings.Select(b => SpatialBuilding.From(b, config))));

    public BuildingInfluence(GameConfigRoot config, BuildingSpace space)
    {
        _config = config;
        Space = space;
        _effects = config.Influences.ToLookup(e => e.Source);
        foreach (var target in space.Buildings)
            if (Resolve(target, Incoming(target)) is { } value)
                _values.Add(target.Id, value);
    }

    public ProductionValue? Value(string id) => _values.GetValueOrDefault(id);

    public InfluenceInspection Inspect(string id, int width, int height)
    {
        var focus = Space.Buildings.First(b => b.Id == id);
        return new(focus, Area(focus, width, height), Value(id),
            [.. Space.Buildings.Select(b => Value(b.Id)).OfType<ProductionValue>()
                .Where(v => v.Modifiers.Any(m => m.SourceId == id))]);
    }

    public InfluenceInspection Preview(SpatialBuilding candidate, int width, int height)
    {
        var outgoing = ImmutableArray.CreateBuilder<ProductionValue>();
        // Reuse static contacts, including suppressed alternatives. Drop the old location
        // before selecting winners, even when it also reached this target.
        foreach (var group in Outgoing(candidate).GroupBy(pair => pair.Target))
        {
            var others = Value(group.Key.Id)!.Modifiers.Where(m => m.SourceId != candidate.Id);
            outgoing.Add(Resolve(group.Key, others.Concat(group.Select(p => p.Modifier)))!);
        }
        return new(candidate, Area(candidate, width, height), Resolve(candidate, Incoming(candidate)),
            [.. outgoing.OrderBy(v => v.TargetId, StringComparer.Ordinal)]);
    }

    private ImmutableArray<GridCoord> Area(SpatialBuilding focus, int width, int height)
    {
        int range = _effects[focus.Kind].Select(e => e.Range).DefaultIfEmpty().Max();
        return range == 0 ? [] : BuildingSpace.AffectedCells(focus, range, width, height);
    }

    private IEnumerable<Modifier> Incoming(SpatialBuilding target)
    {
        foreach (var source in Space.Buildings)
        {
            if (source.Id == target.Id) continue;
            foreach (var e in _effects[source.Kind])
                if (Matches(e, target) && InRange(e, source, target))
                    yield return new(source.Id, e);
        }
    }

    private IEnumerable<(SpatialBuilding Target, Modifier Modifier)> Outgoing(SpatialBuilding source)
    {
        foreach (var e in _effects[source.Kind])
        foreach (var target in Space.Buildings)
            if (source.Id != target.Id && Matches(e, target) && InRange(e, source, target))
                yield return (target, new(source.Id, e));
    }

    private static bool Matches(InfluenceDefinition e, SpatialBuilding b) =>
        e.TargetKinds.Contains(b.Kind) || e.TargetCategories.Contains(b.Category);

    private static bool InRange(InfluenceDefinition e, SpatialBuilding a, SpatialBuilding b) =>
        e.Relationship == Relationship.Adjacent ? BuildingSpace.Adjacent(a, b) : BuildingSpace.Distance(a, b) <= e.Range;

    private ProductionValue? Resolve(SpatialBuilding target, IEnumerable<Modifier> contacts)
    {
        var spec = _config.Buildings[target.Kind];
        if (!spec.IsEco && !spec.IsMilitary) return null;
        var stat = spec.IsEco ? ProductionStat.GoldPulse : ProductionStat.SpawnCount;
        double basis = spec.GoldPulse ?? spec.SpawnCount ?? 1;
        if (_config.Influences.IsEmpty) return new(target.Id, stat, basis, basis, []);
        var ordered = contacts.OrderBy(m => m.Effect.Id, StringComparer.Ordinal)
            .ThenBy(m => m.SourceId, StringComparer.Ordinal).ToArray();
        if (ordered.Length == 0) return new(target.Id, stat, basis, basis, []);
        var strongest = ordered.Where(m => m.Effect.Stacking == Stacking.Strongest).MaxBy(m => m.Effect.Magnitude);
        var unique = new HashSet<string>(StringComparer.Ordinal);
        double value = basis;
        for (int i = 0; i < ordered.Length; i++)
        {
            var m = ordered[i];
            bool apply = m.Effect.Stacking switch
            {
                Stacking.Strongest => ReferenceEquals(m, strongest),
                Stacking.Unique => unique.Add(m.Effect.Id),
                _ => true
            };
            if (apply != m.Applied) ordered[i] = m with { Applied = apply };
            if (apply && m.Effect.Stacking != Stacking.Multiplicative) value += m.Effect.Magnitude;
        }
        foreach (var m in ordered)
            if (m.Effect.Stacking == Stacking.Multiplicative) value *= m.Effect.Magnitude;
        value = spec.IsEco ? Math.Min(value, ConfigLimits.Gold.Max)
            : Math.Clamp(Math.Floor(value), 1, ConfigLimits.SpawnCount.Max);
        return new(target.Id, stat, basis, value, [.. ordered]);
    }
}
