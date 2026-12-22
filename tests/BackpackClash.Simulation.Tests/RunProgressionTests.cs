using System.Text.Json;
using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public class RunProgressionTests
{
    private sealed class Opponent(CityState city) : IOpponentProvider
    {
        public OpponentMatch SelectOpponent(MatchmakingContext context) =>
            context.Prepare(city, new(OpponentSource.Scripted, null, "Test fixture"));
    }

    private static RunState Start(uint seed = 1, string? key = null)
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        return RunBootstrap.CreateProceduralRun(config, prepared, Mulberry32Rng.FormatSeed(seed), key);
    }

    private static RunState Execute(RunState run, GameplayCommand command)
    {
        var preview = GameplayCommands.Evaluate(run, command);
        Assert.True(preview.Legal, preview.Message);
        var ok = Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, command));
        Assert.Equal(preview.GoldDelta, ok.Preview.GoldDelta);
        return ok.Run;
    }

    private static CommandPreview Reject(RunState run, GameplayCommand command, string code)
    {
        Assert.Equal(code, GameplayCommands.Evaluate(run, command).Code);
        var rejection = Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(run, command));
        Assert.Same(run, rejection.Run);
        Assert.Equal(code, rejection.Code);
        return rejection.Preview;
    }

    private static RunState Launch(RunState build, IOpponentProvider? opponent = null) =>
        Execute(Execute(build, new CommitCityCommand(opponent)), new BeginBattleCommand());

    private static ApplyBattleResultCommand Finish(RunState battle) =>
        new(battle.Commitment!.Id, battle.Commitment.Combat.RunToCompletion());

    [Fact]
    public void KeepOnlyCommitmentIsDeterministicSingleUseAndDrawCostsOneLoss()
    {
        var build = Start(key: "run-A");
        var committed = Execute(build, new CommitCityCommand());
        Assert.Equal(GameplayPhase.Committed, committed.Phase);
        Assert.Equal("[\"run-A\",\"mulberry32-1:1\",1]", committed.Commitment!.Id);
        Assert.Equal(Mulberry32Rng.BattleSeed(build.Seed, 1), committed.Commitment.Combat.Seed);
        Reject(committed, new CommitCityCommand(), "wrong-phase");
        Reject(committed, new PlaceBuildingCommand("farm", 0, 4), "wrong-phase");
        Reject(committed, new BeginBuildPhaseCommand(), "wrong-phase");
        var battle = Execute(committed, new BeginBattleCommand());
        Assert.Equal(GameplayPhase.Battle, battle.Phase);
        Reject(committed, new BeginBattleCommand(), "stale-battle");
        Reject(battle, new BeginBattleCommand(), "wrong-phase");
        Reject(battle, new GameplayBuyTileCommand(1, 2, 0), "wrong-phase");
        Reject(battle, new BeginBuildPhaseCommand(), "wrong-phase");
        var command = Finish(battle);
        Assert.Equal("draw", command.Fight.Outcome);
        var settled = Execute(battle, command);
        Assert.Equal((GameplayPhase.Settled, 2, 0, 1), (settled.Phase, settled.Round, settled.Wins, settled.Losses));
        Assert.Equal(build.City.Gold + build.Config.Stipend, settled.City.Gold);
        Reject(settled, command, "already-settled");
        Reject(battle, command, "stale-battle");
        var next = Execute(settled, new BeginBuildPhaseCommand());
        Assert.Null(next.Commitment);
        Assert.Null(next.Settlement);
        Reject(next, new BeginBuildPhaseCommand(), "wrong-phase");
        Reject(next, command, "wrong-phase");
    }

    [Fact]
    public void WrongRunRoundDebugIncompleteAndCopiedResultsCannotSettle()
    {
        var first = Launch(Start(key: "A"));
        var old = Finish(first);
        var next = Launch(Execute(Execute(first, old), new BeginBuildPhaseCommand()));
        var other = Launch(Start(key: "B"));
        Reject(next, old, "stale-battle");
        Reject(other, old, "stale-battle");
        Reject(other, old with { BattleId = other.Commitment!.Id }, "stale-battle");
        var farm = Execute(Start(), new PlaceBuildingCommand("farm", 0, 4));
        var active = Launch(farm);
        var debug = BattlePlaybackSession.FromPrepared(active.Commitment!.Prepared, RunLaunchFingerprint.FromRun(farm));
        var impostor = new ApplyBattleResultCommand(active.Commitment.Id, debug.Combat.RunToCompletion());
        Reject(active, impostor, "incomplete-battle");
        var valid = Finish(active);
        Reject(active, impostor, "stale-battle");
        Reject(active, valid with { Fight = valid.Fight with { Loot = 1000 } }, "stale-battle");
        Execute(active, valid);
    }

    [Fact]
    public void InvalidOutputAndFailedPreparationPreserveExactBuildAndSelection()
    {
        var build = Start();
        var input = G07TestSupport.LoadFixture(CombatBattleFixtureTests.Ranged).Input;
        var illegal = build with { City = G07TestSupport.LoadCity(input.GetProperty("player"), build.Config) };
        var issue = Reject(illegal, new CommitCityCommand(), "output-blocked");
        Assert.Equal("archery-2", issue.BuildingId);
        Assert.Equal(new FootprintCell(3, 11), issue.Output);
        var missingKeep = build.City with { Buildings = [] };
        Reject(build with { City = missingKeep }, new CommitCityCommand(), "invalid-headquarters");
        var badFootprint = build.City with { Buildings = [build.City.Buildings[0] with { W = 1 }] };
        Reject(build with { City = badFootprint }, new CommitCityCommand(), "invalid-footprint");
        var builder = new CityBuilderInteraction(build);
        builder.BeginPlace("farm");
        var coordinator = new RunCoordinator(builder);
        Assert.False(coordinator.Fight(new Opponent(missingKeep)).Legal);
        Assert.Same(build, builder.Run);
        Assert.Equal("farm", builder.PlacementKind);
        Assert.Null(coordinator.Playback);
        Assert.True(coordinator.Fight().Legal);
    }

    [Fact]
    public void UnsupportedCombatAndChangedCommittedCityFailBeforePlayback()
    {
        var run = Start();
        var legacy = run.Procedural.Battlefield with { CombatRules = BattlefieldRulesValidation.SandMovementCombatRulesV2 };
        var prepared = run.Prepared with { Procedural = run.Procedural with { Battlefield = legacy } };
        Reject(run with { Prepared = prepared }, new CommitCityCommand(), "unsupported-mode");
        var committed = Execute(run, new CommitCityCommand());
        Reject(committed with { City = committed.City with { Gold = 0 } }, new BeginBattleCommand(), "stale-battle");
        Reject(committed with { Round = 2 }, new BeginBattleCommand(), "stale-battle");
        Execute(committed, new BeginBattleCommand());
    }

    [Fact]
    public void ActualMixedBattleCarriesProductionUpkeepAndLootOnceAtWinCap()
    {
        var prepared = G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture(CombatBattleFixtureTests.Mixed));
        var run = Start(41);
        run = run with { City = prepared.Cities[0], Wins = run.Config.WinsToEnd - 1, Round = run.Config.WinsToEnd };
        var battle = Launch(run, new Opponent(prepared.Cities[1]));
        var command = Finish(battle);
        Assert.Equal("win", command.Fight.Outcome);
        Assert.Equal(17, command.Fight.PlayerSpawned);
        Assert.Equal(78, command.Fight.PlayerEndGold);
        Assert.Equal(10, command.Fight.Loot);
        var settled = Execute(battle, command);
        Assert.Equal(78 + run.Config.Stipend + 10, settled.City.Gold);
        Assert.Equal(run.Config.WinsToEnd, settled.Wins);
        Assert.Equal(0, settled.Losses);
        Assert.True(settled.Over);
        Assert.Equal(RunEnd.WinCap, settled.EndReason);
        Reject(settled, command, "already-settled");
        Reject(settled, new BeginBuildPhaseCommand(), "run-complete");
        Reject(settled, new CommitCityCommand(), "run-complete");
        Reject(settled, new PlaceBuildingCommand("wall", 1, 1), "run-complete");
    }

    [Fact]
    public void ActualDefeatRestoresDestroyedBuildingsAndOnlyEligibleScarsPersistUntilSurvival()
    {
        var prepared = G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture(CombatBattleFixtureTests.Mixed));
        var run = Start(42) with { City = prepared.Cities[1] };
        var battle = Launch(run, new Opponent(prepared.Cities[0]));
        var command = Finish(battle);
        Assert.Equal("loss", command.Fight.Outcome);
        var settled = Execute(battle, command);
        Assert.Equal((0, 1), (settled.Wins, settled.Losses));
        Assert.Contains("keep-1", command.Fight.PlayerDestroyedIds);
        Assert.False(settled.City.Buildings[0].Scarred);
        Assert.NotEmpty(settled.Settlement!.NewlyScarred);
        Assert.Equal(battle.City.Buildings.Select(b => b.Id), settled.City.Buildings.Select(b => b.Id));
        var repeated = GameplayCommands.ApplyFightResult(settled, command.Fight);
        Assert.Empty(repeated.Settlement!.NewlyScarred);
        Assert.Contains(repeated.City.Buildings, b => b.Scarred);
        var recovered = GameplayCommands.ApplyFightResult(repeated, command.Fight with { PlayerDestroyedIds = [] });
        Assert.Equal(settled.Settlement.NewlyScarred, recovered.Settlement!.Recovered);
        Assert.All(recovered.City.Buildings, b => Assert.False(b.Scarred));
    }

    [Fact]
    public void ScarredFarmUsesConfiguredYieldInNextCombatAndRecovers()
    {
        var run = Execute(Start(), new PlaceBuildingCommand("farm", 0, 4));
        var farm = run.City.Buildings[1];
        var damaged = run with { City = run.City with { Buildings = [run.City.Buildings[0], farm with { Scarred = true }] } };
        var builder = new CityBuilderInteraction(damaged);
        builder.SetHover(farm.X, farm.Y);
        Assert.Contains("Scarred", builder.CursorTooltipText());
        var battle = Launch(damaged);
        var combat = battle.Commitment!.Combat;
        while (!combat.IsComplete && combat.Current.Resources.PlayerGold == run.City.Gold) combat.AdvanceTick();
        Assert.Equal(run.City.Gold + Math.Floor(run.Config.Buildings["farm"].GoldPulse!.Value * run.Config.ScarYield),
            combat.Current.Resources.PlayerGold);
        var settled = Execute(battle, Finish(battle));
        Assert.Equal(farm.Id, Assert.Single(settled.Settlement!.Recovered));
    }

    [Fact]
    public void MirrorAndNextBuildPreserveLandClearingRotatedOutputUpgradeAndLocks()
    {
        var run = Start(17) with { FreeLandUnlocks = 2 };
        var map = run.City.Territory.Map!;
        var forest = FullMapRuntime.MapTiles(map).First(t => t.State == MapTileStateKind.Owned && t.Terrain == "forest");
        run = Execute(run, new GameplayClearTerrainCommand(forest.X, forest.Y));
        var frontier = FullMapRuntime.MapTiles(map).First(t => FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)));
        run = Execute(run, new GameplayBuyTileCommand(frontier.X, frontier.Y, 0));
        var place = (from tile in FullMapRuntime.MapTiles(run.City.Territory.Map!)
                     where tile.State == MapTileStateKind.Owned
                     from rot in new[] { 1, 2, 3 }
                     select new PlaceBuildingCommand("barracks", tile.X, tile.Y, rot))
            .First(c => GameplayCommands.Evaluate(run, c).Legal);
        run = Execute(run, place);
        var id = run.City.Buildings.Last().Id;
        var upgrade = BuildingUpgrade.UpgradeOptions(run.Config, "barracks").First();
        run = Execute(run, new UpgradeBuildingCommand(id, upgrade.Into));
        var building = run.City.Buildings.Last();
        Assert.False(building.Locked);
        var battle = Launch(run);
        foreach (var city in battle.Commitment!.Prepared.Cities)
        {
            Assert.Equal(G07TestSupport.CityFingerprint(run.City), G07TestSupport.CityFingerprint(city));
            Assert.All(city.Buildings, b => Assert.True(b.Locked));
        }
        var next = Execute(Execute(battle, Finish(battle)), new BeginBuildPhaseCommand());
        Assert.Same(run.City.Territory.Map, next.City.Territory.Map);
        Assert.NotEqual(map.Terrain, next.City.Territory.Map!.Terrain);
        Assert.Equal(1, next.City.Territory.Map.Acquired);
        Assert.Equal(1, next.FreeLandUnlocks);
        Assert.NotSame(run.Shop, next.Shop);
        var locked = next.City.Buildings.Last();
        Assert.Equal((building.Id, building.Kind, building.X, building.Y, building.Rot),
            (locked.Id, locked.Kind, locked.X, locked.Y, locked.Rot));
        Assert.Equal(building.Cells, locked.Cells);
        Assert.Equal(BuildingFacing.ResolvedOutput(building, run.Config), BuildingFacing.ResolvedOutput(locked, next.Config));
        Assert.True(locked.Locked);
        var fee = GameplayCommands.Evaluate(next, new MoveBuildingCommand(locked.Id, locked.X, locked.Y, locked.Rot));
        Assert.Equal(-PlacementRuntime.MoveFee(next.Config, locked.Kind), fee.GoldDelta);
        var wall = FullMapRuntime.MapTiles(next.City.Territory.Map).Select(t => new PlaceBuildingCommand("wall", t.X, t.Y))
            .First(c => GameplayCommands.Evaluate(next, c).Legal);
        var added = Execute(next, wall).City.Buildings.Last();
        Assert.False(added.Locked);
        Assert.Equal(0, CityBuilderInteraction.DisplayedMoveFee(added, next.Config));
        Assert.Equal("wall", added.Kind);
    }

    [Fact]
    public void DebugRestartAndFinishNeverAdvanceBuilder()
    {
        var run = Execute(Start(), new PlaceBuildingCommand("farm", 0, 4));
        var coordinator = new RunCoordinator(new CityBuilderInteraction(run));
        Assert.True(BattlefieldPreviewSession.TryCreate(run, true, out var preview, out _));
        var farm = preview!.OriginalBattle.Buildings[0][1].Cells[0];
        Assert.True(preview.TryRemoveBuildingAt(farm.X, farm.Y, out _));
        var debug = BattlePlaybackSession.Start(preview, RunLaunchFingerprint.FromRun(run), true).Restart();
        new BattlefieldBattleDriver(debug).FinishBattle();
        coordinator.OnFrame(debug);
        Assert.False(coordinator.Continue(debug));
        Assert.Same(run, coordinator.Run);
    }

    [Fact]
    public void FinishFromPauseAndWatchedPlaybackMatchIncludingSettlement()
    {
        var prepared = G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture(CombatBattleFixtureTests.Mixed));
        var run = Start(41) with { City = prepared.Cities[0] };
        string Play(bool skip)
        {
            var coordinator = new RunCoordinator(new CityBuilderInteraction(run));
            Assert.True(coordinator.Fight(new Opponent(prepared.Cities[1])).Legal);
            var playback = coordinator.Playback!;
            var driver = new BattlefieldBattleDriver(playback);
            driver.ProcessFrame(0.5);
            if (skip)
            {
                playback.Controller.Paused = true;
                driver.FinishBattle();
            }
            else while (!playback.Combat.IsComplete) driver.ProcessFrame(1.0 / 60);
            coordinator.OnFrame(playback);
            var settled = coordinator.Run;
            return JsonSerializer.Serialize(new { playback.Combat.Result, settled.Settlement, settled.Wins,
                settled.Losses, settled.Round, settled.City.Gold, settled.City.Buildings });
        }
        Assert.Equal(Play(false), Play(true));
    }

    [Fact]
    public void DeterministicMultiRoundRunSettlesOncePerRoundThenResetsFromLossCap()
    {
        var start = Execute(Start(), new PlaceBuildingCommand("farm", 0, 4));
        var builder = new CityBuilderInteraction(start);
        var coordinator = new RunCoordinator(builder);
        for (var round = 1; round <= start.Config.LossesToEnd; round++)
        {
            builder.ToggleCategory(ShopToolbarCategory.Economy);
            builder.BeginPlace("farm");
            Assert.True(coordinator.Fight(new MirrorOpponentProvider()).Legal);
            var playback = coordinator.Playback!;
            Assert.False(coordinator.Fight().Legal);
            Assert.False(coordinator.Continue(playback));
            Assert.Throws<InvalidOperationException>(() => playback.Restart());
            Assert.Equal(0, playback.Combat.Tick);
            var fight = playback.Combat.RunToCompletion();
            Assert.True(fight.Ticks > 0);
            Assert.Equal("draw", fight.Outcome);
            coordinator.OnFrame(playback);
            var settled = coordinator.Run;
            coordinator.OnFrame(playback);
            Assert.Same(settled, coordinator.Run);
            Assert.Equal(round, settled.Losses);
            Assert.Equal(round + 1, settled.Round);
            Assert.Equal(fight.PlayerEndGold + start.Config.Stipend, settled.City.Gold);
            Assert.Same(start.City.Territory.Map, settled.City.Territory.Map);
            Assert.Equal(round == start.Config.LossesToEnd ? RunEnd.LossCap : (RunEnd?)null, settled.EndReason);
            Assert.True(coordinator.Continue(playback));
            Assert.False(coordinator.Continue(playback));
            Assert.Null(coordinator.Playback);
            Assert.Null(coordinator.Run.Commitment);
            Assert.Equal(GameplayPhase.Build, coordinator.Run.Phase);
            Assert.Equal(CityInteractionMode.Idle, builder.Mode);
            Assert.Null(builder.ExpandedCategory);
        }
        var fresh = coordinator.Run;
        Assert.NotEqual(start.Seed, fresh.Seed);
        Assert.NotEqual(start.RunKey, fresh.RunKey);
        Assert.Equal((1, 0, 0, false), (fresh.Round, fresh.Wins, fresh.Losses, fresh.Over));
        Assert.Null(fresh.EndReason);
        Assert.Equal(start.Config.StartGold, fresh.City.Gold);
        Assert.False(Assert.Single(fresh.City.Buildings).Scarred);
    }
}
