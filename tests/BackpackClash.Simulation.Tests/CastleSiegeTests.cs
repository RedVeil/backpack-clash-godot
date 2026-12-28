using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Siege;
using Xunit;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Tests;

public sealed class CastleSiegeTests
{
    private static Campaign Midgame() => new(new(Scenario: Scenario.GrandSiege));

    private static Kingdom Plain() =>
        new Kingdom([.. Enumerable.Repeat(Ground.Grass, Width * Height)], [], []).Build(Site.Keep, new(46, 8));

    private static Kingdom WithNode(Kingdom k, Ground node, int x, int y)
    {
        foreach (var c in Rectangle(new(x, y), 2, 2)) k = k with { Map = k.Map.SetItem(c.Index(), node) };
        return k;
    }

    private static void Resolve(Campaign game)
    {
        for (int i = 0; i < TickRate * Seconds && game.Phase == Phase.Battle; i++) game.Step();
        Assert.Equal(Phase.Results, game.Phase);
    }

    [Fact]
    public void FootprintsRotateRigidlyAndTheCutCornerIsUsable()
    {
        int[] counts = [4, 4, 4, 4, 6, 6, 9, 8, 8, 8, 1, 1, 4, 16, 1, 4, 1];
        foreach (var kind in Enum.GetValues<Site>())
            for (int r = 0; r < 4; r++)
            {
                var cells = kind.Shape(default, r);
                Assert.Equal(counts[(int)kind], cells.Distinct().Count());
                Assert.Equal((r % 2 == 0 ? kind.Spec().Width : kind.Spec().Height) - 1, cells.Max(c => c.X));
                Assert.Equal((r % 2 == 0 ? kind.Spec().Height : kind.Spec().Width) - 1, cells.Max(c => c.Y));
            }
        foreach (int r in Enumerable.Range(0, 4))
        {
            var corner = new GridCoord[] { new(2, 2), new(0, 2), new(0, 0), new(2, 0) }[r].Offset(12, 9);
            var k = Plain().Build(Site.Range, new(12, 9), r);
            Assert.Null(k.At(corner));
            Assert.Equal(3, k.Build(Site.Palisade, corner).City.Length);
            Assert.Same(k, k.Build(Site.Wall, new(13, 10)));
        }
    }

    [Theory]
    [InlineData(17)]
    [InlineData(42)]
    [InlineData(91)]
    public void RichStartsAndLegalOfflineStyles(int seed)
    {
        foreach (var opponent in Enum.GetValues<Rival>())
            foreach (var difficulty in Enum.GetValues<Difficulty>())
            {
                var game = new Campaign(new(seed, opponent, difficulty));
                Assert.Equal(54 * 21, game.Player.Map.Length);
                Assert.False(game.Player.Map.SequenceEqual(game.Cpu.Map));
                Assert.Empty(game.Player.City);
                Assert.Empty(game.Player.Posts);
                Assert.False(game.Commit());
                Assert.Equal(Opening, game.Player.Allowance);
                Assert.True(new Ledger(game.Cpu).Legal);
                Assert.All(game.Cpu.City.Where(b => b.Kind.Spec().Yield > 0), b => Assert.Equal(4, b.Count(game.Cpu)));
                Assert.True(game.Cpu.City.SelectMany(b => b.Cells).All(c => c.Inside() && c.X >= Strip));
                Assert.Equal(game.Cpu.City.Sum(b => b.Cells.Length), game.Cpu.City.SelectMany(b => b.Cells).Distinct().Count());
                Assert.InRange(game.Cpu.Posts.Length, 15, 33);
            }
    }

