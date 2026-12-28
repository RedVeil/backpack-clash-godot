using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.PrototypeA;

public sealed record BuildingOutput(PlacedBuilding Site, Support Bonus, double WaveSeconds,
    double Damage, double GoldPulse, ProducerSupply? Producer, ConsumerSupply? Consumer);

/// <summary>Planning projection for the initial, intact city. Later losses change these estimates live.</summary>
public sealed class CityReadout
{
    public SupportMap Support { get; }
    public FoodAllocation Food { get; }
    public Dictionary<string, BuildingOutput> Buildings { get; } = [];

    public CityReadout(RunState run)
    {
        var config = run.Config;
        Support = new(config, run.City);
        Food = FoodNetwork.ForCity(config, run.City).Allocation;
        foreach (var b in run.City.Buildings)
        {
            var spec = config.Buildings[b.Kind];
            var bonus = Support[b.Id];
            var consumer = Food.Consumers.GetValueOrDefault(b.Id);
            var speed = ClashRules.ProductionRate(config, bonus, consumer?.ProductionSpeed ?? 1, b.Scarred);
            var pulse = (spec.GoldPulse ?? 0) + bonus.Gold;
            double seconds = speed == 0 ? double.PositiveInfinity : (spec.Interval ?? 0) / speed;
            var damage = spec.Spawns == null ? bonus.TowerDamage(spec, b.Scarred, config.ScarYield) : config.Units[spec.Spawns].Damage * bonus.Attack * bonus.UnitHit;
            Buildings[b.Id] = new(b, bonus, seconds, damage, pulse, Food.Producers.GetValueOrDefault(b.Id), consumer);
        }
    }

    public IEnumerable<(string Id, BuildingOutput? Before, BuildingOutput? After)> Changes(CityReadout next)
    {
        foreach (string id in Buildings.Keys.Union(next.Buildings.Keys))
        {
            var a = Buildings.GetValueOrDefault(id);
            var b = next.Buildings.GetValueOrDefault(id);
            if (a == null || b == null || a.Site != b.Site || a.Bonus != b.Bonus ||
                a.Consumer?.Received != b.Consumer?.Received || a.Producer?.Allocated != b.Producer?.Allocated ||
                !(a.Consumer?.Suppliers ?? []).SequenceEqual(b.Consumer?.Suppliers ?? []) ||
                !(a.Producer?.Supplied ?? []).SequenceEqual(b.Producer?.Supplied ?? []))
                yield return (id, a, b);
        }
    }
}
