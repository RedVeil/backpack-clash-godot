using BackpackClash.Simulation.Siege;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Tests;

public class ArchiveTests
{
    private static void Resolve(Campaign game) { while (game.Phase == Phase.Battle) game.Step(); }

    [Fact]
    public void ReportsRevealNoAttackOrdersAndOnlyThePurchasedFacts()
    {
        var land = Scenarios.Start(new(Scenario: Scenario.GrandSiege));
        Assert.Contains(land.Posts, p => p.Attack);
        for (int level = 0; level <= 5; level++)
        {
            var report = Recon.Survey(land, level);
            var view = report.Visible;
            Assert.Equal(land.Map, view.Map);
            Assert.Null(view.Target);
            Assert.Empty(view.Zone.Links);
            Assert.Equal(level == 0 ? Service.Outside : Service.Linked, view.Zone.At(land.City[0].At));
            Assert.Equal(level switch { 0 => 0, 1 => 1, 2 => land.City.Count(b => b.Kind >= Site.Wall), _ => land.City.Length }, view.City.Length);
            Assert.Equal(Enumerable.Range(1, view.City.Length), view.City.Select(b => b.Id));
            Assert.All(view.City, b => Assert.Equal(0, b.First + b.Second + b.Staff + b.Investment));
            if (level < 5) Assert.Empty(view.Posts);
            else Assert.Equal(land.Posts.Where(p => !p.Attack), view.Posts);
            Assert.Equal(level == 4, !report.Regions.IsEmpty);
        }
    }

    [Fact]
    public void GuildPurchasesCannotBeRefundedAfterSeeingIntelAndDoNotAlterEntryValidation()
    {
        var g = new Campaign(new());
        g.Edit(k => k.Build(Site.Keep, k.Board.Settlements[0]));
        Assert.Empty(g.Report.Visible.City);
        var posts = Deployment.StripCells(g.Player.Enemy, Edge.North).Select(c => new Post(Product.Ram, c, true)).ToArray();
        var before = posts.Select(g.Player.Blocked).ToArray();
        g.Edit(k => k.Build(Site.Guild, k.City[0].At.Offset(-2, 0)));
        Assert.Single(g.Report.Visible.City);
        for (int level = 2; level <= 5; level++)
        {
            Assert.True(g.Edit(k => k.Upgrade()));
            Assert.Equal(level, g.Player.Intel);
            Assert.Equal(before, posts.Select(g.Player.Blocked));
            Assert.Null(g.Incoming);
        }
        Assert.Equal(Opening - GuildCost.Sum(), g.Player.Allowance);
        Assert.False(g.Edit(k => k.Upgrade()));
        Assert.Equal(5, Campaign.Load(g.Capture()).Player.Intel);
        Assert.False(g.CanUndo);
        g.Undo();
        Assert.Equal(5, g.Player.Intel);
        Assert.False(g.Edit(k => k.Dismantle(k.City[1].At)));
        Assert.Equal(Opening - GuildCost.Sum(), g.Player.Allowance);
        Assert.True(g.Edit(k => k.Build(Site.Guild, k.City[0].At.Offset(-2, 1), move: 2)));
        g.Undo();
        Assert.Equal(g.Player.City[0].At.Offset(-2, 0), g.Player.City[1].At);
        Assert.Single(Scenarios.Renew(g.Player).Dismantle(g.Player.City[1].At).City);
    }

    [Fact]
    public void TransferReservesValidOriginalsAndFallsBackWithoutDroppingTroops()
    {
        var world = CastleSiegeTests.Plain().Board;
        var landings = new[]{new Landing(Product.Ram,Edge.North,2000,0),new Landing(Product.Guard,Edge.North,2000,0),
            new Landing(Product.Knight,Edge.South,5000,2)};
        var transfer = Deployment.Apply(landings, world);
        Assert.Equal(1, transfer.Moved);
        Assert.Equal(0, transfer.ChangedEdge);
        Assert.Contains(new Post(Product.Ram, landings[0].Position(world), true), transfer.Orders);
        Assert.Equal(7, transfer.Orders.SelectMany(o => o.Cells).Distinct().Count());
        var tiles = world.Tiles.ToBuilder();
        for (int i = Strip; i < world.End; i++) tiles[i + world.Width * Strip] = Ground.Mountain;
        var sealedCoast = world with { Tiles = tiles.ToImmutable() };
        var a = Deployment.Apply(landings, sealedCoast);
        var b = Deployment.Apply(landings, sealedCoast);
        Assert.Equal(2, a.ChangedEdge);
        Assert.Equal(3, a.Orders.Length);
        Assert.Equal(a.Orders.ToArray(), b.Orders.ToArray());
        Assert.All(a.Orders, o => Assert.True(Deployment.Entry(o, sealedCoast)));
    }

