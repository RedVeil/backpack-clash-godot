using System.Text.Json;
using System.Text.Json.Nodes;
using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Influence;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public class InfluenceIntegrationTests
{
    private static RunState Demo() => InfluenceDemo.Create(G07TestSupport.LoadDev().Config);
    private static RunState Execute(RunState run, GameplayCommand command) =>
        Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, command)).Run;
    private static RunState StartBattle(RunState run) =>
        Execute(Execute(run, new CommitCityCommand()), new BeginBattleCommand());

    private static RunState ExecuteAdjacentWall(RunState run, PlacedBuilding focus)
    {
        foreach (var cell in focus.Cells)
        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
        {
            var wall = new PlaceBuildingCommand("wall", cell.X + dx, cell.Y + dy, 0);
            if (GameplayCommands.Evaluate(run, wall).Legal)
                return Execute(run, wall);
        }
        throw new InvalidOperationException($"No legal wall placement adjacent to {focus.Id}.");
    }

    private static (RunState Run, PlacedBuilding Building) PlaceFirstLegalFarm(RunState run)
    {
        var map = run.City.Territory.Map!;
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            var place = new PlaceBuildingCommand("farm", x, y);
            if (!GameplayCommands.Evaluate(run, place).Legal) continue;
            var placed = Execute(run, place);
            return (placed, placed.City.Buildings.Last(b => b.Kind == "farm"));
        }
        throw new InvalidOperationException("No legal farm placement.");
    }

    private static RunState BootstrapMegaGoldLayout()
    {
        var body = JsonNode.Parse(G07TestSupport.LoadDev().Config.Body.GetRawText())!;
        body["influences"] = JsonNode.Parse(
            """
            [
              {"id":"Mega","source":"wall","relationship":"adjacent","range":1,
               "targetKinds":["farm"],"stat":"goldPulse","magnitude":1000000000,"stacking":"additive"}
            ]
            """);
        body["stipend"] = ConfigLimits.Gold.Max;
        var config = ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
        var prepared = ProceduralTerritoryRules.Prepare(
            ((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings);
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:11");
        Assert.Equal("Mega", Assert.Single(config.Influences).Id);
        Assert.Same(config, run.Config);
        (run, var farm) = PlaceFirstLegalFarm(run);
        run = ExecuteAdjacentWall(run, farm);
        Assert.Equal(ConfigLimits.Gold.Max, BuildingInfluence.ForCity(run.Config, run.City).Value(farm.Id)!.Final);
        (run, var second) = PlaceFirstLegalFarm(run);
        return ExecuteAdjacentWall(run, second);
    }

    private static void AdvanceUntilPlayerGoldChanges(BattleSession combat, double startingGold)
    {
        for (int i = 0; i < 2_000 && !combat.IsComplete; i++)
        {
            Assert.True(combat.AdvanceTick());
            if (combat.Current.Resources.PlayerGold != startingGold)
                return;
        }
        throw new InvalidOperationException("Battle ended or timed out before the first eco pulse.");
    }

    [Fact]
    public void ReadOnlyMoveAndUpgradeRecomputeCurrentKindsAndContacts()
    {
        var run = Demo();
        var builder = new CityBuilderInteraction(run);
        builder.SelectBuilding("farm-3");
        var selected = builder.Influence!;
        Assert.Equal(InfluenceRole.Both, selected.Role("barracks-2"));
        Assert.Equal(8, selected.Inspection.Incoming!.Final);
        builder.SetHover(5, 6);
        Assert.Same(selected, builder.Influence);
        builder.BeginMove("farm-3");
        builder.SetHover(4, 4);
        Assert.Equal(2, builder.Influence!.Inspection.Outgoing.Single().Final);
        var map = run.City.Territory.Map!;
        var moves = from y in Enumerable.Range(0, map.Height)
                    from x in Enumerable.Range(0, map.Width)
                    where x <= 1 && GameplayCommands.Evaluate(run, new MoveBuildingCommand("farm-3", x, y, 0)).Legal
                    select (x, y);
        var far = moves.First();
        builder.SetHover(far.x, far.y);
        var preview = builder.Influence!;
        Assert.Empty(preview.Inspection.Outgoing);
        Assert.Equal(6, preview.Inspection.Incoming!.Final);
        Assert.False(builder.SetHover(far.x, far.y));
        Assert.Same(preview, builder.Influence);
        Assert.Same(run, builder.Run);
        Assert.True(builder.TryExecuteAt(far.x, far.y, false));
        builder.SelectBuilding("barracks-2");
        Assert.Equal(1, builder.Influence!.Inspection.Incoming!.Final);
        builder.ResetRun(run);
        builder.SelectBuilding("barracks-2");
        Assert.True(builder.TryUpgradeSelected("guardhouse"));
        Assert.Empty(builder.Influence!.Inspection.Outgoing);
        Assert.Equal(2, builder.Influence.Inspection.Incoming!.Final);
        builder.SelectBuilding("farm-3");
        Assert.Equal(6, builder.Influence!.Inspection.Incoming!.Final);
    }

    [Fact]
    public void PreviewExtendsAcrossOwnershipAndClipsAtNeutralEdge()
    {
        var run = Demo();
        var map = run.City.Territory.Map!;
        var builder = new CityBuilderInteraction(run);
        builder.BeginMove("farm-3");
        builder.SetHover(map.Width - 2, 0);
        Assert.False(builder.ActivePreview!.Legal);
        var area = builder.Influence!.Inspection.Area;
        Assert.Contains(area, c => c.X >= map.Width);
        Assert.All(area, c =>
        {
            Assert.InRange(c.X, 0, map.Width + map.NeutralWidth - 1);
            Assert.InRange(c.Y, 0, map.Height - 1);
        });
    }

    [Fact]
    public void PlacementAndRotationMatchExecutedLayout()
    {
        var run = Demo();
        var b = new CityBuilderInteraction(RunBootstrap.CreateProceduralRun(run.Config, run.Prepared, run.Seed));
        b.BeginPlace("farm");
        Assert.True(b.TryExecuteAt(4, 4, false));
        b.BeginPlace("barracks");
        b.SetHover(7, 3);
        var first = b.Influence!;
        b.RotatePlacement();
        Assert.NotEqual(first.Inspection.Focus.Cells.ToArray(), b.Influence!.Inspection.Focus.Cells.ToArray());
        b.RotatePlacement();
        var preview = b.Influence!;
        Assert.Equal(InfluenceRole.Both, preview.Role("farm-2"));
        Assert.True(b.TryExecuteAt(7, 3, false));
        b.SelectBuilding("barracks-3");
        Assert.Equal(preview.Details, b.Influence!.Details);
        b.SetInfluenceVisible(false);
        Assert.Null(b.Influence);
        b.SetInfluenceVisible(true);
        Assert.Equal(preview.Details, b.Influence!.Details);
    }

    [Fact]
    public void SimultaneousStrikeCleanupOnlyChangesSubsequentPulsesOnThatSide()
    {
        var run = StartBattle(Demo());
        var battle = run.Commitment!.Combat;
        var enemy = battle.Influence(BattleSide.Enemy)!;
        var player = battle.Influence(BattleSide.Player)!;
        var farm = battle.World.Buildings.Single(b => b.Side == BattleSide.Player && b.Id == "farm-3");
        var barracks = battle.World.Buildings.Single(b => b.Side == BattleSide.Player && b.Id == "barracks-2");
        Assert.NotSame(player, enemy);
        Assert.Equal(2, barracks.SpawnCount);
        farm.Cooldown = battle.TickDuration;
        barracks.Cooldown = battle.TickDuration;
        battle.AdvanceTick();
        Assert.Equal(run.City.Gold + 8 - barracks.Spec.Upkeep.GetValueOrDefault(), battle.Current.Resources.PlayerGold);
        Assert.Single(battle.Current.Spawns);
        Assert.Equal(1, barracks.Queue);
        Assert.Same(player, battle.Influence(BattleSide.Player));

        // Commit a lethal strike against the source in the normal strike phase.
        var cell = farm.Cells.First(c => battle.World.Free([new(c.X - 1, c.Y)]));
        var attacker = new Fighter(999, BattleSide.Enemy, run.Config.Units["guard"], [new(cell.X - 1, cell.Y)])
            { Cooldown = 0 };
        farm.Hp = 1;
        battle.World.Add(attacker);
        var gold = battle.Current.Resources.PlayerGold;
        battle.AdvanceTick();
        Assert.False(farm.Alive);
        Assert.Null(battle.Influence(BattleSide.Player)!.Value("farm-3"));
        Assert.Empty(battle.Influence(BattleSide.Player)!.Value("barracks-2")!.Modifiers);
        Assert.Equal(1, barracks.SpawnCount);
        Assert.Same(enemy, battle.Influence(BattleSide.Enemy));
        Assert.Equal(2, enemy.Value("barracks-2")!.Final);
        Assert.Equal(1, barracks.Queue);
        Assert.Equal(gold, battle.Current.Resources.PlayerGold);
        Assert.Equal(8, BuildingInfluence.ForCity(run.Config, run.City).Value("farm-3")!.Final);
        while (battle.Tick < 50) Assert.True(battle.AdvanceTick());
        Assert.Equal(0, barracks.Queue);
        Assert.Equal(2, battle.World.Units.Count(u => u.Side == BattleSide.Player));
        Assert.Equal(gold, battle.Current.Resources.PlayerGold);
    }

    [Fact]
    public void PreviewDestructionRebuildsOnlyTheChangedSideAndResetRestoresValues()
    {
        Assert.True(BattlefieldPreviewSession.TryCreate(Demo(), true, out var preview, out var error), error);
        var enemy = preview!.Influence(BattleSide.Enemy);
        var cell = preview.OriginalBattle.Buildings[0][1].Cells[0];
        Assert.Equal(8, preview.Influence(BattleSide.Player)!.Value("farm-3")!.Final);
        Assert.True(preview.TryRemoveBuildingAt(cell.X, cell.Y, out _));
        Assert.Equal(6, preview.Influence(BattleSide.Player)!.Value("farm-3")!.Final);
        Assert.Same(enemy, preview.Influence(BattleSide.Enemy));
        preview.ResetPreviewDestruction();
        Assert.Equal(8, preview.Influence(BattleSide.Player)!.Value("farm-3")!.Final);
    }

    [Fact]
    public void FingerprintsIsolateDemoAndReconstructedOpponentsUseTheirOwnLayout()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        var run = Execute(Demo(), new CommitCityCommand());
        Assert.Empty(config.Influences);
        Assert.Equal("dfecaae8c2f04cb8708e807188d3d876bfdde52c9d5587b60598cbcb5dca1712", SnapshotRules.For(config).Config);
        var snapshot = CitySnapshot.Capture(run.City, SnapshotRules.For(run.Config));
        Assert.NotEqual(SnapshotRules.For(config), snapshot.Rules);
        Assert.Throws<SnapshotValidationException>(() => SnapshotReconstruction.Restore(snapshot, config, prepared));
        var city = SnapshotReconstruction.Restore(snapshot, run.Config, run.Prepared);
        Assert.Equal(8, BuildingInfluence.ForCity(run.Config, city).Value("farm-3")!.Final);
        var empty = RunBootstrap.CreateProceduralRun(run.Config, run.Prepared, run.Seed);
        var result = BattlePreparation.PrepareBattle(empty.City, city, run.Config, run.Prepared, run.Commitment!.Prepared.Seed);
        var combat = new BattleSession(Assert.IsType<BattlePreparationResult.Ok>(result).Context);
        Assert.Null(combat.Influence(BattleSide.Player)!.Value("farm-3"));
        Assert.Equal(8, combat.Influence(BattleSide.Enemy)!.Value("farm-3")!.Final);
    }

    [Fact]
    public void SaveAndReplayWithLiveEffectsMatchesEveryFrameAndNextRound()
    {
        var run = StartBattle(Demo());
        var combat = run.Commitment!.Combat;
        for (int i = 0; i < 95; i++) Assert.True(combat.AdvanceTick());
        var store = new MemoryRunSaveStore();
        var saves = new RunAutosave(store, run.Config, run.Prepared);
        Assert.True(saves.Save(run), saves.Error);
        Assert.DoesNotContain("Modifiers", store.Read(SaveFile.Active)!);
        var (config, prepared) = G07TestSupport.LoadDev();
        Assert.Null(new RunAutosave(store, config, prepared).Load().Run);
        var restored = new RunAutosave(store, run.Config, run.Prepared).Load();
        Assert.NotNull(restored.Run);
        var replay = restored.Run.Commitment!.Combat;
        Assert.Equal(2, replay.Influence(BattleSide.Player)!.Value("barracks-2")!.Final);
        do
        {
            Assert.Equal(JsonSerializer.Serialize(combat.Current), JsonSerializer.Serialize(replay.Current));
            Assert.Equal(combat.AdvanceTick(), replay.AdvanceTick());
        } while (!combat.IsComplete);
        Assert.Equal(SnapshotJson.Write(combat.Result), SnapshotJson.Write(replay.Result));
        var settled = Execute(restored.Run, new ApplyBattleResultCommand(restored.Run.Commitment.Id, replay.Result!));
        var next = Execute(settled, new BeginBuildPhaseCommand());
        Assert.Equal(2, next.Round);
        Assert.Equal(8, BuildingInfluence.ForCity(next.Config, next.City).Value("farm-3")!.Final);
    }

    [Fact]
    public void CombatAndSettlementClampGoldToCatalogueLimit()
    {
        var capped = BootstrapMegaGoldLayout();
        var farms = capped.City.Buildings.Where(b => b.Kind == "farm").ToArray();
        Assert.Equal(2, farms.Length);
        Assert.All(farms, f =>
            Assert.Equal(ConfigLimits.Gold.Max, BuildingInfluence.ForCity(capped.Config, capped.City).Value(f.Id)!.Final));

        var zeroGold = capped with { City = capped.City with { Gold = 0 } };
        zeroGold = StartBattle(zeroGold);
        var scout = zeroGold.Commitment!.Combat;
        Assert.Equal("Mega", Assert.Single(zeroGold.Config.Influences).Id);
        AdvanceUntilPlayerGoldChanges(scout, 0);
        Assert.Equal(ConfigLimits.Gold.Max, scout.Current.Resources.PlayerGold);

        var run = capped with { City = capped.City with { Gold = ConfigLimits.Gold.Max - 3 } };
        run = StartBattle(run);
        var combat = run.Commitment!.Combat;
        var playerLayout = combat.Influence(BattleSide.Player)!;
        foreach (var farm in farms)
        {
            Assert.Equal(ConfigLimits.Gold.Max, playerLayout.Value(farm.Id)!.Final);
            Assert.Equal(ConfigLimits.Gold.Max,
                combat.World.Buildings.Single(b => b.Side == BattleSide.Player && b.Id == farm.Id).GoldPulse);
        }
        AdvanceUntilPlayerGoldChanges(combat, combat.Current.Resources.PlayerGold);
        Assert.Equal(ConfigLimits.Gold.Max, combat.Current.Resources.PlayerGold);

        for (int i = 0; i < 60; i++) Assert.True(combat.AdvanceTick());
        var store = new MemoryRunSaveStore();
        var saves = new RunAutosave(store, run.Config, run.Prepared);
        Assert.True(saves.Save(run), saves.Error);
        var restored = new RunAutosave(store, run.Config, run.Prepared).Load();
        Assert.NotNull(restored.Run);
        var replay = restored.Run.Commitment!.Combat;
        do
        {
            Assert.Equal(JsonSerializer.Serialize(combat.Current), JsonSerializer.Serialize(replay.Current));
            Assert.Equal(combat.AdvanceTick(), replay.AdvanceTick());
        } while (!combat.IsComplete);
        var result = replay.Result!;
        Assert.Equal(SnapshotJson.Write(combat.Result), SnapshotJson.Write(result));
        Assert.True(SnapshotReconstruction.ValidGold(result.PlayerEndGold));
        var settled = Execute(restored.Run, new ApplyBattleResultCommand(restored.Run.Commitment.Id, result));
        Assert.Equal(ConfigLimits.Gold.Max, settled.City.Gold);
        Assert.True(SnapshotReconstruction.ValidGold(settled.City.Gold));
        var snapshot = CitySnapshot.Capture(settled.City, SnapshotRules.For(settled.Config));
        var city = SnapshotReconstruction.Restore(snapshot, settled.Config, settled.Prepared);
        Assert.Equal(ConfigLimits.Gold.Max, city.Gold);
        Assert.True(saves.Save(settled), saves.Error);
        var reloaded = new RunAutosave(store, settled.Config, settled.Prepared).Load().Run!;
        var next = Execute(reloaded, new BeginBuildPhaseCommand());
        Assert.Equal(2, next.Round);
        Assert.True(SnapshotReconstruction.ValidGold(next.City.Gold));
    }

    [Fact]
    public void NoRulesKeepOriginalProductionAndSkipCombatCache()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        var run = StartBattle(StarterOpponents.Profiles[0].Build(RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:11")));
        var battle = run.Commitment!.Combat;
        Assert.Null(battle.Influence(BattleSide.Player));
        Assert.Equal(1, battle.World.Buildings[1].SpawnCount);
        Assert.Equal(6, battle.World.Buildings[2].GoldPulse);
        Assert.Equal(60, battle.RunToCompletion().PlayerEndGold - run.City.Gold);
    }
}
