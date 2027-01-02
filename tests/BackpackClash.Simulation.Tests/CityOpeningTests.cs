using System.Text.Json;
using BackpackClash.Simulation.CityDefense;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Roads = BackpackClash.Simulation.CityDefense.Terrain;
using static BackpackClash.Simulation.CityDefense.Shelf;

namespace BackpackClash.Simulation.Tests;

public class CityOpeningTests
{
    static int Id(City p, string key) => p.Shop.Single(o => o.Item.Key == key).Item.Id;
    static City Buy(City p, string key) => p.Buy(Id(p, key)).Require();

    [Fact]
    public void RotatingAndMovingACityCarriesFootprintsSlotsAndPurchases()
    {
        var p = City.Start(42);
        int stable = Id(p, "stable"), armor = Id(p, "armor");
        p = Buy(Buy(Buy(p, "stable"), "armor"), "engineer")
            .Place(stable, new(1, 3), 0).Require().Attach(armor, stable).Require();
        var original = p;
        for (int turn = 1; turn <= 4; turn++)
        {
            var next = Opening.Default with { Origin = new(-2, 3), Turn = turn % 4 };
            p = p.Design(next).Require();
            Assert.Equal(35, p.Land.Count);
            Assert.Equal(turn % 4, p.Find(stable)!.Turn);
            Assert.Equal(armor, p.Gear(stable)!.Id);
            Assert.All(p.Find(stable)!.Cells, c => Assert.Contains(c, p.Land));
            Assert.Equal("engineer", Assert.Single(p.Reserve).Key);
            Assert.Equal(original.Gold, p.Gold);
            Assert.Equal(original.Shop, p.Shop);
            Recording.ValidateCity(p);
        }
        Assert.Equal(original.Items, p.Items);
        var moved = p.Design(p.Starting with { Origin = new(0, 3) }).Require();
        Assert.Equal(new Cell(3, 3), moved.Find(stable)!.Pos);
        Assert.Equal(p.Items.Length, moved.Items.Length);
        Assert.Null(moved.Design(moved.Starting with { Origin = new(-3, 3) }).Next);
        Assert.Null(moved.Design(moved.Starting with { Turn = -1 }).Next);
    }

    [Fact]
    public void FortsMoveIndependentlyAndCommitLocksOnlyInfrastructure()
    {
        var p = Buy(City.Start(42), "stable");
        var start = p.Starting;
        foreach (var (lane, pos) in new (int, Cell)[] { (0, new(2, 2)), (1, new(1, 5)), (2, new(3, 10)) })
        {
            p = p.Design(p.Starting.Move(lane, pos)).Require();
            Assert.Equal(start.Move(lane, pos), p.Starting);
            start = p.Starting;
            var road = Roads.Paths(p)[lane];
            Assert.Equal(pos, road[0]);
            Assert.Equal(new Cell(pos.X + 1, pos.Y), road[1]);
            Assert.Equal(new Cell(11, Roads.Row(lane)), road[^1]);
        }
        foreach (var bad in new Cell[] { new(-3, 6), new(1, 3), new(1, 2), new(0, 6), new(8, 6), new(11, 6) })
            Assert.Null(p.Design(start.Move(1, bad)).Next);
        var run = new Campaign("player", p, new("opponent", "Red", City.Start(2)), []).Commit();
        Assert.Null(run.Player!.City.Design(Opening.Default).Next);
        Assert.Null(run.City.Design(Opening.Default).Next);
        var next = run.City.Advance(1, 0);
        Assert.Null(next.Design(Opening.Default).Next);
        Assert.Equal(start, next.Starting);
        Assert.NotNull(next.Place(p.Items.Single().Id, new(1, 3), 0).Next);
        Assert.Equal(p.Gold + Book.Stipend, next.Gold);
    }

