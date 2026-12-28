using BackpackClash.Simulation.Siege;
using System.Diagnostics;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Contains("--terrain"))
{
    foreach (var scenario in new[] { Scenario.Founding, Scenario.River, Scenario.Fortress })
    {
        var maps = Enumerable.Range(0, 1000).Select(n => Kingdom.Land(n, scenario)).ToArray();
        foreach (var ground in Enum.GetValues<Ground>())
        {
            var counts = maps.Select(m => m.Map.Count(t => t == ground)).ToArray();
            Console.WriteLine($"{scenario} {ground}  min {counts.Min()}  mean {counts.Average():F1}  max {counts.Max()}");
        }
    }
    return;
}

if (args.Contains("--pockets"))
{
    Console.WriteLine("seed,rival,station,farm_x,farm_y,farm_held,raids,keep_damage,loss");
    foreach (var seed in Rules.Seeds)
        foreach (var rival in Enum.GetValues<Rival>())
            foreach (var pocket in new[] { true, false })
            {
                var g = new Campaign(new(seed, rival, Scenario: Scenario.Farmland));
                var site = g.Player.City.First(b => b.Kind == Site.Farm);
                var target = pocket ? site : g.Player.City[0];
                g.Edit(k =>
                {
                    k = k.Clear(null, false);
                    var positions = Rules.Rectangle(new(Rules.Strip, 0), Rules.Width - Rules.Strip, Rules.Height)
                        .OrderBy(c => c.Distance(target.At));
                    foreach (var p in Rules.Troops) k = k.Formation(p, false, positions);
                    return k;
                });
                if (!g.Commit()) throw new InvalidOperationException();
                while (g.Phase == Phase.Battle) g.Step();
                Console.WriteLine($"{seed},{rival},{target.Kind},{site.At.X},{site.At.Y},{g.Home.Health(site) > 0},{g.Home.Raids},{g.Home.KeepDamage},{g.Home.Loss}");
            }
    return;
}

bool bench = args.Contains("--bench");
bool splitTest = args.Contains("--split");
Console.WriteLine("scenario,seed,style,rival,attack_target,round,home_hp,enemy_hp,outcome,seconds," +
    "home_result,home_seconds,home_loss,home_keep_damage,home_raids,home_breaches,home_destroyed," +
    "enemy_result,enemy_seconds,enemy_loss,enemy_keep_damage,enemy_raids,enemy_breaches,enemy_destroyed," +
    "army,opponent,attack,defense,invaders,guards,ram,build_left,simulation_ms,home_remaining,away_remaining,last_home_hit,last_enemy_hit");
foreach (int seed in Rules.Seeds)
    foreach (var rival in Enum.GetValues<Rival>())
        foreach (var style in bench ? new[] { Rival.Engineers } : splitTest ? new[] { Rival.Raiders } : Enum.GetValues<Rival>())
            foreach (int split in splitTest ? new[] { 35, 65, 85, 100 } : new[] { 0 })
            {
                var settings = new Settings(seed, rival, bench ? Difficulty.Hard : Difficulty.Normal,
                    bench ? Scenario.GrandSiege : Scenario.Founding, args.Contains("--reverse"));
                var game = new Campaign(settings);
                do
                {
                    if (!bench || game.Round > 1)
                        game.Edit(k => Scenarios.Plan(k, settings with { Opponent = style }, game.Round, split == 0 ? null : split));
                    var timer = Stopwatch.StartNew();
                    if (!game.Commit()) throw new InvalidOperationException("Illegal plan.");
                    int lastHome = 0, lastAway = 0;
                    while (game.Phase == Phase.Battle)
                    {
                        game.Step();
                        if (game.Home.Hits.Count > 0) lastHome = game.Home.Hits[^1].Tick;
                        if (game.Away.Hits.Count > 0) lastAway = game.Away.Hits[^1].Tick;
                    }
                    timer.Stop();
                    var army = game.Player.Posts;
                    Console.WriteLine($"{settings.Scenario},{seed},{style},{rival},{split},{game.Round}," +
                        $"{game.HomeLife},{game.AwayLife},{game.Outcome},{game.Tick / (double)Rules.TickRate:F1}," +
                        $"{Describe(game.Home)},{Describe(game.Away)},{army.Length},{game.Cpu.Posts.Length}," +
                        $"{army.Count(p => p.Attack)},{army.Count(p => !p.Attack)},{game.Cpu.Posts.Count(p => p.Attack)}," +
                        $"{army.Count(p => p.Unit == Product.Guard)},{army.Count(p => p.Unit == Product.Ram)}," +
                        $"{game.Player.Allowance},{timer.Elapsed.TotalMilliseconds:F2}," +
                        $"{game.Home.Raiders},{game.Away.Raiders},{lastHome / 10.0:F1},{lastAway / 10.0:F1}");
                } while (game.Next());
            }

static string Describe(Front front)
{
    var lost = string.Join('|', front.Events.Where(e => e.Destroyed).Select(e => e.Site.Kind));
    return $"{front.Result},{front.Tick / (double)Rules.TickRate:F1},{front.Loss},{front.KeepDamage}," +
        $"{front.Raids},{front.Breaches},{lost}";
}
