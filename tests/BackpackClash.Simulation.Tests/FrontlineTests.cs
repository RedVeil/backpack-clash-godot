using BackpackClash.Simulation.CityDefense;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public class FrontlineTests
{
    static List<Soldier> Pair(int side, int d) => [new(side, 0, 0, d + 45, null), new(side, 0, 1, d, null)];
    static void Hold(Frontline f, List<Soldier> troops, int firstTick, int lastTick)
    {
        for (int tick = firstTick; tick <= lastTick; tick++) f.Update(troops, true, true, tick);
    }

    [Theory]
    [InlineData(50, 0)]
    [InlineData(55, 5)]
    [InlineData(60, 10)]
    [InlineData(70, 20)]
    [InlineData(75, 25)]
    [InlineData(80, 30)]
    [InlineData(100, 50)]
    public void LinearIncomeRetainsFractions(int percent, int tenths)
    {
        var f = new Frontline(1000, 1000);
        var troops = Pair(0, percent * 20);
        Hold(f, troops, 1, 19);
        decimal before = f.Earned(0);
        Hold(f, troops, 20, 619);
        Assert.Equal(percent / 100m, f.Control(0));
        Assert.Equal(1, f.Control(0) + f.Control(1));
        Assert.Equal(tenths / 10m, f.Income(0));
        Assert.Equal(60 * tenths / 10m, f.Earned(0) - before);
        Assert.Equal(0, f.Earned(1));
    }

    [Fact]
    public void NoSupportFromEmptyLaneDeadTroopsOrLoneRider()
    {
        var f = new Frontline(1000, 1000);
        Hold(f, [], 0, 10);
        var rider = new Layout(new City(1) { Items = [new(1, "stable", 9, new(1, 3))] }).Sites[1];
        Hold(f, [new(0, 0, 0, 1970, rider), new(0, 0, 1, 1700, null) { Hp = 0 },
                 new(0, 0, 2, 980, null)], 11, 40);
        Assert.Equal(.5m, f.Control(0));
        Assert.Equal(0, f.Earned(0) + f.Earned(1));
    }

    [Fact]
    public void BoundedRetreatAndSwitchKeepBothLedgerBalances()
    {
        var f = new Frontline(2000, 4000);
        Hold(f, Pair(0, 4000), 1, 20);
        Assert.Equal(5, f.Earned(0));
        Assert.Equal(.75m, f.Control(0));
        Hold(f, [], 21, 21);
        Assert.InRange(f.Control(0), .70m, .74m);
        Hold(f, [], 22, 30);
        Assert.Equal(.5m, f.Control(0));
        Hold(f, Pair(1, 5000), 31, 50);
        Assert.Equal(.75m, f.Control(1));
        Assert.Equal(1000, f.Distance);
        Assert.Equal(0, f.Income(0));
        Assert.Equal(5, f.Earned(0));
        Assert.Equal(5, f.Earned(1));
    }

    [Fact]
    public void UnequalRoadsMirrorAtTheMidBridgeNotHalfTheJoinedLength()
    {
        var straight = new City(1) { Starting = Opening.Classic, Expansion = ["xxx"] };
        var bent = straight.Expand("xxx", new(3, 2), 0).Require();
        var a = new Battle(straight, bent);
        var b = new Battle(bent, straight);
        var left = a.Fronts[0];
        var right = b.Fronts[0];
        Assert.NotEqual(a.Length(0) / 2, left.Distance);
        Assert.Equal((11.5, 2.0), a.Point(0, left.Distance));
        Assert.Equal((11.5, 2.0), b.Point(0, right.Distance));
        int d = left.Distance + right.Distance / 2;
        Hold(left, Pair(0, d), 1, 100);
        Hold(right, Pair(1, d), 1, 100);
        Assert.Equal(.75m, left.Control(0));
        Assert.Equal(left.Earned(0), right.Earned(1));
        Assert.Equal(d, left.Distance);
        Assert.Equal(a.Length(0), left.Distance + right.Distance);
    }

    [Fact]
    public void DeathOnSampleAndCapturedLanesSettleExactlyOnceThroughTick900()
    {
        var b = new Battle(new(1), new(2));
        for (int i = 0; i < 9; i++) b.Step();
        Assert.Equal(0, b.Score(0).Territory);
        b.Troops[1].Clear();
        var pair = Pair(0, 1500);
        foreach (var u in pair) b.Troops[1].Add(new(0, 1, u.File, u.Distance, null) { Damage = u.File * 100 });
        foreach (int side in new[] { 0, 1 })
        {
            int lane = side * 2;
            b.Forts[1 - side][lane].Gate = 0;
            b.Forts[1 - side][lane].Hp = 1;
            b.Troops[lane].Clear();
            b.Troops[lane].Add(new(side, lane, 0, b.Length(lane) - 45, null));
        }
        b.Step();
        Assert.Empty(b.Troops[0]);
        Assert.Single(b.Troops[1]);
        Assert.Equal(1, b.Fronts[0].Control(0));
        Assert.Equal(0, b.Fronts[2].Control(0));
        Assert.Equal(new LanePoints(5, 0, 0), b.Score(0).Lanes);
        Assert.Equal(new LanePoints(0, 0, 5), b.Score(1).Lanes);
        // Restore equal forces in the remaining lane.
        b.Troops[1].Clear();
        var r = b.Finish();
        Assert.Equal(0, r.Outcome);
        Assert.Equal(450, r.Home.Territory);
        Assert.Equal(450, r.Away.Territory);
        b.Step();
        Assert.Equal(r.Home, b.Score(0));
        Assert.Equal(Battle.Limit, b.Tick);
    }

    [Fact]
    public void SimultaneousConquestsStayDrawnEvenWithDifferentScores()
    {
        var b = new Battle(new(1), new(2));
        b.Forts[1][1].Hp = 0;
        for (int i = 0; i < 11; i++) b.Step();
        b.Forts[0][0].Hp = 0;
        b.Forts[0][2].Hp = b.Forts[1][2].Hp = 0;
        var r = b.Finish();
        Assert.True(r.Conquest);
        Assert.Equal(0, r.Outcome);
        Assert.NotEqual(r.Home.Total, r.Away.Total);
        Assert.Equal(12, r.Tick);
        Assert.Equal(.5m, b.Fronts[2].Control(0));
        Assert.Equal(5, r.Home.Territory);
    }

    [Fact]
    public void ControlReversesTimeoutButDoesNotPayGoldOrChangeCombat()
    {
        var lib = new Library(new MemorySnapshotStore(), Path.Combine(G07TestSupport.RepoRoot, Library.Pack));
        City Starter(string name) => lib.Entries.Single(x => x.Name == name && x.City is { Wins: 0, Losses: 2 }).City;
        var a = Starter("Ironwood 7");
        var b = Starter("Ironwood 2");
        var now = new Battle(a, b).Finish();
        var before = new Battle(a, b, false).Finish();
        Assert.Equal(Battle.Limit, now.Tick);
        Assert.Equal(-1, before.Outcome);
        Assert.Equal(1, now.Outcome);
        Assert.True(now.Home.Economy < now.Away.Economy);
        Assert.Equal(before.Home, now.Home with { Lanes = default });
        Assert.Equal(before.Away, now.Away with { Lanes = default });
        var continuing = a with { Losses = 1 };
        Assert.Equal(continuing.Advance(before.Outcome, before.Home.Purse).Gold,
            continuing.Advance(now.Outcome, now.Home.Purse).Gold);
        Assert.Equal(now.Away, new Battle(b, a).Finish().Home);
    }

    [Fact]
    public void ConquestWhileBehindOnPointsStopsIncomeAndKeepsTheLastCompleteSecond()
    {
        var attackers = new City(42) { Starting = Opening.Classic, Items = [new(1, "barracks", 9, new(1, 3))], Next = 2 };
        var merchants = new City(43)
        {
            Starting = Opening.Classic,
            Items = [new(1, "market", 8, new(1, 3)), new(2, "market", 8, new(3, 3)),
                new(3, "market", 8, new(1, 8)), new(4, "market", 8, new(3, 8)),
                new(5, "market", 8, new(-2, 4)), new(6, "market", 8, new(-2, 7)),
                new(7, "work", 5, new(0, 4), 1), new(8, "work", 5, new(0, 7), 1),
                .. Enumerable.Range(1, 6).Select(i => new Item(8 + i, "merchant", 4, Host: i))],
            Next = 15
        };
        var b = new Battle(attackers, merchants);
        var r = b.Finish();
        Assert.True(r.Conquest && r.Home.Total < r.Away.Total);
        Assert.Equal(1, r.Outcome);
        Assert.Equal(705, r.Tick);
        Assert.Equal(r, b.Finish());
        Assert.Equal(r.Home, b.Score(0));
    }

    [Fact]
    public void ActiveRecoveryAndLegacyReportsKeepTheirOwnScoringAndHistory()
    {
        var files = new MemoryRunSaveStore();
        var library = new Library(new MemorySnapshotStore());
        var saves = new Checkpoint(files, library);
        var a = new City(1) { Items = [new(1, "barracks", 9, new(1, 3))], Next = 3 };
        var run = new Campaign("player", a, new("opponent", "Other", new(2)), []).Commit();
        var old = new Battle(run.Player!.City, run.Rival.City, false);
        old.Finish();
        var settled = run.Settle(old);
        files.Replace(SaveFile.Active, Library.Wrap(settled).Replace(Library.Rules, "city-defense:v6.2:obsolete"));
        Assert.Throws<InvalidDataException>(() => saves.Load());
        files.Replace(SaveFile.Active, Library.Wrap(settled));
        var archived = saves.Load()!;
        Assert.False(archived.Result!.Territorial);
        Assert.Equal(old.Result, archived.Replay().Finish());
        saves.Save(archived);
        Assert.Equal(settled.History, saves.Load()!.History);

        var b = run.Replay();
        while (b.Tick < 309) b.Step();
        saves.Save(run with { Tick = b.Tick });
        var loaded = saves.Load()!;
        var resume = loaded.Recover();
        Assert.True(resume.Score(0).Territory > 0);
        Assert.Equal(b.Score(0), resume.Score(0));
        Assert.Equal(b.Finish(), resume.Finish());
        foreach (int speed in new[] { 1, 2, 4 })
        {
            var playback = run.Replay();
            while (playback.Result == null)
                for (int i = 0; i < speed; i++) playback.Step();
            Assert.Equal(b.Result, playback.Result);
        }
        saves.Save(loaded.Settle(resume));
        Assert.Equal(b.Result, saves.Load()!.Recover().Result);
        Assert.Single(library.Entries);
    }
}
