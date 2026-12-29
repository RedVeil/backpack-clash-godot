using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Siege;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using static BackpackClash.Simulation.Siege.Rules;
using static BackpackClash.Simulation.Tests.CastleSiegeTests;

namespace BackpackClash.Simulation.Tests;

public sealed class FrontierTests
{
    private static Settings Setup(int seed = 17) => new(seed, Scenario: Scenario.Opening, Economy: Economy.Persistent);
    private static Kingdom Town() => Plain() with { Stock = Stores.Start, Allowance = 0, Walls = 0 };
    private static void Resolve(Campaign game)
    {
        while (game.Phase == Phase.Battle) game.Step();
        Assert.Equal(Phase.Results, game.Phase);
    }

    [Fact]
    public void OnlyOpeningStockCanPayForConstructionAndHarvestSettlesOnce()
    {
        var k = WithNode(Town(), Ground.Forest, 12, 9);
        var poor = k with { Stock = Stores.Start with { Opening = Stores.Empty.SetItem((int)Product.Gold, 5) } };
        Assert.Same(poor, poor.Build(Site.Farm, new(13, 12)));
        var mill = poor.Build(Site.Woodcutter, new(12,9));
        Assert.Equal(0, mill.Purse.Gold);
        Assert.Equal(24 + Treasury.BaseWood, new Ledger(mill).Net(Product.Wood));
        Assert.Same(mill, mill.Build(Site.House, new(13,12)));
        Assert.Equal(poor.Purse, mill.Dismantle(new(12,9)).Purse);
        for (int i = 0; i < 10; i++)
        {
            mill = mill.Assign(2,0).Assign(2,2);
            mill = mill.Build(Site.Woodcutter, new(12,9), i%4, 2);
            Assert.Equal(26,new Ledger(mill).Net(Product.Wood));
        }
        var fresh = Scenarios.Renew(mill);
        Assert.Equal(26,fresh.Held(Product.Wood));
        Assert.Equal(52,new Ledger(fresh).Net(Product.Wood));
        var home = fresh.Build(Site.House,new(13,12));
        Assert.Equal(new Materials(3,3),fresh.Purse-home.Purse);
        Assert.Equal(0,home.Walls);
        Assert.Equal(home.Purse.Wood-1, home.Build(Site.Palisade,new(16,12)).Purse.Wood);
    }

    [Fact]
    public void TargetNeverDiscardsVeteransAndReplacementsShareCapacityAndUpkeep()
    {
        var k = WithNode(Town(),Ground.Fertile,12,9).Build(Site.Farm,new(12,9))
            .Build(Site.Barracks,new(13,12)).Build(Site.House,new(22,12))
            .Build(Site.House,new(24,12)).Build(Site.House,new(26,12));
        var p = Product.Militia;
        k = k with { Stock = Stores.Start with { Opening = Stores.Start.Opening.SetItem((int)p,18) } };
        k = k.Aim(p,30);
        var l = new Ledger(k);
        Assert.True(l.Legal);
        Assert.Equal(12,l.Recruits(p));
        Assert.Equal(30,l.Army);
        Assert.Equal(6 + k.Construction.Wood,l.Used(Product.Wood));
        Assert.Equal(30+l.HousingFood,l.Used(Product.Food));
        Assert.Equal(18,new Ledger(k.Aim(p,0)).Army);
        Assert.Equal(18,new Ledger(k.Replenish(false)).Army);
        Assert.Equal(20,new Ledger(k.Replenish(false).Aim(p,2)).Army);
        Assert.Equal(17,new Ledger(k.Disband(p,1)).Army);
        var limited = new Ledger(k.Aim(p,100));
        Assert.True(limited.Recruits(p) <= 20);
        Assert.True(limited.Army <= limited.Workforce);
        Assert.True(limited.Missing.ContainsKey(p));
        var broke = k with { Stock = k.Stock! with { Opening = k.Stock.Opening.SetItem((int)Product.Wood, k.Construction.Wood) } };
        Assert.Equal(4,new Ledger(broke).Recruits(p));
        var noHomes = k.Assign(4,0).Assign(5,0).Assign(6,0);
        Assert.False(new Ledger(noHomes).Legal);
        Assert.Equal(18,new Ledger(new Ledger(noHomes).Trim()).Army);
    }

