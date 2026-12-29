using System.Diagnostics;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;

internal static class ArmyTrials
{
    internal static void Play(string[] args)
    {
        var config = ArmyCatalogue.Load(Directory.GetCurrentDirectory());
        var prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings);
        var seeds = args.Contains("--pilot") ? new uint[] { 17 } : [17, 42, 91];
        var jobs = (from seed in seeds from a in Armies.Leaders from b in Armies.Leaders select (seed, a, b)).ToArray();
        Console.WriteLine("seed,left,right,style,round,result,end,seconds,peak,spawn,enemySpawn,damage,keepDamage,taken,keepTaken,income,spent,bank,sectors,sites,food,used,shortage,levels,gear,enemyLevels,enemyGear,reverse,ms");
        var watch = Stopwatch.StartNew();
        var rows = new List<string>[jobs.Length];
        Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, index =>
        {
            var (seed, a, b) = jobs[index];
            var style = seed switch { 17 => Rival.Vanguard, 42 => Rival.Citadel, _ => Rival.Siege };
            var match = new ClashMatch(seed, style, Difficulty.Standard, Opening.Empty, new(a.Race,a.Id), new(b.Race,b.Id));
            var run = match.Start(config, prepared);
            var opponent = match.Opponent();
            void Apply(GameplayCommand command) => run = GameplayCommands.Execute(run, command) switch
            {
                CommandResult.Success ok => ok.Run,
                CommandResult.Rejection error => throw new InvalidOperationException($"{match.Key} {run.Round} {error.Message}"),
                _ => throw new InvalidOperationException()
            };
            var records = rows[index] = [];
            while (!run.Over)
            {
                double initial = run.City.Gold;
                run = ArmyPlans.Spend(run, style, Difficulty.Standard);
                Apply(new CommitCityCommand(opponent));
                Apply(new BeginBattleCommand());
                var combat = run.Commitment!.Combat;
                var field = run.Commitment.Prepared;
                var timer = Stopwatch.StartNew();
                var result = combat.RunToCompletion();
                timer.Stop();
                string reverse = "";
                if (!args.Contains("--pilot"))
                {
                    var flip = (BattlePreparationResult.Ok)BattlePreparation.PrepareBattle(
                        field.Cities[1], field.Cities[0], config, prepared, field.Seed);
                    reverse = new BattleSession(flip.Context).RunToCompletion().Outcome switch
                    {
                        "win" => "loss", "loss" => "win", _ => "draw"
                    };
                }
                double Damage(BattleSide side, bool keep) => combat.Current.Buildings
                    .Where(x => x.Side == side && (!keep || x.Kind == "keep")).Sum(x => x.MaxHp - Math.Max(0, x.Hp));
                var food = new CityReadout(run).Food.Summary;
                string City(int i) => string.Join(" ", field.Cities[i].Buildings.Select(s => $"{s.Kind}:{field.Cities[i].Kit!.Level(s.Id)}"));
                string Gear(int i) => string.Join(" ", field.Cities[i].Kit!.Items.Where(item => item.Site != null).Select(item => item.Kind));
                records.Add($"{seed},{a.Id},{b.Id},{style},{run.Round},{result.Outcome},{result.EndReason},{result.Duration:0.0}," +
                    $"{combat.PeakLivingUnits},{result.PlayerSpawned},{result.EnemySpawned},{Damage(BattleSide.Enemy,false):0.0},{Damage(BattleSide.Enemy,true):0.0}," +
                    $"{Damage(BattleSide.Player,false):0.0},{Damage(BattleSide.Player,true):0.0},{result.PlayerEndGold-run.City.Gold},{initial-run.City.Gold},{run.City.Gold}," +
                    $"{run.City.Territory.Map!.Acquired/9},{run.City.Buildings.Count},{food.Available:0.##},{food.Allocated:0.##},{food.Unsatisfied:0.##}," +
                    $"{City(0)},{Gear(0)},{City(1)},{Gear(1)},{reverse},{timer.Elapsed.TotalMilliseconds:0.0}");
                Apply(new ApplyBattleResultCommand(run.Commitment.Id, result));
                if (!run.Over) Apply(new BeginBuildPhaseCommand());
            }
            Console.Error.WriteLine($"{index} {match.Key} {run.Wins}-{run.Losses} {watch.Elapsed.TotalSeconds:0.0}s");
        });
        foreach (var list in rows)
            foreach (var record in list) Console.WriteLine(record);
    }
}
