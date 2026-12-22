using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class SnapshotPersistenceTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("g11-").FullName;
    public void Dispose() => Directory.Delete(_root, recursive: true);
    private string[] Files(string pattern) => Directory.GetFiles(Path.Combine(_root, "v1"), pattern);
    private SnapshotLibrary Open() => new(new DirectorySnapshotStore(_root));

    private static RunState Start()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        return RunBootstrap.CreateProceduralRun(config, prepared);
    }

    private static RunState Commit(RunState run, SnapshotLibrary library, bool expectRecording = true)
    {
        var committed = Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, new CommitCityCommand(
            new LocalOpponentProvider(library), library))).Run;
        Assert.Equal(expectRecording, library.RecordCommit(committed));
        return committed;
    }

    [Fact]
    public void IdenticalCitiesFromSameSeedShareOneBodyAcrossReopens()
    {
        var first = Start();
        var second = Start();
        Assert.NotEqual(first.InstanceId, second.InstanceId);
        var committed = Commit(first, Open());
        var reopened = Open();
        Assert.False(reopened.RecordCommit(committed));
        Assert.Single(reopened.Entries);
        Assert.Equal(OpponentSource.Recorded, Commit(second, reopened).Commitment!.Opponent.Source);
        Assert.Single(Files("city-*.json"));
        Assert.Equal(2, Files("record-*.json").Length);
        var entries = Open().Entries;
        Assert.Equal(2, entries.Select(e => e.RunId).Distinct().Count());
        Assert.Single(entries.Select(e => e.ContentId).Distinct());
    }

    [Fact]
    public void InterruptedPublishIsInvisibleAndReusesOrphanCityOnRetry()
    {
        var run = Start();
        var committed = Commit(run, Open());
        var record = Assert.Single(Files("record-*.json"));
        File.Move(record, record + ".pending.tmp");
        File.WriteAllText(Assert.Single(Files("city-*.json")) + ".tmp", "{");
        var recovered = Open();
        Assert.Empty(recovered.Entries);
        Assert.True(recovered.RecordCommit(committed));
        Assert.Single(Files("city-*.json"));
        Assert.Single(Open().Entries);
    }

    [Fact]
    public void DamagedOrFutureIndexCannotHideOtherCities()
    {
        var run = Start();
        var library = Open();
        Commit(run, library);
        var file = Assert.Single(Files("record-*.json"));
        var original = File.ReadAllText(file);
        File.WriteAllText(file, original.Replace("\"Version\":1", "\"Version\":2"));
        File.WriteAllText(Path.Combine(_root, "v1", "record-broken.json"), "{");
        var other = Start();
        Commit(other with { City = other.City with { Gold = 12 } }, library);
        var reopened = Open();
        Assert.NotNull(reopened.LastError);
        Assert.Equal(12, Assert.Single(reopened.Entries).Gold);
        Assert.Equal(OpponentSource.Recorded, Commit(Start(), reopened).Commitment!.Opponent.Source);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CorruptOrTamperedCityIsIsolatedDuringSelection(bool truncate)
    {
        var run = Start();
        Commit(run, Open());
        var path = Assert.Single(Files("city-*.json"));
        File.WriteAllText(path, truncate ? "{" : File.ReadAllText(path).Replace("\"Gold\":80", "\"Gold\":70"));
        var reopened = Open();
        var entry = Assert.Single(reopened.Entries);
        StarterOpponents.Populate(reopened, run.Config, run.Prepared);
        var other = Start();
        var active = Commit(other with { City = other.City with { Gold = 45 } }, reopened);
        Assert.Equal(OpponentSource.Scripted, active.Commitment!.Opponent.Source);
        Assert.Contains("Invalid", active.Commitment.Opponent.Diagnostic);
        Assert.Equal(SnapshotStatus.Invalid, reopened.Status(entry, run.Config));
        Assert.NotNull(reopened.LastError);
        // A fresh capture of the damaged body must not overwrite it. Selection still succeeds.
        Assert.Equal(OpponentSource.Recorded, Commit(Start(), Open(), expectRecording: false).Commitment!.Opponent.Source);
    }

    [Fact]
    public void ChangedConfigExcludesRecordedAndScriptedContent()
    {
        var run = Start();
        Commit(run, Open());
        var config = ConfigDocument.LoadConfig(StrictJsonParser.Parse(
            CanonicalJson.Encode(run.Config.Body).Replace("\"stipend\":12", "\"stipend\":13"))).Config;
        var library = Open();
        StarterOpponents.Populate(library, config, run.Prepared);
        Assert.Equal(SnapshotStatus.Incompatible, library.Status(Assert.Single(library.Entries), config));
        var player = RunBootstrap.CreateProceduralRun(config, run.Prepared);
        Assert.Equal(OpponentSource.Mirror, Commit(player, library).Commitment!.Opponent.Source);
    }

    [Fact]
    public void WriteFailureReportsAndSettlementCanStillAdvanceExactlyOnce()
    {
        var run = Start();
        File.WriteAllText(Path.Combine(_root, "v1"), "unavailable");
        var library = Open();
        Assert.NotNull(library.LastError);
        var coordinator = new RunCoordinator(new CityBuilderInteraction(run), library);
        Assert.True(coordinator.Fight().Legal);
        Assert.Contains("Could not record round 1", library.LastError);
        var playback = coordinator.Playback!;
        playback.Combat.RunToCompletion();
        coordinator.OnFrame(playback);
        coordinator.OnFrame(playback);
        Assert.True(coordinator.Continue(playback));
        Assert.Equal(2, coordinator.Run.Round);
        Assert.Equal(run.City.Gold + run.Config.Stipend, coordinator.Run.City.Gold);
        Assert.Empty(library.Entries);
    }
}
