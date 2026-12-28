using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Siege;
using Xunit;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Tests;

public sealed class CastleSiegeTests
{
    private static Campaign Midgame() => new(new(Midgame: true));

    private static void Resolve(Campaign game)
    {
        for (int i = 0; i < TickRate * Seconds && game.Phase == Phase.Battle; i++) game.Step();
        Assert.Equal(Phase.Results, game.Phase);
    }

    [Fact]
    public void FootprintsRotateRigidlyAndTheCutCornerIsUsable()
    {
        int[] counts = [4, 4, 4, 4, 6, 6, 9, 8, 8, 8, 1, 1, 4, 16];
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
            var k = Kingdom.Land(17).Build(Site.Range, new(12, 9), r);
            Assert.Null(k.At(corner));
            Assert.Equal(2, k.Build(Site.Wall, corner).City.Length);
            Assert.Same(k, k.Build(Site.Wall, new(13, 10)));
        }
    }

    [Theory]
    [InlineData(17)]
    [InlineData(42)]
    [InlineData(91)]
    public void RichStartsAndLegalOfflineStyles(int seed)
    {
        foreach (bool mid in new[] { false, true })
            foreach (var opponent in Enum.GetValues<Rival>())
                foreach (var difficulty in Enum.GetValues<Difficulty>())
                {
                    var game = new Campaign(new(seed, opponent, difficulty, mid));
                    var k = game.Player;
                    Assert.Equal(54 * 21, k.Map.Length);
                    Assert.True(k.Map.SequenceEqual(game.Cpu.Map));
                    foreach (var g in Enum.GetValues<Ground>().Skip(1))
                        Assert.Equal(16, k.Map.Count(x => x == g));
                    Assert.True(new Ledger(k).Legal);
                    Assert.True(new Ledger(game.Cpu).Legal);
                    Assert.All(k.City.Where(b => b.Kind.Spec().Yield > 0), b => Assert.Equal(4, b.Count(k)));
                    Assert.Equal(Budget, k.Allowance);
                    Assert.NotSame(k, k.Build(Site.Tower, new(8, 7)));
                    Assert.True(k.City.SelectMany(b => b.Cells).All(c => c.Inside() && c.X >= Strip));
                    Assert.Equal(k.City.Sum(b => b.Cells.Length), k.City.SelectMany(b => b.Cells).Distinct().Count());
                }
    }

    [Fact]
    public void ExtractionMovementAndPreviewArePure()
    {
        var k = Kingdom.Land(17);
        Assert.NotNull(k.Preview(Site.Mine, new(12, 9)).Error);
        Assert.NotNull(k.Preview(Site.Farm, new(10, 5)).Error);
        Assert.NotNull(k.Preview(Site.Tower, new(10, 5)).Error);
        Assert.NotNull(k.Preview(Site.Wall, new(3, 0)).Error);
        k = k.Build(Site.Mine, new(9, 4));
        Assert.Equal(2, new Ledger(k).Made(Product.Iron));
        for (int i = 0; i < 10; i++) Assert.Null(k.Preview(Site.Mine, new(10, 5), 0, 1).Error);
        Assert.Equal(2, new Ledger(k).Made(Product.Iron));
        k = k.Build(Site.Mine, new(10, 5), 1, 1);
        Assert.Equal(8, new Ledger(k).Made(Product.Iron));
        Assert.Same(k, k.Build(Site.Mine, new(11, 6)));
        Assert.Equal(Budget - 5, k.Allowance);
        Assert.Single(k.City);
        Assert.Equal(4, k.City[0].Count(k));
    }

    [Fact]
    public void GlobalLedgerAllowsOverbookingAndUsesExistingSurplusFirst()
    {
        var g = new Campaign(new());
        g.Edit(k => k.Set(6, Product.Weapons, 7).Set(6, Product.Armor, 6));
        var l = new Ledger(g.Player);
        Assert.Equal(-5, l.Net(Product.Iron));
        Assert.Equal(2, l.Errors.Count);
        Assert.False(g.Commit());
        var loaded = Campaign.Load(g.Capture());
        Assert.Equal(7, loaded.Player.City[5].First);
        Assert.False(loaded.Commit());
        g.Undo();
        var k = g.Player.Set(6, Product.Weapons, 3);
        var more = Scenarios.RecruitOne(k, Product.Guard, out var error);
        Assert.Null(error);
        Assert.Equal(3, more.City[5].First);
        Assert.Equal(3, more.City[5].Second);
        Assert.Equal(1, new Ledger(more).Left(Product.Guard));
        var low = Kingdom.Land(17).Build(Site.Farm, new(37, 16)).Build(Site.Woodcutter, new(31, 3))
            with
        { Allowance = Budget };
        low = Scenarios.Recruit(low.Build(Site.Barracks, new(11, 9)), Product.Militia, 6);
        Assert.Equal(6, new Ledger(low).Left(Product.Militia));
        Assert.Equal(0, new Ledger(low).Made(Product.Iron));
    }

    [Fact]
    public void OrdersBlockedByNewBuildingsRemainAndCanBeWithdrawnSelectively()
    {
        var g = Midgame();
        g.Edit(k => k.Clear(null, null));
        var k = g.Player;
        Assert.Same(k, k.Paint(new(Product.Ram, new(3, 0), true)));
        Assert.Same(k, k.Paint(new(Product.Knight, new(53, 0), false)));
        Assert.Same(k, k.Paint(new(Product.Militia, new(4, 0), true)));
        Assert.Same(k, k.Paint(new(Product.Militia, new(3, 0), false)));
        g.Edit(p => p.Paint(new(Product.Ram, new(2, 1), true)));
        Assert.Same(g.Player, g.Player.Paint(new(Product.Militia, new(3, 2), true)));
        Assert.Same(g.Player, g.Player.Paint(new(Product.Ram, new(8, 9), false)));
        g.Edit(p => p.Paint(new(Product.Militia, new(8, 9), false)));
        g.Edit(p => p.Paint(new(Product.Militia, new(8, 10), false)), true);
        g.Undo();
        Assert.Single(g.Player.Posts);
        g.Edit(p => p.Paint(new(Product.Militia, new(8, 9), false)).Build(Site.Wall, new(8, 9)));
        Assert.False(g.Commit());
        Assert.Equal(2, g.Player.Posts.Length);
        g.Edit(p => new Ledger(p).WithdrawMarked());
        Assert.True(Assert.Single(g.Player.Posts).Attack);
        g.Undo();
        g.Edit(p => p.Erase(new(8, 9), false).Set(11, Product.Ram, 0));
        Assert.False(g.Commit());
        g.Edit(p => p.Clear(Product.Ram, true));
        Assert.True(g.Commit());
    }

    [Fact]
    public void ConstructionIsChargedOnceAndRemaindersNeverCarry()
    {
        var g = new Campaign(new());
        g.Edit(k => k.Build(Site.Tower, new(8, 7)));
        Assert.Equal(5, new Ledger(g.Player).Used(Product.Stone));
        g.Undo();
        Assert.Equal(Budget, g.Player.Allowance);
        g.Edit(k => k.Build(Site.Tower, new(8, 7)).Build(Site.Wall, new(14, 7))
            .Build(Site.Gate, new(14, 8)).Build(Site.Wall, new(14, 9)).Build(Site.Wall, new(14, 10)));
        Assert.Equal(6, new Ledger(g.Player).Used(Product.Stone));
        Assert.Equal(1, g.Player.Allowance);
        Assert.True(g.Commit());
        Resolve(g);
        Assert.True(g.Next());
        Assert.False(g.Next());
        Assert.Equal(Budget, g.Player.Allowance);
        Assert.Equal(0, new Ledger(g.Player).Used(Product.Stone));
        Assert.Equal(0, new Ledger(g.Player).Idle);
        Assert.Equal(2, new Ledger(g.Player).Made(Product.Guard));
        Assert.Equal(g.Player.City[1].Output(g.Player), new Ledger(g.Player).Made(Product.Food));
    }

    [Fact]
    public void Seed17RaidCanBeRepairedAndRecoversAfterSafeRound()
    {
        var game = Midgame();
        var first = game.Player;
        Assert.True(game.Commit());
        Resolve(game);
        Assert.True(game.Home.Breaches > 0 && game.Away.Breaches > 0);
        Assert.True(game.Home.KeepDamage > 0 && game.Away.KeepDamage > 0);
        Assert.True(game.Next());
        Assert.Equal(first.Posts, game.Player.Posts);
        var l = new Ledger(game.Player);
        Assert.Equal(-4, l.Net(Product.Iron));
        Assert.Equal(4, game.Player.City[7].First);
        Assert.Equal(3, game.Player.City[7].Limit);
        Assert.False(game.Commit());
        game.Edit(k => k.Set(6, Product.Weapons, 3).Set(6, Product.Armor, 1)
            .Set(7, Product.Guard, 1).Set(8, Product.Bows, 3).Set(9, Product.Archer, 3));
        Assert.Equal(3, new Ledger(game.Player).Errors.Count(e => e.Post != null));
        game.Edit(k => new Ledger(k).WithdrawMarked().Build(Site.Mine, new(43, 3), 0, 4));
        game = Campaign.Load(game.Capture());
        Assert.Equal(4, new Ledger(game.Player).Made(Product.Iron));
        Assert.True(game.Commit());
        Resolve(game);
        Assert.True(game.Next());
        Assert.Equal(8, new Ledger(game.Player).Made(Product.Iron));
        Assert.Equal(3, game.Player.City[5].First);
        Assert.Equal(1, game.Player.City[5].Second);
        Assert.True(new Ledger(game.Player).Legal);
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
        var land = Kingdom.Land(17) with { City = [new(1, Site.Keep, new(46, 8)), new(2, Site.Gate, new(10, 10))] };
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
        var k = Kingdom.Land(17) with { City = [new(1, Site.Keep, new(46, 8))] };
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
        Assert.Equal(4, k.City[6].Limit);
        Assert.Equal(72, k.City.First(b => b.Kind == Site.Wall).MaxHealth);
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
