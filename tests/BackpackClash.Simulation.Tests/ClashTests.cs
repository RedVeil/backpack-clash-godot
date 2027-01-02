using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using static BackpackClash.Simulation.Sides.BattleSide;
using static BackpackClash.Simulation.Tests.FoodIntegrationTests;

namespace BackpackClash.Simulation.Tests;

public class ClashTests
{
    internal static readonly GameConfigRoot Config = ClashRules.Load(G07TestSupport.RepoRoot);
    internal static readonly PreparedProceduralTerritory Prepared =
        ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)Config.Territory!).Details, Config.Buildings);
    private static RunState Start(Opening opening = Opening.Quick, uint seed = 42) =>
        new ClashMatch(seed, Rival.Vanguard, Difficulty.Standard, opening).Start(Config, Prepared);

    private static RunState Restore(RunState run) => RunReconstruction.Restore(
        RunSaveJson.Read(RunSaveJson.Write(RunSave.Capture(run))), Config, Prepared);

    [Theory]
    [InlineData(17)]
    [InlineData(42)]
    [InlineData(91)]
    public void StartsArePlayableAndRepeatable(uint seed)
    {
        var run = Start(seed: seed);
        Assert.InRange(run.City.Territory.StartingTileCount, 72, 79);
        Assert.Equal(44, run.City.Gold);
        Assert.Equal(4, new CityReadout(run).Food.Summary.Allocated);
        Assert.Equal(run.City.Territory.Map, Start(seed: seed).City.Territory.Map);
        Assert.Equal(3, run.FreeLandUnlocks);
        Assert.Empty(DeploymentPreview.Inspect(run));
        var example = Start(Opening.Midgame, seed);
        var view = new CityReadout(example);
        Assert.Equal(48, view.Support["barracks-3"].Armor);
        Assert.Equal(8, view.Food.Summary.Allocated);
        Assert.Equal(10, view.Food.Summary.Available);
        Assert.True(GameplayCommands.Evaluate(example, new CommitCityCommand(ClashMatch.FromRun(example).Opponent())).Legal);
    }

    [Fact]
    public void EverySpecializationKeepsItsGeometryAndDoor()
    {
        foreach (var b in Config.Buildings.Values)
        {
            var family = b.UpgradeOf ?? b.Id;
            Assert.True(family == "keep" || ShopCatalog.CanBuy(Config, family));
            for (int r = 0; r < 4; r++)
            {
                var a = FootprintGeometry.RotateFootprint(b.Footprint, r);
                var parent = FootprintGeometry.RotateFootprint(Config.Buildings[family].Footprint, r);
                Assert.Equal(parent.Cells.ToArray(), a.Cells.ToArray());
                Assert.Equal(parent.Output, a.Output);
                Assert.Equal(b.IsMilitary, a.Output != null);
                int count = family switch
                {
                    "keep" => 16, "barracks" => 9, "archery" or "stables" or "workshop" => 8,
                    "academy" or "smithy" or "temple" => 6, "wall" => 1, _ => 4
                };
                Assert.Equal(count, a.Cells.Length);
                if (b.IsMilitary) Assert.Equal(r, a.Output!.Value.Facing);
            }
        }
        var run = Execute(Start(Opening.Empty), new PlaceBuildingCommand("archery", 6, 8),
            new PlaceBuildingCommand("wall", 6, 8), new UpgradeBuildingCommand("archery-2", "longbowmen"));
        Assert.Equal("wall", PlacementRuntime.BuildingAt(run.City.Buildings, 6, 8)!.Kind);
        Assert.Equal("overlap", GameplayCommands.Evaluate(run, new MoveBuildingCommand("archery-2", 6, 8, 1)).Code);
        Assert.Equal(8, Restore(run).City.Buildings[1].Cells.Count);
    }

    [Fact]
    public void ShiftMillAndTradeOneSmithTargetWithoutDoubleCounting()
    {
        var run = Start(Opening.Midgame);
        var before = new CityReadout(run);
        Assert.Equal(2, before.Support.Links.Count(l => l.Target == "barracks-3"));
        var moved = CityPlan.AcquireAndBuild(run, new MoveBuildingCommand("temple-6", 9, 5, 0));
        Assert.NotNull(moved);
        var after = new CityReadout(moved);
        Assert.Equal(6, after.Food.Summary.Available);
        Assert.Equal(3, after.Food.Consumers["barracks-3"].Received);
        Assert.Equal(3, after.Food.Consumers["archery-7"].Received);
        Assert.Equal(4, after.Buildings["barracks-3"].WaveSeconds);
        var swap = Execute(moved, new MoveBuildingCommand("smithy-4", 2, 10, 2));
        var layout = new CityReadout(swap);
        Assert.Equal(24, layout.Support["barracks-3"].Armor);
        Assert.Equal(48, layout.Support["archery-7"].Armor);
        var priority = Execute(swap, new SetFoodPriorityCommand("archery-7", FoodPriority.High));
        Assert.Equal(2, new CityReadout(priority).Food.Consumers["barracks-3"].Received);
        var sold = Restore(Execute(priority, new SellBuildingCommand("smithy-5")));
        Assert.Equal(0, new CityReadout(sold).Support["barracks-3"].Armor);
        Assert.Equal(24, new CityReadout(sold).Support["archery-7"].Armor);
        Assert.Equal(8, sold.City.NextId);
        Assert.False(GameplayCommands.Evaluate(run, new SellBuildingCommand("keep-1")).Legal);
    }

    [Fact]
    public void RotateStripAndPreviewWholeNetwork()
    {
        var run = Execute(Start(), new PlaceBuildingCommand("academy", 2, 10));
        var first = new CityReadout(run);
        Assert.Equal(32, first.Support["barracks-3"].Haste);
        Assert.Equal(12, SupportMap.Area(Config, run.City.Buildings[^1], 21, 21).Count);
        var turned = Execute(run, new MoveBuildingCommand("academy-4", 2, 10, 2));
        Assert.Equal(2, turned.City.Buildings[^1].Rot);
        Assert.Equal(0, new CityReadout(turned).Support["barracks-3"].Haste);
        var example = Start(Opening.Midgame);
        var preview = FoodNetwork.Preview(example, new SellBuildingCommand("temple-6"));
        Assert.Equal(2, preview.After!.Summary.Unsatisfied);
        Assert.Equal(0, preview.Before.Summary.Unsatisfied);
    }

    [Fact]
    public void DestructionUpdatesBothProjectedCitiesButVeteransKeepTheirEquipment()
    {
        var run = Execute(Start(Opening.Midgame), new UpgradeBuildingCommand("smithy-4", "weaponsmith"),
            new CommitCityCommand(), new BeginBattleCommand());
        var battle = run.Commitment!.Combat;
        while (battle.Time < 3.2) battle.AdvanceTick();
        var guard = battle.World.Units.Single(u => u.Side == Player && u.Spec.Id == "guard");
        Assert.Equal(44 / 144d, guard.Reduction, 10);
        Assert.Equal(12, guard.Spec.Damage);
        Assert.Equal(guard.Reduction, battle.World.Units.Single(u => u.Side == Enemy && u.Spec.Id == "guard").Reduction);
        foreach (var b in battle.World.Buildings.Where(b => b.Side == Player && b.Id is "smithy-4" or "temple-6"))
            b.Hp = 0;
        battle.AdvanceTick();
        Assert.Equal(6, battle.Food(Player).Summary.Available);
        Assert.Equal(10, battle.Food(Enemy).Summary.Available);
        Assert.Equal(24, battle.SupportFor(Player)!["barracks-3"].Armor);
        Assert.Equal(44 / 144d, guard.Reduction, 10);
        while (battle.Time < 7.3) battle.AdvanceTick();
        var next = battle.World.Units.Last(u => u.Side == Player && u.Spec.Id == "guard");
        Assert.NotSame(guard, next);
        Assert.Equal(24 / 124d, next.Reduction, 10);
        Assert.Equal(10, next.Spec.Damage);
    }

    [Fact]
    public void StrandedExitRepairAndDeferredAcceleratedSpawns()
    {
        var closed = Execute(Start(), new PlaceBuildingCommand("wall", 9, 9));
        Assert.Equal("stranded", GameplayCommands.Evaluate(closed, new CommitCityCommand()).Code);
        var old = closed with { City = closed.City with { Buildings = PlacementRuntime.LockAllBuildings(closed.City.Buildings) } };
        Assert.Equal(0, GameplayCommands.Evaluate(old, new MoveBuildingCommand("wall-4", 9, 8, 0)).GoldDelta);
        var run = Execute(old, new MoveBuildingCommand("wall-4", 9, 8, 0), new PlaceBuildingCommand("academy", 2, 10),
            new CommitCityCommand(), new BeginBattleCommand());
        var combat = run.Commitment!.Combat;
        var site = combat.World.Buildings.Single(b => b.Side == Player && b.Id == "barracks-3");
        var door = site.Output!.Value.Cell;
        Assert.True(combat.World.ReservedOutputBlocks(Enemy, door));
        var blocker = new Fighter(900, Player, Config.Units["guard"] with { Speed = 0 }, [door]);
        combat.World.Add(blocker);
        while (combat.Time < 2.5) combat.AdvanceTick();
        Assert.True(site.SpawnReady);
        Assert.Equal(1.32, site.ProductionSpeed, 6);
        blocker.Hp = 0;
        combat.AdvanceTick();
        Assert.Equal(door, combat.Current.Spawns.Single(s => s.Side == Player).Cell);
    }

    [Fact]
    public void ScarDelaysFirstWaveAndGoldWithoutDroppingEither()
    {
        var run = Start();
        var damaged = run.City.Buildings.Select(b => b with { Scarred = Config.Buildings[b.Kind].Scars }).ToList();
        run = run with { City = run.City with { Buildings = damaged } };
        var projection = new CityReadout(run);
        Assert.Equal(3 / 0.85, projection.Buildings["barracks-3"].WaveSeconds, 8);
        Assert.Equal(12 / 0.85, projection.Buildings["farm-2"].WaveSeconds, 8);
        var battle = Execute(run, new CommitCityCommand(), new BeginBattleCommand()).Commitment!.Combat;
        while (battle.Time < 5 && !battle.Current.Spawns.Any(s => s.Side == Player)) battle.AdvanceTick();
        Assert.InRange(battle.Time, 3 / 0.85, 3 / 0.85 + battle.TickDuration);
        Assert.Equal(1, battle.FieldCount(Player, "barracks-3"));
        while (battle.Time < 16 && battle.Current.Resources.PlayerGold == run.City.Gold) battle.AdvanceTick();
        Assert.InRange(battle.Time, 12 / 0.85, 12 / 0.85 + battle.TickDuration);
        Assert.Equal(run.City.Gold + 1, battle.Current.Resources.PlayerGold);
        Assert.False(Config.Buildings["smithy"].Scars);
    }

    [Fact]
    public void UpgradedArmorIsCappedAndSalePreservesTheOtherSource()
    {
        var run = Execute(Start(Opening.Midgame), new UpgradeBuildingCommand("smithy-4", "armoury"),
            new UpgradeBuildingCommand("smithy-5", "armoury"));
        var armor = new CityReadout(run).Support["barracks-3"];
        Assert.Equal(70, armor.Armor);
        Assert.Equal(70 / 170d, armor.Reduction, 9);
        var sold = Execute(run, new SellBuildingCommand("smithy-4"));
        Assert.Equal(42, new CityReadout(sold).Support["barracks-3"].Armor);
        Assert.Equal(28, sold.City.Gold - run.City.Gold);
        Assert.Throws<InvalidDataException>(() => RunReconstruction.Restore(
            RunSave.Capture(sold) with { RunKey = "A/17/Unknown/Standard/Quick" }, Config, Prepared));
    }

    [Theory]
    [InlineData(0, false, "draw")]
    [InlineData(0, true, "win")]
    [InlineData(1, true, "loss")]
    public void TimeoutUsesKeepHealthThenSitesLost(int damage, bool destroyEnemyFarm, string outcome)
    {
        var prepared = Execute(Start(), new CommitCityCommand()).Commitment!.Prepared;
        var battle = new BattleSession(prepared, new(Duration: 1));
        battle.World.Buildings.Single(b => b.Side == Player && b.Id == "keep-1").Hp -= damage;
        if (destroyEnemyFarm) battle.World.Buildings.Single(b => b.Side == Enemy && b.Id == "farm-2").Hp = 0;
        var result = battle.RunToCompletion();
        Assert.Equal("timeout", result.EndReason);
        Assert.Equal(outcome, result.Outcome);
    }

    [Theory]
    [InlineData(Rival.Vanguard, Difficulty.Relaxed)]
    [InlineData(Rival.Vanguard, Difficulty.Standard)]
    [InlineData(Rival.Vanguard, Difficulty.Veteran)]
    [InlineData(Rival.Citadel, Difficulty.Relaxed)]
    [InlineData(Rival.Citadel, Difficulty.Standard)]
    [InlineData(Rival.Citadel, Difficulty.Veteran)]
    public void RivalsCanDevelopThroughFinalMidgameRound(Rival rival, Difficulty difficulty)
    {
        var opponent = new ClashOpponent(new(91, rival, difficulty, Opening.Midgame));
        var first = opponent.Build(Config, Prepared, 1);
        var last = opponent.Build(Config, Prepared, 5);
        Assert.True(last.City.Gold >= 0);
        Assert.True(last.City.Buildings.Count > first.City.Buildings.Count);
        Assert.DoesNotContain(DeploymentPreview.Inspect(last), w => w.Risk is DeploymentRisk.Blocked or DeploymentRisk.Sealed);
        Assert.True(GameplayCommands.Evaluate(last, new CommitCityCommand()).Legal);
        var repeated = opponent.Build(Config, Prepared, 5);
        string Identity(RunState r) => CitySnapshot.Capture(r.City, SnapshotRules.For(Config)).ContentId();
        Assert.Equal(Identity(last), Identity(repeated));
    }

    [Fact]
    public void CitadelFeedsItsExpansionBeforeBuyingAnotherSpecialization()
    {
        var opponent = new ClashOpponent(new(42, Rival.Citadel, Difficulty.Standard, Opening.Midgame));
        var expanded = opponent.Build(Config, Prepared, 3);
        var supplied = opponent.Build(Config, Prepared, 4);
        Assert.True(new CityReadout(expanded).Food.Summary.Unsatisfied > 0);
        Assert.Equal(0, new CityReadout(supplied).Food.Summary.Unsatisfied, 6);
        Assert.Equal(2, supplied.City.Buildings.Count(b => SupportMap.Family(Config, b.Kind) == "farm"));
        Assert.Contains(supplied.City.Buildings, b => b.Kind == "archery");
    }

    [Fact]
    public void ResumeBattleReplaysExactlyAndLossCanBeRecovered()
    {
        var start = Start();
        var match = ClashMatch.FromRun(start);
        var active = Execute(start, new CommitCityCommand(match.Opponent()), new BeginBattleCommand());
        var original = active.Commitment!.Combat;
        for (int tick = 0; tick < 325; tick++) original.AdvanceTick();
        var resumed = Restore(active);
        var combat = resumed.Commitment!.Combat;
        Assert.Equal(original.Tick, combat.Tick);
        var result = combat.RunToCompletion();
        Assert.Equal(SnapshotJson.Write(original.RunToCompletion()), SnapshotJson.Write(result));
        Assert.Equal("loss", result.Outcome);
        var settled = Restore(Execute(resumed, new ApplyBattleResultCommand(resumed.Commitment.Id, result)));
        Assert.Equal(50, settled.Settlement!.Stipend);
        Assert.Equal(10, settled.FreeLandUnlocks);
        Assert.NotEmpty(settled.Settlement.NewlyScarred);
        var adapted = Execute(settled, new BeginBuildPhaseCommand(), new PlaceBuildingCommand("archery", 6, 11),
            new UpgradeBuildingCommand("archery-4", "crossbowmen"), new UpgradeBuildingCommand("farm-2", "plantation"),
            new PlaceBuildingCommand("farm", 2, 10), new PlaceBuildingCommand("smithy", 6, 6, 1),
            new CommitCityCommand(match.Opponent()), new BeginBattleCommand());
        var c = adapted.Commitment!;
        var recovered = Execute(adapted, new ApplyBattleResultCommand(c.Id, c.Combat.RunToCompletion()));
        Assert.Equal(1, recovered.Wins);
        Assert.NotEmpty(recovered.Settlement!.Recovered);
        var other = G07TestSupport.LoadDev();
        Assert.Throws<IncompatibleSaveException>(() => RunReconstruction.Restore(RunSave.Capture(start),
            other.Config, other.Prepared));
    }
}