    [Fact]
    public void PinnedTargetsSurviveSaveAndRecallWithoutRevertingTheStockpile()
    {
        var g = new Campaign(Setup());
        g.Edit(k => k.Aim(Product.Militia, 30));
        g.Pin();
        g.Edit(k => k.Replenish(false).Aim(Product.Militia, 1));
        var loaded = Campaign.Load(g.Capture());
        var opening = loaded.Player.Stock!.Opening;
        Assert.True(loaded.Recall());
        Assert.True(loaded.Player.Stock!.Auto);
        Assert.Equal(30, loaded.Player.Stock.Targets[(int)Product.Militia]);
        Assert.Equal(opening, loaded.Player.Stock.Opening);
        Assert.True(loaded.CanUndo);
        loaded.Undo();
        Assert.False(loaded.Player.Stock.Auto);
        Assert.Equal(1, loaded.Player.Stock.Manual[(int)Product.Militia]);
    }

    [Fact]
    public void AStandingGarrisonCanStillMobilizeWhenNewHousingCompetesForFood()
    {
        var settings = new Settings(42, Rival.Vanguard, Size: 48, Economy: Economy.Persistent);
        var g = new Campaign(settings);
        do
        {
            g.Edit(k => Scenarios.Plan(k, settings with { Opponent = Rival.Wardens }, g.Round));
            Assert.True(new Ledger(g.Player).Legal);
            Assert.True(new Ledger(g.Cpu).Legal);
            Assert.True(g.Commit());
            Resolve(g);
        } while (g.Next());
        Assert.True(g.Round >= 5);
    }

    [Fact]
    public void EquipmentIsPaidOnlyForNewSoldiers()
    {
        var p = Product.Guard;
        var k = Town().Build(Site.Barracks,new(13,12));
        k = k with { Stock = Stores.Start with { Opening = Stores.Start.Opening.SetItem((int)Product.Weapons,4).SetItem((int)Product.Armor,3) } };
        var trained = k.Aim(p,8);
        var l = new Ledger(trained);
        Assert.Equal(3,l.Recruits(p));
        Assert.Equal(1,l.Net(Product.Weapons));
        Assert.Equal(0,l.Net(Product.Armor));
        var next = new Ledger(Scenarios.Renew(trained));
        Assert.Equal(3,next.Army);
        Assert.Equal(0,next.Used(Product.Weapons));
        Assert.Equal(3,next.Used(Product.Food));
    }

    [Fact]
    public void LosingStoneSupplyCanCancelANewDefenseWithoutRefundingDiscovery()
    {
        var g = new Campaign(new(17));
        var k = g.Player.Build(Site.Keep, g.Player.Board.Settlements.Single());
        var cells = Rectangle(new(Strip, Strip), k.Board.Side, k.Board.Side).ToArray();
        var rock = cells.First(c => k.Discovered(c) == Ground.Rock && k.Preview(Site.Quarry, c).Error == null);
        var supplied = k.Build(Site.Quarry, rock);
        var expanded = cells.Where(c => supplied.Zone.At(c) != Service.Outside)
            .OrderByDescending(c => c.Distance(k.City[0].At)).Select(c => supplied.Build(Site.Tower, c))
            .First(x => x.Explored != supplied.Explored);
        var deficit = new Ledger(expanded.Dismantle(rock));
        Assert.False(deficit.Legal);
        var repaired = deficit.Trim();
        Assert.True(new Ledger(repaired).Legal);
        Assert.Equal(expanded.Explored, repaired.Explored);
        Assert.Equal(Opening - Treasury.SurveyPoints, repaired.Allowance);
        g.Edit(_ => repaired);
        Assert.Equal(g.Capture(), Campaign.Load(g.Capture()).Capture());
    }

