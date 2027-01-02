using BackpackClash.Simulation.CityDefense;
using BackpackClash.Simulation.Snapshot;

if (args.Contains("--generate")) League.Generate();
League.Compare();

static class League
{
    static readonly Strategy[] Styles = Enum.GetValues<Strategy>();
    static readonly string[] Names = ["Redvale", "Ironwood", "Goldleaf", "Highwater"];
    static Strategy Style(City p) => (Strategy)(p.Seed % 4);
    static string Source(City p) => $"fort{p.Seed}";
    public static void Generate()
    {
        var pool = Enumerable.Range(80000, 192).Select(i => City.Start((uint)i)).ToArray();
        List<Recording> recordings = [];
        while (pool.Length > 0)
        {
            var plans = new City[pool.Length];
            Parallel.For(0, pool.Length, i => plans[i] = Planner.Prepare(pool[i], Style(pool[i])));
            var positions = plans.GroupBy(p => p.Wins).OrderBy(g => g.Key);
            Console.WriteLine($"Round {pool[0].Round} • " + string.Join(", ", positions.Select(g => $"{g.Key} wins × {g.Count()}")));
            foreach (var group in positions)
                foreach (var p in group.GroupBy(Style).SelectMany(g => g.Take(3)))
                    recordings.Add(new(Source(p), Names[(int)Style(p)] + " " + (p.Seed - 79999), p));
            var survivors = new City[pool.Length];
            Parallel.For(0, plans.Length, i =>
            {
                var p = plans[i];
                var rivals = plans.Where(q => q != p).OrderBy(q => Math.Abs(q.Wins - p.Wins)).Take(16).ToArray();
                var rival = rivals[p.Stream("duel").NextUint32() % rivals.Length];
                var run = new Campaign(Source(p), p, new Recording(Source(rival), "Rival", rival), []).Commit();
                var battle = run.Recover();
                battle.Finish();
                survivors[i] = run.Settle(battle).City;
            });
            pool = survivors.Where(p => !p.Over).ToArray();
        }
        if (recordings.GroupBy(s => (s.City.Wins, s.City.Losses)).Count() != 15) throw new InvalidDataException("Incomplete league");
        Library.WritePack(Library.Pack, recordings);
        Console.WriteLine($"{recordings.Count} recordings.");
    }

    // Keep the actual pairings, fights and campaign progression fixed. Reprice
    // only the accumulated territory on each report, never a conquest.
    record Trial(Strategy Style, Report Result, int First)
    {
        public int Outcome(decimal rate)
        {
            decimal Value(Score s) => s.BasePoints + s.Territory * rate / Battle.MaxLanePointsPerSecond;
            return Result.Conquest ? Result.Outcome : Value(Result.Home).CompareTo(Value(Result.Away));
        }

        public int EconomicSide => Result.Home.Economy.CompareTo(Result.Away.Economy);
        public bool Pressure => !Result.Conquest && EconomicSide != 0 &&
            EconomicSide == Result.Away.Territory.CompareTo(Result.Home.Territory);
    }

    public static void Compare()
    {
        var library = new Library(new MemorySnapshotStore(), Library.Pack);
        List<Trial> trials = [];
        foreach (var style in Styles)
        {
            int victories = 0;
            for (uint i = 0; i < 12; i++)
            {
                var run = Campaign.Start(170 + i, "trial" + i.ToString("D2"), library);
                while (true)
                {
                    run = (run with { City = Planner.Prepare(run.City, style) }).Commit();
                    var b = run.Recover();
                    while (b.Result == null && b.Open(0) && b.Open(1) && b.Open(2)) b.Step();
                    int first = b.Score(0).Bastions.CompareTo(b.Score(1).Bastions);
                    trials.Add(new(style, b.Finish(), first));
                    run = run.Settle(b);
                    if (run.City.Over) break;
                    run = run.Continue(library);
                }
                if (run.City.Wins == 5) victories++;
            }
            var results = trials.Where(t => t.Style == style).Select(t => t.Result).ToList();
            Console.WriteLine($"{style}  battles {results.Count}, wins {results.Count(r => r.Outcome == 1)}, conquest wins {results.Count(r => r.Outcome == 1 && r.Conquest)}, timeouts {results.Count(r => !r.Conquest)}, draws {results.Count(r => r.Outcome == 0)}, campaigns won {victories}, territory {results.Average(r => r.Home.Territory):F2}, economy {results.Average(r => r.Home.Economy):F2}");
        }
        var scores = trials.SelectMany(t => new[] { t.Result.Home, t.Result.Away }).ToArray();
        var timeouts = trials.Where(t => !t.Result.Conquest).ToArray();
        var pressure = trials.Where(t => t.Pressure).ToArray();
        var captures = trials.Where(t => t.First != 0).ToArray();
        var held = captures.Where(t => !t.Result.Conquest).ToArray();
        Console.WriteLine($"{trials.Count} fights, {timeouts.Length} timeouts, mean per player {scores.Average(s => s.Territory):F2} territory, {scores.Average(s => s.Economy):F2} economy");
        foreach (decimal rate in new[] { 0m, 2.5m, 5m, 10m })
        {
            int changed = timeouts.Count(t => t.Outcome(rate) != t.Outcome(0));
            int draws = trials.Count(t => t.Outcome(rate) == 0);
            Console.WriteLine($"Cap {rate}: changed {changed} ({(double)changed / timeouts.Length:P1}), draws {draws} ({(double)draws / trials.Count:P1}), " +
                $"economy over pressure {pressure.Count(t => t.Outcome(rate) == t.EconomicSide)}/{pressure.Length}, " +
                $"first capture wins {captures.Count(t => t.Outcome(rate) == t.First)}/{captures.Length}, " +
                $"at timeout {held.Count(t => t.Outcome(rate) == t.First)}/{held.Length}, " +
                $"style wins {string.Join("/", Styles.Select(s => trials.Count(t => t.Style == s && t.Outcome(rate) > 0)))}");
        }
    }
}
