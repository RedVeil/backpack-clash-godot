using BackpackClash.Simulation.CityDefense;
using BackpackClash.Simulation.Snapshot;

if (args.Contains("--baseline"))
{
    var library = new Library(new MemorySnapshotStore());
    var rules = new BattleRules(100);
    library.Entries.AddRange(League.Generate(rules));
    League.Compare(library, rules);
}
else
{
    if (args.Contains("--generate")) Library.WritePack(Library.Pack, League.Generate(BattleRules.Default));
    if (!args.Contains("--only")) League.Compare(new Library(new MemorySnapshotStore(), Library.Pack), BattleRules.Default);
}

static class League
{
    static readonly Strategy[] Styles = Enum.GetValues<Strategy>();
    static readonly string[] Names = ["Redvale", "Ironwood", "Goldleaf", "Highwater", "Stonebank"];
    static Strategy Style(City p) => (Strategy)(p.Seed % Styles.Length);
    static string Source(City p) => $"fort{p.Seed}";
    public static List<Recording> Generate(BattleRules rules)
    {
        var pool = Enumerable.Range(80000, 200).Select(i => City.Start((uint)i)).ToArray();
        List<Recording> recordings = [];
        while (pool.Length > 0)
        {
            var plans = new City[pool.Length];
            Parallel.For(0, pool.Length, i => plans[i] = Planner.Prepare(pool[i], Style(pool[i])));
            var positions = plans.GroupBy(p => p.Wins).OrderBy(g => g.Key);
            Console.WriteLine($"Round {pool[0].Round} • " + string.Join(", ", positions.Select(g => $"{g.Key} wins × {g.Count()}")));
            foreach (var group in positions)
                foreach (var p in group.GroupBy(Style).SelectMany(g => g.Take(3)))
                    recordings.Add(new(Source(p), Names[(int)Style(p)] + " " + (p.Seed - 79999), p with { Locked = true }));
            var survivors = new City[pool.Length];
            Parallel.For(0, plans.Length, i =>
            {
                var p = plans[i];
                var rivals = plans.Where(q => q != p).OrderBy(q => Math.Abs(q.Wins - p.Wins)).Take(16).ToArray();
                var rival = rivals[p.Stream("duel").NextUint32() % rivals.Length];
                var run = new Campaign(Source(p), p, new Recording(Source(rival), "Rival", rival), []).Commit();
                var battle = new Battle(run.Player!.City, run.Rival.City, rules);
                battle.Finish();
                survivors[i] = run.Settle(battle).City;
            });
            pool = survivors.Where(p => !p.Over).ToArray();
        }
        if (recordings.GroupBy(s => (s.City.Wins, s.City.Losses)).Count() != 15) throw new InvalidDataException("Incomplete league");
        Console.WriteLine($"{recordings.Count} recordings.");
        return recordings;
    }

    record Trial(Strategy Style, City City, City Rival, Report Result, int FirstFall, int FirstEconomy,
        int Damage, int Bought, int Spent, int Upgrades, int BuildingsRolled, int GearRolled, double Length, int Shared)
    {
        public bool Won => Result.Outcome > 0;
        public bool Timeout => !Result.Conquest;
        public int Investment(Kind kind) => City.Items.Where(i => i.Def.Kind == kind).Sum(i => i.Paid);
    }

    static List<Trial> Play(Library library, Strategy style, uint seed, int stipend, bool custom, BattleRules rules)
    {
        var run = Campaign.Start(seed, "trial" + seed, library);
        List<Trial> trials = [];
        while (true)
        {
            // Change only the continuing grant. No change to a completed report or opponent.
            var before = run.City;
            if (before.Round > 1) before = before with { Gold = before.Gold + stipend - Book.Stipend };
            var p = Planner.Prepare(before, style, custom);
            run = (run with { City = p }).Commit();
            var b = new Battle(run.Player!.City, run.Rival.City, rules);
            while (b.Result == null && b.Open(0) && b.Open(1) && b.Open(2)) b.Step();
            int first = b.Forts.SelectMany(f => f).Any(f => f.Hp <= 0) ? b.Tick : 0;
            int goods = b.Score(0).Economy;
            var layout = b.Layouts[0];
            var towers = layout.Sites.Values.Where(t => t.Def.Kind == Kind.Tower).ToArray();
            int overlap = layout.Paths.Count(path => path.Any(c => towers.Count(t => t.Covers(c.X, c.Y)) >= 2));
            trials.Add(new(style, p, run.Rival.City, b.Finish(), first, goods, b.TowerDamage[0],
                p.Items.Length - before.Items.Length, before.Gold - p.Gold,
                p.Items.Skip(before.Items.Length).Count(i => i.Def.Kind == Kind.Upgrade),
                p.BuildingRolls - before.BuildingRolls, p.UpgradeRolls - before.UpgradeRolls,
                layout.Paths.Average(road => road.Length - .5), overlap));
            run = run.Settle(b);
            if (run.City.Over) break;
            run = run.Continue(library);
        }
        return trials;
    }