    [Theory]
    [InlineData(Ground.Fertile)]
    [InlineData(Ground.Iron)]
    [InlineData(Ground.Rock)]
    public void OrdinaryFootprintsAndWallsCanTradeOffResourceTiles(Ground deposit)
    {
        var k = WithNode(Plain(),deposit,12,9);
        var site = deposit switch { Ground.Iron => Site.Mine, Ground.Rock => Site.Quarry, _ => Site.Farm };
        var house = k.Build(Site.House,new(12,9),3);
        Assert.True(house.CoversDeposit(house.City[1]));
        Assert.Same(house,house.Build(site,new(12,9)));
        var moved = house.Build(Site.House,new(15,9),2,2);
        Assert.Equal(4,moved.Build(site,new(12,9)).City[2].Count(moved));
        var wall = k.WallStroke(Site.Palisade,new(11,9),new(14,9));
        Assert.Equal(4,wall.Edits);
        var gate = wall.Result.WallStroke(Site.Gate,new(12,9),new(12,9)).Result;
        Assert.Equal(Site.Gate,gate.At(new(12,9))!.Kind);
        var reopened = gate.WallStroke(Site.Wall,new(11,9),new(14,9),true).Result;
        Assert.Equal(2,reopened.Build(site,new(12,10)).City[1].Count(reopened));
        Assert.Equal(0,k.Build(site,new(15,9)).City[1].Output(k));
        Assert.Equal(4,house.Dismantle(new(12,9)).Build(site,new(12,9)).City[1].Count(k));
    }

    [Theory]
    [InlineData(Economy.Budget)]
    [InlineData(Economy.Persistent)]
    public void DiscoveryCannotBeRefundedOrLeakedByPreviews(Economy economy)
    {
        var g = new Campaign(new(17, Economy: economy));
        var blank = g.Player;
        var at = blank.Board.Settlements.Single();
        Assert.True(blank.Known(at));
        Assert.Same(blank,blank.Build(Site.Keep,at.Offset(4,0)));
        Assert.True(g.Edit(k => k.Build(Site.Keep,at)));
        Assert.False(g.CanUndo);
        var k = g.Player;
        Assert.True(k.Explored.Sum(v => v) > blank.Explored.Sum(v => v));
        var all = Rectangle(new(Strip,Strip),k.Board.Side,k.Board.Side).ToArray();
        var hidden = all.First(c => !k.Known(c) && k.GroundAt(c) == Ground.Iron);
        Assert.Null(k.Discovered(hidden));
        Assert.Equal("Unexplored land.",k.Preview(Site.Mine,hidden).Error);
        Assert.Equal(0,k.Preview(Site.Mine,hidden).Candidate.Count(k));
        var post = all.Where(c => k.Zone.At(c) != Service.Outside).OrderByDescending(c => c.Distance(at))
            .First(c => k.Preview(Site.Outpost,c).Error == null);
        var preview = k.PreviewInfluence(k.Preview(Site.Outpost,post));
        Assert.Equal(k.Explored,preview.Explored);
        Assert.All(preview.Zone.ChangedFrom(k.Zone,true), c => Assert.True(k.Known(c)));
        Assert.True(g.Edit(x => x.Build(Site.Outpost,post)));
        Assert.False(g.CanUndo);
        Assert.Same(g.Player,g.Player.Dismantle(post));
        var next = Scenarios.Renew(g.Player);
        var sold = next.Dismantle(post);
        Assert.Equal(next.Explored,sold.Explored);
        var dest = all.First(c => next.Preview(Site.Outpost,c,move:2).Error == null);
        var moved = next.Build(Site.Outpost,dest,move:2);
        Assert.Equal(1,moved.Surveys);
        if (economy == Economy.Persistent) Assert.Equal(Treasury.Survey,next.Purse-moved.Purse);
        else Assert.Equal(Treasury.SurveyPoints,next.Allowance-moved.Allowance);
        g.Edit(x => x.Build(Site.Guild,at.Offset(-2,0)));
        var target = all.First(c => g.Player.SurveyError(c) == null);
        var before = g.Player;
        g.Edit(x => x.Survey(target));
        Assert.True(g.Player.Known(target));
        Assert.False(g.CanUndo);
        Assert.Same(g.Player,g.Player.Survey(target));
        if (economy == Economy.Persistent) Assert.Equal(Treasury.Survey,before.Purse-g.Player.Purse);
        else Assert.Equal(Treasury.SurveyPoints,before.Allowance-g.Player.Allowance);
        Assert.Equal(g.Capture(),Campaign.Load(g.Capture()).Capture());
    }

