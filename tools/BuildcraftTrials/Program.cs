using System.Globalization;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sim;

// Each strategy plays all other formations per seed. The left city settles real income,
// scars and comeback rewards. The enemy follows the same ghost budget as the game.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Contains("--a5")) { KingdomTrials.Play(args); return; }
if (args.Contains("--a4")) { SnapshotTrials.Play(args); return; }
if (args.Contains("--a3")) { ArmyTrials.Play(args); return; }
var config = ClashRules.LoadBuildcraft(Directory.GetCurrentDirectory());
var prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings);
var strategies = Enum.GetValues<Rival>();
Console.WriteLine("seed,strategy,rival,round,result,end,seconds,spawned,enemy_spawned,lost,killed,sectors,sites,gold,unmet,equipped,swapped,city,gear");
foreach (uint seed in new uint[] { 17, 42, 91 })
foreach (var strategy in strategies)
foreach (int offset in Enumerable.Range(1, strategies.Length - 1))
{
    var rival = strategies[((int)strategy + offset) % strategies.Length];
    var match = new ClashMatch(seed, rival, Difficulty.Standard, Opening.Empty);
    var run = match.Start(config, prepared);
    var opponent = match.Opponent();
    void Apply(GameplayCommand command) =>
        run = ((CommandResult.Success)GameplayCommands.Execute(run, command)).Run;
    while (!run.Over)
    {
        run = BuildcraftPlans.Spend(run, strategy, Difficulty.Standard);
        Apply(new CommitCityCommand(opponent));
        Apply(new BeginBattleCommand());
        var result = run.Commitment!.Combat.RunToCompletion();
        var field = run.Commitment.Prepared;
        var reversed = (BattlePreparationResult.Ok)BattlePreparation.PrepareBattle(
            field.Cities[1], field.Cities[0], config, prepared, field.Seed);
        var control = new BattleSession(reversed.Context).RunToCompletion().Outcome switch
        {
            "win" => "loss", "loss" => "win", _ => "draw"
        };
        var items = run.City.Kit!.Items.Where(i => i.Site != null).ToArray();
        Console.WriteLine($"{seed},{strategy},{rival},{run.Round},{result.Outcome},{result.EndReason},{result.Duration:0.0}," +
            $"{result.PlayerSpawned},{result.EnemySpawned},{result.PlayerDestroyedIds.Length},{result.EnemyDestroyedIds.Length}," +
            $"{run.City.Territory.Map!.Acquired / 9},{run.City.Buildings.Count},{run.City.Gold}," +
            $"{new CityReadout(run).Food.Summary.Unsatisfied:0.##},{items.Length},{control}," +
            $"{string.Join(" ", run.City.Buildings.Select(b => b.Kind))},{string.Join(" ", items.Select(i => i.Kind))}");
        Apply(new ApplyBattleResultCommand(run.Commitment.Id, result));
        if (!run.Over) Apply(new BeginBuildPhaseCommand());
    }
}
