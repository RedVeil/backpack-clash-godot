using System.Diagnostics;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;
using Xunit.Abstractions;

namespace BackpackClash.Simulation.Tests;

public class FoodBenchmarkTests(ITestOutputHelper output)
{
    [Fact]
    public void MeasureFoodWorkloads()
    {
        var run = FoodIntegrationTests.Start();
        var config = run.Config;
        var early = ((CommandResult.Success)GameplayCommands.Execute(run, new PlaceBuildingCommand("barracks", 7, 3, 2))).Run;
        early = ((CommandResult.Success)GameplayCommands.Execute(early, new PlaceBuildingCommand("farm", 4, 4))).Run;
        var map = run.City.Territory.Map!;
        // Synthetic fully owned grass grid, 3x4 slots. Only occupied cells affect food.
        var grass = map with
        {
            Terrain = new string(TerrainKinds.MapCodeFor("grass"), map.Terrain.Length),
            Ownership = new string('1', map.Ownership.Length)
        };
        var buildings = new List<PlacedBuilding>();
        for (int y = 0; y < 5; y++)
        for (int x = 0; x < 7; x++)
        {
            string kind = (x + y) % 3 == 0 ? "farm" : "archery";
            buildings.Add(PlacedBuilding.Make(config, kind, $"{x}-{y}", x * 3, y * 4, 0));
        }
        var dense = run.City with { Buildings = buildings, Territory = run.City.Territory with { Map = grass } };
        var network = FoodNetwork.ForCity(config, dense);
        Assert.Equal(35, network.Producers.Length + network.Consumers.Length);
        Assert.Equal(4, FoodNetwork.ForCity(config, early.City).Allocation.Summary.Allocated);
        var dead = new HashSet<string> { "0-0", "1-0" };
        Assert.Equal(network.Producers.Length - 1, network.Without(dead).Producers.Length);
        var p = Enumerable.Range(0, 24).Select(i => new FoodProducer($"p{i}", 6)).ToArray();
        var c = Enumerable.Range(0, 48).Select(i => new FoodConsumer($"c{i}", 4 + i % 3)).ToArray();
        var edges = (from a in p from b in c select new FoodLink(a.Id, b.Id)).ToArray();
        var previews = buildings.Where(b => b.Kind == "farm").Select(b => new PlaceBuildingCommand("farm", b.X, b.Y)).ToArray();
        var planning = run with { City = dense with { Buildings = buildings.Where(b => b.Kind != "farm").ToArray() } };
        Assert.Equal(12, previews.Length);
        foreach (var cmd in previews) Assert.True(FoodNetwork.Preview(planning, cmd).Quote.Legal);
        Measure("Early city", 200, _ => FoodNetwork.ForCity(config, early.City with { }));
        Measure($"Dense city ({network.Eligible.Length} links)", 100, _ => FoodNetwork.ForCity(config, dense with { }));
        Measure("Complete 24 x 48", 30, _ => FoodAllocator.Solve(p, c, edges));
        Measure("Fresh previews", 200, i => FoodNetwork.Preview(planning with { }, previews[i % previews.Length]));
        Measure("Cached previews", 2000, i => FoodNetwork.Preview(planning, previews[i % previews.Length]));
        Measure("Two deaths", 100, _ => network.Without(dead));
    }

    private void Measure(string name, int count, Action<int> operation)
    {
        var samples = new List<double>();
        for (int iteration = -2; iteration < 7; iteration++)
        {
            var timer = Stopwatch.StartNew();
            for (int i = 0; i < count; i++) operation(i);
            timer.Stop();
            if (iteration >= 0) samples.Add(timer.Elapsed.TotalMicroseconds / count);
        }
        output.WriteLine($"{name} ({count} per sample) {samples.Order().ElementAt(3):F3} us/op");
    }
}