    [Theory]
    [InlineData(0,850,1,850,false,false,Verdict.Defeat,EndReason.KeepDestroyed)]
    [InlineData(5,850,0,850,false,true,Verdict.Victory,EndReason.KeepDestroyed)]
    [InlineData(0,850,0,850,false,false,Verdict.MutualLoss,EndReason.KeepDestroyed)]
    [InlineData(150,300,200,600,false,true,Verdict.Victory,EndReason.Timeout)]
    [InlineData(150,300,300,600,false,true,Verdict.MutualLoss,EndReason.Timeout)]
    [InlineData(149,300,300,600,true,false,Verdict.Defeat,EndReason.AttackersEliminated)]
    [InlineData(850,850,850,850,true,false,Verdict.MutualLoss,EndReason.AttackersEliminated)]
    public void RoundDecisionUsesExactFractionsAndKeepPriority(int a,int aMax,int b,int bMax,bool empty,bool timed,Verdict expected,EndReason reason)
        => Assert.Equal(new RoundResult(expected,reason),RoundResult.Decide(a,aMax,b,bMax,empty,timed));

    [Fact]
    public void SymmetricInvasionsStopOnSameTickAndBothCrownsPay()
    {
        var settings = new Settings(42,Scenario: Scenario.GrandSiege);
        var city = Scenarios.Start(settings);
        var all = Scenarios.Deploy(city with { Target = city.Board },100,Edge.North);
        var snap = SiegeSnapshot.Freeze(all,1,5);
        var g = Campaign.Watch(settings,snap,snap,false,Crown);
        Resolve(g);
        Assert.Equal(Verdict.MutualLoss,g.Result.Verdict);
        Assert.Equal(EndReason.KeepDestroyed,g.Result.Reason);
        Assert.Equal(g.Home.Tick,g.Away.Tick);
        Assert.Equal(g.Tick,g.Home.Events.Last(e => e.Site.Kind == Site.Keep).Tick);
        Assert.Equal(24,g.Home.RoundLoss);
        Assert.Equal(g.Home.Loss,g.Away.Loss);
        Assert.Equal(Outcome.Undecided,g.Outcome);
        var idle = SiegeSnapshot.Freeze(all.Clear(null,true),1,5);
        var empty = Campaign.Watch(settings,idle,idle,false,Crown);
        Assert.Equal(0,empty.Tick);
        Assert.Equal(Phase.Results,empty.Phase);
        Assert.Equal(Verdict.MutualLoss,empty.Result.Verdict);
        Assert.Equal(32,empty.Home.Loss);
    }

