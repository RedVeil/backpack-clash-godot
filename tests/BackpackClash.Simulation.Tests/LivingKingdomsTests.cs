using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Siege;
using Xunit;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Tests;

public sealed class LivingKingdomsTests
{
    private const int Width = DefaultSide + 2 * Strip, Height = Width;
    private static Kingdom Plain() => CastleSiegeTests.Plain();

    [Theory]
    [InlineData(Scenario.Founding)]
    [InlineData(Scenario.Fortress)]
    [InlineData(Scenario.River)]
    public void GeographySupportsFullSizeRoutesAndRichSitesAcrossSeeds(Scenario scenario)
    {
        foreach (int side in Board.Sizes)
            for (int seed = 0; seed < 128; seed++)
            {
                var k = Kingdom.Land(seed, scenario, side);
                Assert.True(k.Map.SequenceEqual(Kingdom.Land(seed, scenario, side).Map));
                int Width = k.Width, Height = Width;
                Assert.Contains(Ground.Lake, k.Map);
                Assert.Contains(Ground.Mountain, k.Map);
                Assert.Contains(Ground.River, k.Map);
                foreach (var ground in new[] { Ground.Fertile, Ground.Iron, Ground.Forest, Ground.Rock })
                {
                    Assert.InRange(k.Map.Count(g => g == ground), 32, side*side/9);
                    Assert.Contains(Enumerable.Range(0, k.Map.Length - Width - 1), i => i % Width != Width - 1 &&
                        k.Map[i] == ground && k.Map[i + 1] == ground &&
                        k.Map[i + Width] == ground && k.Map[i + Width + 1] == ground);
                }
                foreach (var basin in k.Board.Settlements)
                {
                    var city = k.Build(Site.Keep, basin);
                    Assert.Single(city.City);
                    foreach (var kind in new[] { Site.Farm, Site.Woodcutter })
                        Assert.True(Rectangle(basin.Offset(-12, -12), 28, 28).Where(c => city.Zone.At(c) != Service.Outside && city.GroundAt(c) == kind.Spec().Node)
                            .Any(c => city.Preview(kind, c).Error == null && new Building(2, kind, c).Count(city) == 4), $"{side} {scenario} {seed} {basin} {kind}");
                }
                foreach (var edge in Enum.GetValues<Edge>())
                    Assert.True(Deployment.StripCells(k.Board, edge).Count(c => Deployment.Entry(new(Product.Ram, c, true), k.Board)) >= 4, $"bad edge {side} {scenario} {seed} {edge}");
                // Flood cardinal moves of a 2×2 ram from the landing strip.
                var swept = new bool[Width * Height];
                var visited = new HashSet<GridCoord>();
                var queue = new Queue<GridCoord>();
                queue.Enqueue(k.Board.Settlements.First());
                while (queue.TryDequeue(out var c))
                {
                    if (!visited.Add(c) || !k.Board.Interior(c) || !k.Board.Interior(c.Offset(1, 1))) continue;
                    int i = c.Index(Width);
                    if (!k.Map[i].Passable() || !k.Map[i + 1].Passable() || !k.Map[i + Width].Passable() || !k.Map[i + Width + 1].Passable()) continue;
                    swept[i] = swept[i + 1] = swept[i + Width] = swept[i + Width + 1] = true;
                    queue.Enqueue(c.Offset(1, 0));
                    queue.Enqueue(c.Offset(-1, 0));
                    queue.Enqueue(c.Offset(0, 1));
                    queue.Enqueue(c.Offset(0, -1));
                }
                Assert.True(swept.SequenceEqual(k.Map.Select((t, i) => t.Passable() && k.Board.Interior(new(i % Width, i / Width)))), $"unreachable {side} {scenario} {seed}");
            }
    }

    [Fact]
    public void FoundingAndFreshSaveCannotSpendBeforeChoosingTheOnlyKeep()
    {
        var g = Campaign.Load(new Campaign(new(1693)).Capture());
        var k = g.Player;
        Assert.Empty(k.City);
        Assert.Same(k, k.Build(Site.Barracks, new(48, 9)));
        Assert.Same(k, k.Build(Site.Keep, new(Strip - 1, 0)));
        Assert.False(g.Commit());
        Assert.True(g.Edit(p => p.Build(Site.Keep, p.Board.Settlements[0])));
        Assert.Equal(Opening, g.Player.Allowance);
        Assert.Same(g.Player, g.Player.Build(Site.Keep, new(48, 1)));
        Assert.Same(g.Player, g.Player.Build(Site.Keep, new(48, 1), move: 1));
        Assert.Equal(g.Capture(), Campaign.Load(g.Capture()).Capture());
        Assert.False(g.CanUndo); // Founding reveals new terrain.
    }

