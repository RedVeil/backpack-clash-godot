using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Siege;
using Xunit;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Tests;

public sealed class LivingKingdomsTests
{
    private static Kingdom Plain() => new Kingdom([.. Enumerable.Repeat(Ground.Grass, Width * Height)], [], [])
        .Build(Site.Keep, new(48, 9));

    [Theory]
    [InlineData(Scenario.Founding)]
    [InlineData(Scenario.Fortress)]
    [InlineData(Scenario.River)]
    public void GeographySupportsFullSizeRoutesAndRichSitesAcrossSeeds(Scenario scenario)
    {
        for (int seed = 0; seed < 256; seed++)
        {
            var k = Kingdom.Land(seed, scenario);
            Assert.True(k.Map.SequenceEqual(Kingdom.Land(seed, scenario).Map));
            Assert.Contains(Ground.Lake, k.Map);
            Assert.Contains(Ground.Mountain, k.Map);
            Assert.Contains(Ground.River, k.Map);
            foreach (var ground in new[] { Ground.Fertile, Ground.Iron, Ground.Forest, Ground.Rock })
            {
                Assert.InRange(k.Map.Count(g => g == ground), 40, 64);
                Assert.Contains(Enumerable.Range(0, k.Map.Length - Width - 1), i => i % Width != Width - 1 &&
                    k.Map[i] == ground && k.Map[i + 1] == ground &&
                    k.Map[i + Width] == ground && k.Map[i + Width + 1] == ground);
            }
            int passes = 0;
            bool before = false;
            for (int y = 0; y < Height - 1; y++)
            {
                bool open = Enumerable.Range(0, Width).All(x => k.Map[y * Width + x].Passable() && k.Map[(y + 1) * Width + x].Passable());
                if (open && !before) passes++;
                before = open;
            }
            Assert.True(passes >= 3, $"seed {seed} lacks three independent ram lanes");
            // Flood cardinal moves of a 2×2 ram from the landing strip.
            var swept = new bool[Width * Height];
            var visited = new HashSet<GridCoord>();
            var queue = new Queue<GridCoord>();
            queue.Enqueue(default);
            while (queue.TryDequeue(out var c))
            {
                if (!visited.Add(c) || !c.Inside() || c.X == Width - 1 || c.Y == Height - 1) continue;
                int i = c.Index();
                if (!k.Map[i].Passable() || !k.Map[i + 1].Passable() || !k.Map[i + Width].Passable() || !k.Map[i + Width + 1].Passable()) continue;
                swept[i] = swept[i + 1] = swept[i + Width] = swept[i + Width + 1] = true;
                queue.Enqueue(c.Offset(1, 0));
                queue.Enqueue(c.Offset(-1, 0));
                queue.Enqueue(c.Offset(0, 1));
                queue.Enqueue(c.Offset(0, -1));
            }
            Assert.True(swept.SequenceEqual(k.Map.Select(t => t.Passable())));
            foreach (int y in new[] { 1, 8, 15 }) Assert.Null(k.Preview(Site.Keep, new(48, y)).Error);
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
        Assert.True(g.Edit(p => p.Build(Site.Keep, new(48, 8))));
        Assert.Equal(Opening, g.Player.Allowance);
        Assert.Same(g.Player, g.Player.Build(Site.Keep, new(48, 1)));
        Assert.Same(g.Player, g.Player.Build(Site.Keep, new(48, 1), move: 1));
        Assert.Equal(g.Capture(), Campaign.Load(g.Capture()).Capture());
        g.Undo();
        Assert.Empty(g.Player.City);
    }

    [Fact]
    public void MountainWaterForestAndCrossingsHaveDifferentEffects()
    {
        var k = Kingdom.Land(42).Build(Site.Keep, new(48, 8));
        foreach (var terrain in new[] { Ground.Mountain, Ground.Lake, Ground.River, Ground.Bridge, Ground.Forest })
        {
            int i = k.Map.IndexOf(terrain);
            var c = new GridCoord(i % Width, i / Width);
            Assert.NotNull(k.Preview(Site.Palisade, c).Error);
            Assert.Equal(terrain.Passable(), k.Blocked(new(Product.Guard, c, false)) == null);
            Assert.Equal(terrain == Ground.Bridge, k.Preview(Site.Barricade, c).Error == null);
        }
        var p = Plain() with { Posts = [new(Product.Militia, new(7, 10), true)] };
        for (int y = 0; y < Height; y++) p = p with { Map = p.Map.SetItem(Width * y + 8, Ground.Forest) };
        var f = new Front(p, p, 1);
        f.Step();
        Assert.Equal(new GridCoord(8, 10), f.Units[0].At);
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
                    Assert.NotEmpty(k.Posts);
                    Assert.Equal(0, new Ledger(k).Idle);
                    Assert.Equal((game.Settings.Seasons == 1 ? Opening : Budget) - k.Allowance, k.City.Where(b => b.New).Sum(b => b.Kind.Spec().Cost));
                    Assert.Equal(BasicWalls - k.Walls, k.City.Count(b => b.New && b.Kind.Barrier() && b.PaidStone == 0));
                    Assert.All(k.City, b => Assert.Equal(b, k.At(b.Cells[0])));
                    if (preset == Scenario.GrandSiege) Assert.True(k.Posts.Length >= 50);
                }
                if (preset == Scenario.Iron) Assert.Contains(game.Player.City, b => b.Kind == Site.Mine && b.At.X < 23);
                if (preset == Scenario.Farmland) Assert.Contains(game.Player.City, b => b.Kind == Site.Farm && b.At.X < 23);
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
        g.Edit(p => Scenarios.Deploy(p, 35, 3, 36));
        Assert.True(new Ledger(g.Player).Legal);
        Assert.Equal(0, new Ledger(g.Player).Idle);
        g.Undo();
        Assert.Equal(k, g.Player);
    }

