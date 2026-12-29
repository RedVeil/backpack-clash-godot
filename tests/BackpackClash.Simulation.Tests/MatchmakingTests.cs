using BackpackClash.Simulation.Siege;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Tests;

public sealed class MatchmakingTests
{
    private static Settings Setup(int seed, Economy mode = Economy.Persistent) =>
        new(seed, Scenario: Scenario.Opening, Size: 48, Economy: mode);

    private static void Resolve(Campaign game)
    {
        Assert.True(game.Commit());
        while (game.Phase == Phase.Battle) game.Step();
    }

    private static Campaign RecordThrough(SiegeArchive archive, int seed, int round)
    {
        var g = new Campaign(Setup(seed) with { Library = false }, archive);
        while (true)
        {
            Resolve(g);
            if (g.Round == round) return g;
            Assert.True(g.Next());
            g.Edit(k => Scenarios.Plan(k, g.Settings, g.Round));
        }
    }

    [Fact]
    public void SamePlayerWithMultipleSeedsCannotRematchEvenAfterReloadOrOneInterveningRound()
    {
        var store = new MemorySnapshotStore();
        var me = new SiegeArchive(store);
        var first = new SiegeArchive(store, Guid.NewGuid());
        var second = new SiegeArchive(store, Guid.NewGuid());
        RecordThrough(first, 42, 1);
        var g = new Campaign(Setup(17), me);
        Assert.True(g.Settings.Library);
        Assert.Equal(first.PlayerId, g.OpponentId);
        Resolve(g);
        var afterFirst = g.Capture();
        // Another run by the same author has both a new seed and a new pair key.
        RecordThrough(first, 91, 3);
        var noMatch = Campaign.Load(afterFirst, me);
        Assert.True(noMatch.Next());
        Assert.False(noMatch.Guest);

        var source = RecordThrough(second, 57, 2);
        var sourceData = source.Capture();
        g = Campaign.Load(afterFirst, me);
        var next = g.PrepareNext();
        Assert.Equal(afterFirst, g.Capture());
        Assert.True(g.Next());
        Assert.Equal(next.Capture(), g.Capture());
        Assert.Equal(second.PlayerId, g.OpponentId);
        Assert.Equal(source.Player.Board.Seed, g.Player.Enemy.Seed);
        Assert.Equal(source.Player.Stock!.Opening.ToArray(), g.Cpu.Stock!.Opening.ToArray());
        var locked = g.Capture();
        g = Campaign.Load(locked, me);
        Assert.Equal(locked, g.Capture());
        Assert.Equal(second.PlayerId, g.OpponentId);
        Resolve(g);
        Assert.Equal(sourceData, source.Capture());
        var replay = me.Replay(me.List().Single(r => r.PlayerId == me.PlayerId && r.Round == 2));
        while (replay.Phase == Phase.Battle) replay.Step();
        Assert.Equal(g.Capture(), replay.Capture());
        g = Campaign.Load(g.Capture(), me);
        Assert.True(g.Next());
        Assert.False(g.Guest); // Player one has a third-round snapshot and is still excluded.
        Assert.Equal(3, g.Round);
        Assert.DoesNotContain(g.Player.Enemy.Seed, new[] { 17, 42, 57 });
    }