    [Fact]
    public void VariedOpeningsAndExpansionsJoinAtTheBridgeWithNoSharedCells()
    {
        HashSet<Opening> seen = [];
        for (uint seed = 0; seed < 45; seed++)
        {
            var p = Planner.Arrange(City.Start(seed), (Strategy)(seed % 5));
            seen.Add(p.Starting);
            foreach (var road in Roads.Paths(p)) Assert.InRange(road.Length - 1, Roads.MinOpening, Roads.MaxOpening);
            var q = Planner.Arrange(City.Start(seed + 11), Strategy.Mixed);
            p = (p with { Locked = true }).Advance(1, 0);
            string piece = p.Expansion[0];
            var fit = Roads.Fits(p, piece).First();
            p = p.Expand(piece, fit.Pos, fit.Turn).Require();
            Recording.ValidateCity(p);
            var b = new Battle(p, q);
            var all = b.Roads.SelectMany(c => c).ToArray();
            Assert.Equal(all.Length, all.Distinct().Count());
            Assert.Empty(all.Intersect(p.Land.Concat(q.Land.Select(c => Roads.World(1, c)))));
            for (int i = 0; i < 3; i++)
            {
                var road = b.Roads[i];
                Assert.Equal(p.Starting.Fort(i), road[0]);
                Assert.Equal(Roads.World(1, q.Starting.Fort(i)), road[^1]);
                Assert.Equal((11.5, (double)Roads.Row(i)), b.Point(i, b.Fronts[i].BridgeDistance));
                Assert.Equal(.5m, b.Fronts[i].Control(0));
                Assert.All(road.Zip(road.Skip(1)), pair => Assert.Equal(1, Roads.Distance(pair.First, pair.Second)));
            }
        }
        Assert.True(seen.Count > 30);
    }

    [Fact]
    public void AShorterCenterRouteMustYieldTheSouthernApproach()
    {
        // North-first greedy routing sends Center under the island and traps
        // South. Reserving South first lets Center pass above the island.
        var opening = new Opening(new(3, 2), 1, new(-2, 0), new(1, 6), new(4, 12));
        var p = City.Start(42).Design(opening).Require();
        var paths = Roads.Paths(p);
        Assert.Contains(new Cell(4, 1), paths[1]);
        Assert.Contains(new Cell(10, 10), paths[2]);
        Assert.Empty(paths[0].Intersect(paths[1]));
        Assert.Empty(paths[1].Intersect(paths[2]));
        Assert.Equal(paths.SelectMany(r => r), Roads.Paths(p).SelectMany(r => r));
    }

    [Fact]
    public void ReroutingChangesDeploymentAndCoverageAndSoldiersAdvanceOnBends()
    {
        var p = City.Start(42);
        int bolt = Id(p, "bolt"), stable = Id(p, "stable");
        p = Buy(Buy(p, "stable"), "bolt").Place(stable, new(1, 3), 0).Require().Place(bolt, new(3, 4), 0).Require();
        Assert.Equal([0], new Layout(p).Sites[stable].Nearest());
        var q = p.Design(p.Starting.Move(1, new(1, 5))).Require();
        var layout = new Layout(q);
        Assert.Equal([1], layout.Sites[stable].Nearest());
        Assert.All(layout.Paths.Take(2), road => Assert.Contains(road, c => layout.Sites[bolt].Covers(c.X, c.Y)));
        var battle = new Battle(q, City.Start(7));
        for (int tick = 0; tick < 80; tick++) battle.Step();
        Assert.Contains(battle.Troops[1], u => u.Origin?.Item.Id == stable);
        foreach (var d in Book.All.Where(d => d.Kind == Kind.Army))
        {
            var b = new Battle(q, City.Start(7));
            var site = layout.Sites[stable] with { Item = new(1, d.Key, d.Cost) };
            var unit = new Soldier(0, 1, 0, 100, site);
            b.Troops[1].Clear();
            b.Troops[1].Add(unit);
            while (unit.Distance < b.Fronts[1].BridgeDistance)
            {
                b.Troops[1].RemoveAll(u => u != unit);
                int before = unit.Distance;
                b.Step();
                Assert.True(unit.Distance > before);
            }
        }
    }

