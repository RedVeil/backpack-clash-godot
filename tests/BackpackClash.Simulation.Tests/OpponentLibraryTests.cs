using System.Diagnostics;
using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Territory;
using Xunit;
using Xunit.Abstractions;

namespace BackpackClash.Simulation.Tests;

public class OpponentLibraryTests(ITestOutputHelper output)
{
    private static RunState Start(uint seed = 1)
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        return RunBootstrap.CreateProceduralRun(config, prepared, Mulberry32Rng.FormatSeed(seed));
    }

    private static RunState Execute(RunState run, GameplayCommand command) =>
        Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, command)).Run;

    private static SnapshotLibrary Empty() => new(new MemorySnapshotStore());

    private static RunState Sample(RunState template, double gold, int round = 1) => template with
    {
        City = template.City with { Gold = gold }, Round = round, Wins = round - 1, Losses = 0,
        InstanceId = Guid.NewGuid().ToString("N"),
    };

    private static OpponentInfo Pick(SnapshotLibrary library, RunState run)
    {
        var match = new LocalOpponentProvider(library).SelectOpponent(MatchmakingContext.FromRun(run));
        Assert.IsType<BattlePreparationResult.Ok>(match.Result);
        return match.Info;
    }

    [Fact]
    public void CommittedRoundTripPreservesTerrainPurchasesClearingAndRigidRotatedUpgrade()
    {
        var run = Execute(Start(11), new PlaceBuildingCommand("barracks", 7, 3, 2));
        run = Execute(run, new UpgradeBuildingCommand("barracks-2", "guardhouse"));
        var map = run.City.Territory.Map!;
        var price = TileLand.LandPrice(run.City.Territory, run.Procedural.FullMap.Pricing, 0).Price;
        var tile = FullMapRuntime.MapTiles(map).First(t => FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)));
        run = Execute(run, new GameplayBuyTileCommand(tile.X, tile.Y, price));
        var forest = FullMapRuntime.MapTiles(map).First(t => t.State == MapTileStateKind.Owned && t.Terrain == "forest");
        run = Execute(run, new GameplayClearTerrainCommand(forest.X, forest.Y));
        run = run with { City = run.City with
        {
            Gold = 12.25, Buildings = [run.City.Buildings[0], run.City.Buildings[1] with { Scarred = true }],
        }};
        var before = SnapshotJson.Write(run.City);
        var library = Empty();
        var command = new CommitCityCommand(new LocalOpponentProvider(library), library);
        Assert.True(GameplayCommands.Evaluate(run, command).Legal);
        Assert.Empty(library.Entries);
        var committed = Execute(run, command);
        Assert.Empty(library.Entries);
        Assert.True(library.RecordCommit(committed));
        Assert.Equal(before, SnapshotJson.Write(run.City));
        Assert.False(library.RecordCommit(committed));
        Assert.Equal("stale-battle", Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(run, command)).Code);
        var entry = Assert.Single(library.Entries);
        Assert.Equal(OpponentSource.Mirror, committed.Commitment!.Opponent.Source);
        var snapshot = CitySnapshot.Capture(committed.Commitment.Prepared.Cities[0], entry.Rules);
        var json = SnapshotJson.Write(snapshot);
        Assert.DoesNotContain("Facing", json);
        Assert.Equal(entry.ContentId, SnapshotJson.Read<CitySnapshot>(json).ContentId());
        var restored = library.Load(entry, run.Config, run.Prepared)!;
        Assert.Equal(SnapshotJson.Write(committed.City), SnapshotJson.Write(restored));
        Assert.NotSame(restored.Buildings, library.Load(entry, run.Config, run.Prepared)!.Buildings);
        Assert.Equal(1, restored.Territory.Map!.Acquired);
        Assert.NotEqual(map.Terrain, restored.Territory.Map.Terrain);
        Assert.Equal(12.25, restored.Gold);
        Assert.True(restored.Buildings[1].Scarred);
        Assert.Equal(BuildingFacing.ResolvedOutput(run.City.Buildings[1], run.Config),
            BuildingFacing.ResolvedOutput(restored.Buildings[1], run.Config));
    }

    [Fact]
    public void RejectsUnsupportedRulesAndMalformedCitiesEvenWithRecomputedIds()
    {
        var run = StarterOpponents.Profiles[0].Build(Start(11));
        var context = MatchmakingContext.FromRun(run);
        var city = CitySnapshot.Capture(context.Player, context.Rules);
        var keep = city.Buildings[0];
        var military = city.Buildings[1];
        var outputCell = BuildingFacing.BuildingOutput(run.City.Buildings[1], run.Config)!.Value;
        var wall = new SnapshotBuilding("wall-4", "wall", outputCell.X, outputCell.Y, 0, false, true);
        CitySnapshot[] invalid =
        [
            city with { Rules = city.Rules with { Schema = 2 } },
            city with { Rules = city.Rules with { Simulation = "unknown" } },
            city with { Rules = city.Rules with { Combat = "unknown" } },
            city with { Rules = city.Rules with { Config = new string('a', 64) } },
            city with { Map = city.Map with { Version = FullMapVersions.V1 } },
            city with { Map = city.Map with { Width = 1 } },
            city with { Map = city.Map with { Terrain = "!" + city.Map.Terrain[1..] } },
            city with { Map = city.Map with { Ownership = new string('0', city.Map.Ownership.Length) } },
            city with { Map = city.Map with { Acquired = 2 } },
            city with { Gold = -1 }, city with { Gold = double.PositiveInfinity },
            city with { Buildings = [military] }, city with { Buildings = [keep, military with { Id = keep.Id }] },
            city with { Buildings = [keep, military with { Kind = "unknown" }] },
            city with { Buildings = [keep, military with { Rotation = 4 }] },
            city with { Buildings = [keep, military with { X = keep.X, Y = keep.Y }] },
            city with { Buildings = [keep, military, wall] },
        ];
        foreach (var bad in invalid)
            Assert.Throws<SnapshotValidationException>(() => SnapshotReconstruction.Restore(bad, run.Config, run.Prepared));
    }

    [Fact]
    public void PrioritiesExcludeSelfCurrentRunFutureRoundsAndAlreadyFoughtCities()
    {
        var run = Start() with { Round = 2, Wins = 1 };
        var library = Empty();
        library.Add(Sample(run, 10, 3), SnapshotOrigin.Player);
        library.Add(run with { City = run.City with { Gold = 30 } }, SnapshotOrigin.Player);
        Assert.Equal(OpponentSource.Mirror, Pick(library, run).Source);
        library.Add(Sample(run, 11), SnapshotOrigin.Player);
        string Id(double gold) => library.Entries.Single(e => e.Gold == gold).ContentId;
        Assert.Equal(Id(11), Pick(library, run).ContentId);
        library.Add(Sample(run, 12, 2), SnapshotOrigin.Scripted);
        Assert.Equal(Id(12), Pick(library, run).ContentId);
        library.Add(Sample(run, run.City.Gold, 2), SnapshotOrigin.Player);
        Assert.Equal(Id(12), Pick(library, run).ContentId);
        library.Add(Sample(run, 13, 2), SnapshotOrigin.Player);
        Assert.Equal(Id(13), Pick(library, run).ContentId);
        run = run with { Encountered = run.Encountered.Add(Id(13)) };
        Assert.Equal(Id(12), Pick(library, run).ContentId);
        library.Add(Sample(run, 14, 2), SnapshotOrigin.Player);
        Assert.Equal(Id(14), Pick(library, run).ContentId);
    }

    [Fact]
    public void StableAcrossOrderAndExtraOccurrences()
    {
        var run = Start();
        var samples = Enumerable.Range(1, 8).Select(i => Sample(run, i)).ToArray();
        var a = Empty();
        var b = Empty();
        foreach (var sample in samples) a.Add(sample, SnapshotOrigin.Player);
        foreach (var sample in samples.Reverse()) b.Add(sample, SnapshotOrigin.Player);
        for (int i = 0; i < 50; i++) b.Add(Sample(run, 5), SnapshotOrigin.Player);
        var seen = new HashSet<string>();
        for (uint seed = 1; seed <= 12; seed++)
        {
            var next = run with { Seed = Mulberry32Rng.FormatSeed(seed) };
            var id = Pick(a, next).ContentId!;
            Assert.Equal(id, Pick(b, next).ContentId);
            seen.Add(id);
        }
        Assert.True(seen.Count > 1);
    }

    [Fact]
    public void IncompatibleCombinedFieldFallsBackButBadPlayerReturnsDeploymentIssue()
    {
        var run = Start();
        var library = Empty();
        var map = run.City.Territory.Map!;
        var blocked = map.Terrain.ToCharArray();
        for (int y = 0; y < map.Height; y++) blocked[y * (map.Width + map.NeutralWidth) + map.Width] = '3';
        var territory = run.City.Territory with { Map = map with { Terrain = new string(blocked) } };
        library.Add(run with { InstanceId = Guid.NewGuid().ToString("N"),
            City = run.City with { Territory = territory } }, SnapshotOrigin.Player);
        library.Add(Sample(run, 12), SnapshotOrigin.Scripted);
        var info = Pick(library, run);
        Assert.Equal(OpponentSource.Scripted, info.Source);
        Assert.Contains("Incompatible field", info.Diagnostic);
        var input = G07TestSupport.LoadFixture(CombatBattleFixtureTests.Ranged).Input;
        var bad = run with { City = G07TestSupport.LoadCity(input.GetProperty("player"), run.Config) };
        var result = GameplayCommands.Execute(bad, new CommitCityCommand(new LocalOpponentProvider(library), library));
        var fail = Assert.IsType<CommandResult.Rejection>(result);
        Assert.Equal("output-blocked", fail.Code);
        Assert.Equal("archery-2", fail.Preview.BuildingId);
        Assert.Equal(2, library.Entries.Count);
    }

    [Fact]
    public void StarterRunThenRecordedBattleLockedAgainstRerollAndDebugDoesNotSettle()
    {
        var run = Start();
        var library = Empty();
        StarterOpponents.Populate(library, run.Config, run.Prepared);
        var coordinator = new RunCoordinator(new CityBuilderInteraction(run), library);
        var initial = library.Entries.Count;
        for (int round = 1; round <= run.Config.LossesToEnd; round++)
        {
            Assert.True(coordinator.Fight().Legal);
            var active = coordinator.Playback!;
            Assert.Equal(OpponentSource.Scripted, coordinator.Run.Commitment!.Opponent.Source);
            Assert.Equal(initial + round, library.Entries.Count);
            var result = active.Combat.RunToCompletion();
            coordinator.OnFrame(active);
            coordinator.OnFrame(active);
            Assert.Equal(round, coordinator.Run.Losses);
            Assert.Equal(result.PlayerEndGold + run.Config.Stipend + result.Loot, coordinator.Run.City.Gold);
            Assert.True(coordinator.Continue(active));
        }
        var fresh = coordinator.Run;
        Assert.NotEqual(run.InstanceId, fresh.InstanceId);
        Assert.Empty(fresh.Encountered);
        var match = new LocalOpponentProvider(library).SelectOpponent(MatchmakingContext.FromRun(fresh));
        var prepared = Assert.IsType<BattlePreparationResult.Ok>(match.Result).Context;
        var debug = BattlePlaybackSession.FromPrepared(prepared, RunLaunchFingerprint.FromRun(fresh));
        debug.Combat.RunToCompletion();
        coordinator.OnFrame(debug);
        Assert.Same(fresh, coordinator.Run);
        Assert.Equal(initial + run.Config.LossesToEnd, library.Entries.Count);
        Assert.True(coordinator.Fight().Legal);
        var commitment = coordinator.Run.Commitment!;
        Assert.Equal(OpponentSource.Recorded, commitment.Opponent.Source);
        var recorded = library.Entries.Single(e => e.RunId == run.InstanceId && e.Round == 1);
        Assert.Equal(recorded.ContentId, commitment.Opponent.ContentId);
        Assert.Contains(recorded.ContentId, coordinator.Run.Encountered);
        library.Add(Sample(fresh, 5), SnapshotOrigin.Player);
        Assert.False(coordinator.Fight().Legal);
        Assert.Same(commitment, coordinator.Run.Commitment);
        commitment.Combat.RunToCompletion();
        coordinator.OnFrame(coordinator.Playback!);
        Assert.Equal(GameplayPhase.Settled, coordinator.Run.Phase);
        Assert.Equal(run.City.Gold, library.Load(recorded, run.Config, run.Prepared)!.Gold);
    }

    [Fact]
    public void RecordedArmyFightsAcrossRunsAndAllOutcomesKeepPreBattleResources()
    {
        var store = new MemorySnapshotStore();
        void Fight(RunState build, string expected)
        {
            var library = new SnapshotLibrary(store);
            var expectedCity = MatchmakingContext.FromRun(build).Player;
            var coordinator = new RunCoordinator(new CityBuilderInteraction(build), library);
            Assert.True(coordinator.Fight().Legal);
            var playback = coordinator.Playback!;
            var saved = library.Entries.Single(e => e.RunId == build.InstanceId);
            Assert.Equal(expectedCity.Gold, saved.Gold);
            Assert.Equal((1, 0, 0), (saved.Round, saved.Wins, saved.Losses));
            var fight = playback.Combat.RunToCompletion();
            Assert.Equal(expected, fight.Outcome);
            if (expected == "loss")
            {
                Assert.Equal(OpponentSource.Recorded, coordinator.Run.Commitment!.Opponent.Source);
                Assert.True(fight.EnemySpawned > 0);
            }
            coordinator.OnFrame(playback);
            var restored = new SnapshotLibrary(store).Load(saved, build.Config, build.Prepared);
            Assert.Equal(SnapshotJson.Write(expectedCity), SnapshotJson.Write(restored));
            Assert.Equal(fight.PlayerEndGold + fight.Loot + build.Config.Stipend, coordinator.Run.City.Gold);
        }

        Fight(Start(), "draw");
        Fight(StarterOpponents.Profiles[0].Build(Start(11)), "win");
        Fight(Start(), "loss");
        Assert.Equal(3, new SnapshotLibrary(store).Entries.Count);
    }

    [Fact]
    public void ThousandUniqueCitiesReadOnlySelectedBodies()
    {
        var run = Start();
        var directory = Directory.CreateTempSubdirectory("g11-scale-");
        try { MeasureSelection(run, new CountingStore(new DirectorySnapshotStore(directory.FullName))); }
        finally { directory.Delete(recursive: true); }
    }

    private void MeasureSelection(RunState run, CountingStore store)
    {
        var library = new SnapshotLibrary(store);
        var walls = TerritoryParcelGeometry.OwnedTiles(run.City.Territory)
            .Select(t => new PlaceBuildingCommand("wall", t.X, t.Y))
            .Where(c => GameplayCommands.Evaluate(run, c).Legal).ToArray();
        var pairs = from i in Enumerable.Range(0, walls.Length) from b in walls.Skip(i + 1) select (walls[i], b);
        foreach (var (a, b) in pairs.Take(1000))
        {
            var built = Execute(Execute(run, a), b);
            var locked = MatchmakingContext.FromRun(built).Player;
            library.Add(built with { InstanceId = Guid.NewGuid().ToString("N"), City = locked }, SnapshotOrigin.Player);
        }
        Assert.Equal(1000, library.Entries.DistinctBy(e => e.LayoutId).Count());
        var reopened = new SnapshotLibrary(store);
        Assert.Equal(1000, reopened.Entries.Count);
        Assert.Equal(0, store.BodiesRead);
        var times = new List<double>();
        for (uint i = 0; i <= 30; i++)
        {
            var start = Stopwatch.GetTimestamp();
            var choice = Pick(reopened, run with { Seed = Mulberry32Rng.FormatSeed(i) });
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Assert.Equal(OpponentSource.Recorded, choice.Source);
            if (i > 0) times.Add(elapsed);
        }
        Assert.Equal(31, store.BodiesRead);
        times.Sort();
        output.WriteLine($"1000 cities, n=30, selection + validation + G07: median {(times[14]+times[15])/2:F3} ms; p95 {times[28]:F3} ms");
    }

    private sealed class CountingStore(ISnapshotStore store) : ISnapshotStore
    {
        public int BodiesRead { get; private set; }
        public IEnumerable<string> OccurrenceKeys() => store.OccurrenceKeys();
        public string Read(string key)
        {
            if (key.StartsWith("city-", StringComparison.Ordinal)) BodiesRead++;
            return store.Read(key);
        }
        public void PutOnce(string key, string json) => store.PutOnce(key, json);
    }
}