    [Fact]
    public void ExtractionMovementAndPreviewArePure()
    {
        var k = WithNode(Plain(), Ground.Iron, 10, 5);
        Assert.NotNull(k.Preview(Site.Mine, new(12, 9)).Error);
        Assert.NotNull(k.Preview(Site.Farm, new(10, 5)).Error);
        Assert.NotNull(k.Preview(Site.Tower, new(10, 5)).Error);
        Assert.NotNull(k.Preview(Site.Wall, new(3, 0)).Error);
        k = k.Build(Site.Mine, new(9, 4));
        Assert.Equal(4, new Ledger(k).Made(Product.Iron));
        for (int i = 0; i < 10; i++) Assert.Null(k.Preview(Site.Mine, new(10, 5), 0, 2).Error);
        Assert.Equal(4, new Ledger(k).Made(Product.Iron));
        k = k.Build(Site.Mine, new(10, 5), 1, 2);
        Assert.Equal(16, new Ledger(k).Made(Product.Iron));
        Assert.Same(k, k.Build(Site.Mine, new(11, 6)));
        Assert.Equal(Opening - 7, k.Allowance);
        Assert.Equal(2, k.City.Length);
        Assert.Equal(4, k.City[1].Count(k));
    }

    [Fact]
    public void GlobalLedgerAllowsOverbookingAndUsesExistingSurplusFirst()
    {
        var g = new Campaign(new(Scenario: Scenario.Opening));
        int id = g.Player.City.Single(b => b.Kind == Site.Smith).Id;
        g.Edit(k => k.Set(id, Product.Weapons, 18).Set(id, Product.Armor, 16));
        var l = new Ledger(g.Player);
        Assert.Equal(-18, l.Net(Product.Iron));
        Assert.Equal(2, l.Errors.Count);
        Assert.False(g.Commit());
        var loaded = Campaign.Load(g.Capture());
        Assert.Equal(18, loaded.Player.City[id - 1].First);
        Assert.False(loaded.Commit());
        g.Undo();
        var k = WithNode(WithNode(Plain(), Ground.Iron, 12, 9), Ground.Fertile, 40, 4)
            .Build(Site.Mine, new(12, 9)).Build(Site.Farm, new(40, 4))
            .Build(Site.Smith, new(31, 2)).Build(Site.Barracks, new(25, 2)).Set(4, Product.Weapons, 3);
        var more = Scenarios.RecruitOne(k, Product.Guard, out var error);
        Assert.Null(error);
        Assert.Equal(3, more.City[3].First);
        Assert.Equal(1, more.City[3].Second);
        Assert.Equal(1, new Ledger(more).Left(Product.Guard));
        var low = WithNode(WithNode(Plain(), Ground.Fertile, 37, 16), Ground.Forest, 31, 3)
            .Build(Site.Farm, new(37, 16)).Build(Site.Woodcutter, new(31, 3));
        low = Scenarios.Recruit(low.Build(Site.Barracks, new(11, 9)), Product.Militia, 19);
        Assert.Equal(19, new Ledger(low).Left(Product.Militia));
        Assert.Equal(10, new Ledger(low).Used(Product.Wood));
        Assert.Equal(0, new Ledger(low).Made(Product.Iron));
    }

    [Fact]
    public void OrdersBlockedByNewBuildingsRemainAndCanBeWithdrawnSelectively()
    {
        var g = Midgame();
        g.Edit(k => k.Clear(null, null));
        var k = g.Player;
        Assert.Same(k, k.Paint(new(Product.Ram, new(Strip - 1, 0), true)));
        Assert.Same(k, k.Paint(new(Product.Knight, new(53, 0), false)));
        Assert.Same(k, k.Paint(new(Product.Militia, new(Strip, 0), true)));
        Assert.Same(k, k.Paint(new(Product.Militia, new(3, 0), false)));
        g.Edit(p => p.Paint(new(Product.Ram, new(2, 1), true)));
        Assert.Same(g.Player, g.Player.Paint(new(Product.Militia, new(3, 2), true)));
        Assert.Same(g.Player, g.Player.Paint(new(Product.Ram, k.City[0].At, false)));
        var at = Rectangle(new(Strip, 0), Width - Strip, Height).First(c => k.Preview(Site.Palisade, c).Error == null);
        g.Edit(p => p.Paint(new(Product.Militia, at, false)));
        g.Edit(p => p.Paint(new(Product.Militia, new(4, 9), true)), true);
        g.Undo();
        Assert.Single(g.Player.Posts);
        g.Edit(p => p.Paint(new(Product.Militia, at, false)).Build(Site.Palisade, at));
        Assert.False(g.Commit());
        Assert.Equal(2, g.Player.Posts.Length);
        g.Edit(p => new Ledger(p).WithdrawMarked());
        Assert.True(Assert.Single(g.Player.Posts).Attack);
        g.Undo();
        g.Edit(p => p.Erase(at, false).Set(k.City.First(b => b.Kind == Site.Workshop).Id, Product.Ram, 0));
        Assert.False(g.Commit());
        g.Edit(p => p.Clear(Product.Ram, true));
        Assert.True(g.Commit());
    }

