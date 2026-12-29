using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Siege;
using Xunit;
using static BackpackClash.Simulation.Siege.Rules;
using static BackpackClash.Simulation.Tests.CastleSiegeTests;

namespace BackpackClash.Simulation.Tests;

public class ExpansionTests
{
    private static Kingdom District() => Plain().Build(Site.Outpost, new(31, 12))
        .Build(Site.Outpost, new(39, 12)).Build(Site.House, new(46, 12));

    [Fact]
    public void CompleteFootprintNeedsContinuousLandAndRelaysCannotLeapfrog()
    {
        var k = Plain();
        Assert.Same(k, k.Build(Site.Outpost, new(36, 12)));
        var district = District();
        Assert.Equal(4, district.City.Length);
        Assert.Equal(2, district.Zone.Links.Count);
        Assert.Equal(8, new Ledger(district).Population);
        Assert.Same(district, district.Build(Site.Outpost, new(37, 12), move: 2));
        var moved = district.Build(Site.Outpost, new(7, 12), move: 2);
        Assert.Contains(new GridCoord(46, 12), moved.Zone.ChangedFrom(district.Zone, false));
        Assert.Equal(Service.Outside, moved.City[^1].Service);
        Assert.Equal(0, new Ledger(moved).Population);
        Assert.NotEmpty(moved.Zone.ChangedFrom(district.Zone, true));
        var sold = district.Dismantle(new(31, 12));
        Assert.Equal(Service.Outside, sold.Zone.At(new(39, 12)));
        Assert.Same(sold, sold.Build(Site.Barracks, new(42, 12)));
        Assert.Equal(8, new Ledger(sold.Build(Site.Outpost, new(31, 12))).Population);
    }

    [Theory]
    [InlineData(Ground.Mountain)]
    [InlineData(Ground.Lake)]
    public void InfluenceCannotJumpTheWatershed(Ground terrain)
    {
        var k = Plain();
        var tiles = k.Map.ToBuilder();
        for (int y = Strip; y < k.Board.End; y++) tiles[new GridCoord(24, y).Index(k.Width)] = terrain;
        k = (k with { Board = k.Board with { Tiles = tiles.ToImmutable() } }).Reflow();
        Assert.Equal(Service.Outside, k.Zone.At(new(25, 12)));
        Assert.Same(k, k.Build(Site.Outpost, new(25, 12)));
        tiles[new GridCoord(24, 12).Index(k.Width)] = Ground.Bridge;
        k = (k with { Board = k.Board with { Tiles = tiles.ToImmutable() } }).Reflow();
        Assert.Equal(Service.Linked, k.Zone.At(new(25, 12)));
    }

    [Fact]
    public void DisruptionNeverStacksAndARedundantRelayPreservesTheDistrict()
    {
        var k = District();
        var hit = (k with { City = k.City.SetItem(1, k.City[1] with { Scar = true }) }).Reflow();
        Assert.Equal(Service.Disrupted, hit.City[^1].Service);
        Assert.Equal(6, new Ledger(hit).Population);
        var twice = hit with { City = hit.City.SetItem(3, hit.City[3] with { Scar = true }) };
        Assert.Equal(6, new Ledger(twice).Population);
        Assert.Equal(8, new Ledger(Scenarios.Renew(twice)).Population);
        var redundant = hit.Build(Site.Village, new(29, 14));
        Assert.Equal(5, redundant.City.Length);
        Assert.Equal(Service.Linked, redundant.City[3].Service);
        Assert.Equal(8, redundant.City[3].Residents);
    }

