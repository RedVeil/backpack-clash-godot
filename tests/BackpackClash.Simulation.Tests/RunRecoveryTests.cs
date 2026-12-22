using System.Text.Json;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Battlefield;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class RunRecoveryTests
{
    private static RunState Start(uint seed = 11)
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        return RunBootstrap.CreateProceduralRun(config, prepared, Mulberry32Rng.FormatSeed(seed), "Recovery");
    }

    private static RunState Army() => StarterOpponents.Profiles[0].Build(Start());
    private static RunState Execute(RunState run, GameplayCommand command) =>
        Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, command)).Run;
    private static RunAutosave Open(RunState run, IRunSaveStore store) => new(store, run.Config, run.Prepared);
    private static RunState Load(RunState template, IRunSaveStore store)
    {
        var load = Open(template, store).Load();
        Assert.True(load.Run != null, load.Message);
        return load.Run;
    }

    private static RunState RoundTrip(RunState run)
    {
        var store = new MemoryRunSaveStore();
        var saves = Open(run, store);
        Assert.True(saves.Save(run), saves.Error);
        var restored = Load(run, store);
        Assert.Equal(RunSaveJson.Write(RunSave.Capture(run)), RunSaveJson.Write(RunSave.Capture(restored)));
        return restored;
    }

    [Fact]
    public void FreshPlacementMovementUpgradeLandAndTemporaryBlockedOutput()
    {
        var run = RoundTrip(Start()) with { FreeLandUnlocks = 2 };
        run = Execute(run, new PlaceBuildingCommand("barracks", 7, 3, 2));
        run = Execute(run, new UpgradeBuildingCommand("barracks-2", "guardhouse"));
        var map = run.City.Territory.Map!;
        var tile = FullMapRuntime.MapTiles(map).First(t => FullMapRuntime.IsPurchaseFrontier(map, new(t.X, t.Y)));
        run = Execute(run, new GameplayBuyTileCommand(tile.X, tile.Y, 0));
        var forest = FullMapRuntime.MapTiles(map).First(t => t.State == MapTileStateKind.Owned && t.Terrain == "forest");
        run = RoundTrip(Execute(run, new GameplayClearTerrainCommand(forest.X, forest.Y)));
        Assert.False(run.City.Buildings[1].Locked);
        Assert.Equal(1, run.FreeLandUnlocks);
        var cell = BuildingFacing.BuildingOutput(run.City.Buildings[1], run.Config)!.Value;
        run = RoundTrip(Execute(run, new PlaceBuildingCommand("wall", cell.X, cell.Y)));
        Assert.False(GameplayCommands.Evaluate(run, new CommitCityCommand()).Legal);
        var moves = FullMapRuntime.MapTiles(map).Where(t => t.State == MapTileStateKind.Owned && (t.X,t.Y) != (cell.X,cell.Y))
            .Select(t => new MoveBuildingCommand("wall-3", t.X, t.Y, 0));
        run = RoundTrip(Execute(run, moves.First(c => GameplayCommands.Evaluate(run, c).Legal)));
        Assert.True(GameplayCommands.Evaluate(run, new CommitCityCommand()).Legal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterruptedCaptureResumesExactCommitmentOnce(bool alreadyRecorded)
    {
        var store = new MemorySnapshotStore();
        var library = new SnapshotLibrary(store);
        var committed = Execute(Army(), new CommitCityCommand());
        if (alreadyRecorded) Assert.True(library.RecordCommit(committed));
        var restored = RoundTrip(committed);
        library = new SnapshotLibrary(store);
        var coordinator = new RunCoordinator(new(restored), library);
        coordinator.Recover();
        coordinator.Recover();
        Assert.Single(library.Entries);
        Assert.True(coordinator.Playback!.Controller.Paused);
        Assert.Equal(0, coordinator.Playback.Combat.Tick);
        Assert.Same(restored.Commitment!.Prepared.Cities[0], coordinator.Run.City);
        Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(restored, new BeginBattleCommand()));
        Assert.False(coordinator.Fight().Legal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(45)]
    [InlineData(210)]
    [InlineData(-1)]
    public void ReplayMatchesEveryRemainingFrameEvenAfterLibraryReplacement(int tick)
    {
        var opponent = StarterOpponents.Profiles[1].Build(Start(18));
        var library = new SnapshotLibrary(new MemorySnapshotStore());
        Assert.True(library.RecordCommit(Execute(opponent, new CommitCityCommand())));
        var run = Execute(Army(), new CommitCityCommand(new LocalOpponentProvider(library)));
        Assert.Equal(OpponentSource.Recorded, run.Commitment!.Opponent.Source);
        run = Execute(run, new BeginBattleCommand());
        var original = run.Commitment!.Combat;
        var revision = original.LiveNavigationRevision;
        while (tick < 0 ? original.LiveNavigationRevision == revision : original.Tick < tick)
            Assert.True(original.AdvanceTick());
        var restored = RoundTrip(run);
        var replacement = new SnapshotLibrary(new MemorySnapshotStore());
        if (tick > 0) Assert.True(replacement.RecordCommit(Execute(Start(1), new CommitCityCommand())));
        var coordinator = new RunCoordinator(new(restored), replacement);
        coordinator.Recover();
        Assert.Equal(tick > 0 ? 1 : 0, replacement.Entries.Count);
        Assert.True(coordinator.Playback!.Controller.Paused);
        var replay = coordinator.Playback.Combat;
        Assert.Equal(NavigationMaskDigest.Compute(original.LiveNavigationMasks), NavigationMaskDigest.Compute(replay.LiveNavigationMasks));
        Assert.Equal(JsonSerializer.Serialize(original.Current), JsonSerializer.Serialize(replay.Current));
        Assert.Equal(Digest(original), Digest(replay));
        Assert.Equal(SnapshotJson.Write(original.Result), SnapshotJson.Write(replay.Result));
        Assert.True(replay.Result!.PlayerSpawned > 0);
        var foreign = new ApplyBattleResultCommand(run.Commitment.Id, original.Result!);
        Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(restored, foreign));
        coordinator.OnFrame(coordinator.Playback);
        var settled = RoundTrip(coordinator.Run);
        Assert.Equal(replay.Result.PlayerEndGold + replay.Result.Loot + run.Config.Stipend, settled.City.Gold);
        Assert.Equal(JsonSerializer.Serialize(original.Current), JsonSerializer.Serialize(settled.Commitment!.Combat.Current));
        Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(settled, foreign));

        static string Digest(BattleSession combat)
        {
            var frames = new List<string>();
            do frames.Add(JsonSerializer.Serialize(combat.Current)); while (combat.AdvanceTick());
            return Sha256Hex.Hash(string.Join("\n", frames));
        }
    }

    [Fact]
    public void RepeatedRecoveryMatchesUninterruptedMilitaryRunThroughFinalSummary()
    {
        var initial = Army();
        var baseline = Play(false);
        var restored = Play(true);
        Assert.Equal(baseline, restored);

        List<string> Play(bool interrupt)
        {
            var run = initial;
            var store = new MemoryRunSaveStore();
            var recordings = new MemorySnapshotStore();
            var history = new List<string>();
            var coordinator = Bind(run);
            while (true)
            {
                Assert.True(coordinator.Fight().Legal);
                var playback = coordinator.Playback!;
                for (int i = 0; i < 80; i++) Assert.True(playback.Combat.AdvanceTick());
                Assert.True(coordinator.Flush());
                Restart();
                playback = coordinator.Playback!;
                var result = playback.Combat.RunToCompletion();
                Assert.True(result.PlayerSpawned > 0);
                coordinator.OnFrame(playback);
                Restart();
                var settled = coordinator.Run;
                history.Add(RunSaveJson.Write(RunSave.Capture(settled)));
                coordinator.OnFrame(coordinator.Playback!);
                Assert.Same(settled, coordinator.Run);
                Assert.Equal(settled.Round - 1, recordings.OccurrenceKeys().Count());
                var previous = coordinator.Playback!;
                Assert.True(coordinator.Continue(previous));
                Assert.False(coordinator.Continue(previous));
                if (settled.Over)
                {
                    Assert.NotEqual(initial.InstanceId, coordinator.Run.InstanceId);
                    Assert.Equal(1, coordinator.Run.Round);
                    return history;
                }
                Restart();
                Assert.Equal(settled.City.Gold, coordinator.Run.City.Gold);
                Assert.Equal(settled.Encountered, coordinator.Run.Encountered);
            }

            RunCoordinator Bind(RunState state)
            {
                var saves = Open(state, store);
                var loaded = saves.Load();
                var rounds = new RunCoordinator(new(loaded.Run ?? state),
                    StarterOpponents.CreateLibrary(state, recordings), saves);
                if (loaded.Run != null) rounds.Recover();
                return rounds;
            }
            void Restart()
            {
                if (interrupt) coordinator = Bind(Load(run, store));
            }
        }
    }

    private sealed class BlockingReadStore(MemoryRunSaveStore files) : IRunSaveStore
    {
        public bool BlockActive;
        public string? Read(SaveFile file)
        {
            if (file == SaveFile.Active && BlockActive) throw new IOException("Device unavailable");
            return files.Read(file);
        }
        public void Replace(SaveFile file, string json, bool preserveDamaged = false) =>
            files.Replace(file, json, preserveDamaged);
    }

    [Fact]
    public void UnreadableActiveDoesNotRecoverOlderBackup()
    {
        var run = Start();
        var files = new MemoryRunSaveStore();
        var older = RunSaveJson.Write(RunSave.Capture(run));
        var newer = RunSaveJson.Write(RunSave.Capture(Execute(run, new PlaceBuildingCommand("barracks", 7, 3, 2))));
        files.Replace(SaveFile.Backup, older);
        files.Replace(SaveFile.Active, newer);
        var store = new BlockingReadStore(files) { BlockActive = true };
        var load = Open(run, store).Load();
        Assert.Null(load.Run);
        Assert.True(load.StorageFailure);
        Assert.Contains("Device unavailable", load.Message);
        Assert.Equal(older, files.Read(SaveFile.Backup));
    }

    [Fact]
    public void RetryLoadAfterActiveStorageReturns()
    {
        var run = Start();
        var files = new MemoryRunSaveStore();
        var progressed = Execute(run, new PlaceBuildingCommand("barracks", 7, 3, 2));
        files.Replace(SaveFile.Active, RunSaveJson.Write(RunSave.Capture(progressed)));
        files.Replace(SaveFile.Backup, RunSaveJson.Write(RunSave.Capture(run)));
        var store = new BlockingReadStore(files) { BlockActive = true };
        var autosave = Open(run, store);
        Assert.Null(autosave.Load().Run);
        store.BlockActive = false;
        var load = autosave.Load();
        Assert.NotNull(load.Run);
        Assert.False(load.StorageFailure);
        Assert.Equal("barracks", load.Run!.City.Buildings[^1].Kind);
        Assert.Null(load.Message);
    }

    [Fact]
    public void FailedFlushLeavesDurableCheckpointUntilConfirmedProceed()
    {
        var run = Start();
        var store = new FailingStore();
        var saves = Open(run, store);
        Assert.True(saves.Save(run));
        var durable = store.Files.Read(SaveFile.Active);
        run = Execute(run, new PlaceBuildingCommand("barracks", 7, 3, 2));
        store.Fail = GameplayPhase.Build;
        Assert.False(saves.Save(run));
        Assert.False(saves.Save(run));
        Assert.Equal(durable, store.Files.Read(SaveFile.Active));
        store.Fail = null;
        Assert.True(saves.Save(run));
        Assert.NotEqual(durable, store.Files.Read(SaveFile.Active));
    }

    [Fact]
    public void InaccessiblePrimaryBlocksSilentRepairUntilExplicitReplace()
    {
        var run = Start();
        var files = new MemoryRunSaveStore();
        files.Replace(SaveFile.Active, RunSaveJson.Write(RunSave.Capture(run)));
        files.Replace(SaveFile.Backup, RunSaveJson.Write(RunSave.Capture(run)));
        var store = new BlockingReadStore(files) { BlockActive = true };
        var saves = Open(run, store);
        Assert.True(saves.Load().StorageFailure);
        var edited = Execute(run, new PlaceBuildingCommand("barracks", 7, 3, 2));
        Assert.False(saves.Save(edited));
        Assert.Equal(files.Read(SaveFile.Active), RunSaveJson.Write(RunSave.Capture(run)));
        Assert.True(saves.Save(edited, replace: true));
    }

    [Fact]
    public void CorruptActiveStillRecoversVerifiedBackup()
    {
        var run = Army();
        var files = new MemoryRunSaveStore();
        var saves = Open(run, files);
        Assert.True(saves.Save(run));
        var committed = Execute(run, new CommitCityCommand());
        Assert.True(saves.Save(committed));
        files.Replace(SaveFile.Active, "{");
        var load = saves.Load();
        Assert.Equal(GameplayPhase.Committed, load.Run!.Phase);
        Assert.Contains("Recovered backup", load.Message);
    }

    private sealed class FailingStore : IRunSaveStore
    {
        public readonly MemoryRunSaveStore Files = new();
        public GameplayPhase? Fail;
        public int Writes;
        public string? Read(SaveFile file) => Files.Read(file);
        public void Replace(SaveFile file, string json, bool preserveDamaged = false)
        {
            if (file == SaveFile.Active && RunSaveJson.Read(json).Phase == Fail) throw new IOException("Disk full");
            Files.Replace(file, json);
            Writes++;
        }
    }

    [Fact]
    public void WriteFailuresBeforeAndAfterRecordingAndSettlementLeaveSafeRetry()
    {
        var run = Start();
        var store = new FailingStore();
        var saves = Open(run, store);
        Assert.True(saves.Save(run));
        var library = new SnapshotLibrary(new MemorySnapshotStore());
        var rounds = new RunCoordinator(new(run), library, saves);
        store.Fail = GameplayPhase.Committed;
        Assert.False(rounds.Fight().Legal);
        Assert.Same(run, rounds.Run);
        Assert.Empty(library.Entries);
        Assert.Equal(GameplayPhase.Build, Load(run, store).Phase);
        store.Fail = GameplayPhase.Battle;
        Assert.True(rounds.Fight().Legal);
        Assert.True(rounds.Playback!.Controller.Paused);
        Assert.Single(library.Entries);
        Assert.Equal(GameplayPhase.Committed, Load(run, store).Phase);
        store.Fail = GameplayPhase.Settled;
        rounds.OnFrame(rounds.Playback);
        Assert.Contains("Disk full", saves.Error);
        Assert.False(rounds.Continue(rounds.Playback));
        Assert.Equal(GameplayPhase.Committed, Load(run, store).Phase);
        var settled = rounds.Run;
        rounds.OnFrame(rounds.Playback);
        Assert.Same(settled, rounds.Run);
        store.Fail = GameplayPhase.Build;
        Assert.False(rounds.Continue(rounds.Playback));
        var result = Load(run, store);
        Assert.Equal(GameplayPhase.Settled, result.Phase);
        Assert.Equal(1, result.Losses);
        Assert.Equal("draw", result.Commitment!.Combat.Result!.Outcome);
        Assert.Equal(run.City.Gold + run.Config.Stipend, result.City.Gold);
        store.Fail = null;
        Assert.True(rounds.Continue(rounds.Playback));
        Assert.Equal(result.City.Gold, Load(run, store).City.Gold);
        Assert.Single(library.Entries);
    }

    [Fact]
    public void RestartAfterFailedSettlementReplaysFromDurableTickWithOneReward()
    {
        var run = Army();
        var store = new FailingStore();
        var recordings = new MemorySnapshotStore();
        var coordinator = new RunCoordinator(new(run), new(recordings), Open(run, store));
        Assert.True(coordinator.Fight(new Farms()).Legal);
        var playback = coordinator.Playback!;
        for (int i = 0; i < 100; i++) Assert.True(playback.Combat.AdvanceTick());
        Assert.True(coordinator.Flush());
        store.Fail = GameplayPhase.Settled;
        playback.Combat.RunToCompletion();
        coordinator.OnFrame(playback);
        Assert.False(coordinator.Continue(playback));
        var expected = RunSaveJson.Write(RunSave.Capture(coordinator.Run));
        store.Fail = null;
        var saves = Open(run, store);
        var recovered = new RunCoordinator(new(saves.Load().Run!), new(recordings), saves);
        recovered.Recover();
        var resumed = recovered.Playback!;
        Assert.Equal(100, resumed.Combat.Tick);
        resumed.Combat.RunToCompletion();
        recovered.OnFrame(resumed);
        Assert.Equal(expected, RunSaveJson.Write(RunSave.Capture(Load(run, store))));
        Assert.Single(recordings.OccurrenceKeys());
    }

    [Fact]
    public void WritesOnlyOnSuccessfulChangesAndElapsedPlayback()
    {
        var run = Start();
        var store = new FailingStore();
        var saves = Open(run, store);
        var builder = new CityBuilderInteraction(run);
        var rounds = new RunCoordinator(builder, new(new MemorySnapshotStore()), saves);
        Assert.True(rounds.Flush());
        var before = store.Writes;
        builder.BeginPlace("barracks");
        builder.SetHover(0, 0);
        Assert.False(builder.TryExecuteAt(-1, -1, false));
        Assert.True(rounds.Flush());
        Assert.Equal(before, store.Writes);
        builder.RotatePlacement();
        builder.RotatePlacement();
        Assert.True(builder.TryExecuteAt(7, 3, false));
        Assert.True(store.Writes > before);
        Assert.True(rounds.Fight().Legal);
        before = store.Writes;
        for (int i = 0; i < 14; i++)
        {
            rounds.Playback!.Combat.AdvanceTick();
            saves.Update(rounds.Run, .1, false);
        }
        Assert.Equal(before, store.Writes);
        saves.Update(rounds.Run, .2, false);
        Assert.Equal(14, Load(run, store).Commitment!.Combat.Tick);
        Assert.True(store.Writes > before);
    }

    [Fact]
    public void AtomicFilesIgnoreTempsAndDoNotCrossCommitmentOrSettlementOnDamage()
    {
        var dir = Directory.CreateTempSubdirectory("g12-");
        try
        {
            var run = Army();
            var store = new DirectoryRunSaveStore(dir.FullName);
            var active = Path.Combine(dir.FullName, "active-run.json");
            var saves = Open(run, store);
            Assert.True(saves.Save(run));
            var committed = Execute(run, new CommitCityCommand());
            Assert.True(saves.Save(committed));
            File.WriteAllText(active + ".pending.tmp", "{");
            File.WriteAllText(active, "{");
            var recovered = saves.Load();
            Assert.Contains("backup", recovered.Message);
            Assert.Equal(GameplayPhase.Committed, recovered.Run!.Phase);
            var battle = Execute(recovered.Run, new BeginBattleCommand());
            Assert.True(saves.Save(battle));
            Assert.Equal("{", File.ReadAllText(active + ".damaged"));
            var result = battle.Commitment!.Combat.RunToCompletion();
            var settled = Execute(battle, new ApplyBattleResultCommand(battle.Commitment.Id, result));
            Assert.True(saves.Save(settled));
            File.WriteAllText(active, new string('x', RunSaveJson.MaxBytes + 1));
            Assert.Equal(GameplayPhase.Settled, Load(run, store).Phase);
            Assert.Equal(GameplayPhase.Battle, RunSaveJson.Read(store.Read(SaveFile.Previous)!).Phase);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void SandboxCannotWriteOrChangeACommittedCheckpoint()
    {
        var run = Army();
        var store = new FailingStore();
        var saves = Open(run, store);
        var library = new SnapshotLibrary(new MemorySnapshotStore());
        var rounds = new RunCoordinator(new(run), library, saves);
        Assert.True(rounds.Flush());
        var writes = store.Writes;
        Assert.True(BattlefieldPreviewSession.TryCreate(run, true, out var preview, out _));
        var sandbox = BattlePlaybackSession.Start(preview!, RunLaunchFingerprint.FromRun(run), true).Restart();
        new BattlefieldBattleDriver(sandbox).FinishBattle();
        rounds.OnFrame(sandbox);
        Assert.False(rounds.Continue(sandbox));
        Assert.Equal(writes, store.Writes);
        Assert.Empty(library.Entries);
        Assert.True(rounds.Fight().Legal);
        var durable = store.Read(SaveFile.Active);
        Assert.False(saves.Save(run));
        Assert.Equal(durable, store.Read(SaveFile.Active));
        Assert.Equal(GameplayPhase.Battle, Load(run, store).Phase);
    }

    [Fact]
    public void RestoredWinCapIncludesLootAndRecoveryOfExistingScars()
    {
        var army = Execute(Army(), StarterOpponents.Profiles[0].Specialty);
        var buildings = army.City.Buildings.Select(b => b.Kind == "farm" ? b with { Scarred = true } : b).ToArray();
        var run = RoundTrip(army with
        {
            City = army.City with { Buildings = buildings, Gold = 80 }, Round = army.Config.WinsToEnd,
            Wins = army.Config.WinsToEnd - 1,
        });
        Assert.True(run.City.Buildings[2].Scarred);
        var battle = Execute(Execute(run, new CommitCityCommand(new Farms())), new BeginBattleCommand());
        var result = battle.Commitment!.Combat.RunToCompletion();
        var final = RoundTrip(Execute(battle, new ApplyBattleResultCommand(battle.Commitment.Id, result)));
        Assert.True(result.Loot > 0);
        Assert.Equal(result.PlayerEndGold + result.Loot + run.Config.Stipend, final.City.Gold);
        Assert.Contains("farm-3", final.Settlement!.Recovered);
        Assert.Equal(RunEnd.WinCap, final.EndReason);
        Assert.True(final.Over);
        Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(final, new BeginBuildPhaseCommand()));
    }

    private sealed class Farms : IOpponentProvider
    {
        public OpponentMatch SelectOpponent(MatchmakingContext context)
        {
            var enemy = Start(1);
            foreach (var t in FullMapRuntime.MapTiles(enemy.City.Territory.Map!).OrderByDescending(t => t.X))
                if (GameplayCommands.Execute(enemy, new PlaceBuildingCommand("farm", t.X, t.Y)) is CommandResult.Success ok)
                    enemy = ok.Run;
            return context.Prepare(MatchmakingContext.FromRun(enemy).Player, new(OpponentSource.Scripted, null, "Farms"));
        }
    }

    [Fact]
    public void RecomputedChecksumsCannotBypassValidationOrCompatibility()
    {
        var run = Army();
        var store = new MemoryRunSaveStore();
        var saves = Open(run, store);
        Assert.True(saves.Save(run));
        var save = RunSave.Capture(run);
        foreach (var incompatible in new[] { save with { Schema = 2 },
                     save with { City = save.City with { Rules = save.City.Rules with { Config = "other" } } },
                     save with { City = save.City with { Rules = save.City.Rules with { Simulation = "other" } } } })
        {
            var json = RunSaveJson.Write(incompatible);
            store.Replace(SaveFile.Active, json);
            var load = saves.Load();
            Assert.Null(load.Run);
            Assert.True(load.RequiresConfirmation);
            Assert.False(saves.Save(run));
            Assert.Equal(json, store.Read(SaveFile.Active));
        }
        var battle = Execute(Execute(run, new CommitCityCommand()), new BeginBattleCommand());
        var started = RunSave.Capture(battle);
        var c = started.Battle!;
        var result = battle.Commitment!.Combat.RunToCompletion();
        var settled = RunSave.Capture(Execute(battle, new ApplyBattleResultCommand(c.Id, result)));
        foreach (var invalid in new[]
        {
            save with { Round = 4 }, save with { InstanceId = "bad" }, save with { Seed = "mulberry32-1:42" },
            save with { City = save.City with { Gold = -1 } }, save with { City = save.City with { NextId = 99 } },
            save with { City = save.City with { Map = save.City.Map with { Terrain = "000" } } },
            started with { Battle = c with { Id = "foreign" } }, started with { Battle = c with { Tick = 99999 } },
            started with { Battle = c with { RecordingKey = "other" } },
            settled with { Result = settled.Result! with { Loot = 999 } },
            settled with { Settlement = settled.Settlement! with { NextGold = 999 } },
        })
        {
            var isolated = new MemoryRunSaveStore();
            isolated.Replace(SaveFile.Active, RunSaveJson.Write(invalid));
            Assert.Null(Open(run, isolated).Load().Run);
        }
    }
}