    static void CheckOpenings()
    {
        var p = City.Start(42);
        int valid = 0, rejected = 0, blocked = 0, attempts = 0;
        void Try(Opening opening)
        {
            attempts++;
            var edit = p.Design(opening);
            if (edit.Next is not { } city)
            {
                rejected++;
                if (edit.Error.StartsWith("Blocks")) blocked++;
                return;
            }
            valid++;
            var paths = Terrain.Paths(city);
            var cells = paths.SelectMany(r => r).ToArray();
            if (paths.Length != 3 || cells.Distinct().Count() != cells.Length || cells.Any(city.Land.Contains) ||
                paths.Any(r => r.Zip(r.Skip(1)).Any(pair => Terrain.Distance(pair.First, pair.Second) != 1)))
                throw new InvalidDataException("Invalid route accepted");
        }
        for (int x = Terrain.HomeX; x < Terrain.RiverX; x++)
            for (int y = 0; y < Terrain.Height; y++)
            {
                for (int t = 0; t < 4; t++) Try(p.Starting with { Origin = new(x, y), Turn = t });
                for (int l = 0; l < 3; l++) Try(p.Starting.Move(l, new(x, y)));
            }
        Console.WriteLine($"Opening previews {attempts}, valid {valid}, rejected {rejected} including {blocked} blocked, no invalid accepted paths.");
    }

    // Pair same-seed openings with similar spending on tower and army footprints.
    // Reuse the board for each multiplier, including all support and equipment.
    static void CompareInvestments()
    {
        static int Cost(City city, Kind k) => city.Active.Where(i => i.Def.Kind == k).Sum(i => i.Paid);
        var pairs = Enumerable.Range(400, 150).AsParallel().Select(seed =>
        {
            var p = City.Start((uint)seed);
            return (Defense: Planner.Prepare(p, Strategy.Defensive), Attack: Planner.Prepare(p, Strategy.Offensive));
        }).Where(x => Math.Abs(Cost(x.Defense, Kind.Tower) - Cost(x.Attack, Kind.Army)) <= 6).ToArray();
        Console.WriteLine($"Comparable openings {pairs.Length}, towers {pairs.Average(x=>Cost(x.Defense, Kind.Tower)):F1}g vs army {pairs.Average(x=>Cost(x.Attack, Kind.Army)):F1}g");
        foreach (int strength in new[] { 100, 115, 130 })
        {
            var results = pairs.AsParallel().Select(x =>
            {
                var b = new Battle(x.Defense, x.Attack, new BattleRules(strength));
                return (Report: b.Finish(), Damage: b.TowerDamage[0]);
            }).ToArray();
            Console.WriteLine($"{strength}% defense wins {results.Count(x=>x.Report.Outcome>0)}, all forts held {results.Count(x=>x.Report.Home.Bastions==3)}, conquered {results.Count(x=>x.Report.Conquest && x.Report.Outcome<0)}, tower damage {results.Average(x=>x.Damage):F0}");
        }
    }

