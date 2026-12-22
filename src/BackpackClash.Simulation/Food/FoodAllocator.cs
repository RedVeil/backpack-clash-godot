using System.Collections.Immutable;
using System.Numerics;
using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Food;

public sealed record FoodProducer(string Id, double Capacity, double TerrainBonus = 0, int Range = 0)
{
    public double Effective => Capacity * (1 + TerrainBonus);
}

public sealed record FoodConsumer(string Id, double Demand, FoodPriority Priority = FoodPriority.Normal);
public sealed record FoodLink(string Producer, string Consumer);
public sealed record FoodTransfer(FoodLink Link, double Amount);
public sealed record ProducerSupply(FoodProducer Source, double Allocated, ImmutableArray<FoodTransfer> Supplied)
{
    public double Remaining => Math.Max(0, Source.Effective - Allocated);
}

public sealed record ConsumerSupply(FoodConsumer Consumer, double Received, ImmutableArray<FoodTransfer> Suppliers)
{
    public double Satisfaction => Consumer.Demand == 0 ? 1 : Math.Min(1, Received / Consumer.Demand);
    public double ProductionSpeed => Satisfaction;
    public double Unsatisfied => Math.Max(0, Consumer.Demand - Received);
}

public sealed record FoodSummary(double Available, double Allocated, double Demand, double Unused,
    double Unsatisfied, int Partial, int Unsupplied);

public sealed record FoodAllocation(ImmutableSortedDictionary<string, ProducerSupply> Producers,
    ImmutableSortedDictionary<string, ConsumerSupply> Consumers, ImmutableArray<FoodTransfer> Transfers,
    FoodSummary Summary);

/// <summary>Lexicographic max-min satisfaction. Only tight cuts permanently bind a producer.</summary>
public static class FoodAllocator
{
    // A binary64 number >= 2^-30 has at most 82 fractional bits. Scaling by a power
    // of two preserves every input bit, even for recurring terrain proportions.
    private const int FractionBits = 82;

    private static BigInteger Units(double amount)
    {
        if (!double.IsFinite(amount) || amount < 0 || amount > 1e18 || amount is > 0 and < 1e-9)
            throw new ArgumentOutOfRangeException(nameof(amount));
        return new BigInteger(Math.ScaleB(amount, FractionBits));
    }