    [Fact]
    public void ConstructionIsChargedOnceAndRemaindersNeverCarry()
    {
        var g = new Campaign(new());
        g.Edit(_ => WithNode(Plain(), Ground.Rock, 25, 7).Build(Site.Quarry, new(25, 7)));
        g.Edit(k => k.Build(Site.Tower, new(8, 7)));
        Assert.Equal(3, new Ledger(g.Player).Used(Product.Stone));
        g.Undo();
        Assert.Equal(Opening - 5, g.Player.Allowance);
        g.Edit(k => k.Build(Site.Tower, new(8, 7)).Build(Site.Wall, new(14, 7)).Build(Site.Gate, new(14, 8)));
        for (int i = 0; i < BasicWalls; i++) g.Edit(k => k.Build(Site.Palisade, new(17, i)));
        Assert.Equal(5, new Ledger(g.Player).Used(Product.Stone));
        Assert.Equal(Opening - 7, g.Player.Allowance);
        Assert.True(g.Commit());
        Resolve(g);
        Assert.True(g.Next());
        Assert.False(g.Next());
        Assert.Equal(Budget, g.Player.Allowance);
        Assert.Equal(BasicWalls, g.Player.Walls);
        Assert.Equal(0, new Ledger(g.Player).Used(Product.Stone));
        Assert.Equal(0, new Ledger(g.Player).Idle);
        Assert.Equal(g.Player.City[1].Output(g.Player), new Ledger(g.Player).Made(Product.Stone));
    }

    [Fact]
    public void Seed17RaidCanBeRepairedAndRecoversAfterSafeRound()
    {
        var game = new Campaign(new(Scenario: Scenario.Farmland));
        var first = game.Player;
        Assert.True(game.Commit());
        Resolve(game);
        Assert.True(game.Home.Raids > 0);
        Assert.True(game.Next());
        Assert.Equal(first.Posts, game.Player.Posts);
        Assert.Contains(game.Player.City, b => b.Scar);
        var farm = game.Player.City.First(b => b.Kind == Site.Farm && b.Scar);
        Assert.Equal(18, farm.Output(game.Player));
        Assert.Equal(first.City[farm.Id - 1].First, farm.First);
        game.Edit(k => new Ledger(k).Trim());
        game = Campaign.Load(game.Capture());
        Assert.True(new Ledger(game.Player).Legal);
        var safe = Rectangle(new(Strip, 0), Width - Strip, Height)
            .Where(c => game.Player.Preview(Site.Farm, c, 0, farm.Id).Error == null)
            .OrderByDescending(c => c.X).First(c => new Building(farm.Id, Site.Farm, c).Count(game.Player) == 4);
        game.Edit(k => k.Build(Site.Farm, safe, 0, farm.Id));
        Assert.Equal(18, game.Player.City[farm.Id - 1].Output(game.Player));
        game.Edit(k =>
        {
            k = new Ledger(k).Trim().Clear(null, null);
            var positions = Rectangle(new(Strip, 0), Width - Strip, Height).OrderBy(c => c.Distance(safe));
            foreach (var at in positions.Take(60))
                if (k.City.Count(b => b.Kind.Tower()) < 6) k = k.Build(Site.Tower, at);
            foreach (var unit in Troops) k = k.Formation(unit, false, positions);
            return k;
        });
        Assert.True(game.Commit());
        Resolve(game);
        bool survived = game.Home.Health(game.Player.City[farm.Id - 1]) > 0;
        Assert.True(game.Next());
        Assert.True(survived);
        Assert.Equal(24, game.Player.City[farm.Id - 1].Output(game.Player));
    }