    public static void Compare(Library library, BattleRules rules)
    {
        List<Trial>[] Sample(int stipend, bool custom = true)
        {
            var runs = new List<Trial>[Styles.Length * 20];
            Parallel.For(0, runs.Length, i => runs[i] = Play(library, Styles[i / 20], (uint)(170 + i % 20), stipend, custom, rules));
            return runs;
        }
        var runs = Sample(Book.Stipend);
        var all = runs.SelectMany(r => r).ToArray();
        Console.WriteLine($"Campaigns at {rules.TowerPercent}%: {all.Length} battles, {runs.Length} campaigns, {runs.DistinctBy(r => r[0].City.Starting).Count()} layouts");
        foreach (var group in runs.GroupBy(r => r[0].Style))
        {
            var t = group.SelectMany(r => r).ToArray();
            var falls = t.Where(x => x.FirstFall > 0).ToArray();
            var first = group.Select(r => r[0]).ToArray();
            var last = group.Select(r => r[^1]).ToArray();
            var pressure = t.Where(x => x.Timeout && x.Result.Home.Territory < x.Result.Away.Territory).ToArray();
            var behind = t.Where(x => x.Timeout && x.Result.Home.Bastions < x.Result.Away.Bastions).ToArray();
            Console.WriteLine($"{group.Key} {t.Count(x=>x.Won)}/{t.Length}, campaigns {group.Count(r=>r.Count(x=>x.Won)==5)}, " +
                $"conquests {t.Count(x=>x.Won && !x.Timeout)}/{t.Count(x=>!x.Timeout)}, timeouts {t.Count(x=>x.Won && x.Timeout)}/{t.Count(x=>x.Timeout)}, draws {t.Count(x=>x.Result.Outcome==0)}, " +
                $"roads {first.Average(x=>x.Length):F2} to {last.Average(x=>x.Length):F2}, first fall {falls.Average(x=>x.FirstFall*.1):F1}s ({falls.Length}), goods then {falls.Average(x=>x.FirstEconomy):F0}, " +
                $"economy {t.Average(x=>x.Result.Home.Economy):F0}, territory {t.Average(x=>x.Result.Home.Territory):F0} vs {t.Average(x=>x.Result.Away.Territory):F0}, " +
                $"tower {t.Average(x=>x.Investment(Kind.Tower)):F1}g, army {t.Average(x=>x.Investment(Kind.Army)):F1}g, damage {t.Average(x=>x.Damage):F0}, overlap {t.Average(x=>x.Shared):F2}, " +
                $"won under pressure {pressure.Count(x=>x.Won)}/{pressure.Length}, down a fort {behind.Count(x=>x.Won)}/{behind.Length}, layouts {first.DistinctBy(x=>x.City.Starting).Count()}");
        }

        // Re-fight the identical legal positions. Both players get the same
        // rule change. Never feed an experimental result back into matchmaking.
        foreach (var settings in new[] { new BattleRules(100), new BattleRules(115), new BattleRules(130), new BattleRules(100, true), new BattleRules(115, true) })
        {
            var paired = all.AsParallel().AsOrdered().Select(t =>
            {
                var b = new Battle(t.City, t.Rival, settings);
                return t with { Result = b.Finish(), Damage = b.TowerDamage[0] };
            }).ToArray();
            Console.WriteLine($"{settings}: wins " + string.Join("/", Styles.Select(k => paired.Count(x => x.Style == k && x.Won))) +
                $", outcomes changed vs campaign {paired.Zip(all).Count(p => p.First.Result.Outcome != p.Second.Result.Outcome)}, conquests {paired.Count(x=>!x.Timeout)}, defense/turtle damage {paired.Where(x=>x.Style is Strategy.Defensive or Strategy.Turtle).Average(x=>x.Damage):F0}");
        }
        var fixedRuns = Sample(Book.Stipend, false);
        foreach (var grouping in fixedRuns.GroupBy(r => r[0].Style))
        {
            var t = grouping.SelectMany(r => r).ToArray();
            Console.WriteLine($"Classic layout {grouping.Key} {t.Count(x=>x.Won)}/{t.Length} wins, {t.Average(x=>x.Shared):F2} lanes with overlap");
        }
        foreach (int grant in new[] { 14, 18, 22 })
        {
            var sample = grant == Book.Stipend ? all : Sample(grant).SelectMany(r => r).ToArray();
            foreach (var g in sample.GroupBy(x => x.City.Round).OrderBy(g=>g.Key))
                Console.WriteLine($"{grant}g R{g.Key} n={g.Count()} items {g.Average(t=>t.Bought):F2} spent {g.Average(t=>t.Spent):F2}g " +
                    $"upgrades {g.Average(t=>t.Upgrades):F2} ({g.Count(t=>t.Upgrades>0)*100.0/g.Count():F0}%) rolls {g.Average(t=>t.BuildingsRolled):F2}/{g.Average(t=>t.GearRolled):F2} no purchase {g.Count(t=>t.Bought==0)}");
        }
        CheckOpenings();
        CompareInvestments();
        var losers = library.Entries.Where(x => x.City is { Wins: 0, Losses: 2 }).ToArray();
        foreach (var a in losers)
            foreach (var b in losers)
            {
                var r = new Battle(a.City,b.City).Finish();
                if (r.DecidedByControl && r.Outcome == 1 && r.Home.Economy < r.Away.Economy && r.Home.BasePoints < r.Away.BasePoints)
                {
                    Console.WriteLine($"Control comeback {a.Name} vs {b.Name}");
                    return;
                }
            }
    }
}
