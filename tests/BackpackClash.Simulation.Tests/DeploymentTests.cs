using System.Text.Json.Nodes;
using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using static BackpackClash.Simulation.Sides.BattleSide;
using static BackpackClash.Simulation.Tests.FoodIntegrationTests;

namespace BackpackClash.Simulation.Tests;

public class DeploymentTests
{
    private static RunState City(int seed) => MapSession.Generate(G07TestSupport.RepoRoot, $"mulberry32-1:{seed}").Run;

    private static RunState Workshop() => Execute(City(29),
        new PlaceBuildingCommand("farm", 8, 12), new PlaceBuildingCommand("workshop", 5, 13, 1));

    private static RunState Shared() => Execute(City(11),
        new PlaceBuildingCommand("barracks", 6, 3, 2), new PlaceBuildingCommand("barracks", 1, 4, 3),
        new PlaceBuildingCommand("farm", 0, 3));

    private static RunState RoundTwo(RunState run)
    {
        var battle = Execute(run, new CommitCityCommand(), new BeginBattleCommand());
        var c = battle.Commitment!;
        return Execute(battle, new ApplyBattleResultCommand(c.Id, c.Combat.RunToCompletion()), new BeginBuildPhaseCommand());
    }

    private static (BattleSession Left, BattleSession Right) Pair(RunState run, string opponent)
    {
        var context = MatchmakingContext.FromRun(run);
        var library = StarterOpponents.CreateLibrary(run, new MemorySnapshotStore());
        var entry = library.Entries.Single(e => e.Round == run.Round && e.RunId == opponent);
        var other = library.Load(entry, run.Config, run.Prepared)!;
        BattleSession Fight(CityState a, CityState b)
        {
            var prepared = Assert.IsType<BattlePreparationResult.Ok>(
                BattlePreparation.PrepareBattle(a, b, run.Config, run.Prepared, context.BattleSeed));
            return new(prepared.Context, new(Diagnostics: true, CollectDecisions: true));
        }
        return (Fight(context.Player, other), Fight(other, context.Player));
    }

    [Fact]
    public void Seed29_SuppliedRamsBacktrackAndLeaveThePocket()
    {
        var run = Workshop();
        var warning = Assert.Single(DeploymentPreview.Inspect(run));
        Assert.Equal(DeploymentRisk.Detour, warning.Risk);
        Assert.Equal(new FootprintCell(4, 15), warning.Exit);
        var (battle, _) = Pair(RoundTwo(run), "Cavalry");
        Assert.Equal("mulberry32-1:1239778351", battle.Seed);
        var paths = new Dictionary<int, HashSet<GridCoord>>();
        var crossed = new HashSet<int>();
        int hits = 0;
        while (battle.AdvanceTick())
        {
            foreach (var u in battle.Current.Units.Where(u => u.Side == Player))
            {
                if (!paths.TryGetValue(u.Id, out var seen)) paths[u.Id] = seen = [];
                if (u.Cell.X >= battle.BattlefieldField.Neutral.X) crossed.Add(u.Id);
                if (u.Moved && !crossed.Contains(u.Id))
                    Assert.True(seen.Add(u.Cell), $"Ram {u.Id} revisited {u.Cell} at {battle.Tick}");
            }
            hits += battle.Current.Attacks.Count(a => a.Side == Player && a.BuildingId != null);
        }
        Assert.Equal(3, battle.Diagnostics!.Sand.ExcludedSpawns);
        Assert.Equal(3, crossed.Count);
        Assert.True(hits > 0);
        Assert.Equal(0, battle.Diagnostics.Sand.TrappedExcluded);
    }

