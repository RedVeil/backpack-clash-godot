using System.Globalization;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;

// Run from the repository root. Write one CSV row per settled round, including a side-swapped control.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var config = ClashRules.Load(Directory.GetCurrentDirectory());
var prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings);
Console.WriteLine("seed,rival,strategy,round,result,end,seconds,damage_taken,damage_dealt,deployed,opposing_deployed," +
    "sites_lost,sites_destroyed,tiles_bought,gold_held,swapped_result_from_original_perspective,layout");
foreach (uint seed in new uint[] { 17, 42, 91 })
foreach (var rival in Enum.GetValues<Rival>())
foreach (var strategy in Enum.GetValues<Strategy>())
{
    var match = new ClashMatch(seed, rival, Difficulty.Standard, Opening.Quick);
    var run = match.Start(config, prepared);
    void Apply(GameplayCommand command) =>
        run = ((CommandResult.Success)GameplayCommands.Execute(run, command)).Run;
    while (!run.Over)
    {
        run = Spend(run, strategy);
        Apply(new CommitCityCommand(match.Opponent()));
        Apply(new BeginBattleCommand());
        var battle = run.Commitment!.Combat;
        var result = battle.RunToCompletion();
        var field = run.Commitment.Prepared;
        var reversed = (BattlePreparationResult.Ok)BattlePreparation.PrepareBattle(
            field.Cities[1], field.Cities[0], config, prepared, field.Seed);
        var control = new BattleSession(reversed.Context).RunToCompletion().Outcome switch
        {
            "win" => "loss", "loss" => "win", _ => "draw"
        };
        double Damage(BattleSide side)
        {
            var keep = battle.Current.Buildings.Single(b => b.Side == side && b.Kind == "keep");
            return keep.MaxHp - keep.Hp;
        }
        Console.WriteLine($"{seed},{rival},{strategy},{run.Round},{result.Outcome},{result.EndReason},{result.Duration:0.0}," +
            $"{Damage(BattleSide.Player):0},{Damage(BattleSide.Enemy):0},{result.PlayerSpawned},{result.EnemySpawned}," +
            $"{result.PlayerDestroyedIds.Length},{result.EnemyDestroyedIds.Length},{run.City.Territory.Map!.Acquired}," +
            $"{run.City.Gold},{control},{string.Join(" ", run.City.Buildings.Select(b => b.Kind))}");
        Apply(new ApplyBattleResultCommand(run.Commitment.Id, result));
        if (!run.Over) Apply(new BeginBuildPhaseCommand());
    }
}

static RunState Spend(RunState run, Strategy strategy)
{
    // Legal purchases in priority order, skipping unaffordable or occupied sites.
    var keep = run.City.Buildings[0];
    void Try(GameplayCommand command)
    {
        if (GameplayCommands.Execute(run, command) is CommandResult.Success ok &&
            !DeploymentPreview.Inspect(ok.Run).Any(w => w.Risk is DeploymentRisk.Blocked or DeploymentRisk.Sealed))
            run = ok.Run;
    }
    void Place(string kind, int x, int y, int rotation = 0)
    {
        if (PlacementRuntime.BuildingAt(run.City.Buildings, keep.X + x, keep.Y + y) == null)
            Try(new PlaceBuildingCommand(kind, keep.X + x, keep.Y + y, rotation));
    }
    void Upgrade(string kind, string target)
    {
        if (run.City.Buildings.FirstOrDefault(b => b.Kind == kind) is { } site)
            Try(new UpgradeBuildingCommand(site.Id, target));
    }
    if (strategy == Strategy.Dense)
    {
        Place("smithy", 4, 0, 1);
        Upgrade("barracks", "guardhouse");
        Upgrade("smithy", "weaponsmith");
        Place("smithy", 5, 5);
        Upgrade("smithy", "armoury");
        Place("academy", 0, 4);
        Upgrade("farm", "plantation");
        if (run.City.Gold >= 35) run = CityPlan.Extend(run, "archery", 4, 7);
    }
    else if (strategy == Strategy.Expand || run.Round > 1)
    {
        Place("archery", 4, 5);
        Upgrade("farm", "plantation");
        Place("farm", 0, 4);
        if (strategy == Strategy.Recover)
        {
            Upgrade("archery", "crossbowmen");
            Upgrade("barracks", "pikemenCamp");
            Place("smithy", 4, 0, 1);
            if (run.Round >= 3)
            {
                if (run.City.Buildings.All(b => b.Kind is not ("workshop" or "catapultWorks")))
                    run = CityPlan.Extend(run, "workshop", 0, 6);
                Upgrade("workshop", "catapultWorks");
                Upgrade("smithy", "weaponsmith");
            }
        }
        else if (run.City.Gold >= 30)
        {
            run = CityPlan.Extend(run, run.Round == 3 ? "workshop" : "archery", 7, 1);
            run = CityPlan.Extend(run, "farm", 7, 0);
        }
    }
    return run;
}

enum Strategy { Dense, Expand, Recover }
