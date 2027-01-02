using BackpackClash.Simulation.CityDefense;
using BackpackClash.Simulation.Snapshot;

League.Generate();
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

    public static void Compare()
    {
        var library = new Library(new MemorySnapshotStore(), Library.Pack);
        foreach (var style in Styles)
        {
            List<Report> results = [];
            int victories = 0;
            for (uint i = 0; i < 12; i++)
            {
                var run = Campaign.Start(170 + i, "trial" + i.ToString("D2"), library);
                while (true)
                {
                    run = (run with { City = Planner.Prepare(run.City, style) }).Commit();
                    var b = run.Recover();
                    results.Add(b.Finish());
                    run = run.Settle(b);
                    if (run.City.Over) break;
                    run = run.Continue(library);
                }
                if (run.City.Wins == 5) victories++;
            }
            Console.WriteLine($"{style}  battles {results.Count}, wins {results.Count(r => r.Outcome == 1)}, conquest wins {results.Count(r => r.Outcome == 1 && r.Conquest)}, timeouts {results.Count(r => !r.Conquest)}, draws {results.Count(r => r.Outcome == 0)}, mean {results.Average(r => r.Tick) / 10:F1}s, campaigns won {victories}, comeback {results.Count(r => r.Outcome == 1 && r.Home.Bastions < r.Away.Bastions)}");
        }
    }
}
