using GeometryCell = BackpackClash.Simulation.Geometry.GridCoord;
using BackpackClash.Simulation.Kingdoms;
using BackpackClash.Simulation.Snapshot;
using Race = BackpackClash.Simulation.PrototypeA.Race;
using static BackpackClash.Simulation.Kingdoms.Category;

static class KingdomTrials
{
    const string Dir = "docs/prototype-a5/";
    static readonly ParallelOptions Workers = new() { MaxDegreeOfParallelism = 4 };
    static Campaign Start(int i, int seed)
    {
        uint n = (uint)(i * 97 + seed);
        return new(Sha256Hex.Hash("a5-" + n), Plan.Start(n, (Race)(i % 3), (Chief)((i / 3) % 6)), []);
    }
    static Strategy Policy(int i) => (Strategy)((i + i / 18 * 3) % 10);
    public static void Play(string[] args)
    {
        if (args.Contains("--generate")) Generate();
        else if (args.Contains("--controls")) Controls();
        else if (args.Contains("--tables")) Tables();
        else Evaluate();
    }
    static void Generate()
    {
        var runs = Enumerable.Range(0, 540).Select(i => Start(i, 10000)).ToArray();
        List<Snapshot5> snapshots = [];
        for (int round = 1; round <= 7; round++)
        {
            var active = Enumerable.Range(0, runs.Length).Where(i => !runs[i].City.Over).ToArray();
            Parallel.ForEach(active, Workers, i => runs[i] = runs[i] with { City = new Planner(Policy(i)).Spend(runs[i].City) });
            var order = active.OrderBy(i => runs[i].City.Wins).ThenBy(i => runs[i].City.Stream("pair").NextUint32()).ToArray();
            var field = order.Select(i => Snapshot5.Freeze(runs[i].City, runs[i].Source)).ToArray();
            snapshots.AddRange(field);
            Console.Error.WriteLine($"Round {round} · {string.Join(" ", field.GroupBy(f => f.City.Wins).Select(g => $"{g.Key}W={g.Count()}"))}");
            Parallel.For(0, order.Length, Workers, k =>
            {
                int i = order[k], foe = (k ^ 1) < order.Length ? k ^ 1 : k - 1;
                var match = runs[i].Commit(field[foe]);
                var battle = match.Recover(); battle.Finish();
                var result = match.Settle(battle);
                runs[i] = result.City.Over ? result : result.Continue();
            });
        }
        var groups = snapshots.GroupBy(x => (x.City.Wins, x.City.Losses)).ToArray();
        if (groups.Length != 15 || groups.Min(g => g.DistinctBy(x => x.Source).Count()) < 12) throw new InvalidDataException("Coverage");
        snapshots = groups.SelectMany(g => g.Take(115)).ToList();
        Archive.Write(Archive.Pack, snapshots);
        Console.Error.WriteLine($"{snapshots.Count} entries, {snapshots.DistinctBy(s => s.Layout).Count()} layouts");
    }
    static void Evaluate()
    {
        var library = new Archive(new MemorySnapshotStore(), Archive.Pack);
        string[] logs = new string[324];
        Parallel.For(0, logs.Length, Workers, i =>
        {
            var run = Start(i, 80000);
            List<string> rows = [];
            while (true)
            {
                var bot = new Planner(Policy(i));
                var p = bot.Spend(run.City);
                var enemy = library.Select(p, run.Source, run.History);
                var locked = (run with { City = p }).Commit(enemy);
                var b = locked.Recover();
                var result = b.Finish();
                var settled = locked.Settle(b);
                var sites = b.Stats[0];
                var ours = b.Scores[0];
                var falls = b.Scores.SelectMany((side, n) => side.Where(l => l.Fell > 0).Select(l => (l.Fell, n))).OrderBy(x => x.Fell).ToArray();
                int Count(Op op) => bot.Log.Count(e => e.Action == op);
                string Family(Category kind) => string.Join(" ", p.Active.Where(x => x.Def.Kind == kind).Select(x => x.Key).Order(StringComparer.Ordinal));
                int Cells(Category kind) => p.Active.Where(x => x.Def.Kind == kind).Sum(x => x.Cells.Length);
                int Cost(Category kind) => p.Active.Where(x => x.Def.Kind == kind).Sum(x => x.Paid);
                rows.Add(string.Join(",", i, p.Seed, p.Race, p.Leader, Policy(i), p.Round, p.Wins, p.Losses, enemy.Source, enemy.City.Wins,
                    run.City.Gold, p.Gold, settled.History.Last().Income, p.Land.Count, p.Active.Sum(x => x.Cells.Length), p.Reserve.Count(),
                    Count(Op.Buy), Count(Op.Sell), Count(Op.Roll), bot.Expensive, bot.Blocked, bot.Log.Count(e => e.Action == Op.Move && run.City.Find(e.Id)?.Pos != null),
                    sites.Sites.Count, sites.Sites.Values.Count(s => s.Word > 0), sites.Sites.Values.Sum(s => s.Targets.Count),
                    p.Items.Count(x => x.Host != 0 && p.Find(x.Host)?.Pos != null), Count(Op.Improve), sites.Demand, sites.Food,
                    string.Join(" ", bot.Expanded), string.Join(" ", bot.Picks.Select(x => x.Key)),
                    string.Join(" ", bot.Picks.Where(x => x.Def.Kind != Overlay).Select(x => x.Word)), string.Join(" ", bot.Recipes),
                    Family(Army), Family(Defense), Family(Support), Family(Economy), Cost(Army), Cost(Defense), Cells(Army), Cells(Defense),
                    string.Join(" ", sites.Lanes().Select(v => v.ToString("0.00"))), p.Posts.Count, ours.Sum(x => x.Sent), ours.Sum(x => x.Damage),
                    ours.Sum(x => x.Defense), ours.Sum(x => x.Redirected), falls.ElementAtOrDefault(0).Fell, falls.ElementAtOrDefault(1).Fell,
                    falls.Length == 0 || falls.Length > 1 && falls[1].Fell == falls[0].Fell ? 0 : falls[0].n * 2 - 1, result.Stalled, result.Peak, result.Ticks, result.Outcome,
                    settled.City.Over ? 1 : 0, p.Shop.Count(o => !o.Free && o.Item.Paid > p.Gold),
                    bot.Picks.Count(x => x.Paid > 0), p.Active.Count(x => x.Def.Kind == Defense),
                    string.Join(" ", p.Active.Where(x => x.Def.Kind == Defense).Select(x => x.Key + "=" + result.Contributions.GetValueOrDefault(x.Id))),
                    string.Join(" ", ours.Select(x => x.Redirected)), string.Join(" ", ours.Select(x => x.Bastion))));
                if (settled.City.Over) break;
                run = settled.Continue();
            }
            logs[i] = string.Join("\n", rows);
        });
        File.WriteAllLines(Dir + "trials.csv", ["id,seed,faction,leader,style,round,wins,losses,foe,foeWins,gold,bank,income,cells,used,reserve,bought,sold,rolls,expensive,blocked,moves,sites,active,links,gear,ability,demand,food,expansion,picks,keywords,recipes,army,defenses,support,economy,armyCost,defenseCost,armyCells,defenseCells,lanes,posts,sent,damage,defenseDamage,redirected,first,second,firstWinner,stalled,peak,ticks,outcome,terminal,unaffordableAtEnd,paid,forts,fortDamage,redirectByLane,bastions", .. logs]);
    }
    // Controlled fixtures isolate one purchase, or change only lane distribution.
    // These are never eligible for matchmaking or the bundled pack.
    static Plan Fixture(int seed, string style, bool enemy = false)
    {
        var p = Plan.Start((uint)seed, Race.Humans, Chief.Alchemist);
        p.Items.Clear(); p.Posts.Clear();
        for (int x = 0; x < 6; x++) for (int y = 0; y < 6; y++) p.Land.Add(new(x, y));
        var last = style switch { "moderate" => "bow", "heavy" => "cannon", "siege" => "siege", "garrison" => "guard", _ => "archery" };
        string[] keys = ["barracks", "barracks", style == "heavy" ? "bow" : style == "garrison" ? "guard" : "archery", last, "grain"];
        int index = 0;
        foreach (var key in keys)
        {
            var a = Market.Make(p, key, Catalogue.All[key].Price, (enemy ? "opposing" : "controlled") + index);
            p.Items.Add(a);
            var position = index switch
            {
                0 => new GeometryCell(0, 0),
                1 => new GeometryCell(2, 0),
                2 => new GeometryCell(0, 2),
                3 => new GeometryCell(3, 2),
                _ => new GeometryCell(0, 4)
            };
            // Fixed positions leave the interchangeable slot in the same orientation.
            p = Planning.Try(p, new(Op.Move, a.Id, Pos: position)).Require();
            if (a.Def.Kind == Army)
            {
                int lane = style == "one" ? 0 : style == "two" ? index % 2 : style == "three" && index == 3 ? 1 : index % 3;
                p = Planning.Try(p, new(Op.Assign, a.Id, Lane: (lane + seed) % 3)).Require();
            }
            else if (a.Def.Kind == Defense) p = Planning.Try(p, new(Op.Deploy, a.Id, 0, new(2, 0), Lane: (index + seed) % 3)).Require();
            index++;
        }
        return p;
    }
    static void Controls()
    {
        string[] styles = ["pure", "moderate", "heavy", "three", "two", "one", "siege", "garrison"];
        List<string> logs = ["seed,style,rival,budget,side,outcome,ticks,defense,enemyDefense,ownHp,foeHp,stalled"];
        foreach (int seed in Enumerable.Range(101, 24))
        {
            var plans = styles.ToDictionary(k => k, k => Fixture(seed, k));
            foreach (string style in styles)
                foreach (string rival in new[] { "pure", "two", "heavy", "siege" })
                    foreach (int side in new[] { 0, 1 })
                    {
                        var a = plans[style]; var b = Fixture(seed, rival, true);
                        var fight = side == 0 ? new Battle(a, b) : new Battle(b, a);
                        var r = fight.Finish();
                        var ours = r.Lanes[side]; var theirs = r.Lanes[1 - side];
                        logs.Add(string.Join(",", seed, style, rival, a.Items.Sum(i => i.Paid), side, side == 0 ? r.Outcome : -r.Outcome, r.Ticks,
                            ours.Sum(s => s.Defense), theirs.Sum(s => s.Defense), ours.Sum(s => s.Bastion), theirs.Sum(s => s.Bastion), r.Stalled));
                    }
        }
        File.WriteAllLines(Dir + "controls.csv", logs);
        HoldTests();
    }
    static void HoldTests()
    {
        List<string> logs = ["seed,attack,defense,side,cost,arrival,held,damage"];
        foreach (int seed in Enumerable.Range(101, 24))
            foreach (string attack in new[] { "merc", "stables", "siege" })
                foreach (string defense in new[] { "empty", "archery", "bow", "guard", "ballista" })
                    foreach (int side in new[] { 0, 1 })
                    {
                        Plan Single(string id, string label)
                        {
                            var p = Plan.Start((uint)seed, Race.Humans, Chief.Alchemist);
                            p.Items.Clear(); p.Posts.Clear();
                            if (id == "empty") return p;
                            var a = Market.Make(p, id, Catalogue.All[id].Price, label);
                            p.Items.Add(a);
                            p = Planning.Try(p, new(Op.Move, a.Id)).Require();
                            if (a.Def.Kind == Defense) p = Planning.Try(p, new(Op.Deploy, a.Id, 0, new(2, 0), Lane: 1)).Require();
                            return p;
                        }
                        var a = Single(defense, "hold"); var b = Single(attack, "attack");
                        var fight = side == 0 ? new Battle(a, b) : new Battle(b, a);
                        int first = 0;
                        while (fight.Result == null)
                        {
                            fight.Step();
                            if (first == 0 && fight.Scores[side][1].Bastion < Battle.Hp) first = fight.Tick;
                        }
                        var score = fight.Scores[side][1];
                        logs.Add(string.Join(",", seed, attack, defense, side, a.Items.Sum(i => i.Paid), first, score.Bastion > 0 ? 1 : 0, score.Damage));
                    }
        File.WriteAllLines(Dir + "holds.csv", logs);
    }
    static void Tables()
    {
        string Name(string key) => Catalogue.All[key].Name;
        List<string> rows = ["# Shared catalogue", "", "Every faction can acquire the same ordinary items. Craft-only prices show nominal value. Resale uses actual paid gold. Each x marks a cell and / starts another row. Timing is in tenths of a second. Speed is in tenths of a field unit per second. Stats precede keywords, gear, leaders and the 1.12 defense hit and 1.30 defense HP factors. All physical items roll a [keyword](KEYWORDS.md) and can be primary ingredients where listed in [recipes](RECIPES.md).", "",
            "| ID | Item | Role | Shape | Gold | Tier | Base effect | HP / hit / range / speed / delay / armor | Ability or fit |",
            "|---|---|---|---|---:|---|---|---|---|"];
        foreach (var d in Catalogue.All.Values)
        {
            string body = d.Body is { } b ? $"{b.Hp} / {b.Hit} / {b.Range} / {b.Speed} / {b.Delay} / {b.Armor}" : "";
            rows.Add($"| {d.Id} | {d.Name} | {d.Kind} | {d.Shape} | {d.Price} | {(d.Crafted ? "Craft" : d.Rarity.ToString())} | {d.Description} | {body} | {d.Role}{d.Fits} |");
        }
        rows.AddRange(["", "## Abilities", "", "Pikes double hits against horses. Horses deal 1.7× damage to ranged troops. Siege prioritizes structures in reach, dealing 2.8× to buildings and 0.65× to units. Breakers bypass armor. Drain heals 30% of direct damage against troops. Healers prioritize the most missing allied HP in reach. Blast deals 40% to surrounding troops. Pierce deals 70% to one troop behind the target. Slow halves movement for two seconds. Guards defend their home radius. A beacon adds 30% to nearby allied hits. Walls and gates block the road. See [design](DESIGN.md) for deployment.", "", "Overlay fit uses the printed role. Any includes all physical sites. Attack requires positive hit, Gold requires base gold, Ranged requires at least five reach. Area requires an extendable pattern and Directional needs a front, ray or two-ahead pattern. A matching intrinsic drain, splash, pierce or slow excludes redundant gear. The same overlay cannot occupy two slots on a site."]);
        File.WriteAllLines(Dir + "CATALOGUE.md", rows);
        File.WriteAllLines(Dir + "RECIPES.md", ["# Crafting", "", "Choose the primary first. Its ID, keyword roll, permanent level, lane and compatible gear carry over. The second item and its field positions disappear. Its gear and any incompatible primary gear return to reserve. The result retains its origin and rotation when it fits, otherwise it goes to reserve. Crafted defenses must be redeployed. All recipes stay within the primary role and accept its keyword. A crafted site has two sockets before the Alchemist bonus.", "", "| Primary | Consumed | Result | Shape | Effect |", "|---|---|---|---|---|", .. Catalogue.Recipes.Select(r => $"| {Name(r.Primary)} | {Name(r.Other)} | {Name(r.Result)} | {Catalogue.All[r.Result].Shape} | {Catalogue.All[r.Result].Description} |")]);
        File.WriteAllLines(Dir + "patterns.md", ["| Pattern | Counts | Roll |", "|---|---|---|", .. Enum.GetValues<Pattern>().Select(w => $"| {w} | {Spatial.Rule(w)} | {Spatial.Base(w)}–{Spatial.Base(w) + 3}% |")]);
    }
}
