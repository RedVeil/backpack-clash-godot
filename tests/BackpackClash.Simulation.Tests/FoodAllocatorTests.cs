using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public class FoodAllocatorTests
{
    [Theory]
    [InlineData(4, 4, 3, 3)]
    [InlineData(3, 6, 2, 4)]
    [InlineData(0, 4, 0, 4)]
    public void ProportionalService(int x, int y, int first, int second)
    {
        var result = FoodAllocator.Solve([new("A", 6)], [new("X", x), new("Y", y)],
            [new("A", "X"), new("A", "Y"), new("A", "X")]);
        Assert.Equal(2, result.Transfers.Length);
        Assert.Equal(first, result.Consumers["X"].Received);
        Assert.Equal(second, result.Consumers["Y"].Received);
        Assert.Equal(x == 0 ? 1 : second / (double)y, result.Consumers["X"].ProductionSpeed);
        Assert.Equal(6 - first - second, result.Summary.Unused);
    }

    [Theory]
    [InlineData(FoodPriority.Normal)]
    [InlineData(FoodPriority.High)]
    public void ReroutesFlexibleConsumerToPreserveRestrictedOne(FoodPriority priority)
    {
        var result = FoodAllocator.Solve([new("A", 4), new("B", 4)],
            [new("X", 4, priority), new("Y", 4)], [new("A", "X"), new("B", "X"), new("A", "Y")]);
        Assert.Equal(4, Assert.Single(result.Producers["A"].Supplied).Amount);
        Assert.Equal("Y", Assert.Single(result.Producers["A"].Supplied).Link.Consumer);
        Assert.Equal("X", Assert.Single(result.Producers["B"].Supplied).Link.Consumer);
        Assert.Equal(0, result.Summary.Unsatisfied);
    }

    [Fact]
    public void StrictTiersAndDisconnectedSurplus()
    {
        var result = FoodAllocator.Solve([new("A", 6), new("B", 12), new("C", 0)],
            [new("H", 4, FoodPriority.High), new("N", 4), new("L", 4, FoodPriority.Low),
                new("remote", 3), new("isolated", 2), new("empty", 2)],
            [new("A", "N"), new("A", "H"), new("A", "L"), new("B", "remote"), new("C", "empty")]);
        Assert.Equal(4, result.Consumers["H"].Received);
        Assert.Equal(2, result.Consumers["N"].Received);
        Assert.Equal(0, result.Consumers["L"].Received);
        Assert.Equal(0, result.Consumers["isolated"].ProductionSpeed);
        Assert.Equal(new FoodSummary(18, 9, 19, 9, 10, 1, 3), result.Summary);
    }

    [Fact]
    public void TightSubsetsCanIncludeAlreadySatisfiedHigherTiers()
    {
        FoodProducer[] p = [new("a", 5), new("b", 3), new("c", 5)];
        FoodConsumer[] c = [new("x", 4, FoodPriority.High), new("y", 3), new("z", 6), new("w", 6)];
        FoodLink[] links = [new("a", "x"), new("b", "x"), new("a", "y"), new("b", "z"), new("c", "w"), new("b", "w")];
        var result = FoodAllocator.Solve(p, c, links);
        Assert.Equal(4d / 9, result.Consumers["y"].Satisfaction, 12);
        Assert.Equal(4d / 9, result.Consumers["z"].Satisfaction, 12);
        Assert.Equal(5d / 6, result.Consumers["w"].Satisfaction, 12);
        Assert.Equal(result.Transfers.ToArray(), FoodAllocator.Solve(p.Reverse(), c.Reverse(), links.Reverse()).Transfers.ToArray());
    }

    [Fact]
    public void RandomNetworksMatchAllSubsetConstraints()
    {
        var random = new Random(14014);
        for (int trial = 0; trial < 500; trial++)
        {
            var p = Enumerable.Range(0, random.Next(6)).Select(i => new FoodProducer($"p{i}", random.Next(17) / 2d)).ToArray();
            var c = Enumerable.Range(0, random.Next(1, 8)).Select(i =>
                new FoodConsumer($"c{i}", random.Next(9), (FoodPriority)random.Next(3))).ToArray();
            var links = (from a in p from b in c where random.Next(2) == 1 select new FoodLink(a.Id, b.Id)).ToArray();
            var result = FoodAllocator.Solve(p, c, links);
            var expected = Exhaustive(p, c, links);
            Assert.All(result.Transfers, t => Assert.True(double.IsFinite(t.Amount) && t.Amount >= 0));
            foreach (var source in result.Producers.Values)
            {
                Assert.InRange(source.Allocated, 0, source.Source.Effective);
                Assert.Equal(source.Allocated, source.Supplied.Sum(t => t.Amount), 10);
            }
            foreach (var target in result.Consumers.Values)
            {
                Assert.InRange(target.Received, 0, target.Consumer.Demand);
                Assert.Equal(expected[target.Consumer.Id], target.Received, 10);
                Assert.Equal(target.Received, target.Suppliers.Sum(t => t.Amount), 10);
            }
            random.Shuffle(p);
            random.Shuffle(c);
            random.Shuffle(links);
            Assert.Equal(result.Transfers.ToArray(), FoodAllocator.Solve(p, c, links).Transfers.ToArray());
        }
    }

    // Fractional Hall condition: every subset's receipts must fit the union of its neighbors.
    // Enumerate all inequalities directly, raising one tier until any constraint binds.
    private static Dictionary<string, double> Exhaustive(FoodProducer[] p, FoodConsumer[] c, FoodLink[] edges)
    {
        var subsets = Enumerable.Range(1, (1 << c.Length) - 1).Select(mask =>
        {
            var members = c.Where((_, i) => (mask & (1 << i)) != 0).ToArray();
            var capacity = p.Where(a => members.Any(b => edges.Contains(new(a.Id, b.Id)))).Sum(a => a.Capacity);
            return (members, capacity);
        }).ToArray();
        var result = c.ToDictionary(b => b.Id, _ => 0d);
        foreach (var tier in new[] { FoodPriority.High, FoodPriority.Normal, FoodPriority.Low })
        {
            var active = c.Where(b => b.Priority == tier && b.Demand > 0).ToHashSet();
            while (active.Count > 0)
            {
                double ratio = 1;
                FoodConsumer[] bound = [.. active];
                foreach (var (members, capacity) in subsets)
                {
                    var weight = members.Where(active.Contains).Sum(b => b.Demand);
                    if (weight == 0) continue;
                    var limit = (capacity - members.Sum(b => result[b.Id])) / weight;
                    if (limit >= ratio) continue;
                    ratio = limit;
                    bound = members;
                }
                foreach (var b in bound)
                    if (active.Remove(b)) result[b.Id] = b.Demand * ratio;
            }
        }
        return result;
    }

    [Fact]
    public void RejectsInvalidInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FoodAllocator.Solve([new("a", double.NaN)], [], []));
        Assert.Throws<ArgumentOutOfRangeException>(() => FoodAllocator.Solve([], [new("x", -1)], []));
        Assert.Throws<ArgumentException>(() => FoodAllocator.Solve([], [], [new("a", "x")]));
    }
}