    [Fact]
    public void CameraReadsAndResumeCannotSpawnTwiceOrChangeOutcome()
    {
        var a = Midgame();
        var b = Midgame();
        Assert.True(a.Commit() && b.Commit());
        Assert.False(a.Commit());
        Assert.False(a.Edit(k => k.Clear(null, null)));
        Assert.Equal(a.Player.Posts.Length + a.Cpu.Posts.Length, a.Home.Units.Count + a.Away.Units.Count);
        while (a.Phase == Phase.Battle)
        {
            a.Step();
            b.Step();
            var view = a.Tick % 2 == 0 ? a.Home : a.Away;
            _ = view.Events.Count + view.Keep + view.Raiders;
            if (b.Tick == 560) b = Campaign.Load(b.Capture());
        }
        Assert.NotEqual(a.Home.Tick, a.Away.Tick);
        Assert.Equal(Math.Max(a.Home.Tick, a.Away.Tick), a.Tick);
        Assert.Equal(a.Capture(), b.Capture());
        b = Campaign.Load(b.Capture());
        Assert.Equal(a.Home.Events, b.Home.Events);
        Assert.Equal(a.Away.Events, b.Away.Events);
        Assert.Equal(a.Player.Posts.Count(p => p.Attack), b.Away.Units.Count(u => u.Invader));
        Assert.True(a.Next() && b.Next());
        Assert.Equal(a.Capture(), b.Capture());
        Assert.Throws<InvalidDataException>(() => Campaign.Load(a.Capture().Replace("castle-siege-b", "other")));
    }

    [Fact]
    public void DefendersStayLocalAndGatesPermitPassage()
    {
        var land = Plain() with { City = [new(1, Site.Keep, new(46, 8)), new(2, Site.Gate, new(10, 10))] };
        Assert.Null(land.Blocked(new(Product.Guard, new(10, 10), false)));
        Assert.NotNull(land.Blocked(new(Product.Guard, new(46, 8), false)));
        var field = new Front(land with { Posts = [new(Product.Guard, new(40, 18), false)] },
            land with { Posts = [new(Product.Militia, new(3, 10), true)] }, 1);
        for (int i = 0; i < 200; i++) field.Step();
        Assert.Equal(new GridCoord(40, 18), field.Units.Single(u => !u.Invader).At);
        Assert.Equal(0, field.Breaches);
    }

    [Fact]
    public void RamBreaksAnUnavoidableBarrierAndDefendersCanHoldAnEnclosureUntilTimeout()
    {
        var k = Plain() with { City = [new(1, Site.Keep, new(46, 8))] };
        for (int y = 0; y < Height; y++) k = k with { City = k.City.Add(new(k.City.Length + 1, Site.Wall, new(12, y))) };
        var ram = new Front(k, k with { Posts = [new(Product.Ram, new(2, 9), true)] }, 1);
        while (ram.Result == Finish.Fighting) ram.Step();
        Assert.True(ram.Breaches >= 2);
        Assert.True(ram.KeepDamage > 0);
        var foot = new Front(k, k with { Posts = [new(Product.Militia, new(3, 10), true)] }, 1);
        while (foot.Breaches == 0 && foot.Result == Finish.Fighting) foot.Step();
        Assert.True(foot.Tick > ram.Events.First(e => e.Destroyed).Tick);
        for (int x = 13; x < 19; x++)
            for (int y = 0; y < Height; y++) k = k with { City = k.City.Add(new(k.City.Length + 1, Site.Wall, new(x, y))) };
        var f = new Front(k, k with { Posts = [new(Product.Militia, new(3, 10), true)] }, 1);
        while (f.Result == Finish.Fighting) f.Step();
        Assert.Equal(Finish.Timeout, f.Result);
        Assert.Equal(Seconds * TickRate, f.Tick);
        Assert.True(f.Breaches > 0);
    }