    [Fact]
    public void NormalizedDepthAndOrientationSurviveEveryResolution()
    {
        foreach (int n in Board.Sizes)
            foreach (var edge in Enum.GetValues<Edge>())
                foreach (var unit in Troops)
                {
                    var world = Board.Create(42, n);
                    var source = Deployment.StripCells(world, edge).Select(c => new Post(unit, c, true)).First(p => Deployment.Entry(p, world));
                    var encoded = Landing.Encode(source, world);
                    Assert.Equal(edge, encoded.Edge);
                    Assert.Equal(source.At, encoded.Position(world));
                    var larger = Board.Create(17, n == 48 ? 96 : 48);
                    var projected = Landing.Encode(new Post(unit, encoded.Position(larger), true), larger);
                    Assert.Equal(encoded.Edge, projected.Edge);
                    Assert.Equal(encoded.Depth, projected.Depth);
                    Assert.InRange(Math.Abs(encoded.Along - projected.Along), 0, 110);
                }
    }

    [Fact]
    public void CommittedPairIsAppendOnlyAndReplayRebuildsBothBattles()
    {
        var archive = new SiegeArchive(new MemorySnapshotStore());
        var g = new Campaign(new(Scenario: Scenario.GrandSiege), archive);
        Assert.Empty(archive.List());
        Assert.True(g.Commit());
        for (int i = 0; i < 176; i++) g.Step();
        g = Campaign.Load(g.Capture(), archive);
        var replay = archive.Replay(Assert.Single(archive.List()));
        Assert.Equal(0, replay.Tick);
        Resolve(g); Resolve(replay);
        Assert.Equal(g.Capture(), replay.Capture());
        Assert.Equal(g.Home.Events, replay.Home.Events);
        Assert.Equal(g.Away.Events, replay.Away.Events);
        Assert.Single(archive.List());
    }

    [Fact]
    public void NewRecordingsDoNotRerollAnExistingLockAndDifferentWorldSizesCanMatch()
    {
        var store = new MemorySnapshotStore();
        var archive = new SiegeArchive(store);
        var settings = new Settings(42, Scenario: Scenario.Opening, Library: true);
        var initial = new Campaign(settings, archive);
        Assert.False(initial.Guest);
        var other = new Campaign(new(91, Scenario: Scenario.Opening, Size: 96), new SiegeArchive(store, Guid.NewGuid()));
        var saved = initial.Capture();
        Assert.True(other.Commit());
        var loaded = Campaign.Load(saved, archive);
        Assert.False(loaded.Guest);
        Assert.Equal(saved, loaded.Capture());
        var g = new Campaign(settings, archive);
        Assert.True(g.Guest);
        Assert.Equal(DefaultSide, g.Player.Board.Side);
        Assert.Equal(96, g.Player.Enemy.Side);
        Assert.True(SiegeSnapshot.Matches(other.Player.Board, g.Player.Enemy));
        Assert.True(g.Commit());
        Assert.Equal(other.Player.Posts.Count(p => p.Attack), g.Home.Raiders);
        Assert.Equal(other.Player.Posts.Count(p => !p.Attack), g.Away.Defenders);
        Assert.Equal(other.Player.Posts.Length, g.Home.Raiders + g.Away.Defenders);
        Assert.All(g.Home.Units, u => Assert.Equal(u.Stats.Health, u.Health));
        Assert.Equal(other.Player.City.ToArray(), g.Away.Land.City.ToArray());
        Resolve(g);
        Assert.True(g.Next());
        Assert.False(g.Guest);
        Assert.Equal(DefaultSide, g.Player.Enemy.Side);
        Assert.Equal(2, archive.List().Count());
    }

    [Fact]
    public void BrokenEconomyAlteredAttackAndWrongRulesCannotBecomeSnapshots()
    {
        var g = new Campaign(new(Scenario: Scenario.Opening));
        var s = SiegeSnapshot.Freeze(g.Player, 1, 1);
        Assert.Throws<InvalidDataException>(() => (s with { Control = "" }).Validate());
        Assert.Throws<InvalidDataException>(() => (s with { Invasion = [] }).Validate());
        Assert.Throws<InvalidDataException>(() => (s with { Balance = "old" }).Validate());
        Assert.Throws<InvalidDataException>(() => (s with { Frequency = 1 }).Validate());
        Assert.Throws<InvalidDataException>(() => (s with { Land = g.Player with { Allowance = Opening } }).Validate());
        var repeated = g.Player with { Posts = g.Player.Posts.Add(g.Player.Posts.First()) };
        Assert.Throws<InvalidDataException>(() => SiegeSnapshot.Freeze(repeated, 1, 1));
        var unfunded = g.Player.Assign(g.Player.City.First(b => b.Kind == Site.Woodcutter).Id, 0);
        Assert.Throws<InvalidDataException>(() => SiegeSnapshot.Freeze(unfunded, 1, 1));
    }

    [Fact]
    public void DistinctSameRoundDefensesNeverAffectTheRecordedIncomingFormation()
    {
        var a = new Campaign(new(42, Rival.Pincers));
        var b = new Campaign(new(42, Rival.Pincers));
        a.Edit(k => k.Build(Site.Keep, k.Board.Settlements[0]));
        b.Edit(k => k.Build(Site.Keep, k.Board.Settlements[0].Offset(-1,0)));
        Assert.True(a.Commit() && b.Commit());
        Assert.Equal(a.Incoming!.Orders.ToArray(), b.Incoming!.Orders.ToArray());
        Assert.Equal(4, a.Incoming.Orders.Select(p => Deployment.Side(p.At, a.Player.Board)).Distinct().Count());
    }
}
