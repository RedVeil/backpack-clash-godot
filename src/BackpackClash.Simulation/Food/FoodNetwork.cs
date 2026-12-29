using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Food;

public sealed record FoodPreview(CommandPreview Quote, FoodAllocation Before, FoodAllocation? After);

/// <summary>One friendly city in local coordinates. Reflection preserves G13 distances.</summary>
public sealed class FoodNetwork
{
    private static readonly ConditionalWeakTable<GameConfigRoot, ConditionalWeakTable<CityState, FoodNetwork>> Cities = new();
    private static readonly ConditionalWeakTable<TerritoryState, OccupancyIndex> Terrain = new();
    private static readonly ConditionalWeakTable<RunState, PreviewCache> Previews = new();

    private sealed class PreviewCache
    {
        internal readonly Dictionary<GameplayCommand, FoodPreview> Quotes = [];
        internal readonly List<FoodNetwork> Networks = [];
    }

    private static readonly FoodNetwork Empty = new([], [], []);

    public ImmutableArray<FoodProducer> Producers { get; }
    public ImmutableArray<FoodConsumer> Consumers { get; }
    public ImmutableArray<FoodLink> Eligible { get; }
    public FoodAllocation Allocation { get; }

    private FoodNetwork(ImmutableArray<FoodProducer> producers, ImmutableArray<FoodConsumer> consumers,
        ImmutableArray<FoodLink> eligible)
    {
        Producers = producers;
        Consumers = consumers;
        Eligible = eligible;
        Allocation = FoodAllocator.Solve(producers, consumers, eligible);
    }

    public static FoodNetwork ForCity(GameConfigRoot config, CityState city) =>
        config.Food == null ? Empty : Cities.GetValue(config, _ => new()).GetValue(city, c => Build(config, c));

    internal static void PrepareClone(GameConfigRoot config, CityState source, CityState clone)
    {
        if (config.Food != null)
            Cities.GetValue(config, _ => new()).Add(clone, ForCity(config, source));
    }

    private static FoodNetwork Build(GameConfigRoot config, CityState city, PreviewCache? cache = null)
    {
        if (config.Food is not { } rules) return Empty;
        var table = TerrainTableRuntime.FromConfig(((TerritoryConfig.Procedural)config.Territory!).Details);
        var support = config.IsClash ? new PrototypeA.SupportMap(config, city) : null;
        var sources = ImmutableArray.CreateBuilder<FoodProducer>();
        var targets = ImmutableArray.CreateBuilder<FoodConsumer>();
        var spatial = new List<SpatialBuilding>();
        OccupancyIndex? index = null;
        foreach (var b in city.Buildings)
        {
            if (rules.Producers.TryGetValue(b.Kind, out var producer))
            {
                index ??= Terrain.GetValue(city.Territory, TerritoryParcelGeometry.BuildOccupancyIndex);
                var profile = TerrainFootprint.FootprintProfile(index, [.. b.Cells.Select(c => new Coord(c.X, c.Y))]);
                sources.Add(new(b.Id, Math.Max(0, producer.Capacity + (support?[b.Id].Food ?? 0)),
                    config.IsArmies && PrototypeA.SupportMap.Family(config, b.Kind) != "farm" ? 0 : TerrainFootprint.FoodProductionBonus(table, profile), producer.Range + (support?[b.Id].Delivery ?? 0)));
            }
            else if (rules.Demands.TryGetValue(b.Kind, out var demand))
                targets.Add(new(b.Id, support == null ? demand : Math.Max(1, demand - support[b.Id].Relief -
                    (support[b.Id].Has(PrototypeA.Gear.Rations) ? 2 : 0)), b.Priority));
            else continue;
            spatial.Add(SpatialBuilding.From(b, config));
        }

        var space = new BuildingSpace(spatial);
        var links = ImmutableArray.CreateBuilder<FoodLink>();
        foreach (var target in space.Buildings.Where(b => rules.Demands.ContainsKey(b.Kind)))
        foreach (var source in space.Affecting(target, b => rules.Producers.GetValueOrDefault(b.Kind)?.Range + (support?[b.Id].Delivery ?? 0)))
            links.Add(new(source.Id, target.Id));
        // Different positions can induce exactly the same capacitated graph.
        if (cache != null)
            foreach (var prior in cache.Networks)
                if (sources.SequenceEqual(prior.Producers) && targets.SequenceEqual(prior.Consumers)
                    && links.SequenceEqual(prior.Eligible)) return prior;
        var network = new FoodNetwork(sources.ToImmutable(), targets.ToImmutable(), links.ToImmutable());
        cache?.Networks.Add(network);
        return network;
    }

    // Death cannot create spatial contacts. Remove the entire batch before resolving once.
    internal FoodNetwork Without(IReadOnlySet<string> dead)
    {
        if (!dead.Any(id => Allocation.Producers.ContainsKey(id) || Allocation.Consumers.ContainsKey(id))) return this;
        return new([.. Producers.Where(p => !dead.Contains(p.Id))], [.. Consumers.Where(c => !dead.Contains(c.Id))],
            [.. Eligible.Where(e => !dead.Contains(e.Producer) && !dead.Contains(e.Consumer))]);
    }

    public static FoodPreview Preview(RunState run, GameplayCommand command)
    {
        // Restrict execution to immutable build transformations. Never claim a phase transition.
        if (command is not (PlaceBuildingCommand or MoveBuildingCommand or UpgradeBuildingCommand or SetFoodPriorityCommand or SellBuildingCommand or AssignItem))
            throw new ArgumentException("Expected placement, move/rotation, upgrade, sale or food priority.", nameof(command));
        var cache = Previews.GetValue(run, _ => new());
        lock (cache)
        {
            if (cache.Quotes.TryGetValue(command, out var cached)) return cached;
            var current = ForCity(run.Config, run.City);
            if (cache.Quotes.Count >= 128)
            {
                cache.Quotes.Clear();
                cache.Networks.Clear();
            }
            if (cache.Networks.Count == 0) cache.Networks.Add(current);
            FoodPreview result = GameplayCommands.Execute(run, command) switch
            {
                CommandResult.Success ok => new(ok.Preview, current.Allocation, Build(run.Config, ok.Run.City, cache).Allocation),
                CommandResult.Rejection error => new(error.Preview, current.Allocation, null),
                _ => throw new InvalidOperationException()
            };
            if (result.Quote.Footprint is { } cells)
                result = result with { Quote = result.Quote with { Footprint = cells.ToImmutableArray() } };
            return cache.Quotes[command] = result;
        }
    }
}