    public static FoodAllocation Solve(IEnumerable<FoodProducer> producers, IEnumerable<FoodConsumer> consumers,
        IEnumerable<FoodLink> eligible)
    {
        var sources = producers.OrderBy(p => p.Id, StringComparer.Ordinal).ToArray();
        var targets = consumers.OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
        var links = eligible.Distinct().OrderBy(e => e.Producer, StringComparer.Ordinal)
            .ThenBy(e => e.Consumer, StringComparer.Ordinal).ToArray();
        var sourceIndex = sources.Select((p, i) => (p.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var targetIndex = targets.Select((c, i) => (c.Id, i)).ToDictionary(x => x.Id, x => x.i);
        if (targets.Any(c => !Enum.IsDefined(c.Priority)) || sources.Any(p => p.Capacity < 0 || p.TerrainBonus < 0)
            || links.Any(e => !sourceIndex.ContainsKey(e.Producer) || !targetIndex.ContainsKey(e.Consumer)))
            throw new ArgumentException("Invalid priority, producer or supply link.");

        var capacity = sources.Select(p => Units(p.Effective)).ToArray();
        var demand = targets.Select(c => Units(c.Demand)).ToArray();
        var edges = links.Select(e => (P: sourceIndex[e.Producer], C: targetIndex[e.Consumer])).ToArray();
        var amounts = new double[links.Length];
        var received = new double[targets.Length];
        Allocate(targets, capacity, demand, edges, amounts, received);

        var transfers = links.Select((link, k) => new FoodTransfer(link, amounts[k])).ToImmutableArray();
        var positive = transfers.Where(t => t.Amount > 0);
        var outgoing = positive.ToLookup(t => t.Link.Producer);
        var incoming = positive.ToLookup(t => t.Link.Consumer);
        var supply = sources.ToImmutableSortedDictionary(p => p.Id, p => new ProducerSupply(p,
            Math.Min(p.Effective, outgoing[p.Id].Sum(t => t.Amount)), [.. outgoing[p.Id]]), StringComparer.Ordinal);
        var service = targets.ToImmutableSortedDictionary(c => c.Id, c => new ConsumerSupply(c,
            Math.Min(c.Demand, received[targetIndex[c.Id]]), [.. incoming[c.Id]]), StringComparer.Ordinal);
        return new(supply, service, transfers, new(sources.Sum(p => p.Effective), received.Sum(),
            targets.Sum(c => c.Demand), supply.Values.Sum(p => p.Remaining), service.Values.Sum(c => c.Unsatisfied),
            service.Values.Count(c => c.Satisfaction is > 0 and < 1), service.Values.Count(c => c.Satisfaction == 0)));
    }

    private static void Allocate(FoodConsumer[] targets, BigInteger[] capacity, BigInteger[] demand,
        (int P, int C)[] edges, double[] amounts, double[] received)
    {
        int offset = targets.Length, start = offset + capacity.Length, end = start + 1;
        var available = capacity.Select(n => n > 0).ToArray();
        var fixedDemand = new bool[targets.Length];

        foreach (var tier in new[] { FoodPriority.High, FoodPriority.Normal, FoodPriority.Low })
        {
            var active = targets.Select(c => c.Priority == tier && c.Demand > 0).ToArray();
            while (active.Contains(true))
            {
                // Start at full service. Each deficient cut gives a strictly lower candidate
                // ratio for a nested subset. Keep higher-tier totals, never their route.
                BigInteger numerator = 1, denominator = 1;
                bool[]? tight = null;
                for (int attempt = 0; ; attempt++)
                {
                    if (attempt > targets.Length) throw new InvalidOperationException("Non-decreasing food cut.");
                    var (flow, routes, requested) = BuildFlow(active, numerator, denominator);
                    if (flow.Send(start, end, requested) != requested)
                    {
                        tight = flow.Reachable();
                        (numerator, denominator) = CutRatio(tight, active);
                        continue;
                    }

                    // Keep the entire feasible routing, including prior tiers outside this cut.
                    // Further passes can replace every route except those in exhausted neighborhoods.
                    double Amount(BigInteger n) => Math.ScaleB((double)n / (double)denominator, -FractionBits);
                    for (int k = 0; k < edges.Length; k++)
                        if (routes[k] is { } arc) amounts[k] = Amount(arc.Reverse.Left);
                    if (tight != null)
                        for (int j = 0; j < capacity.Length; j++)
                            if (tight[offset + j]) available[j] = false;
                    for (int i = 0; i < targets.Length; i++)
                    {
                        if (tight != null && !tight[i]) continue;
                        if (!active[i] && !fixedDemand[i]) continue;
                        received[i] = active[i] && tight != null ? Amount(demand[i] * numerator) : targets[i].Demand;
                        fixedDemand[i] = tight == null;
                        active[i] = false;
                    }
                    break;
                }
            }
        }

        (Flow, Arc?[], BigInteger) BuildFlow(bool[] active, BigInteger numerator, BigInteger denominator)
        {
            var flow = new Flow(end + 1);
            BigInteger requested = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                if (!active[i] && !fixedDemand[i]) continue;
                var need = demand[i] * (active[i] ? numerator : denominator);
                flow.Add(start, i, need);
                requested += need;
            }
            for (int j = 0; j < capacity.Length; j++)
                if (available[j]) flow.Add(offset + j, end, capacity[j] * denominator);
            var routes = new Arc?[edges.Length];
            for (int k = 0; k < edges.Length; k++)
            {
                var (p, c) = edges[k];
                if (available[p] && (active[c] || fixedDemand[c]))
                    routes[k] = flow.Add(c, offset + p, requested + 1);
            }
            return (flow, routes, requested);
        }

        // Flexible consumers in the cut share what remains after reserving fixed totals.
        (BigInteger, BigInteger) CutRatio(bool[] tight, bool[] active)
        {
            BigInteger numerator = 0, denominator = 0;
            for (int j = 0; j < capacity.Length; j++)
                if (tight[offset + j]) numerator += capacity[j];
            for (int i = 0; i < targets.Length; i++)
            {
                if (!tight[i]) continue;
                if (active[i]) denominator += demand[i];
                else numerator -= demand[i];
            }
            return (numerator, denominator);
        }
    }

    private sealed class Arc(int to, BigInteger left)
    {
        internal readonly int To = to;
        internal BigInteger Left = left;
        internal Arc Reverse = null!;
    }

    // Dinic blocking flows. The final unsuccessful BFS is the source side of the minimum cut.
    private sealed class Flow(int size)
    {
        private readonly List<Arc>[] _adj = Enumerable.Range(0, size).Select(_ => new List<Arc>()).ToArray();
        private readonly int[] _level = new int[size], _next = new int[size];

        internal Arc Add(int from, int to, BigInteger capacity)
        {
            var arc = new Arc(to, capacity);
            arc.Reverse = new(from, 0) { Reverse = arc };
            _adj[from].Add(arc);
            _adj[to].Add(arc.Reverse);
            return arc;
        }

        internal bool[] Reachable() => _level.Select(n => n >= 0).ToArray();

        internal BigInteger Send(int start, int end, BigInteger limit)
        {
            BigInteger total = 0;
            var queue = new Queue<int>();
            while (total < limit)
            {
                Array.Fill(_level, -1);
                _level[start] = 0;
                queue.Enqueue(start);
                while (queue.TryDequeue(out var v))
                foreach (var arc in _adj[v])
                {
                    if (arc.Left == 0 || _level[arc.To] >= 0) continue;
                    _level[arc.To] = _level[v] + 1;
                    queue.Enqueue(arc.To);
                }
                if (_level[end] < 0) break;
                Array.Clear(_next);
                while (total < limit)
                {
                    var pushed = Push(start, end, limit - total);
                    if (pushed == 0) break;
                    total += pushed;
                }
            }
            return total;
        }

        private BigInteger Push(int v, int end, BigInteger limit)
        {
            if (v == end) return limit;
            for (; _next[v] < _adj[v].Count; _next[v]++)
            {
                var arc = _adj[v][_next[v]];
                if (arc.Left == 0 || _level[arc.To] != _level[v] + 1) continue;
                var pushed = Push(arc.To, end, BigInteger.Min(limit, arc.Left));
                if (pushed == 0) continue;
                arc.Left -= pushed;
                arc.Reverse.Left += pushed;
                return pushed;
            }
            return 0;
        }
    }
}