    [Fact]
    public void OpeningOffersAlwaysIncludeFunctionalChoicesWithNoFreeItemsOrDuplicates()
    {
        for (uint seed = 0; seed < 300; seed++)
        {
            var city = City.Start(seed);
            Assert.Equal(City.Start(seed).Shop, city.Shop);
            Assert.Equal(10, city.Shop.DistinctBy(o => o.Item.Key).Count());
            var designs = city.Offers(Buildings).Select(o => o.Item.Def).ToArray();
            Assert.Equal(6, designs.Length);
            Assert.Contains(designs, d => d.Kind == Kind.Army && d.Key != "siege");
            Assert.Contains(designs, d => d.Kind == Kind.Tower);
            Assert.Contains(designs, d => d.Kind == Kind.Economy && d.Period > 0);
            Assert.Contains(designs, d => d.Kind == Kind.Support);
            Assert.DoesNotContain(designs, d => d.Kind == Kind.Upgrade);
            Assert.All(city.Offers(Upgrades), o => Assert.Equal(Kind.Upgrade, o.Item.Def.Kind));
            Assert.All(city.Shop, o => Assert.True(o.Item.Paid == o.Item.Def.Cost && o.Item.Paid > 0));
        }
    }

    [Fact]
    public void InterleavedPinsRerollsAndStoredUpgradesSurviveResumeAndRoundChange()
    {
        var p = City.Start(42);
        var pins = new[] { p.Offers(Buildings).Last(), p.Offers(Upgrades).Last() };
        foreach (var o in pins) p = p.Pin(o.Item.Id).Require();
        var a = p.Roll(Buildings).Require();
        var b = p.Roll(Upgrades).Require();
        Assert.Equal(p.Offers(Upgrades), a.Offers(Upgrades));
        Assert.Equal(p.Offers(Buildings), b.Offers(Buildings));
        a = a.Roll(Upgrades).Require();
        b = b.Roll(Buildings).Require();
        Assert.Equal(a.Shop, b.Shop);
        Assert.Equal(54, a.Gold);
        var item = a.Offers(Upgrades).First(o => !o.Pin).Item;
        a = a.Buy(item.Id).Require();
        Assert.Equal(item, Assert.Single(a.Reserve));
        Assert.Equal(54 - item.Paid, a.Gold);
        Assert.Equal(b.Offers(Buildings), a.Offers(Buildings));
        var library = new Library(new MemorySnapshotStore());
        var saves = new Checkpoint(new MemoryRunSaveStore(), library);
        var run = new Campaign("player", a, new("opponent", "Red", City.Start(5)), []);
        saves.Save(run);
        var restored = saves.Load()!;
        Assert.Equal(JsonSerializer.Serialize(run), JsonSerializer.Serialize(restored));
        Assert.Equal(a.Roll(Upgrades).Require().Shop, restored.City.Roll(Upgrades).Require().Shop);
        var next = restored.Commit().City.Advance(1, 0);
        foreach (var o in pins) Assert.Contains(o with { Pin = true }, next.Shop);
        Assert.DoesNotContain(next.Shop, o => !o.Pin && a.Shop.Contains(o));
        Assert.Equal(a.Items, next.Items);
        Assert.Throws<InvalidDataException>(() => Recording.ValidateCity(a with { Items = [item with { Paid = 0 }] }));
    }

    [Fact]
    public void ExperimentalCoverageCannotEarnOrStackAndSupportRestoresPressure()
    {
        var f = new Frontline(1000, 1000) { Protected = (_, _) => true };
        for (int i = 1; i <= 10; i++) f.Update([], true, true, i);
        Assert.Equal(0m, f.Earned(0) + f.Earned(1));
        List<Soldier> invaders = [new(0, 1, 0, 1600, null), new(0, 1, 1, 1500, null)];
        for (int i = 11; i <= 20; i++) f.Update(invaders, true, true, i);
        Assert.Equal(1.25m, f.Income(0));
        invaders.Add(new(0, 1, 2, 1460, null));
        for (int i = 21; i <= 30; i++) f.Update(invaders, true, true, i);
        Assert.Equal(2.5m, f.Income(0));
        Assert.Equal(0m, f.Earned(1));
    }
}