    [Fact]
    public void WallRemovalRefundsOnlyCurrentPurchasesAndNeverBreaksIds()
    {
        var k = Plain();
        for (int y = 0; y < BasicWalls; y++) k = k.Build(Site.Palisade, new(14, y));
        Assert.Equal(0, k.Walls);
        Assert.Equal(Opening, k.Allowance);
        Assert.Same(k, k.Build(Site.Gate, new(14, 18)));
        k = k.Dismantle(new(14, 3));
        Assert.Equal(1, k.Walls);
        Assert.Equal(Enumerable.Range(1, k.City.Length), k.City.Select(b => b.Id));
        k = k.Build(Site.Gate, new(14, 3));
        k = k with { City = [.. k.City.Select(b => b with { New = false })], Walls = BasicWalls };
        k = k.Dismantle(new(14, 3));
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
        for (int x = 10; x < 15; x++)
        {
            k = k with { Walls = BasicWalls };
            for (int y = 0; y < BasicWalls; y++) k = k.Build(Site.Palisade, new(x, y));
        }
        Assert.Equal(WallLimit, k.City.Count(b => b.Kind.Barrier()));
        Assert.Contains("Limit", k.Preview(Site.Gate, new(20, 1)).Error);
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
        int requested = new Ledger(g.Player).Used(Product.Iron);
        Assert.True(g.Commit());
        while (g.Phase == Phase.Battle) g.Step();
        Assert.Contains(g.Home.Events, e => e.Destroyed && e.Site.Kind == Site.Mine);
        Assert.True(g.Next());
        var ledger = new Ledger(g.Player);
        Assert.Equal(requested, ledger.Used(Product.Iron));
        Assert.True(ledger.Net(Product.Iron) < 0);
        Assert.False(g.Commit());
        g.Edit(_ => ledger.Trim());
        Assert.True(g.Commit());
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
                    var land = Kingdom.Land(seed, scenario).Build(Site.Keep, new(48, 8));
                    var field = new Front(land, land with { Posts = [new(type, new(Strip - 2, 18), true)] }, 1);
                    while (field.Result == Finish.Fighting) field.Step();
                    Assert.True(field.KeepDamage > 0, $"{seed} {type} {scenario}");
                }
    }
}