    [Fact]
    public void MountainWaterForestAndCrossingsHaveDifferentEffects()
    {
        foreach (var terrain in new[] { Ground.Mountain, Ground.Lake, Ground.River, Ground.Bridge, Ground.Forest })
        {
            var k = CastleSiegeTests.WithNode(Plain(), terrain, 13, 12).Reflow();
            var c = new GridCoord(13, 12);
            Assert.NotNull(k.Preview(Site.Palisade, c).Error);
            Assert.Equal(terrain.Passable(), k.Blocked(new(Product.Guard, c, false)) == null);
            Assert.Equal(terrain == Ground.Bridge, k.Preview(Site.Barricade, c).Error == null);
        }
        var p = Plain() with { Posts = [new(Product.Militia, new(7, 12), true)] };
        for (int y = 0; y < Height; y++) p = p with { Board = p.Board with { Tiles = p.Map.SetItem(Width * y + 8, Ground.Forest) } };
        var f = new Front(p, p, 1);
        f.Step();
        Assert.Equal(new GridCoord(8, 12), f.Units[0].At);
        Assert.True(f.Units[0].TravelTicks > Product.Militia.Stats().MoveTicks);
    }

    [Fact]
    public void AllPresetsAreEditableAndUseLegalGrantsAndSupplies()
    {
        foreach (var preset in Enum.GetValues<Scenario>().Skip(1))
            foreach (int seed in Seeds)
            {
                var game = new Campaign(new(seed, Scenario: preset));
                foreach (var k in new[] { game.Player, game.Cpu })
                {
                    Assert.True(new Ledger(k).Legal);
                    Assert.True(k.Posts.Length > 0, $"{seed} {k.Board.Seed} {preset} {string.Join(" ", k.City.Where(b => !b.Kind.Barrier()).Select(b => b.Kind))}");
                    Assert.Equal(0, new Ledger(k).Idle);
                    Assert.Equal((game.Settings.Seasons == 1 ? Opening : Budget + k.TaxGrant) - k.Allowance, k.City.Sum(b => (b.New ? b.Kind.Spec().Cost : 0) + b.Investment));
                    Assert.Equal(BasicWalls - k.Walls, k.City.Count(b => b.New && b.Kind.Barrier() && b.PaidStone == 0));
                    Assert.All(k.City, b => Assert.Equal(b, k.At(b.Cells[0])));
                    if (preset == Scenario.GrandSiege) Assert.True(k.Posts.Length >= 50, $"{seed} {k.Board.Seed} {k.Posts.Length} {string.Join(" ", k.City.Where(b => !b.Kind.Barrier()).Select(b => b.Kind))}");
                }
                if (preset == Scenario.Iron) Assert.Contains(game.Player.City, b => b.Kind == Site.Mine);
                if (preset == Scenario.Farmland) Assert.Contains(game.Player.City, b => b.Kind == Site.Farm && b.At.Distance(game.Player.City[0].At) > 7);
                if (preset == Scenario.Fortress) Assert.Contains(game.Player.City, b => b.Kind == Site.Wall);
                Assert.True(game.Edit(k => k.Clear(null, true)));
                Assert.Equal(game.Capture(), Campaign.Load(game.Capture()).Capture());
            }
    }

    [Fact]
    public void LargeFormationsFitWholeUnitsAndDoNotSpendRecruitsTwice()
    {
        var g = new Campaign(new(Scenario: Scenario.GrandSiege));
        g.Edit(k => k.Clear(null, null));
        int available = new Ledger(g.Player).Made(Product.Ram);
        Assert.True(available > 1);
        g.Edit(k => k.Formation(Product.Ram, true, Rectangle(default, Strip, Height)));
        var k = g.Player;
        Assert.Equal(available, k.Posts.Length);
        Assert.Equal(available * 4, k.Posts.SelectMany(p => p.Cells).Distinct().Count());
        Assert.Same(k, k.Formation(Product.Ram, false, Rectangle(default, Width, Height)));
        g.Edit(p => Scenarios.Deploy(p, 35, Edge.East));
        Assert.True(new Ledger(g.Player).Legal);
        Assert.Equal(0, new Ledger(g.Player).Idle);
        g.Undo();
        Assert.Equal(k, g.Player);
    }