    [Fact]
    public void PersistentBothFrontsFreezeAndSettleOnceIncludingReservesBeforeRematching()
    {
        var archive = new SiegeArchive(new MemorySnapshotStore());
        var g = new Campaign(Setup(),archive);
        var opening = g.Capture();
        g.Edit(k => k.Replenish(false));
        g.Undo();
        Assert.Equal(opening,g.Capture());
        g = Campaign.Load(opening,archive);
        g.Edit(k => Scenarios.Deploy(k,100,Edge.North));
        var last = g.Player.Posts.Last();
        g.Edit(k => k.Erase(last.At,true));
        var l = new Ledger(g.Player);
        Assert.Equal(1,l.Idle);
        Assert.Same(g.Player,g.Player.Formation(last.Unit,false,[g.Player.City[0].At]));
        Assert.True(g.Commit());
        for (int i=0;i<50;i++) g.Step();
        var live = Campaign.Load(g.Capture(),archive);
        Resolve(g); Resolve(live);
        var restored = Campaign.Load(g.Capture(),archive);
        var replay = archive.Replay(archive.List().Single());
        Resolve(replay);
        Assert.Equal(g.Result,replay.Result);
        Assert.Equal(g.Capture(),live.Capture());
        Assert.Equal(g.Capture(),restored.Capture());
        Assert.Equal(g.Tick,replay.Tick);
        Assert.Equal(EndReason.KeepDestroyed,g.Result.Reason);
        var fallen = g.Home.Keep == 0 ? g.Home : g.Away;
        Assert.Equal(g.Tick,fallen.Events.First(e => e.Site.Kind == Site.Keep && e.Destroyed).Tick);
        Assert.All(new[]{g.Home,g.Away}, f => Assert.True(f.Tick <= g.Tick && f.Result != Finish.Fighting));
        Assert.True(fallen.Loss > (fallen == g.Home ? g.Away : g.Home).Loss);
        int tick = g.Tick;
        g.Step();
        Assert.Equal(tick,g.Tick);
        var balance = l.Settle(g.Home,g.Away)!;
        var prior = g.Cpu.Board.Seed;
        Assert.Equal(l.Army-Troops.Sum(p => l.Casualties(p,g.Home,g.Away)),Troops.Sum(balance.Held));
        Assert.True(balance.Held(last.Unit)>0);
        Assert.True(g.Next() && restored.Next());
        Assert.False(g.Next());
        Assert.Equal(g.Capture(),restored.Capture());
        Assert.Equal(balance.Opening.ToArray(),g.Player.Stock!.Opening.ToArray());
        Assert.NotEqual(prior, g.Cpu.Board.Seed);
        Assert.True(new Ledger(g.Cpu).Legal);
        Assert.InRange(g.Cpu.Life, 1, Crown - 1);
        Assert.DoesNotContain(g.Player.City,b => b.Scar);
        var survivors = g.Player.Replenish(false);
        var ready = Scenarios.Deploy(survivors,50,Edge.West);
        var front = new Front(ready,ready,2);
        Assert.Equal(Troops.Sum(balance.Held),front.Units.Count);
        Assert.All(front.Units,u => Assert.Equal(u.Stats.Health,u.Health));
    }

    [Fact]
    public void OnlyMatchingEconomyCanSupplyAGuestAndSourcesStayImmutable()
    {
        var store = new MemorySnapshotStore();
        var archive = new SiegeArchive(store);
        var source = new Campaign(Setup(42), new SiegeArchive(store, Guid.NewGuid()));
        Assert.True(source.Commit());
        var initial = source.Capture();
        var guest = new Campaign(Setup() with { Library = true },archive);
        Assert.True(guest.Guest);
        Assert.False(new Campaign(Setup() with { Economy = Economy.Budget, Library = true },archive).Guest);
        Assert.True(guest.Commit());
        Resolve(guest);
        Assert.True(guest.Next());
        Assert.False(guest.Guest);
        Assert.Equal(initial,source.Capture());
        Assert.Equal(initial,archive.Replay(archive.List().Single(r => r.Seed==42)).Capture());
    }

    [Theory]
    [InlineData(48)]
    [InlineData(72)]
    [InlineData(96)]
    public void PairedTerrainIsScarceAndPresetsAreLegal(int size)
    {
        foreach (var scenario in Enum.GetValues<Scenario>())
        {
            var cfg = Setup(42) with { Size = size, Scenario = scenario };
            var k = Scenarios.Start(cfg);
            var baseline = Kingdom.Land(cfg.Seed,scenario,size);
            Assert.True(SiegeSnapshot.Matches(k.Board,baseline.Board));
            var keep = baseline.Build(Site.Keep,baseline.Board.Settlements.Single());
            Assert.DoesNotContain(Rectangle(new(Strip,Strip),size,size),c => keep.Zone.At(c) != Service.Outside && keep.GroundAt(c) == Ground.Iron);
            if (scenario == Scenario.Founding) continue;
            Assert.True(new Ledger(k).Legal);
            Assert.NotEmpty(k.Posts);
            Assert.Contains(k.City,b => b.Kind == Site.Outpost || scenario == Scenario.Opening);
            SiegeSnapshot.Freeze(k,1,cfg.Seasons).Validate();
        }
    }
}