    [Fact]
    public void MidEscapeSaveReplaysEveryRemainingStep()
    {
        var run = Execute(Workshop(), new CommitCityCommand(), new BeginBattleCommand());
        var original = run.Commitment!.Combat;
        while (!original.World.Units.Any(u => u.Side == Player && u.Moved && u.Memory.Excluded))
            Assert.True(original.AdvanceTick());
        var store = new MemoryRunSaveStore();
        var saves = new RunAutosave(store, run.Config, run.Prepared);
        Assert.True(saves.Save(run), saves.Error);
        var resumed = new RunAutosave(store, run.Config, run.Prepared).Load().Run!.Commitment!.Combat;
        do
        {
            Assert.Equal(original.Tick, resumed.Tick);
            Assert.Equal(original.Current.Units.Select(u => (u.Id, u.Cell, u.Hp, u.MoveAcc)),
                resumed.Current.Units.Select(u => (u.Id, u.Cell, u.Hp, u.MoveAcc)));
            Assert.Equal(original.AdvanceTick(), resumed.AdvanceTick());
        } while (!original.IsComplete);
        Assert.Equal(SnapshotJson.Write(original.Result), SnapshotJson.Write(resumed.Result));
    }

    [Theory]
    [InlineData(2, "Ranged")]
    [InlineData(2, "Infantry")]
    [InlineData(29, "Cavalry")]
    [InlineData(11, "Mixed")]
    [InlineData(11, "Defensive")]
    public void SwappingCitiesReflectsEveryTick(int seed, string opponent)
    {
        var run = seed switch
        {
            2 => Execute(RoundTwo(Execute(City(2), new PlaceBuildingCommand("farm", 8, 8),
                new PlaceBuildingCommand("barracks", 5, 13, 1))), new UpgradeBuildingCommand("barracks-3", "guardhouse")),
            29 => RoundTwo(Workshop()),
            _ => Shared(),
        };
        var (left, right) = Pair(run, opponent);
        if (seed == 2) Assert.Equal("mulberry32-1:1133663413", left.Seed);
        int width = left.BattlefieldField.Width;
        // Match by army and spawn order. Global replay IDs can differ on a simultaneous pulse.
        while (left.AdvanceTick())
        {
            Assert.True(right.AdvanceTick());
            var a = left.Current;
            var b = right.Current;
            Assert.Equal(a.Resources.PlayerGold, b.Resources.EnemyGold);
            Assert.Equal(a.Resources.EnemyGold, b.Resources.PlayerGold);
            Assert.Equal(a.NavigationRevision, b.NavigationRevision);
            foreach (var side in new[] { Player, Enemy })
            {
                Assert.True(a.Units.Where(u => u.Side == side)
                    .Select(u => (u.Kind, u.Cell.X, u.Cell.Y, u.Hp, u.MoveAcc, u.Cooldown))
                    .SequenceEqual(b.Units.Where(u => u.Side != side)
                        .Select(u => (u.Kind, width - 1 - u.Cell.X, u.Cell.Y, u.Hp, u.MoveAcc, u.Cooldown))),
                    $"Different {side} units at tick {left.Tick}");
                Assert.True(a.Buildings.Where(x => x.Side == side).Select(x => (x.Id, x.Hp, x.Cycle, x.SpawnCharge))
                    .SequenceEqual(b.Buildings.Where(x => x.Side != side).Select(x => (x.Id, x.Hp, x.Cycle, x.SpawnCharge))),
                    $"Different {side} buildings at tick {left.Tick}");
            }
        }
        Assert.True(right.IsComplete);
        Assert.Equal(left.Tick, right.Tick);
        Assert.Equal(left.Result!.Outcome switch { "win" => "loss", "loss" => "win", _ => "draw" }, right.Result!.Outcome);
        Assert.Equal(left.Result.EndReason, right.Result.EndReason);
        Assert.Equal(0, left.Diagnostics!.Sand.AtomicExecutionFailures + right.Diagnostics!.Sand.AtomicExecutionFailures);
    }

    [Fact]
    public void SharedDoorWarnsBothProducersAndBlockingItStillRejectsCommit()
    {
        var shared = Shared();
        var warnings = DeploymentPreview.Inspect(shared);
        Assert.Equal(2, warnings.Count);
        Assert.All(warnings, w => Assert.Equal(DeploymentRisk.Shared, w.Risk));
        Assert.True(GameplayCommands.Evaluate(shared, new CommitCityCommand()).Legal);
        var blocked = Execute(shared, new PlaceBuildingCommand("wall", 5, 3));
        Assert.All(DeploymentPreview.Inspect(blocked), w => Assert.Equal(DeploymentRisk.Blocked, w.Risk));
        Assert.Equal("output-blocked", GameplayCommands.Evaluate(blocked, new CommitCityCommand()).Code);
        var moved = Execute(blocked, new MoveBuildingCommand("wall-5", 9, 8, 0));
        Assert.Equal(warnings, DeploymentPreview.Inspect(moved));
    }

