using BackpackClash.Simulation.Siege;
using static BackpackClash.Simulation.Siege.Rules;
using System.Diagnostics;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int side = args.Contains("--64") ? 64 : 48;
if (args.Contains("--terrain"))
{
    Console.WriteLine("size,scenario,seed,basin,fertile,forest,iron,rock,area");
    foreach (var scenario in new[] { Scenario.Founding, Scenario.River, Scenario.Fortress })
        for (int seed = 0; seed < 100; seed++)
        {
            var world = Kingdom.Land(seed, scenario, side);
            foreach (var basin in world.Board.Settlements)
            {
                var k = world.Build(Site.Keep, basin);
                var cells = Rectangle(new(Strip, Strip), side, side).Where(c => k.Zone.At(c) != Service.Outside).ToArray();
                int Coverage(Site s) => cells.Where(c => k.GroundAt(c) == s.Spec().Node || k.GroundAt(c) == Ground.Grass &&
                    Rectangle(c, 2, 2).Any(x => k.GroundAt(x) == s.Spec().Node)).Select(c => k.Preview(s, c))
                    .Where(q => q.Error == null).Select(q => q.Candidate.Count(k)).DefaultIfEmpty().Max();
                Console.WriteLine(string.Join(",", side, scenario, seed, world.Board.Settlements.IndexOf(basin), Coverage(Site.Farm), Coverage(Site.Woodcutter), Coverage(Site.Mine), Coverage(Site.Quarry), cells.Length));
            }
        }
    return;
}

if (args.Contains("--basins"))
{
    Console.WriteLine("size,seed,basin,x,y,keep,raids,garrison,invasion,contact,ticks");
    for (int seed = 0; seed < 32; seed++)
        for (int i = 0; i < 4; i++)
        {
            var game = new Campaign(new(seed, Rival.Vanguard, Size: side));
            var site = game.Player.Board.Settlements[i];
            game.Edit(k => Scenarios.Plan(k.Build(Site.Keep, site), game.Settings, 1));
            if (!game.Commit()) throw new InvalidDataException("Invalid opening");
            int defenders = game.Home.Defenders, invasion = game.Home.Raiders;
            while (game.Phase == Phase.Battle) game.Step();
            Console.WriteLine(string.Join(",", side, seed, i + 1, site.X, site.Y, game.Home.KeepDamage, game.Home.Raids,
                defenders, invasion, game.Home.FirstContact, game.Home.Tick));
        }
    return;
}

if (args.Contains("--bench"))
{
    double Measure(int n, Action task)
    {
        task();
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < n; i++) task();
        return timer.Elapsed.TotalMilliseconds / n;
    }
    int seed = 0;
    var game = new Campaign(new(42, Rival.Pincers, Scenario: Scenario.GrandSiege, Size: side));
    var land = game.Player;
    Console.WriteLine($"{side} generation {Measure(200, () => Board.Create(seed++, side)):F3} ms, territory {Measure(500, () => land.Reflow()):F3} ms, ledger {Measure(1000, () => new Ledger(land)):F3} ms");
    var timing = new List<double>[] { [], [], [] };
    // Report entire ticks, not just queue operations. A tick that rebuilds
    // a field can also contain intercepts, combat, movement and destruction.
    for (int i = 0; i < 10; i++)
    {
        var match = new Campaign(new(Seeds[i % Seeds.Length], (Rival)i, Scenario: Scenario.GrandSiege, Size: side));
        match.Commit();
        while (match.Phase == Phase.Battle)
        {
            int fields = match.Home.FieldBuilds + match.Away.FieldBuilds;
            int local = match.Home.LocalSearches + match.Away.LocalSearches;
            long start = Stopwatch.GetTimestamp();
            match.Step();
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            int mode = fields != match.Home.FieldBuilds + match.Away.FieldBuilds ? 2 :
                local != match.Home.LocalSearches + match.Away.LocalSearches ? 1 : 0;
            timing[mode].Add(elapsed);
        }
    }
    foreach (var (group, i) in timing.Select((ticks, index) => (ticks, index)))
    {
        group.Sort();
        string label = new[] { "other", "local search", "field rebuild" }[i];
        Console.WriteLine($"{label} ticks {group.Count} mean {group.Average():F4} ms p95 {group[group.Count * 95 / 100]:F4} ms");
    }
    return;
}

