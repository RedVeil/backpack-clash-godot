using System.Text.Json.Nodes;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Territory;
using Xunit;
using static BackpackClash.Simulation.Sides.BattleSide;

namespace BackpackClash.Simulation.Tests;

public class FoodIntegrationTests
{
    private const string Seed = "mulberry32-1:11";
    private const string Barracks = "barracks-2", Farm = "farm-3", Archery = "archery-4";
    private static readonly PlaceBuildingCommand Infantry = new("barracks", 7, 3, 2);
    private static readonly PlaceBuildingCommand Field = new("farm", 4, 4);
    private static readonly PlaceBuildingCommand Range = new("archery", 0, 3);

    internal static RunState Start(Action<JsonNode>? edit = null)
    {
        var config = FoodRules.NormalGame(G07TestSupport.LoadDev().Config.Body);
        var body = JsonNode.Parse(config.Body.GetRawText())!;
        body["territory"]!["terrain"]!["fertile"]!["foodBonus"] = 0;
        edit?.Invoke(body);
        config = ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
        var prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings);
        return RunBootstrap.CreateProceduralRun(config, prepared, Seed);
    }

    internal static RunState Execute(RunState run, params GameplayCommand[] commands)
    {
        foreach (var command in commands)
            run = Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, command)).Run;
        return run;
    }

    private static FoodAllocation Current(RunState run) => FoodNetwork.ForCity(run.Config, run.City).Allocation;
    private static RunState Pair() => Execute(Start(), Infantry, Field, Range);
    private static BattleSession Fight(RunState run) =>
        Execute(run, new CommitCityCommand(), new BeginBattleCommand()).Commitment!.Combat;

    private static Structure PlayerBuilding(BattleSession battle, string id) =>
        battle.World.Buildings.Single(b => b.Id == id && b.Side == Player);

    [Fact]
    public void NormalGameHasFoodAndAffordableStarters()
    {
        var run = MapSession.Generate(G07TestSupport.RepoRoot, Seed).Run;
        Assert.NotNull(run.Config.Food);
        Assert.Equal(0.5, run.Procedural.Terrain["fertile"].FoodBonus);
        Assert.Equal(34, Execute(run, Infantry, Field).City.Gold);
        Assert.Equal(72, StarterOpponents.CreateLibrary(run, new MemorySnapshotStore()).Entries.Count);
        Assert.Equal(1, Current(Execute(run, Infantry, Field)).Consumers[Barracks].ProductionSpeed);
    }

    [Theory]
    [InlineData("version", "\"v2\"")]
    [InlineData("defaultPriority", "\"urgent\"")]
    [InlineData("demands.barracks", "-1")]
    [InlineData("demands.wall", "4")]
    [InlineData("producers.farm.capacity", "-1")]
    [InlineData("producers.farm.range", "1.5")]
    [InlineData("producers.farm.range", "33")]
    [InlineData("producers.wall", "{\"capacity\":6,\"range\":4}")]
    public void InvalidEconomyRejected(string path, string json)
    {
        Assert.Throws<ConfigValidationException>(() => Start(body =>
        {
            var keys = path.Split('.');
            var obj = keys.SkipLast(1).Aggregate(body["economy"]!, (node, key) => node[key]!);
            obj[keys[^1]] = JsonNode.Parse(json);
        }));
    }

    [Fact]
    public void ZeroDemandIsSelfSufficientAndDefaultPriorityCanBeOverridden()
    {
        var run = Execute(Start(body =>
        {
            body["economy"]!["defaultPriority"] = "low";
            body["economy"]!["demands"]!["barracks"] = 0;
            body["economy"]!["producers"]!["farm"]!["capacity"] = 0;
        }), Infantry, Field);
        Assert.Equal(FoodPriority.Low, run.City.Buildings[1].Priority);
        Assert.Equal(0, Current(run).Summary.Available);
        Assert.Equal(1, Current(run).Consumers[Barracks].ProductionSpeed);
        Assert.True(Fight(run).RunToCompletion().PlayerSpawned > 0);
        var normal = Execute(run, new SetFoodPriorityCommand(Barracks, FoodPriority.Normal));
        Assert.Equal(FoodPriority.Normal, Reload(normal).City.Buildings[1].Priority);
    }

    [Fact]
    public void BuildPreviewsAreReadOnlyAndIncludeNetworkWideDeltas()
    {
        var run = Execute(Start(), Infantry, Field);
        var before = RunSaveJson.Write(RunSave.Capture(run));
        var preview = FoodNetwork.Preview(run, Range);
        Assert.Same(preview, FoodNetwork.Preview(run, Range));
        Assert.Same(preview.Before, Current(run));
        Assert.Equal(1, preview.Before.Consumers[Barracks].Satisfaction);
        Assert.Equal(0.75, preview.After!.Consumers[Barracks].Satisfaction);
        Assert.Equal(0.75, preview.After.Consumers[Archery].Satisfaction);
        Assert.Null(FoodNetwork.Preview(run, Field).After);
        var move = (from y in Enumerable.Range(0, 18)
                    from x in Enumerable.Range(0, 2)
                    let cmd = new MoveBuildingCommand(Farm, x, y, 1)
                    where FoodNetwork.Preview(run, cmd).After?.Summary.Unsupplied == 1
                    select cmd).First();
        Assert.Equal(0, Current(Execute(run, move)).Consumers[Barracks].Received);
        Assert.Equal(before, RunSaveJson.Write(RunSave.Capture(run)));

        run = Execute(run, Range);
        var upgrade = FoodNetwork.Preview(run, new UpgradeBuildingCommand(Farm, "plantation"));
        Assert.Null(upgrade.After); // Only four gold left.
        var funded = run with { City = run.City with { Gold = 100 } };
        Assert.Equal(9, FoodNetwork.Preview(funded, new UpgradeBuildingCommand(Farm, "plantation")).After!.Summary.Available);
        var upgradeView = FoodView.City(funded, new UpgradeBuildingCommand(Farm, "plantation"))!;
        Assert.Contains("Capacity 6 → 9", upgradeView.Projection);
        Assert.Equal(2, upgradeView.ChangedFrom.Count);
        var priority = new SetFoodPriorityCommand(Archery, FoodPriority.High);
        var after = FoodNetwork.Preview(run, priority).After!;
        Assert.Equal(4, after.Consumers[Archery].Received);
        Assert.Equal(2, after.Consumers[Barracks].Received);
        Assert.Equal(3, Current(run).Consumers[Barracks].Received);
        Assert.Equal(after.Summary, Current(Execute(run, priority)).Summary);
        Assert.Throws<ArgumentException>(() => FoodNetwork.Preview(run, new CommitCityCommand()));
    }

    [Fact]
    public void PriorityValidationAndUpgradePreserveIdentityAndPlacement()
    {
        var run = Execute(Start(), Infantry, Field);
        foreach (var command in new SetFoodPriorityCommand[]
                 { new("missing", FoodPriority.Low), new(Farm, FoodPriority.High), new(Barracks, (FoodPriority)9) })
            Assert.Same(run, Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(run, command)).Run);
        var change = new SetFoodPriorityCommand(Barracks, FoodPriority.High);
        var changed = Execute(run, change);
        Assert.Equal(run.City.Gold, changed.City.Gold);
        Assert.Equal(run.City.Buildings[1] with { Priority = FoodPriority.High }, changed.City.Buildings[1]);
        var upgrade = new UpgradeBuildingCommand(Barracks, "guardhouse");
        var preview = FoodNetwork.Preview(changed, upgrade);
        Assert.Equal(FoodPriority.High, preview.After!.Consumers[Barracks].Consumer.Priority);
        var upgraded = Execute(changed, upgrade);
        Assert.Equal(changed.City.Buildings[1] with { Kind = "guardhouse" }, upgraded.City.Buildings[1]);
        foreach (var phase in new[] { GameplayPhase.Committed, GameplayPhase.Battle, GameplayPhase.Settled })
            Assert.Equal("wrong-phase", GameplayCommands.Evaluate(upgraded with { Phase = phase }, change).Code);
    }

    [Fact]
    public void TerrainBonusUsesOnlyOccupiedCellsAndMovesWithRotatedFootprint()
    {
        var run = Start(body =>
        {
            body["territory"]!["terrain"]!["fertile"]!["foodBonus"] = 0.5;
            foreach (var kind in new[] { "farm", "ranch", "plantation", "supplyDepot" })
            {
                body["buildings"]![kind]!["w"] = 2;
                body["buildings"]![kind]!["h"] = 1;
            }
        });
        var map = run.City.Territory.Map!;
        var codes = Enumerable.Repeat(TerrainKinds.MapCodeFor("grass"), map.Terrain.Length).ToArray();
        codes[4 * (map.Width + map.NeutralWidth) + 5] = TerrainKinds.MapCodeFor("fertile");
        var territory = run.City.Territory with { Map = map with { Terrain = new string(codes), Ownership = new string('1', map.Ownership.Length) } };
        run = run with { City = run.City with { Territory = territory } };
        run = Execute(run, Infantry, Field);
        Assert.Equal(0.25, Current(run).Producers[Farm].Source.TerrainBonus);
        Assert.Equal(7.5, Current(run).Summary.Available);
        Assert.Contains("+ 1.5 terrain", FoodView.City(run)!.Inspect(Farm));
        var rotate = new MoveBuildingCommand(Farm, 4, 4, 1);
        Assert.Equal(6, FoodNetwork.Preview(run, rotate).After!.Summary.Available);
        Assert.Equal(6, Current(Execute(run, rotate)).Summary.Available);
        var move = new MoveBuildingCommand(Farm, 15, 15, 1);
        Assert.Equal(6, FoodNetwork.Preview(run, move).After!.Summary.Available);
        var view = FoodView.City(run, move)!;
        Assert.Single(view.Food.Producers);
        Assert.Contains(Barracks, view.ChangedFrom.Keys);
        Assert.NotEqual(FoodView.City(run)!.Areas[Farm], view.Areas[Farm]);
        var moved = Execute(run, move);
        Assert.Equal(1, moved.City.Buildings[2].Rot);
        Assert.Equal(0, Current(moved).Summary.Allocated);
        Assert.Equal(6, Current(moved).Summary.Available);
    }

    [Fact]
    public void InclusiveManhattanRadiusIgnoresOutputsAndDoesNotRelay()
    {
        var run = Start();
        PlacedBuilding Make(string kind, string id, int x, int y, int rot = 0) =>
            PlacedBuilding.Make(run.Config, kind, id, x, y, rot);
        var farm = Make("farm", "a", 0, 0);
        var consumers = new[] { Make("barracks", "b", 6, 0, 2), Make("archery", "c", 6, 3, 2),
            Make("archery", "d", 10, 0), Make("wall", "wall", 4, 1) };
        var city = run.City with { Buildings = [farm, .. consumers] };
        var net = FoodNetwork.ForCity(run.Config, city);
        Assert.Equal(new FoodLink("a", "b"), Assert.Single(net.Eligible));
        Assert.Equal(2, net.Allocation.Summary.Unsupplied);
        Assert.Equal(2, net.Allocation.Summary.Unused);
    }

    [Fact]
    public void UnsuppliedMilitaryNeverPulses()
    {
        var battle = Fight(Execute(Start(), Infantry));
        var b = PlayerBuilding(battle, Barracks);
        Assert.Equal(0, battle.RunToCompletion().PlayerSpawned);
        Assert.Equal(b.Interval, b.Cooldown);
        Assert.Equal(0, b.Charge);
    }

    [Fact]
    public void LegacyConfigStillTreatsMilitaryIntervalAsSustainingActivity()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        Assert.Null(config.Food);
        var run = Execute(RunBootstrap.CreateProceduralRun(config, prepared, Seed), Infantry);
        var battle = Execute(run, new CommitCityCommand(), new BeginBattleCommand()).Commitment!.Combat;
        Assert.False(battle.IsComplete);
        Assert.All(battle.World.Buildings.Where(b => b.Spec.IsMilitary), b => Assert.Equal(1, b.ProductionSpeed));
    }

    [Fact]
    public void UnsuppliedMirrorCitiesEndAtOpeningTick()
    {
        var battle = Fight(Execute(Start(), Infantry));
        Assert.False(battle.AdvanceTick());
        Assert.Equal("armies-gone", battle.Result!.EndReason);
        Assert.Equal(0, battle.Tick);
        Assert.Empty(battle.World.Units);
    }

    [Fact]
    public void LosingFinalFoodProducerEndsIdleBattle()
    {
        var battle = Fight(Execute(Start(), Infantry, Field));
        Assert.Empty(battle.World.Units);
        foreach (var farm in battle.World.Buildings.Where(b => b.Spec.Id == "farm").ToArray())
            farm.Hp = 0;
        battle.AdvanceTick();
        Assert.False(battle.AdvanceTick());
        Assert.Equal("armies-gone", battle.Result!.EndReason);
    }

    [Fact]
    public void PrepaidQueueKeepsBattleAliveWithoutSupply()
    {
        var battle = Fight(Execute(Start(), Infantry, Field));
        var b = PlayerBuilding(battle, Barracks);
        b.Queue = 2;
        PlayerBuilding(battle, Farm).Hp = 0;
        battle.AdvanceTick();
        Assert.Equal(0, b.ProductionSpeed);
        Assert.False(battle.IsComplete);
        Assert.True(battle.RunToCompletion().PlayerSpawned >= 2);
    }

    [Fact]
    public void PartialSupplySustainsIdleBattle()
    {
        var battle = Fight(Pair());
        Assert.False(battle.IsComplete);
        Assert.All(battle.World.Buildings.Where(b => b.Spec.IsMilitary), b => Assert.True(b.ProductionSpeed > 0));
        Assert.True(battle.AdvanceTick());
        Assert.False(battle.IsComplete);
    }

    [Fact]
    public void LivingUnitsPreventIdleTerminationDespiteUnsuppliedMilitary()
    {
        var run = Execute(Start(), Infantry, Field);
        var battle = Fight(run);
        PlayerBuilding(battle, Farm).Hp = 0;
        battle.AdvanceTick();
        var field = battle.BattlefieldField;
        GridCoord? cell = null;
        for (int y = 0; y < field.Height && cell == null; y++)
        for (int x = 0; x < field.Width && cell == null; x++)
        {
            var candidate = new GridCoord(x, y);
            if (battle.World.Free([candidate])) cell = candidate;
        }
        Assert.NotNull(cell);
        battle.World.Add(new Fighter(99, Player, run.Config.Units["guard"], [cell.Value]));
        Assert.True(battle.AdvanceTick());
        Assert.False(battle.IsComplete);
    }

    [Fact]
    public void SpeedsChangeOnlyAfterDeathBatchWithoutResetOrCrossCitySupply()
    {
        var run = Pair();
        var commitment = Execute(run, new CommitCityCommand(), new BeginBattleCommand()).Commitment!;
        var battle = commitment.Combat;
        var b = PlayerBuilding(battle, Barracks);
        var original = battle.Food(Player);
        var enemy = battle.Food(Enemy);
        Assert.Equal(0.75, b.ProductionSpeed);
        for (int i = 0; i < 20; i++) battle.AdvanceTick();
        Assert.Same(original, battle.Food(Player));
        Assert.Equal(b.Interval - 20 * battle.TickDuration * 0.75, b.Cooldown, 10);
        PlayerBuilding(battle, Archery).Hp = 0;
        battle.AdvanceTick();
        Assert.Equal(1, b.ProductionSpeed);
        Assert.Equal(b.Interval - 21 * battle.TickDuration * 0.75, b.Cooldown, 10);
        Assert.Equal(2, battle.Food(Player).Summary.Unused);
        var live = FoodView.Battle(commitment.Prepared, battle.Food(Player), 0);
        Assert.False(live.Sites.ContainsKey(Archery));
        Assert.Contains("100%", live.Inspect(Barracks));
        PlayerBuilding(battle, Farm).Hp = 0;
        var previous = b.Cooldown;
        battle.AdvanceTick();
        Assert.Equal(previous - battle.TickDuration, b.Cooldown);
        Assert.Equal(0, b.ProductionSpeed);
        for (int i = 0; i < 100; i++) battle.AdvanceTick();
        Assert.Equal(previous - battle.TickDuration, b.Cooldown);
        var starved = FoodView.Battle(commitment.Prepared, battle.Food(Player), 0);
        Assert.Empty(starved.Areas);
        Assert.Contains("No supplier", starved.Inspect(Barracks));
        Assert.Same(enemy, battle.Food(Enemy));
        Assert.Equal(2, Current(run).Summary.Partial);
        Assert.Equal(4, run.City.Buildings.Count);
    }

    [Fact]
    public void SimultaneousDeathsAndRestorationAfterPriorityReservation()
    {
        var run = Execute(Start(body => body["economy"]!["producers"]!["farm"]!["capacity"] = 4),
            Infantry, Field, Range, new SetFoodPriorityCommand(Archery, FoodPriority.High));
        var battle = Fight(run);
        var b = PlayerBuilding(battle, Barracks);
        b.Cooldown = b.Interval / 2;
        for (int i = 0; i < 30; i++) battle.AdvanceTick();
        Assert.Equal(b.Interval / 2, b.Cooldown);
        PlayerBuilding(battle, Archery).Hp = 0;
        battle.AdvanceTick();
        Assert.Equal(b.Interval / 2, b.Cooldown);
        battle.AdvanceTick();
        Assert.Equal(b.Interval / 2 - battle.TickDuration, b.Cooldown);
        var batch = Fight(run);
        PlayerBuilding(batch, Archery).Hp = PlayerBuilding(batch, Farm).Hp = 0;
        int revision = batch.LiveNavigationRevision;
        batch.AdvanceTick();
        Assert.Equal(revision + 1, batch.LiveNavigationRevision);
        Assert.Equal(2, batch.Current.BuildingDeaths.Length);
        Assert.Empty(batch.Food(Player).Producers);
        Assert.Equal(0, Assert.Single(batch.Food(Player).Consumers).Value.Received);
    }

    [Fact]
    public void BlockedOutputKeepsReservationAndEarnedCycle()
    {
        var run = Pair();
        var battle = Fight(run);
        var b = PlayerBuilding(battle, Barracks);
        b.Cooldown = 0.01;
        var blocker = new Fighter(99, Player, run.Config.Units["guard"], [b.Output!.Value.Cell]);
        battle.World.Add(blocker);
        battle.AdvanceTick();
        Assert.Empty(battle.Current.Spawns);
        Assert.Equal(3, battle.Food(Player).Consumers[Barracks].Received);
        Assert.Equal(3, battle.Food(Player).Consumers[Archery].Received);
        Assert.Equal(0, b.Queue);
        Assert.Equal(1, b.Charge);
        blocker.Hp = 0;
        battle.AdvanceTick();
        Assert.Contains(battle.Current.Spawns, s => s.BuildingId == Barracks);
    }

    [Fact]
    public void ScarChargeAndModifiedBatchSurviveProducerLossWithoutGoldUpkeep()
    {
        var demo = InfluenceDemo.Create(Start().Config);
        var run = demo with { City = demo.City with { Gold = 0, Buildings = demo.City.Buildings.Select(b =>
            b.Id == Barracks ? b with { Scarred = true } : b).ToArray() } };
        var battle = Fight(run);
        var b = PlayerBuilding(battle, Barracks);
        Assert.Equal(2, b.SpawnCount);
        b.Cooldown = 0;
        battle.AdvanceTick();
        Assert.Equal(run.Config.ScarYield, b.Charge);
        Assert.Empty(battle.Current.Spawns);
        b.Cooldown = 0;
        PlayerBuilding(battle, Farm).Hp = 0;
        battle.AdvanceTick();
        Assert.Equal(1, b.Queue);
        Assert.Equal(1, b.SpawnCount);
        Assert.Equal(0, b.ProductionSpeed);
        Assert.Equal(0, battle.Current.Resources.PlayerGold);
        Assert.Single(battle.Current.Spawns);
        battle.AdvanceTick();
        Assert.Equal(1, b.Queue);
        battle.AdvanceTick();
        Assert.Single(battle.Current.Spawns);
        Assert.Equal(0, b.Queue);
        Assert.Equal(2, battle.Current.Units.Count(u => u.Side == Player));
        Assert.All(battle.Current.Units, u => Assert.Equal(run.Config.Units[u.Kind].Hp, u.Hp));
    }

    [Fact]
    public void SnapshotIdentityIncludesPriorityAndRejectsForgedValues()
    {
        var run = Pair();
        var original = RunSave.Capture(run).City;
        var changed = RunSave.Capture(Execute(run, new SetFoodPriorityCommand(Barracks, FoodPriority.Low))).City;
        Assert.NotEqual(original.ContentId(), changed.ContentId());
        Assert.Equal(original.LayoutId(), changed.LayoutId());
        foreach (var (index, value) in new[] { (1, (FoodPriority)12), (2, FoodPriority.High) })
        {
            var invalid = original with
            {
                Buildings = original.Buildings.SetItem(index, original.Buildings[index] with { Priority = value })
            };
            Assert.Throws<SnapshotValidationException>(() =>
                SnapshotReconstruction.Restore(invalid, run.Config, run.Prepared, buildPhase: true));
        }
    }

    private static RunState Reload(RunState run) =>
        RunReconstruction.Restore(RunSaveJson.Read(RunSaveJson.Write(RunSave.Capture(run))), run.Config, run.Prepared);

    [Fact]
    public void PrioritiesRoundTripThroughRecordingRecoverySettlementAndNextBuild()
    {
        var run = Execute(Pair(), new SetFoodPriorityCommand(Barracks, FoodPriority.High));
        var restored = Reload(run);
        Assert.Equal(4, Current(restored).Consumers[Barracks].Received);
        Assert.DoesNotContain("Received", RunSaveJson.Write(RunSave.Capture(run)));
        var store = new MemorySnapshotStore();
        var committed = Execute(restored, new CommitCityCommand());
        Assert.True(new SnapshotLibrary(store).RecordCommit(committed));
        var library = new SnapshotLibrary(store);
        var row = Assert.Single(library.Entries);
        var opponent = library.Load(row, run.Config, run.Prepared)!;
        Assert.Equal(FoodPriority.High, opponent.Buildings[1].Priority);
        var match = Execute(Start(), new CommitCityCommand(new LocalOpponentProvider(library)));
        Assert.Equal(OpponentSource.Recorded, match.Commitment!.Opponent.Source);
        Assert.Equal(4, match.Commitment.Combat.Food(Enemy).Consumers[Barracks].Received);
        var active = Execute(Reload(committed), new BeginBattleCommand());
        var combat = active.Commitment!.Combat;
        for (int i = 0; i < 130; i++) Assert.True(combat.AdvanceTick());
        var resumed = Reload(active);
        var replay = resumed.Commitment!.Combat;
        Assert.Contains("High", FoodView.Battle(resumed.Commitment.Prepared, replay.Food(Player), 0).Inspect(Barracks));
        Assert.Equal(SnapshotJson.Write(combat.Current), SnapshotJson.Write(replay.Current));
        var result = combat.RunToCompletion();
        Assert.Equal(SnapshotJson.Write(result), SnapshotJson.Write(replay.RunToCompletion()));
        var settled = Reload(Execute(resumed, new ApplyBattleResultCommand(resumed.Commitment.Id, replay.Result!)));
        var next = Execute(settled, new BeginBuildPhaseCommand());
        Assert.Equal(result.PlayerEndGold + result.Loot + run.Config.Stipend, next.City.Gold);
        Assert.True(next.City.Buildings[1].Locked);
        Assert.Equal(FoodPriority.High, next.City.Buildings[1].Priority);
        var changed = Execute(next, new SetFoodPriorityCommand(Barracks, FoodPriority.Low));
        Assert.Equal(next.City.Gold, changed.City.Gold);
        Assert.Equal(2, Current(changed).Consumers[Barracks].Received);
    }

    [Fact]
    public void LegacyBytesRemainReadableOnlyWithLegacyRules()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        var old = Execute(RunBootstrap.CreateProceduralRun(config, prepared, Seed), Infantry, new CommitCityCommand());
        var saves = new MemoryRunSaveStore();
        var prior = new RunAutosave(saves, config, prepared);
        Assert.True(prior.Save(old), prior.Error);
        var bytes = saves.Read(SaveFile.Active)!;
        Assert.DoesNotContain("Priority", bytes);
        var run = Start();
        var incompatible = new RunAutosave(saves, run.Config, run.Prepared).Load();
        Assert.Null(incompatible.Run);
        Assert.Contains("changed", incompatible.Message);
        Assert.Equal(bytes, saves.Read(SaveFile.Active));
        Assert.NotNull(prior.Load().Run);
        var library = new SnapshotLibrary(new MemorySnapshotStore());
        Assert.True(library.RecordCommit(old));
        var entry = Assert.Single(library.Entries);
        Assert.Equal(SnapshotStatus.Incompatible, library.Status(entry, run.Config));
        Assert.Null(library.Load(entry, run.Config, run.Prepared));
        Assert.NotNull(library.Load(entry, config, prepared));
    }
}