    [Fact]
    public void SelfOlderRoundsWrongSeasonAndForgedIndexAreNeverEligible()
    {
        var store = new MemorySnapshotStore();
        var local = new SiegeArchive(store);
        var foreign = new SiegeArchive(store, Guid.NewGuid());
        RecordThrough(local, 91, 1);
        Assert.Equal(local.PlayerId, new SiegeArchive(store).PlayerId);
        var me = new Campaign(Setup(17), local);
        Assert.False(me.Guest);
        RecordThrough(foreign, 42, 1);
        Assert.Null(local.Match(2, 2, me.Player, []));
        Assert.Null(local.Match(1, 2, me.Player, []));
        // Two different players can choose the same popular starter seed.
        Assert.Equal(foreign.PlayerId, local.Match(1, 1, me.Player, [new(Guid.NewGuid(), 42)])!.PlayerId);
        Assert.False(new Campaign(Setup(17) with { Library = false }, local).Guest);
        Assert.False(new Campaign(Setup(42), local).Guest);
        Assert.False(new Campaign(Setup(17, Economy.Budget), local).Guest);
        Assert.Equal(foreign.PlayerId, new Campaign(Setup(17), local).OpponentId);

        var record = local.List().Single(r => r.PlayerId == foreign.PlayerId);
        var forged = new MemorySnapshotStore();
        forged.PutOnce("city-" + record.Key, store.Read("city-" + record.Key));
        forged.PutOnce("record-" + record.Key, System.Text.Json.JsonSerializer.Serialize(record with { PlayerId = Guid.NewGuid() }));
        Assert.False(new Campaign(Setup(17), new SiegeArchive(forged)).Guest);
    }

    [Theory]
    [InlineData(Economy.Budget)]
    [InlineData(Economy.Persistent)]
    public void FallbackChangesWorldAndStyleAndEarnsItsOwnProgress(Economy mode)
    {
        var settings = Setup(17, mode);
        var g = new Campaign(settings);
        var worlds = new HashSet<int> { g.Player.Board.Seed };
        var styles = new HashSet<string>();
        do
        {
            Assert.True(worlds.Add(g.Cpu.Board.Seed));
            Assert.True(styles.Add(g.OpponentName));
            Assert.False(g.Guest);
            Assert.Equal(mode, g.Cpu.Mode);
            Assert.True(new Ledger(g.Cpu).Legal);
            Assert.True(SiegeSnapshot.Matches(g.Player.Enemy, g.Cpu.Board));
            Assert.All(g.Player.Posts.Where(p => p.Attack), p => Assert.True(Deployment.Entry(p, g.Player.Enemy)));
            if (g.Round > 1) Assert.InRange(g.Cpu.Life, 1, Crown - 1);
            g.Edit(k => Scenarios.Plan(k, settings, g.Round));
            Resolve(g);
        } while (g.Next());
        Assert.InRange(g.Round, 3, Rounds);
    }

    [Fact]
    public void LastRoundCanUseTheSecondSurvivorWithoutRepeatingAnyOfEightPreviousRivals()
    {
        var settings = Setup(17) with { Scenario = Scenario.Founding };
        var past = Enumerable.Range(0, 8)
            .Select(i => new PastOpponent(Guid.Empty, 100 + i, (Rival)(i * 3 % 10))).ToArray();
        var last = Matchmaking.Generate(settings, Rounds, Scenarios.Start(settings), past, 0);
        Assert.Equal(Rounds, last.Round);
        Assert.Equal(Rounds, last.Season);
        Assert.Equal(Rival.Pincers, last.Style);
        Assert.DoesNotContain(past, p => p.Style == last.Style || p.Seed == last.Land.Board.Seed);
        Assert.InRange(last.Land.Life, 1, Crown - 1);
        Assert.True(new Ledger(last.Land).Legal);
    }

    [Fact]
    public void InstallationIdSurvivesRestartAndExchangingPairsDoesNotCopyIt()
    {
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var a = SiegeArchive.Open(Path.Combine(root, "a"));
            var b = SiegeArchive.Open(Path.Combine(root, "b"));
            Assert.NotEqual(a.PlayerId, b.PlayerId);
            RecordThrough(a, 42, 1);
            Assert.Equal(a.PlayerId, SiegeArchive.Open(Path.Combine(root, "a")).PlayerId);
            string Records(string name) => Path.Combine(root, name, "recordings", "v1");
            Directory.CreateDirectory(Records("b"));
            foreach (string file in Directory.GetFiles(Records("a"), "*.json"))
                File.Copy(file, Path.Combine(Records("b"), Path.GetFileName(file)));
            var restarted = SiegeArchive.Open(Path.Combine(root, "b"));
            Assert.Equal(b.PlayerId, restarted.PlayerId);
            Assert.Equal(a.PlayerId, new Campaign(Setup(17), restarted).OpponentId);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