if (args.Contains("--presets"))
{
    foreach (var s in Enum.GetValues<Scenario>())
    {
        var g = new Campaign(new(17, Rival.Raiders, Scenario: s, Size: side));
        var k = g.Player; var l = new Ledger(k);
        Console.WriteLine($"{s} {l.Legal} {k.Allowance}bp intel{k.Intel} {l.Jobs}/{l.Workforce} workers +{l.Tax} tax {k.Posts.Length} troops {string.Join(" ", k.City.Where(b => !b.Kind.Barrier()).Select(b => b.Kind))}");
        if (!k.City.IsEmpty) { g.Commit(); Campaign.Load(g.Capture()); }
    }
    return;
}

Console.WriteLine("size,seed,style,rival,round,arm,intel,edges,units,survived,garrison,keep,raids,extraction,loss,finish,ticks,contact,stalled,relocated,fallback,residents,tax,hubs,fields,searches,pair_ms,outcome,peak_army,untouched,keep_x,keep_y");
bool compare = args.Contains("--compare");
var seeds = args.Contains("--short") ? new[] { 17 } : Seeds;
foreach (int seed in seeds)
    foreach (var style in Enum.GetValues<Rival>())
    {
        var rival = compare ? style : (Rival)(((int)style + seed % 9 + 1) % 10);
        foreach (int intel in compare ? Enumerable.Range(0, 6) : new[] { -1 })
        {
            var settings = new Settings(seed, rival, Scenario: args.Contains("--late") ? Scenario.GrandSiege : Scenario.Founding, Size: side);
            var g = new Campaign(settings);
            while (true)
            {
                var k = settings.Scenario == Scenario.Founding ? Scenarios.Plan(g.Player, settings with { Opponent = style }, g.Round) : g.Player;
                if (compare)
                {
                    // A fixed invasion budget and army. The adviser may only use
                    // the requested survey of the same frozen opponent.
                    var report = Recon.Survey(Scenarios.Start(settings, true), intel);
                    var aim = report.Visible;
                    var pick = Enum.GetValues<Edge>().SelectMany(e => new[] { 20, 50, 80 }.Select(a =>
                    {
                        var anchor = new Landing(Product.Militia, e, a * 100, 0).Position(k.Enemy);
                        int cost = aim.City.IsEmpty ? 0 : anchor.Distance(aim.City[0].At);
                        cost += aim.City.Count(b => b.Kind >= Site.Wall && b.At.Distance(anchor) < 14) * 3;
                        cost -= aim.City.Count(b => b.Kind < Site.Wall && b.At.Distance(anchor) < 12) * 2;
                        cost += report.Regions.Count(z => z.Center.Distance(anchor) < 14) * 6 + aim.Posts.Count(p => p.At.Distance(anchor) < 14);
                        return (e, a, cost);
                    })).MinBy(x => x.cost);
                    if (intel > 0) k = Scenarios.Deploy(k, 70, pick.e, false, pick.a);
                    else k = Scenarios.Deploy(k, 70, Edge.North, false, 20);
                }
                g.Edit(_ => k);
                if (!g.Commit()) throw new InvalidOperationException(string.Join(", ", new Ledger(k).Errors));
                var sw = Stopwatch.StartNew();
                while (g.Phase == Phase.Battle) g.Step();
                sw.Stop();
                foreach (bool home in new[] { false, true })
                {
                    var field = home ? g.Home : g.Away;
                    var invaders = field.Units.Where(u => u.Invader).ToList();
                    var l = new Ledger(field.Land);
                    int edges = invaders.Select(u => Deployment.Side(u.Order.At, field.Land.Board)).Distinct().Count();
                    var resourceLoss = field.Land.City.Count(b => b.Kind.Spec().Yield > 0 && field.Health(b) == 0);
                    Console.WriteLine(string.Join(",", side, seed, style, rival, g.Round, home ? "snapshot" : "active",
                        compare ? intel : g.Player.Intel, edges, invaders.Count, field.Raiders, field.Units.Count - invaders.Count,
                        field.KeepDamage, field.Raids, resourceLoss, field.Loss, field.Result, field.Tick, field.FirstContact,
                        field.Stalled, home ? g.Incoming!.Moved : 0, home ? g.Incoming!.ChangedEdge : 0, l.Population, l.Tax,
                        field.Land.City.Count(b => b.Kind.Radius() > 0), field.FieldBuilds, field.LocalSearches,
                        sw.Elapsed.TotalMilliseconds.ToString("F2"), g.Outcome, g.Home.Units.Count + g.Away.Units.Count,
                        invaders.Count(u => !u.Engaged && u.Health > 0), field.Land.City[0].At.X, field.Land.City[0].At.Y));
                }
                if (compare || args.Contains("--late") || !g.Next()) break;
            }
        }
    }
