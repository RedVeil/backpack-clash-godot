using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using static BackpackClash.Simulation.Sides.BattleSide;

namespace BackpackClash.Simulation.Tests;

public sealed class SnapshotRunTests : IDisposable
{
    private static readonly GameConfigRoot Config = ArmyCatalogue.LoadSnapshotRules(G07TestSupport.RepoRoot);
    private static readonly PreparedProceduralTerritory Prepared =
        ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)Config.Territory!).Details, Config.Buildings);
    private readonly string _root = Directory.CreateTempSubdirectory("a4-").FullName;
    public void Dispose() => Directory.Delete(_root, true);
    private static StarterPack Pack() => new(Path.Combine(G07TestSupport.RepoRoot, "docs", "prototype-a4", StarterPack.Filename));
    private static RunState Start(uint seed = 42, Commander leader = Commander.Marshal, Opening opening = Opening.Quick) =>
        new ClashMatch(seed, Rival.Citadel, Difficulty.Veteran, opening, new(Armies.Leader(leader).Race, leader)).Start(Config, Prepared);
    private static RunState Apply(RunState run, GameplayCommand command) =>
        Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, command)).Run;
    private static RunState Restore(RunState run) =>
        RunReconstruction.Restore(RunSaveJson.Read(RunSaveJson.Write(RunSave.Capture(run))), Config, Prepared);
    private static BattleResult Result(string outcome) => new(outcome, "timeout", 1, 1, null, null, 0, 0, [], [], [], [],
        new BattleResources(74, 0), 9, null);

    [Theory]
    [InlineData("WWWWW", 5, 0)]
    [InlineData("LLL", 0, 3)]
    [InlineData("DDD", 0, 3)]
    [InlineData("WLLWWWW", 5, 2)]
    [InlineData("LLWWWWL", 4, 3)]
    [InlineData("WWWWDDL", 4, 3)]
    public void TerminalRecordAndScheduledRewards(string path, int wins, int losses)
    {
        var run = Start();
        foreach (var outcome in path)
        {
            Assert.False(run.Over);
            int r = run.Round;
            var before = run.City.Kit;
            run = GameplayCommands.ApplyFightResult(run, Result(outcome switch { 'W' => "win", 'L' => "loss", _ => "draw" }));
            Assert.Equal(r == path.Length, run.Over);
            Assert.Equal(1 + (run.Over ? r - 1 : r) / 2, run.FreeLandUnlocks);
            Assert.Equal(run.Over ? 0 : 42, run.Settlement!.Stipend);
            Assert.Equal(74 + 9 + run.Settlement.Stipend, run.City.Gold);
            Assert.InRange(run.Round, 1, 7);
            if (!run.Over) run = Apply(run, new BeginBuildPhaseCommand());
            else Assert.Same(before, run.City.Kit);
        }
        Assert.Equal((wins, losses), (run.Wins, run.Losses));
        foreach (var cmd in new GameplayCommand[] { new CommitCityCommand(),new BeginBuildPhaseCommand(),
            new PlaceBuildingCommand("farm",12,16),new RollOffers(),new BeginBattleCommand() })
            Assert.False(GameplayCommands.Evaluate(run, cmd).Legal);
    }

    [Fact]
    public void AllAndOnlyLegalRecordsWithIndependentCoverage()
    {
        using var pack = Pack();
        var library = new SnapshotLibrary(new MemorySnapshotStore(), pack: pack);
        Assert.Equal(9, pack.Index.Select(e => e.Army!.Commander).Distinct().Count());
        Assert.Equal(pack.Index.Length, library.Entries.Count);
        Assert.All(pack.Index, e => Assert.Equal(SnapshotStatus.Compatible, library.Status(e, Config)));
        var sample = pack.Index[0] with { Credits = 0 };
        for (int w = -1; w <= 5; w++)
            for (int l = -1; l <= 3; l++)
                for (int r = 0; r <= 8; r++)
                {
                    bool legal = w >= 0 && w < 5 && l >= 0 && l < 3 && r == w + l + 1;
                    Assert.Equal(legal, (sample with { Round = r, Wins = w, Losses = l }).ValidFor(Config));
                    if (legal) Assert.True(pack.Index.Where(e => e.Wins == w && e.Losses == l).DistinctBy(e => e.RunId).Count() >= 12);
                }
        Assert.False((sample with { Army = new(Race.Orks, Commander.Marshal) }).ValidFor(Config));
        Assert.False((sample with { RunId = "invalid" }).ValidFor(Config));
        Assert.Throws<IncompatibleSaveException>(() => RunReconstruction.Restore(RunSave.Capture(Start()) with { Schema = 1 }, Config, Prepared));
        Assert.Throws<InvalidDataException>(() => RunReconstruction.Restore(RunSave.Capture(Start()) with { Round = 8, Wins = 5, Losses = 2 }, Config, Prepared));
    }

    [Fact]
    public void DestructionDisablesSitesOnlyForThisBattle()
    {
        var run = Start(42, Commander.Engineer, Opening.Volley);
        var before = new CityReadout(run);
        var committed = Apply(run, new CommitCityCommand());
        var battle = Apply(committed, new BeginBattleCommand()).Commitment!.Combat;
        Assert.Contains(run.City.Buildings, b => b.Kind == "cannonTower");
        Assert.Contains(run.City.Buildings, b => b.Kind == "forge");
        Assert.Contains(run.City.Buildings, b => b.Kind == "mine");
        var victim = run.City.Buildings.First(b => Config.Buildings[b.Kind].IsMilitary);
        var supported = battle.SupportFor(Player)![victim.Id];
        foreach (var b in battle.World.Buildings.Where(b => b.Side == Player && b.Id.StartsWith("forge-"))) b.Hp = 0;
        battle.AdvanceTick();
        Assert.NotEqual(supported, battle.SupportFor(Player)![victim.Id]);
        foreach (var b in battle.World.Buildings.Where(b => b.Side == Player && b.Id != "keep-1")) b.Hp = 0;
        battle.AdvanceTick();
        Assert.Equal(0, battle.Food(Player).Summary.Available);
        var result = battle.RunToCompletion();
        Assert.Equal(0, result.PlayerSpawned);
        Assert.Equal(run.City.Gold, result.PlayerEndGold);
        Assert.Contains(victim.Id, result.PlayerDestroyedIds);
        var next = Apply(GameplayCommands.ApplyFightResult(committed, result), new BeginBuildPhaseCommand());
        Assert.DoesNotContain(next.City.Buildings, b => b.Scarred);
        Assert.Equal(run.City.Kit!.Items, next.City.Kit!.Items);
        Assert.Equal(run.City.Kit.Levels, next.City.Kit.Levels);
        var after = new CityReadout(next);
        foreach (var (id, b) in before.Buildings)
        {
            var a = after.Buildings[id];
            Assert.Equal((b.WaveSeconds, b.Damage, b.GoldPulse, b.Bonus), (a.WaveSeconds, a.Damage, a.GoldPulse, a.Bonus));
        }
        var fresh = Apply(next, new CommitCityCommand()).Commitment!.Combat;
        Assert.All(fresh.Current.Buildings, b => Assert.Equal(b.MaxHp, b.Hp));
        var snapshot = CitySnapshot.Capture(committed.City, SnapshotRules.For(Config));
        Assert.Throws<SnapshotValidationException>(() => SnapshotReconstruction.Restore(snapshot with
        {
            Buildings = snapshot.Buildings.SetItem(1, snapshot.Buildings[1] with { Scarred = true })
        }, Config, Prepared));
    }

    [Fact]
    public void SavedCommitmentSurvivesRestartAndLibraryRemoval()
    {
        using var pack = Pack();
        var store = new DirectorySnapshotStore(_root);
        var library = new SnapshotLibrary(store, pack: pack);
        var run = ArmyPlans.Spend(Start(), Rival.Guild, Difficulty.Veteran);
        var provider = new LocalOpponentProvider(library);
        var commit = new CommitCityCommand(provider, library);
        Assert.True(GameplayCommands.Evaluate(run, commit).Legal);
        Assert.False(GameplayCommands.Evaluate(run, new PlaceBuildingCommand("invalid", 0, 0)).Legal);
        Assert.Empty(store.OccurrenceKeys());
        var pending = Apply(run, commit);
        var opponent = pending.Commitment!.Opponent.Entry!;
        Assert.Equal(opponent, Apply(Restore(run), commit).Commitment!.Opponent.Entry);
        Assert.Equal(run.Seed, pending.City.Territory.Map!.Seed);
        Assert.NotEqual(run.Seed, pending.Commitment.Prepared.Cities[1].Territory.Map!.Seed);
        var saves = new RunAutosave(new DirectoryRunSaveStore(_root), Config, Prepared);
        Assert.True(saves.Save(pending), saves.Error);
        var reopened = new SnapshotLibrary(store);
        var coordinator = new RunCoordinator(new CityBuilderInteraction(saves.Load().Run!), reopened, saves);
        coordinator.Recover();
        var player = Assert.Single(reopened.Entries);
        Assert.Equal((1, 0, 0, run.InstanceId), (player.Round, player.Wins, player.Losses, player.RunId));
        Assert.Equal(CitySnapshot.Capture(pending.City, player.Rules).ContentId(), player.ContentId);
        Assert.False(reopened.RecordCommit(pending));
        Assert.False(GameplayCommands.Evaluate(run, new CommitCityCommand(provider, reopened)).Legal);
        Assert.Equal(opponent, coordinator.Run.Commitment!.Opponent.Entry);
        var playback = coordinator.Playback!;
        playback.Combat.AdvanceTick();
        var checkpoint = Restore(coordinator.Run);
        Assert.Equal(1, checkpoint.Commitment!.Combat.Tick);
        Assert.Equal(opponent, checkpoint.Commitment.Opponent.Entry);
        playback.Combat.RunToCompletion();
        coordinator.OnFrame(playback);
        coordinator.OnFrame(playback);
        var settled = Restore(coordinator.Run);
        Assert.Single(settled.History);
        Assert.Equal(opponent, settled.History[0].Snapshot);
        Assert.Equal(opponent.Army, settled.History[0].Army);
        Assert.Single(store.OccurrenceKeys());
        var next = Start();
        var prior = new LocalOpponentProvider(new SnapshotLibrary(store, pack: pack), 1);
        Assert.Equal(player, prior.SelectOpponent(MatchmakingContext.FromRun(next)).Info.Entry);
        Assert.NotEqual(player, prior.SelectOpponent(MatchmakingContext.FromRun(run)).Info.Entry);
        Assert.Equal(SnapshotOrigin.Scripted, new LocalOpponentProvider(library, 0)
            .SelectOpponent(MatchmakingContext.FromRun(next)).Info.Entry!.Origin);
        File.WriteAllText(Directory.GetFiles(_root, "city-*", SearchOption.AllDirectories).Single(), "bad");
        Assert.Equal(SnapshotOrigin.Scripted, prior.SelectOpponent(MatchmakingContext.FromRun(next)).Info.Entry!.Origin);
        Assert.Equal(opponent, Restore(settled).Commitment!.Opponent.Entry);
        Assert.Equal(opponent.ContentId, CitySnapshot.Capture(library.Load(opponent, Config, Prepared)!, opponent.Rules).ContentId());
    }

    [Fact]
    public void OrderingFreshnessStageAndStreams()
    {
        var a = Start(17);
        var b = Start(91, Commander.Horde);
        var left = new SnapshotLibrary(new MemorySnapshotStore());
        var right = new SnapshotLibrary(new MemorySnapshotStore());
        var roundTwo = Apply(GameplayCommands.ApplyFightResult(a, Result("win")), new BeginBuildPhaseCommand());
        var pool = new[] { a, b, roundTwo }.Select(run => run with { City = MatchmakingContext.FromRun(run).Player }).ToArray();
        foreach (var run in pool) left.Add(run, SnapshotOrigin.Scripted);
        foreach (var run in pool.Reverse()) right.Add(run, SnapshotOrigin.Scripted);
        var probe = Start();
        var c = MatchmakingContext.FromRun(probe);
        var p = new LocalOpponentProvider(left);
        var picked = p.SelectOpponent(c).Info.Entry!;
        Assert.Equal(picked, new LocalOpponentProvider(right).SelectOpponent(c).Info.Entry);
        Assert.NotEqual(picked, p.SelectOpponent(c with { Encountered = new HashSet<string> { picked.ContentId } }).Info.Entry);
        Assert.NotEqual(picked, p.SelectOpponent(c with { History = [new(1, picked.Army!, picked, "win")] }).Info.Entry);
        Assert.Equal(1, p.SelectOpponent(c with { Round = 2, Losses = 1 }).Info.Entry!.Wins);
        Assert.IsType<BattlePreparationResult.Fail>(p.SelectOpponent(c with { Round = 3, Losses = 2 }).Result);
        var mirror = Apply(probe, new CommitCityCommand());
        var real = Apply(probe, new CommitCityCommand(p));
        Assert.Equal(mirror.Commitment!.Combat.Seed, real.Commitment!.Combat.Seed);
        Assert.Equal(mirror.City.Kit, real.City.Kit);
        Assert.Equal(picked, real.Commitment.Opponent.Entry);
        Assert.Equal(picked, p.SelectOpponent(c with { Player = MatchmakingContext.FromRun(b).Player }).Info.Entry);
    }

    [Theory]
    [InlineData(50222, Commander.Forge, 5, 2)]
    [InlineData(50000, Commander.Marshal, 0, 3)]
    public void CompleteRealRuns(uint seed, Commander leader, int wins, int losses)
    {
        using var pack = Pack();
        var lib = new SnapshotLibrary(new MemorySnapshotStore(), pack: pack);
        var provider = new LocalOpponentProvider(lib);
        var run = Start(seed, leader, Opening.Empty);
        while (!run.Over)
        {
            var ready = ArmyPlans.Spend(run, leader == Commander.Marshal ? Rival.Vanguard : Rival.Citadel, Difficulty.Veteran);
            var committed = Apply(ready, new CommitCityCommand(provider, lib));
            Assert.True(lib.RecordCommit(committed));
            var e = committed.Commitment!.Opponent.Entry!;
            Assert.Equal((run.Round, run.Wins, run.Losses), (e.Round, e.Wins, e.Losses));
            Assert.DoesNotContain(run.History, h => h.Snapshot!.RunId == e.RunId || h.Snapshot.ContentId == e.ContentId);
            var active = Apply(committed, new BeginBattleCommand());
            var result = active.Commitment!.Combat.RunToCompletion();
            run = Apply(active, new ApplyBattleResultCommand(active.Commitment.Id, result));
            if (!run.Over) run = Apply(run, new BeginBuildPhaseCommand());
        }
        var final = Restore(run);
        Assert.Equal((wins, losses), (final.Wins, final.Losses));
        Assert.Equal(wins + losses, final.Round);
        Assert.Equal(final.Round, final.History.Length);
        Assert.Equal(final.Round, lib.Entries.Count(e => e.Origin == SnapshotOrigin.Player));
        Assert.True(final.History.Select(h => h.Army.Commander).Distinct().Count() > 1);
        Assert.False(GameplayCommands.Evaluate(final, new BeginBuildPhaseCommand()).Legal);
    }

    private sealed class InterruptedStore : ISnapshotStore
    {
        private readonly MemorySnapshotStore _disk = new();
        public bool Offline = true;
        public IEnumerable<string> OccurrenceKeys() => _disk.OccurrenceKeys();
        public string Read(string key) => _disk.Read(key);
        public void PutOnce(string key, string json)
        {
            if (Offline && key.StartsWith("record-")) throw new IOException("Full disk");
            _disk.PutOnce(key, json);
        }
    }

    [Fact]
    public void InterruptedRecordingRetriesOnlyTheDurableCommitment()
    {
        using var pack = Pack();
        var disk = new InterruptedStore();
        var library = new SnapshotLibrary(disk, pack: pack);
        var save = new RunAutosave(new MemoryRunSaveStore(), Config, Prepared);
        var coordinator = new RunCoordinator(new CityBuilderInteraction(Start()), library, save);
        Assert.True(coordinator.Fight().Legal);
        var durable = save.Load().Run!;
        Assert.Equal(GameplayPhase.Committed, durable.Phase);
        Assert.Null(coordinator.Playback);
        Assert.Empty(disk.OccurrenceKeys());
        disk.Offline = false;
        coordinator.Recover();
        coordinator.Recover();
        Assert.Equal(GameplayPhase.Battle, coordinator.Run.Phase);
        Assert.Equal(durable.Commitment!.Opponent, coordinator.Run.Commitment!.Opponent);
        Assert.Single(disk.OccurrenceKeys());
        Assert.True(library.EnsureRecorded(durable));
        Assert.Single(disk.OccurrenceKeys());
        var altered = RunSave.Capture(durable);
        var battle = altered.Battle!;
        var entry = battle.Opponent.Entry! with { RunId = durable.InstanceId };
        Assert.Throws<InvalidDataException>(() => RunReconstruction.Restore(altered with
        { Battle = battle with { Opponent = battle.Opponent with { Entry = entry } } }, Config, Prepared));
    }

    [Fact]
    public void SandboxAndPreviewsCannotPolluteLocalStore()
    {
        var lib = new SnapshotLibrary(new MemorySnapshotStore());
        var demo = Start(17, Commander.Merchant, Opening.Orchard);
        var coordinator = new RunCoordinator(new CityBuilderInteraction(demo), lib,
            new RunAutosave(new MemoryRunSaveStore(), Config, Prepared));
        Assert.True(coordinator.Fight(ClashMatch.FromRun(demo).Opponent()).Legal);
        Assert.Empty(lib.Entries);
        Assert.Equal(ClashMatch.FromRun(demo).Enemy, Restore(coordinator.Run).Commitment!.Prepared.Cities[1].Kit!.Army);
        var player = Start();
        var invalid = new CommitCityCommand(new LocalOpponentProvider(lib), lib);
        Assert.False(GameplayCommands.Evaluate(player, invalid).Legal);
        Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(player, invalid));
        Assert.Empty(lib.Entries);
    }

    [Fact]
    public void ExactStageOutranksOriginAndLayoutBreaksTies()
    {
        var library = new SnapshotLibrary(new MemorySnapshotStore());
        var opponent = Start(17);
        RunState Next(RunState run, string outcome)
        {
            var next = Apply(GameplayCommands.ApplyFightResult(run, Result(outcome)), new BeginBuildPhaseCommand());
            return next with { City = MatchmakingContext.FromRun(next).Player };
        }
        var a = Next(opponent, "win");
        var b = Next(Start(91, Commander.Horde), "win");
        var local = Next(Start(42, Commander.Forge), "loss");
        library.Add(a, SnapshotOrigin.Scripted);
        library.Add(b, SnapshotOrigin.Scripted);
        library.Add(local, SnapshotOrigin.Player);
        var provider = new LocalOpponentProvider(library, 1);
        var c = MatchmakingContext.FromRun(Next(Start(), "win"));
        var entry = provider.SelectOpponent(c).Info.Entry!;
        Assert.Equal(1, entry.Wins);
        var past = entry with { RunId = Guid.NewGuid().ToString("N"), ContentId = new string('a', 64) };
        var other = provider.SelectOpponent(c with { History = [new(1, past.Army!, past, "win")] }).Info.Entry!;
        Assert.NotEqual(entry.LayoutId, other.LayoutId);
        Assert.Equal(1, other.Wins);
        Assert.Equal(local.InstanceId, provider.SelectOpponent(c with { Wins = 0, Losses = 1 }).Info.Entry!.RunId);
        Assert.Null(library.Load(entry with { LayoutId = new string('a', 64) }, Config, Prepared));
        Assert.Null(library.Load(entry with { Rules = entry.Rules with { Schema = 3 } }, Config, Prepared));
    }

    [Fact]
    public void RetentionPreservesRareRecordsAndSharedContent()
    {
        var library = new SnapshotLibrary(new DirectorySnapshotStore(_root));
        var run = Start();
        var city = MatchmakingContext.FromRun(run).Player;
        var late = run with { Round = 7, Wins = 4, Losses = 2, City = city with { Kit = city.Kit!.Deal(Config, city, 7) } };
        library.Add(late, SnapshotOrigin.Player);
        for (int i = 0; i < 42; i++)
            library.Add(run with { City = city, InstanceId = Guid.NewGuid().ToString("N") }, SnapshotOrigin.Player);
        var reopened = new SnapshotLibrary(new DirectorySnapshotStore(_root));
        Assert.Equal(41, reopened.Entries.Count);
        Assert.Equal(2, Directory.GetFiles(_root, "city-*", SearchOption.AllDirectories).Length);
        foreach (var e in reopened.Entries.DistinctBy(e => e.Round))
            Assert.NotNull(reopened.Load(e, Config, Prepared));
    }
}
