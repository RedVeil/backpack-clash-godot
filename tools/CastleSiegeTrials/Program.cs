using BackpackClash.Simulation.Siege;
using static BackpackClash.Simulation.Siege.Rules;
using System.Diagnostics;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int side = args.Contains("--96") ? 96 : args.Contains("--48") ? 48 : 72;
Economy mode = args.Contains("--persistent") ? Economy.Persistent : Economy.Budget;
if (args.Contains("--terrain"))
{
    Console.WriteLine("size,scenario,seed,buildable,controlled,open_pct,farm,wood,stone,iron,extraFood,extraWood,extraStone,extraIron,directions,ramEntries");
    foreach (var scenario in new[] { Scenario.Founding, Scenario.River, Scenario.Fortress })
        for (int seed = 0; seed < 40; seed++)
        {
            var world = Kingdom.Land(seed, scenario, side);
            var origin = world.Board.Settlements.Single();
            var k = world.Build(Site.Keep, origin);
            var cells = Rectangle(new(Strip, Strip), side, side).ToArray();
            var start = cells.Where(c => k.Zone.At(c) != Service.Outside).ToArray();
            var outer = cells.Except(start).ToArray();
            int Coverage(Site s)
            {
                var spots = start.Where(c => k.GroundAt(c) == s.Spec().Node);
                var used = new HashSet<BackpackClash.Simulation.Geometry.GridCoord>();
                foreach (var c in spots)
                {
                    var square = s.Shape(c,0);
                    if (square.All(t => !used.Contains(t) && k.Zone.At(t) != Service.Outside && k.GroundAt(t) == s.Spec().Node))
                        used.UnionWith(square);
                }
                return used.Count / 4;
            }
            int Distance(Ground g) => outer.Where(c => k.GroundAt(c) == g).Min(c => c.Distance(origin));
            var directions = outer.Where(c => k.Known(c) && k.GroundAt(c) is > Ground.Grass and < Ground.River)
                .Select(c => Math.Abs(c.X-origin.X) > Math.Abs(c.Y-origin.Y) ? Math.Sign(c.X-origin.X) : 2*Math.Sign(c.Y-origin.Y)).Distinct().Count();
            int mouths = Enum.GetValues<Edge>().Min(e => Deployment.StripCells(k.Board,e).Count(c => Deployment.Entry(new(Product.Ram,c,true),k.Board)));
            Console.WriteLine(string.Join(",",side,scenario,seed,start.Count(c => Kingdom.Fits(Site.House,k.GroundAt(c)) && k.At(c)==null),start.Length,
                cells.Count(c => k.GroundAt(c).Passable()) * 100 / cells.Length,Coverage(Site.Farm),Coverage(Site.Woodcutter),Coverage(Site.Quarry),Coverage(Site.Mine),
                Distance(Ground.Fertile), Distance(Ground.Forest), Distance(Ground.Rock),Distance(Ground.Iron), directions, mouths));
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
    var game = new Campaign(new(42, Rival.Pincers, Scenario: Scenario.GrandSiege, Size: side, Economy: mode));
    var land = game.Player;
    Console.WriteLine($"{side} generation {Measure(40, () => Board.Create(seed++, side)):F3} ms, territory + vision {Measure(100, () => land.Reflow().Discover()):F3} ms, ledger {Measure(300, () => new Ledger(land)):F3} ms");
    var save = game.Capture();
    Console.WriteLine($"planning load {Measure(5, () => Campaign.Load(save)):F2} ms, save {Measure(10, () => game.Capture()):F2} ms");
    game.Commit();
    while (game.Phase == Phase.Battle) game.Step();
    var replay = game.Capture();
    Console.WriteLine($"results replay {Measure(3, () => Campaign.Load(replay)):F2} ms, {replay.Length} chars");
    var timing = new List<double>[] { [], [], [] };
    // Report entire ticks, not just queue operations. A tick that rebuilds
    // a field can also contain intercepts, combat, movement and destruction.
    for (int i = 0; i < 4; i++)
    {
        var match = new Campaign(new(Seeds[i % Seeds.Length], (Rival)i, Scenario: Scenario.GrandSiege, Size: side, Economy: mode));
        match.Commit();
        while (match.Phase == Phase.Battle)
        {
            int fields = match.Home.FieldBuilds + match.Away.FieldBuilds;
            int local = match.Home.LocalSearches + match.Away.LocalSearches;
            long start = Stopwatch.GetTimestamp();
            match.Step();
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            int category = fields != match.Home.FieldBuilds + match.Away.FieldBuilds ? 2 :
                local != match.Home.LocalSearches + match.Away.LocalSearches ? 1 : 0;
            timing[category].Add(elapsed);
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

if (args.Contains("--splits"))
{
    Console.WriteLine("size,economy,scenario,seed,rival,attack_pct,army,away,killed,replaceGold,verdict,reason,tick,homeHP,awayHP,homeCrown,awayCrown");
    foreach (var scenario in new[] { Scenario.Opening, Scenario.GrandSiege })
    foreach (int seed in Seeds)
    foreach (var rival in new[] { Rival.Raiders, Rival.Wardens, Rival.Pincers })
    {
        var save = new Campaign(new(seed, rival, Scenario: scenario, Size: side, Economy: mode)).Capture();
        foreach (int split in new[] { 40, 60, 80 })
        {
            var game = Campaign.Load(save);
            game.Edit(k => Scenarios.Deploy(k, split, Edge.North));
            if (!game.Commit()) throw new InvalidDataException("Illegal split");
            while (game.Phase == Phase.Battle) game.Step();
            var ledger = new Ledger(game.Player);
            int Killed(Product p) => ledger.Casualties(p, game.Home, game.Away);
            Console.WriteLine(string.Join(",", side, mode, scenario, seed, rival, split, ledger.Army,
                game.Player.Posts.Count(p => p.Attack), Troops.Sum(Killed),
                mode == Economy.Persistent ? Troops.Sum(p => Treasury.Pay(p, Killed(p))) : 0,
                game.Result.Verdict, game.Result.Reason, game.Tick, game.Home.Keep, game.Away.Keep, game.HomeLife, game.AwayLife));
        }
    }
    return;
}

if (args.Contains("--scenarios"))
{
    Console.WriteLine("size,economy,scenario,seed,rival,army,enemy,verdict,reason,tick,homeHP,awayHP");
    foreach (var scenario in new[] { Scenario.GrandSiege, Scenario.Opening, Scenario.Iron, Scenario.Intelligence, Scenario.Extended })
    foreach (int seed in new[] { 42,17,91 })
    foreach (var rival in new[] { Rival.Pincers, Rival.Wardens, Rival.Raiders })
    {
        var g = new Campaign(new(seed,rival,Scenario: scenario,Size:side,Economy:mode));
        if (!g.Commit()) throw new InvalidDataException("Illegal preset");
        while (g.Phase == Phase.Battle) g.Step();
        Console.WriteLine(string.Join(",",side,mode,scenario,seed,rival,g.Player.Posts.Length,g.Home.Units.Count+g.Away.Units.Count-g.Player.Posts.Length,
            g.Result.Verdict,g.Result.Reason,g.Tick,g.Home.Keep,g.Away.Keep));
    }
    return;
}

if (args.Contains("--presets"))
{
    foreach (var s in Enum.GetValues<Scenario>())
    {
        var g = new Campaign(new(17, Rival.Raiders, Scenario: s, Size: side, Economy: mode));
        var k = g.Player; var l = new Ledger(k);
        Console.WriteLine($"{s} {l.Legal} {k.Allowance}bp intel{k.Intel} {l.Jobs}/{l.Workforce} workers +{l.Tax} tax {k.Posts.Length} troops {string.Join(" ", k.City.Where(b => !b.Kind.Barrier()).Select(b => b.Kind))}");
        if (!k.City.IsEmpty) { g.Commit(); Campaign.Load(g.Capture()); }
    }
    return;
}

Console.WriteLine("size,seed,style,rival,round,arm,intel,edges,units,survived,garrison,keep,raids,extraction,loss,finish,ticks,contact,stalled,relocated,fallback,residents,tax,hubs,fields,searches,pair_ms,outcome,peak_army,untouched,keep_x,keep_y,economy,verdict,reason,clock,keepHit,control,collectors,mines,army,killed,retained,recruits,missing,replaceGold,income,buildGold,trainGold,stock,composition,wideIdle,plan_ms,homeHP,awayHP,opponentSeed" + (mode == Economy.Persistent ? ",refillGold" : ""));
bool compare = args.Contains("--compare");
var seeds = args.Contains("--short") ? new[] { 17 } : Seeds;
foreach (int seed in seeds)
    foreach (var style in Enum.GetValues<Rival>())
    {
        if (args.Contains("--paired") && style is not (Rival.Raiders or Rival.Wardens or Rival.Engineers or Rival.Settlers)) continue;
        var rival = compare ? style : (Rival)(((int)style + seed % 9 + 1) % 10);
        foreach (int intel in compare ? Enumerable.Range(0, 6) : new[] { -1 })
        {
            var settings = new Settings(seed, rival, Scenario: args.Contains("--late") ? Scenario.GrandSiege : Scenario.Founding, Size: side, Economy: mode);
            var g = new Campaign(settings);
            var priorLosses = new Dictionary<Product, int>();
            while (true)
            {
                var planning = Stopwatch.StartNew();
                var k = settings.Scenario == Scenario.Founding ? Scenarios.Plan(g.Player, settings with { Opponent = style }, g.Round) : g.Player;
                planning.Stop();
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
                    // Only the active player continues through the campaign.
                    // A new opponent's own previous battle isn't in this CSV.
                    int refill = 0;
                    if (home && mode == Economy.Persistent)
                    {
                        foreach (var unit in Troops)
                        {
                            int replaced = Math.Min(l.Recruits(unit), priorLosses.GetValueOrDefault(unit));
                            refill += Treasury.Pay(unit, replaced);
                            priorLosses[unit] = l.Casualties(unit, field, home ? g.Away : g.Home);
                        }
                    }
                    int edges = invaders.Select(u => Deployment.Side(u.Order.At, field.Land.Board)).Distinct().Count();
                    var resourceLoss = field.Land.City.Count(b => b.Kind.Spec().Yield > 0 && field.Health(b) == 0);
                    Console.WriteLine(string.Join(",", side, seed, style, g.OpponentName, g.Round, home ? "snapshot" : "active",
                        compare ? intel : g.Player.Intel, edges, invaders.Count, field.Raiders, field.Units.Count - invaders.Count,
                        field.KeepDamage, field.Raids, resourceLoss, field.Loss, field.Result, field.Tick, field.FirstContact,
                        field.Stalled, home ? g.Incoming!.Moved : 0, home ? g.Incoming!.ChangedEdge : 0, l.Population, l.Tax,
                        field.Land.City.Count(b => b.Kind.Radius() > 0), field.FieldBuilds, field.LocalSearches,
                        sw.Elapsed.TotalMilliseconds.ToString("F2"), g.Outcome, g.Home.Units.Count + g.Away.Units.Count,
                        invaders.Count(u => !u.Engaged && u.Health > 0), field.Land.City[0].At.X, field.Land.City[0].At.Y, mode,g.Result.Verdict,g.Result.Reason,g.Tick,
                        field.Events.FirstOrDefault(e => e.Site.Kind == Site.Keep)?.Tick ?? 0,
                        Rectangle(new(Strip,Strip),side,side).Count(c => field.Land.Zone.At(c) != Service.Outside),
                        field.Land.City.Count(b => b.Kind.Spec().Yield > 0 && b.Output(field.Land) > 0),field.Land.City.Count(b => b.Kind == Site.Mine && b.Output(field.Land)>0),
                        l.Army,Troops.Sum(p => l.Casualties(p,field,home ? g.Away : g.Home)),Troops.Sum(field.Land.Held),Troops.Sum(l.Recruits),
                        l.Missing.Count, Troops.Sum(p => Treasury.Pay(p,l.Casualties(p,field,home ? g.Away : g.Home))),
                        mode == Economy.Persistent ? l.Income : Budget + l.Tax,
                        mode == Economy.Persistent ? field.Land.Construction.Gold : field.Land.City.Sum(b => b.New ? b.Kind.Spec().Cost : 0),
                        mode == Economy.Persistent ? Troops.Sum(p => Treasury.Pay(p,l.Recruits(p))) : 0,
                        string.Join("/",Treasury.Resources.Select(l.Net)), string.Join("/",Troops.Select(l.Made)),
                        invaders.Count(u => u.Stats.Width > 1 && !u.Engaged && u.Health > 0),
                        planning.Elapsed.TotalMilliseconds.ToString("F2"),g.Home.Keep,g.Away.Keep,g.Player.Enemy.Seed) +
                        (mode != Economy.Persistent ? "" : home ? $",{refill}" : ","));
                }
                if (compare || args.Contains("--late") || !g.Next()) break;
            }
        }
    }