    [Fact]
    public void PopulationConsumesFoodAndTaxesArriveOnlyInTheNextGrant()
    {
        var k = WithNode(Plain(), Ground.Fertile, 12, 10).Build(Site.Farm, new(12, 10))
            .Build(Site.House, new(15, 9)).Build(Site.Market, new(18, 9));
        var l = new Ledger(k);
        Assert.True(l.Legal);
        Assert.Equal(8, l.Capacity);
        Assert.Equal(4, l.HousingFood);
        Assert.Equal(BaseWorkers + 8, l.Workforce);
        Assert.Equal(3, l.Jobs);
        Assert.Equal(3, l.Tax);
        var empty = k.Assign(3, 0);
        Assert.Equal(k.Allowance, empty.Allowance);
        Assert.Equal(0, new Ledger(empty).Tax);
        Assert.Equal(2, new Ledger(k.Assign(4, 0)).Tax);
        var next = Scenarios.Renew(k);
        Assert.Equal(Budget + 3, next.Allowance);
        Assert.Equal(next.Allowance, next.Dismantle(new(15, 9)).Allowance);
        Assert.Equal(24, next.City[1].Output(next));
        Assert.Equal(12, next.Assign(2, 1).City[1].Output(next));
        Assert.Equal(0, next.Assign(2, 0).City[1].Output(next));
        var boom = Scenarios.Start(new(Scenario: Scenario.GrandSiege));
        Assert.InRange(new Ledger(boom).Tax, 1, TaxCap);
    }

    [Fact]
    public void UnsupportedWorkAndFoodBlockCommitUntilThePlayerActs()
    {
        var g = new Campaign(new(Scenario: Scenario.GrandSiege));
        g.Edit(k =>
        {
            foreach (var b in k.City.Where(b => b.Kind is Site.House or Site.Village)) k = k.Assign(b.Id, 0);
            return k;
        });
        Assert.Contains(new Ledger(g.Player).Errors, e => e.Labor);
        Assert.False(g.Commit());
        g.Undo();
        g.Edit(k =>
        {
            foreach (var b in k.City.Where(b => b.Kind == Site.Farm)) k = k.Assign(b.Id, 0);
            return k;
        });
        Assert.True(new Ledger(g.Player).Unsupported > 0);
        Assert.False(g.Commit());
        var before = g.Player;
        g.Edit(k => new Ledger(k).Trim());
        Assert.True(new Ledger(g.Player).Legal);
        g.Undo();
        Assert.Same(before, g.Player);
    }

    [Fact]
    public void PinnedOrdersSurviveReloadWithoutDuplicatingDeployment()
    {
        var g = new Campaign(new(Scenario: Scenario.Opening));
        var b = g.Player.City.First(x => x.Kind == Site.Barracks);
        var farm = g.Player.City.First(x => x.Kind == Site.Farm);
        g.Pin();
        g.Edit(k => k.Set(b.Id, Product.Militia, 0).Assign(farm.Id, 0));
        Assert.False(g.Commit());
        g = Campaign.Load(g.Capture());
        var posts = g.Player.Posts;
        Assert.True(g.Recall());
        Assert.Equal(posts, g.Player.Posts);
        Assert.Equal(b.First, g.Player.City[b.Id - 1].First);
        Assert.Equal(2, g.Player.City[farm.Id - 1].Staff);
        Assert.True(new Ledger(g.Player).Legal);
        g.Undo();
        Assert.Equal(0, g.Player.City[b.Id - 1].First);
    }

    [Fact]
    public void EasyRivalsGrowMoreSlowlyFromTheSameGrant()
    {
        var settings = new Settings(17, Rival.Vanguard, Difficulty.Easy);
        var city = Scenarios.Start(settings, true);
        Assert.Equal(16, city.Posts.Length);
        // A first-season Vanguard may have only a single barracks. Give both
        // planners the same developed town so supply won't hide the growth cap.
        var next = Scenarios.Renew(Scenarios.Start(settings with { Scenario = Scenario.GrandSiege }));
        var easy = Scenarios.Plan(next, settings, 2);
        var normal = Scenarios.Plan(next, settings with { Level = Difficulty.Normal }, 2);
        Assert.True(new Ledger(easy).Legal && new Ledger(normal).Legal);
        Assert.Equal(25, easy.Posts.Length);
        Assert.True(normal.Posts.Length > easy.Posts.Length);
        Assert.Equal(easy.TaxGrant, normal.TaxGrant);
    }