    [Fact]
    public void IdenticalAllOutAttacksCanFallTogetherWithoutSideBias()
    {
        var g = Midgame();
        g.Edit(_ => g.Cpu);
        // Same immutable city on each front; no sharing of combat bodies.
        var k = Scenarios.Deploy(g.Player, 100, 6, 30);
        var a = new Front(k, k, 1);
        var b = new Front(k, k, 1);
        while (a.Result == Finish.Fighting) { a.Step(); b.Step(); }
        Assert.Equal(Finish.Fallen, a.Result);
        Assert.Equal(a.Result, b.Result);
        Assert.Equal(a.Loss, b.Loss);
        Assert.Equal(a.Events, b.Events);
        Assert.NotSame(a.Units[0], b.Units[0]);
    }

    [Fact]
    public void SimultaneousDefeatsCountOverkillAndAnExactTieDraws()
    {
        Assert.Equal(Outcome.Draw, Campaign.Compare(-12, -12));
        Assert.Equal(Outcome.Victory, Campaign.Compare(-1, -10));
        Assert.Equal(Outcome.Defeat, Campaign.Compare(-10, -1));
    }

    [Fact]
    public void FullInvestmentInDefenseCannotStallBothSieges()
    {
        var g = Midgame();
        g.Edit(k => k.Clear(null, true));
        Assert.True(g.Commit());
        Assert.Equal(Finish.Repelled, g.Away.Result);
        Assert.Equal(0, g.Away.Tick);
        Assert.Equal(9, g.Home.Pressure);
        Assert.Equal(Phase.Battle, g.Phase);
        Resolve(g);
        Assert.True(g.Home.Tick > 0);
        Assert.Equal(0, g.Away.Tick);
    }

    [Fact]
    public void DamagedSharedCapacityRoundsDownAndAllOrdersCanBeCancelled()
    {
        var k = Midgame().Player;
        k = k with { City = [.. k.City.Select(b => b with { Scar = b.Kind != Site.Keep })] };
        Assert.Equal(15, k.City.First(b => b.Kind == Site.Barracks).Limit);
        Assert.Equal(56, k.City.First(b => b.Kind == Site.Palisade).MaxHealth);
        Assert.False(new Ledger(k).Legal);
        foreach (var b in k.City)
            foreach (var p in b.Recipes) k = k.Set(b.Id, p, 0);
        k = new Ledger(k).WithdrawMarked();
        Assert.True(new Ledger(k).Legal);
        Assert.Empty(k.Posts);
        Assert.True(new Ledger(Scenarios.Recruit(k, Product.Militia, 4)).Legal);
    }

    [Theory]
    [InlineData(17, Rival.Wardens, 35)]
    [InlineData(42, Rival.Raiders, 80)]
    [InlineData(91, Rival.Wardens, 80)]
    [InlineData(17, Rival.Raiders, 80)]
    [InlineData(42, Rival.Wardens, 35)]
    [InlineData(91, Rival.Raiders, 35)]
    public void CampaignEndsWithLegalPlans(int seed, Rival rival, int split)
    {
        var game = new Campaign(new(seed, rival));
        do
        {
            game.Edit(k => Scenarios.Plan(k, game.Settings with { Opponent = Rival.Raiders }, game.Round, split));
            Assert.True(game.Commit());
            Resolve(game);
            Assert.True(game.Tick <= Seconds * TickRate);
            if (game.Round == 1) Assert.Equal(Outcome.Undecided, game.Outcome);
        } while (game.Next());
        Assert.InRange(game.Round, 3, Rounds);
        Assert.NotEqual(Outcome.Undecided, game.Outcome);
        Assert.False(game.Commit());
        Assert.Equal(game.Outcome, Campaign.Load(game.Capture()).Outcome);
    }
}