    [Fact]
    public void WallRemovalRefundsOnlyCurrentPurchasesAndNeverBreaksIds()
    {
        var k = Plain();
        for (int y = 0; y < BasicWalls; y++) k = k.Build(Site.Palisade, new(14, y + 5));
        Assert.Equal(0, k.Walls);
        Assert.Equal(Opening, k.Allowance);
        Assert.Same(k, k.Build(Site.Gate, new(14, 20)));
        k = k.Dismantle(new(14, 8));
        Assert.Equal(1, k.Walls);
        Assert.Equal(Enumerable.Range(1, k.City.Length), k.City.Select(b => b.Id));
        k = k.Build(Site.Gate, new(14, 8));
        k = k with { City = [.. k.City.Select(b => b with { New = false })], Walls = BasicWalls };
        k = k.Dismantle(new(14, 8));
        Assert.Equal(BasicWalls, k.Walls);
        Assert.Same(k, k.Dismantle(k.City[0].At));
        Assert.True(Site.Wall.Spec().Health > Site.Palisade.Spec().Health);
    }

    [Fact]
    public void TowersPreferTheirSpecialtyAndWallsAreBounded()
    {
        var k = Plain() with
        {
            City = [new(1, Site.Keep, new(48, 9)), new(2, Site.Ballista, new(10, 9))],
            Posts = [new(Product.Militia, new(7, 9), true), new(Product.Ram, new(5, 11), true)]
        };
        var f = new Front(k, k, 1);
        f.Step();
        Assert.Equal(Product.Militia.Stats().Health, f.Units[0].Health);
        Assert.Equal(Product.Ram.Stats().Health - 42, f.Units[1].Health);
        k = Plain();
        foreach (var c in Rectangle(new(Strip, Strip), DefaultSide, DefaultSide))
        {
            if (k.Walls == 0) k = k with { Walls = BasicWalls };
            if (c != new GridCoord(20, 8)) k = k.Build(Site.Palisade, c);
            if (k.City.Length == 1 + WallLimit) break;
        }
        Assert.Equal(WallLimit, k.City.Count(b => b.Kind.Barrier()));
        Assert.Contains("Limit", k.Preview(Site.Gate, new(20, 8)).Error);
    }

    [Fact]
    public void DamagedOrdersRemainUntilExplicitUndoableTrim()
    {
        var g = new Campaign(new(Scenario: Scenario.GrandSiege));
        g.Edit(k => k with { City = [.. k.City.Select(b => b with { Scar = b.Kind != Site.Keep })] });
        var intent = g.Player;
        Assert.False(g.Commit());
        g.Edit(k => new Ledger(k).Trim());
        Assert.True(new Ledger(g.Player).Legal);
        Assert.True(g.Player.Posts.Length < intent.Posts.Length);
        g.Undo();
        Assert.Equal(intent, g.Player);
        Assert.False(g.Commit());
    }

    [Fact]
    public void ExposedIronLeavesAVisibleRepairableDeficit()
    {
        var g = new Campaign(new(17, Rival.Raiders, Scenario: Scenario.Iron));
        var mine = g.Player.City.First(b => b.Kind == Site.Mine);
        var k = g.Player;
        var smith = k.City.First(b => b.Kind == Site.Smith);
        int order = Math.Min(32, new Ledger(k).Made(Product.Iron));
        g.Edit(v => v.Set(smith.Id, Product.Weapons, order / 2).Set(smith.Id, Product.Armor, order - order / 2));
        g.Edit(v => v with { City = v.City.SetItem(mine.Id - 1, mine with { Scar = true }) });
        var ledger = new Ledger(g.Player);
        Assert.Equal(order, ledger.Used(Product.Iron));
        Assert.True(ledger.Net(Product.Iron) < 0);
        Assert.False(g.Commit());
        g.Edit(_ => ledger.Trim());
        Assert.True(new Ledger(g.Player).Legal);
    }

    [Fact]
    public void MapSwapReversesGeographyWithoutChangingGrants()
    {
        var game = new Campaign(new(42));
        var flip = new Campaign(new(42, SwapMaps: true));
        Assert.True(game.Player.Map.SequenceEqual(flip.Cpu.Map));
        Assert.True(game.Cpu.Map.SequenceEqual(flip.Player.Map));
        Assert.Equal(game.Player.Allowance, flip.Player.Allowance);
    }

    [Fact]
    public void SiegeEnginesAndCavalryReachUndefendedKeepsThroughPasses()
    {
        foreach (var seed in Seeds)
            foreach (var type in new[] { Product.Ram, Product.Knight })
                foreach (var scenario in new[] { Scenario.Founding, Scenario.Fortress, Scenario.River })
                {
                    var world = Kingdom.Land(seed, scenario);
                    var land = world.Build(Site.Keep, world.Board.Settlements[0]);
                    var field = new Front(land, land with { Posts = [new(type, Deployment.StripCells(land.Board, Edge.West).First(c => Deployment.Entry(new(type, c, true), land.Board)), true)] }, 1);
                    while (field.Result == Finish.Fighting) field.Step();
                    Assert.True(field.KeepDamage > 0, $"{seed} {type} {scenario}");
                }
    }
}