    [Fact]
    public void SealedDoorIsTacticalAndDestructionReopensTheRoute()
    {
        var run = Execute(Workshop(), new PlaceBuildingCommand("wall", 3, 15),
            new PlaceBuildingCommand("wall", 4, 14), new PlaceBuildingCommand("wall", 4, 16));
        Assert.Equal(DeploymentRisk.Sealed, Assert.Single(DeploymentPreview.Inspect(run)).Risk);
        var (battle, _) = Pair(run, "Cavalry");
        while (battle.Tick < 300 && battle.Diagnostics!.Sand.TrappedExcluded == 0)
            Assert.True(battle.AdvanceTick());
        Assert.True(battle.Diagnostics!.Sand.TrappedExcluded > 0);
        var ram = battle.World.Units.First(u => u.Side == Player);
        battle.World.Buildings.Single(b => b.Side == Player && b.Id == "wall-4").Hp = 0;
        for (int i = 0; i < 80 && ram.Cell.X == 4; i++) battle.AdvanceTick();
        Assert.True(ram.Cell.X < 4);
    }

    [Fact]
    public void ObstructedFarEdgeDoesNotStrandAConnectedArmy()
    {
        var config = City(29).Config;
        var field = G07TestSupport.AssemblePaintedWorld(8, 14, 1, (x, _) => x == 17 ? "rock" : "grass");
        var keep = new Structure("keep", Enemy, config.Buildings["keep"], [new(14, 5)]);
        var world = new CombatWorld(field, TerrainTableRuntime.Provisional, config.Fight,
            [keep], true, spawnProtection: true, reliableDeployment: true);
        var guard = new Fighter(1, Player, config.Units["guard"], [new(2, 5)]);
        world.Add(guard);
        Assert.False(world.Permitted(guard, guard.Cell));
        for (int tick = 1; tick <= 150 && world.Attacks.Count == 0; tick++)
        {
            world.Step(tick);
            world.ApplyStrikes();
        }
        Assert.Contains(world.Attacks, hit => hit.BuildingId == keep.Id);
    }

    [Fact]
    public void V4ReproducesHistoricalOutcomesAndCannotEnterV5MatchmakingOrResume()
    {
        var current = City(2);
        var body = JsonNode.Parse(current.Config.Body.GetRawText())!;
        body["territory"]!["battlefield"]!["combatRules"] = BattlefieldRulesValidation.SandMovementCombatRulesV4;
        var config = ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
        var prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings);
        var old = RunBootstrap.CreateProceduralRun(config, prepared, current.Seed);
        var round = RoundTwo(Execute(old, new PlaceBuildingCommand("farm", 8, 8), new PlaceBuildingCommand("barracks", 5, 13, 1)));
        var run = Execute(round, new UpgradeBuildingCommand("barracks-3", "guardhouse"));
        var (left, right) = Pair(run, "Ranged");
        Assert.Equal(1439, left.RunToCompletion().Ticks);
        Assert.Equal(937, right.RunToCompletion().Ticks);
        var library = new SnapshotLibrary(new MemorySnapshotStore());
        var committed = Execute(run, new CommitCityCommand());
        Assert.True(library.RecordCommit(committed));
        var entry = Assert.Single(library.Entries);
        Assert.Null(library.Load(entry, current.Config, current.Prepared));
        var match = new LocalOpponentProvider(library).SelectOpponent(MatchmakingContext.FromRun(RoundTwo(current)));
        Assert.Equal(OpponentSource.Mirror, match.Info.Source);
        var store = new MemoryRunSaveStore();
        Assert.True(new RunAutosave(store, config, prepared).Save(committed));
        Assert.Null(new RunAutosave(store, current.Config, current.Prepared).Load().Run);
        Assert.NotNull(new RunAutosave(store, config, prepared).Load().Run);
    }
}