    [Fact]
    public void CongestedColumnsCanDetourOutOfACoastalPocket()
    {
        var world = Kingdom.Land(91);
        var land = world.Build(Site.Keep, world.Board.Settlements.First());
        var edge = Deployment.StripCells(world.Board, Edge.South).OrderBy(c => Math.Abs(c.X - 44));
        var positions = new List<Post>();
        foreach (var type in new[] { Product.Ram, Product.Militia })
            foreach (var at in edge)
            {
                if (positions.Count(p => p.Unit == type) == (type == Product.Ram ? 4 : 24)) break;
                var order = new Post(type, at, true);
                if (Deployment.Entry(order, land.Board) && !positions.Any(p => p.Cells.Intersect(order.Cells).Any())) positions.Add(order);
            }
        var front = new Front(land, world with { Posts = [.. positions] }, 1);
        while (front.Result == Finish.Fighting) front.Step();
        Assert.True(front.KeepDamage > 0);
        Assert.DoesNotContain(front.Units, u => !land.Board.Interior(u.At) && u.Health > 0);
    }

    [Fact]
    public void WallPreviewStopsAtTerrainAndGatesReplaceOneSegment()
    {
        var k = WithNode(Plain(), Ground.Lake, 19, 10);
        var q = k.WallStroke(Site.Palisade, new(13, 10), new(22, 12));
        Assert.Equal(6, q.Edits);
        Assert.NotNull(q.Error);
        Assert.Null(q.Result.At(new(21, 10)));
        Assert.Equal(BasicWalls, k.Walls);
        var gate = q.Result.WallStroke(Site.Gate, new(15, 10), new(15, 10)).Result;
        Assert.Equal(BasicWalls - 6, gate.Walls);
        Assert.Null(gate.Blocked(new(Product.Guard, new(15, 10), false)));
        Assert.NotNull(gate.Blocked(new(Product.Guard, new(16, 10), false)));
        var cut = gate.WallStroke(Site.Palisade, new(15, 10), new(16, 10), true);
        Assert.Equal(2, cut.Edits);
        Assert.Equal(BasicWalls - 4, cut.Result.Walls);
        var corner = k.WallStroke(Site.Palisade, new(14, 14), new(16, 18));
        Assert.Equal(7, corner.Cells.Length);
        Assert.All(corner.Cells.Zip(corner.Cells.Skip(1)), p => Assert.Equal(1, Math.Abs(p.First.X - p.Second.X) + Math.Abs(p.First.Y - p.Second.Y)));
    }

    [Theory]
    [InlineData(48)]
    [InlineData(72)]
    [InlineData(96)]
    public void WideBodiesMarchFromAllFourSidesAndTheCornersAreNotEntries(int side)
    {
        var world = Kingdom.Land(42, Scenario.Fortress, side);
        var k = world.Build(Site.Keep, world.Board.Settlements[0]);
        Assert.False(Deployment.Entry(new(Product.Ram, new(Strip - 2, Strip - 1), true), k.Board));
        Assert.False(Deployment.Entry(new(Product.Knight, new(k.Board.End - 1, 2), true), k.Board));
        Assert.False(Deployment.Entry(new(Product.Militia, new(1, 2), true), k.Board));
        foreach (var edge in Enum.GetValues<Edge>())
            foreach (var unit in new[] { Product.Militia, Product.Ram, Product.Knight })
            {
                var post = Deployment.StripCells(k.Board, edge).Select(c => new Post(unit, c, true)).First(p => Deployment.Entry(p, k.Board));
                Assert.Equal(post.At, Landing.Encode(post, k.Board).Position(k.Board));
                var field = new Front(k, k with { Posts = [post] }, 1);
                while (field.Result == Finish.Fighting) field.Step();
                Assert.True(field.KeepDamage > 0, $"{side} {edge} {unit}");
                Assert.Equal(0, field.Stalled);
            }
    }

    [Fact]
    public void OpposingApproachesStayAlliedAndNeverOccupyTheSameTile()
    {
        var k = Plain();
        var force = k with { Posts = [.. Enum.GetValues<Edge>().Select(edge => new Post(Product.Ram, new Landing(Product.Ram, edge, 3000, 0).Position(k.Board), true))] };
        var field = new Front(k, force, 1);
        while (field.Result == Finish.Fighting)
        {
            field.Step();
            var alive = field.Units.Where(u => u.Health > 0).ToArray();
            Assert.Equal(4 * alive.Length, alive.SelectMany(u => Rectangle(u.At, 2, 2)).Distinct().Count());
            Assert.DoesNotContain(field.Hits, h => h.Invader && k.At(h.To) == null);
        }
        Assert.Equal(Finish.Fallen, field.Result);
    }
}
