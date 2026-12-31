using BackpackClash.Simulation.Kingdoms;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using System.Globalization;
using System.Text.Json;
using Race = BackpackClash.Simulation.PrototypeA.Race;

namespace BackpackClash.Simulation.Tests;

public class KingdomBattleTests
{
    static Plan Start(uint seed = 42) => Plan.Start(seed, Race.Humans, Chief.Alchemist);
    static Plan Blank()
    {
        var p = Start();
        p.Items.Clear(); p.Posts.Clear(); return p;
    }
    static int Put(Plan p, string key, int lane, int x = 0, int y = 0)
    {
        var item = Kingdoms.Market.Make(p, key, 0, "lab" + p.Next);
        p.Items.Add(item with { Pos = new(x, y), Lane = lane, Word = Pattern.Socket, Value = 24 });
        return item.Id;
    }
    [Fact]
    public void DeploymentsAreIndependentAndFinite()
    {
        var p = Start();
        var original = p.Posts.Single();
        Assert.Null(Planning.Try(p, new(Op.Deploy, 4, 0, new(1, 1))).Next);
        Assert.Null(Planning.Try(p, new(Op.Deploy, 4, 1, new(1, 0))).Next);
        var moved = Planning.Try(p, new(Op.Move, 4, Pos: new(0, 4))).Require();
        Assert.Equal(original, moved.Posts.Single());
        var next = Planning.Try(moved, new(Op.Deploy, 4, 0, new(1, 2), Lane: 2)).Require();
        Assert.Equal(2, next.Posts.Single().Lane);
        Assert.Empty(Planning.Try(next, new(Op.Store, 4)).Require().Posts);
        Assert.Empty(Planning.Try(next, new(Op.Sell, 4)).Require().Posts);
        var id = Put(next, "wall", 0, 2, 3);
        for (int i = 0; i < 3; i++) next = Planning.Try(next, new(Op.Deploy, id, i, new(i, 1))).Require();
        Assert.Equal(4, next.Posts.Count);
        Assert.Null(Planning.Try(next, new(Op.Deploy, id, 3, new(3, 1))).Next);
        Assert.Null(Planning.Try(next, new(Op.Deploy, id, 1, new(0, 1))).Next);
    }
    [Fact]
    public void CountersWavesAndLaneIsolation()
    {
        var p = Blank(); Put(p, "siege", 2);
        var b = new Battle(p, p.Copy());
        Assert.Equal(1, b.Wave);
        for (int i = 0; i < Battle.Interval * 2; i++) b.Step();
        Assert.All(b.Scores.SelectMany(x => x), s => Assert.Equal(0, s.Sent));
        b.Step();
        Assert.Equal(3, b.Wave);
        Assert.Equal(1, b.Scores[0][2].Sent);
        Assert.Equal(1, b.Scores[1][2].Sent);
        while (b.Result == null)
        {
            b.Step();
            for (int i = 0; i < 3; i++)
                Assert.All(b.Fronts[i], u => { Assert.Equal(i, u.Lane); Assert.InRange(u.Y, -400, 400); });
        }
        Assert.Equal(0, b.Result.Outcome);
    }
    [Fact]
    public void BarricadesFallBeforeBastionsAndGuardLeashIsLocal()
    {
        var p = Blank(); Put(p, "barracks", 0); Put(p, "barracks", 0, 2); Put(p, "grain", 0, 0, 3);
        var q = Blank();
        int id = Put(q, "barricade", 0), fort = Put(q, "guard", 0, 1);
        q.Posts.Add(new(id, 0, 0, 3, 1)); q.Posts.Add(new(fort, 0, 1, 1, 0));
        var b = new Battle(p, q);
        Assert.Equal(2, b.Fronts[1].Count(u => u.Guard));
        bool wall = false;
        while (b.Result == null)
        {
            b.Step();
            Assert.All(b.Fronts[1].Where(u => u.Guard), u => Assert.True(Math.Abs(u.X - u.Home) <= u.Site!.Reach * 100));
            if (b.Fronts[0].Any(u => u.Wall)) Assert.Equal(Battle.Hp, b.Scores[1][0].Bastion);
            else wall = true;
        }
        Assert.True(wall); Assert.Equal(0, b.Scores[1][0].Bastion);
        Assert.Equal(0, b.Result.Stalled);
    }
    [Fact]
    public void ResolutionRedirectsBothArmiesAndFreezesSurvivors()
    {
        var p = Start(); var q = Start();
        p.Fallback = 0; q.Fallback = 2;
        var b = new Battle(p, q);
        b.Fronts[1].Single(a => a.Bastion && a.Side == 1).Health = 0;
        b.Step();
        Assert.True(b.Closed(1));
        var survivors = b.Fronts[1].Select(a => (a.X, a.Y, a.Health)).ToArray();
        for (int i = 0; i < Battle.Interval; i++) b.Step();
        Assert.Equal(survivors, b.Fronts[1].Select(a => (a.X, a.Y, a.Health)));
        Assert.True(b.Scores[0][0].Redirected > 0);
        Assert.True(b.Scores[1][2].Redirected > 0);
        Assert.Equal(0, b.Scores[1][0].Sent);
    }
    [Fact]
    public void DefenseDamageAndSimultaneousBatches()
    {
        var p = Start(); var q = Start();
        q = Planning.Try(q, new(Op.Assign, 1, Lane: 0)).Require();
        var b = new Battle(p, q);
        b.Finish();
        Assert.True(b.Scores[0][0].Defense > 0);
        Assert.Equal(0, b.Scores[0][1].Defense);
        b = new Battle(p, p.Copy());
        foreach (var lane in b.Fronts.Take(2))
            foreach (var actor in lane.Where(a => a.Bastion)) actor.Health = 0;
        b.Step(); Assert.Equal(0, b.Result!.Outcome);
        Assert.Equal(1, b.Tick);
    }
    [Fact]
    public void TimeoutRanksCountThenHpAndExactTiesLoseALife()
    {
        var b = new Battle(Blank(), Blank());
        var s = b.Scores;
        Assert.Null(Battle.Verdict(s, false));
        Assert.Equal(0, Battle.Verdict(s, true));
        s[0][1].Bastion = 1; s[0][2].Bastion = 1;
        Assert.Equal(-1, Battle.Verdict(s, true));
        s[1][0].Bastion = 0;
        Assert.Equal(1, Battle.Verdict(s, true));
        s[1][1].Bastion = 0;
        Assert.Equal(1, Battle.Verdict(s, false));
        var p = Blank();
        var run = new Campaign("abcdef", p, []).Commit(Snapshot5.Freeze(Blank(), "ghijkl"));
        b = run.Recover(); b.Finish();
        Assert.Equal(Battle.Limit, b.Tick);
        var next = run.Settle(b);
        Assert.Equal(1, next.City.Losses);
        Assert.Equal(p.Gold + 42, next.City.Gold);
        Assert.Single(next.City.Expansions);
        Assert.Throws<InvalidOperationException>(() => next.Settle(b));
    }
    [Fact]
    public void TwoLanesWinAndReverseWithoutSideBias()
    {
        var p = Blank(); Put(p, "barracks", 0); Put(p, "clan", 2, 3);
        var win = new Battle(p, Blank()).Finish(); var loss = new Battle(Blank(), p).Finish();
        Assert.Equal(1, win.Outcome);
        Assert.Equal(-1, loss.Outcome);
        Assert.Equal(win.Ticks, loss.Ticks);
        Assert.Equal(2, win.Lanes[1].Count(s => s.Bastion == 0));
    }
    [Theory]
    [InlineData(0)]
    [InlineData(83)]
    [InlineData(290)]
    public void CheckpointsFreezeReplayAndPublishOnce(int ticks)
    {
        var disk = new MemorySnapshotStore();
        var saves = new MemoryRunSaveStore();
        var index = new Archive(disk);
        var store = new Checkpoint(saves, index);
        var run = new Campaign("player", new Planner(Strategy.Craft).Spend(Start()), []);
        store.Write(run);
        Assert.Equal(JsonSerializer.Serialize(run), JsonSerializer.Serialize(store.Load()));
        Assert.Empty(index.Entries);
        run = run.Commit(Snapshot5.Freeze(Start(91), "rival1"));
        store.Write(run);
        var live = run.Recover();
        for (int i = 0; i < ticks; i++) live.Step();
        store.Write(run with { Fight = run.Fight! with { Tick = ticks } });
        var restart = new Archive(disk);
        var reloaded = new Checkpoint(saves, restart).Load()!;
        Assert.Single(restart.Entries); Assert.Single(disk.OccurrenceKeys());
        var replay = reloaded.Recover();
        Assert.Equal(ticks, replay.Tick);
        Assert.Equal(JsonSerializer.Serialize(live.Finish()), JsonSerializer.Serialize(replay.Finish()));
        var settled = reloaded.Settle(replay);
        store.Write(settled);
        var again = store.Load()!;
        Assert.Equal(settled.City.Gold, again.City.Gold);
        Assert.Single(again.History);
        Assert.Single(index.Entries);
        Assert.Equal(again.Fight!.Result!.Outcome, again.Recover().Result!.Outcome);
    }
    [Fact]
    public void RetryAfterRecordingFailureUsesSavedPair()
    {
        var saves = new MemoryRunSaveStore();
        var store = new Checkpoint(saves, new Archive(new Interrupted()));
        var frozen = new Campaign("active", Start(), []).Commit(Snapshot5.Freeze(Start(17), "remote"));
        Assert.Throws<IOException>(() => store.Write(frozen));
        var index = new Archive(new MemorySnapshotStore());
        Assert.Equal("remote", new Checkpoint(saves, index).Load()!.Fight!.Rival.Source);
        Assert.Single(index.Entries);
    }
    class Interrupted : ISnapshotStore
    {
        public IEnumerable<string> OccurrenceKeys() => [];
        public string Read(string key) => throw new IOException();
        public void PutOnce(string key, string json) => throw new IOException();
    }
    [Fact]
    public void ExactStageFreshnessLayoutAndIndependentSeed()
    {
        var library = new Archive(new MemorySnapshotStore());
        var p = Start(); p.Wins = 1;
        var q = p.Copy(); q.Wins = 0; q.Losses = 1;
        library.Entries.AddRange([Snapshot5.Freeze(p, "mycity"), Snapshot5.Freeze(q, "closer"), Snapshot5.Freeze(Start(), "wrong1")]);
        Assert.Equal("closer", library.Select(p, "mycity", []).Source);
        var seen = Snapshot5.Freeze(p, "repeat");
        library.Entries.Add(seen);
        List<Encounter> history = [new(seen.Source, seen.Name, seen.Layout, 1, 43, 44)];
        Assert.Equal("repeat", library.Select(p, "mycity", history).Source);
        library.Entries.Add(Snapshot5.Freeze(p, "unseen"));
        Assert.Equal("unseen", library.Select(p, "mycity", history).Source);
        library.Entries.Add(Snapshot5.Freeze(Planning.Try(p, new(Op.Store, 1)).Require(), "unique"));
        Assert.Equal("unique", library.Select(p, "mycity", history).Source);
        library.Entries.Reverse();
        Assert.Equal("unique", library.Select(Planning.Try(p, new(Op.Roll)).Require(), "mycity", history).Source);
        Assert.Throws<InvalidDataException>(() => (seen with { Rules = "snapshots-v4" }).Validate());
        var bad = p.Copy(); bad.Items.Add(bad.Items.First());
        Assert.Throws<InvalidDataException>(() => Snapshot5.ValidatePlan(bad));
    }
    [Fact]
    public void ExpandedLayoutHashesArePortableAcrossNumberFormats()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            var other = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            other.NumberFormat.NegativeSign = "−";
            other.NumberFormat.NumberDecimalSeparator = ",";
            CultureInfo.CurrentCulture = other;
            var city = Blank();
            Put(city, "spears", 2, -3, 0);
            Assert.Contains("1.6/wave", Catalogue.All["spears"].Description);
            var layout = Snapshot5.Freeze(city, "locale").Layout;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            Assert.Equal(layout, Snapshot5.Freeze(city, "locale").Layout);
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }

    [Fact]
    public void ShippedPackCoversEveryRecordAndSupportsFullIndependentRuns()
    {
        var library = new Archive(new MemorySnapshotStore(), Path.Combine(G07TestSupport.RepoRoot, Archive.Pack));
        Assert.InRange(library.Entries.Count, 500, 1500);
        Assert.Equal(18, library.Entries.DistinctBy(s => (s.City.Leader, s.City.Race)).Count());
        var groups = library.Entries.GroupBy(s => (s.City.Wins, s.City.Losses)).ToArray();
        Assert.Equal(15, groups.Length);
        Assert.All(groups, g => Assert.True(g.DistinctBy(s => s.Source).Count() >= 12));
        foreach (var strategy in Enum.GetValues<Strategy>())
        {
            var run = new Campaign("tester", Start((uint)(4000 + strategy.GetHashCode())), []);
            while (!run.City.Over)
            {
                var bot = new Planner(strategy);
                var p = bot.Spend(run.City);
                Assert.Equal(JsonSerializer.Serialize(p), JsonSerializer.Serialize(bot.Log.Aggregate(run.City, (s, e) => Planning.Try(s, e).Require())));
                var rival = library.Select(p, run.Source, run.History);
                Assert.Equal(p.Wins, rival.City.Wins);
                run = (run with { City = p }).Commit(rival);
                var b = run.Recover(); b.Finish();
                run = run.Settle(b);
                if (!run.City.Over) run = run.Continue();
            }
            Assert.InRange(run.History.Count, 3, 7);
            Assert.Equal(run.History.Count, run.History.DistinctBy(e => e.Source).Count());
        }
    }
}
