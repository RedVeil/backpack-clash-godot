using System.Text.Json;
using BackpackClash.Simulation.CityDefense;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Roads = BackpackClash.Simulation.CityDefense.Terrain;
using Shapes = BackpackClash.Simulation.Kingdoms.Shapes;

namespace BackpackClash.Simulation.Tests;

public class CityDefenseTests
{
    static City Empty => new(42);
    static City Setup(params Item[] items) => Empty with { Items = items, Next = 100 };
    static Library Pack() => new(new MemorySnapshotStore(), Path.Combine(G07TestSupport.RepoRoot, Library.Pack));
    static void Until(Battle b, int tick)
    {
        while (b.Tick < tick && b.Result == null) b.Step();
    }

    [Fact]
    public void StartHasOneTerritoryAndProtectedBuildings()
    {
        var p = City.Start(42);
        Assert.Equal(35, p.Land.Count);
        Assert.Equal(3, p.Shop.Count(o => o.Free));
        Assert.Equal(6, p.Shop.Count(o => !o.Free));
        Assert.Equal(22, Book.All.Count(d => d.Kind != Kind.Upgrade));
        Assert.Equal(8, Book.All.Count(d => d.Kind == Kind.Upgrade));
        var layout = new Layout(p);
        foreach (var c in layout.Paths.SelectMany(path => path))
        {
            Assert.Null(p.Place(3, c, 0).Next);
            Assert.DoesNotContain(c, p.Land);
        }
        var corrupt = p with { Land = [.. p.Land, new(11, 12)], Wins = 1 };
        Assert.Throws<InvalidDataException>(() => Recording.ValidateCity(corrupt));
        Assert.Null((p with { Expansion = ["xxx"] }).Expand("xxx", new(9, 12), 0).Next);
    }

    [Fact]
    public void ExhaustiveOpeningRotationsNeverCutAnIndividualRoad()
    {
        var land = Roads.Start();
        int legal = 0, rejected = 0;
        foreach (var shape in Roads.Pieces)
            for (int turn = 0; turn < 4; turn++)
                for (int y = 0; y < Roads.Height; y++)
                    for (int x = Roads.HomeX; x < Roads.RiverX; x++)
                    {
                        var cells = Shapes.At(shape, turn, new(x, y));
                        string? error = Roads.Check(land, cells, out var next);
                        bool attach = cells.All(c => Roads.Inside(c) && !land.Contains(c) && !Roads.Fixed(c)) &&
                            cells.Any(c => land.Any(a => Roads.Distance(a, c) == 1));
                        if (!attach) { Assert.NotNull(error); continue; }
                        // Independent reachability check from the *other* end of each band.
                        bool blocked = false;
                        for (int lane = 0; lane < 3; lane++)
                        {
                            int row = Roads.Row(lane);
                            HashSet<Cell> reached = [new(11, row)];
                            int before;
                            do
                            {
                                before = reached.Count;
                                foreach (var c in reached.ToArray())
                                    foreach (var d in Shapes.Steps)
                                    {
                                        var n = new Cell(c.X + d.X, c.Y + d.Y);
                                        if (n.X is >= 2 and <= 11 && n.Y >= (lane == 0 ? 0 : row - 1) && n.Y <= (lane == 2 ? 12 : row + 1)
                                            && !land.Contains(n) && !cells.Contains(n)) reached.Add(n);
                                    }
                            } while (reached.Count > before);
                            blocked |= !reached.Contains(new(2, row));
                        }
                        Assert.Equal(blocked, error != null);
                        if (blocked) { rejected++; continue; }
                        legal++;
                        var paths = Roads.Paths(next);
                        var all = paths.SelectMany(p => p).ToArray();
                        Assert.Equal(all.Length, all.Distinct().Count());
                        Assert.Empty(all.Intersect(next));
                    }
        Assert.True(legal > 20 && rejected > 0);
    }

    [Fact]
    public void RearPlotsFitLargeBuildingsAndExpandBehindEitherFlankWithoutMovingRoads()
    {
        var p = City.Start(42);
        for (int x = -2; x <= 0; x++)
            for (int y = 4; y <= 8; y++)
                Assert.Contains(new Cell(x, y), p.Land);
        Assert.Null(p.Place(1, new(-3, 5), 0).Next);
        p = p.Place(1, new(-2, 5), 0).Require().Place(2, new(-2, 7), 0).Require();
        Assert.Equal([1], new Layout(p).Sites[1].Nearest());
        p = p with { Expansion = ["xxx"] };
        var north = p.Expand("xxx", new(-2, 3), 0).Require();
        var south = p.Expand("xxx", new(-2, 9), 0).Require();
        var battle = new Battle(north, south);
        for (int lane = 0; lane < 3; lane++)
        {
            var road = battle.Roads[lane];
            Assert.Equal(22, road.Length);
            Assert.Equal(new Cell(1, Roads.Row(lane)), road[0]);
            Assert.Equal(new Cell(22, Roads.Row(lane)), road[^1]);
        }
        Assert.Equal(new Cell(25, 5), Roads.World(1, new(-2, 5)));
        Assert.Equal(new Cell(-2, 5), Roads.World(1, new(25, 5)));
    }

    [Fact]
    public void PreviousA6RunGainsRearPlotsWithoutChangingItsReplayOrReplacingARecording()
    {
        static string Old<T>(T data) => Library.Wrap(data).Replace(Library.Rules, Library.PreviousRules);
        var original = City.Start(42);
        original.Land.RemoveWhere(c => c.X < 0);
        var player = new Recording("player", "Local player", original, true);
        var rival = new Recording("rival1", "Rival", original);
        var run = new Campaign("player", original, rival, [], player, 81);
        var expected = run.Recover().Finish();
        var files = new MemoryRunSaveStore();
        files.Replace(SaveFile.Active, Old(run));
        var recordings = new MemorySnapshotStore();
        recordings.PutOnce("record-player-1", Old(player));
        var library = new Library(recordings);
        var checkpoint = new Checkpoint(files, library);
        var restored = checkpoint.Load()!;
        Assert.Equal(35, restored.City.Land.Count);
        Assert.Equal(35, restored.Rival.City.Land.Count);
        Assert.Equal(expected, restored.Recover().Finish());
        checkpoint.Save(restored);
        Assert.Equal(expected, checkpoint.Load()!.Recover().Finish());
        Assert.Equal(Old(player), recordings.Read("record-player-1"));
        Assert.Single(library.Entries);
    }

    [Fact]
    public void IndependentBendsJoinWithoutJumpsAndChangeTheClosestLane()
    {
        var p = Setup(new Item(1, "range", 9, new(3, 4))) with { Expansion = ["xxx"] };
        var q = p.Expand("xxx", new(3, 2), 0).Require();
        var other = p.Expand("xxx", new(3, 10), 0).Require();
        Assert.Equal([0, 1], new Layout(p).Sites[1].Nearest());
        Assert.Equal([1], new Layout(q).Sites[1].Nearest());
        var b = new Battle(q, other);
        Assert.True(b.Length(0) > b.Length(1) && b.Length(2) > b.Length(1));
        foreach (var road in b.Roads)
            for (int i = 1; i < road.Length; i++) Assert.Equal(1, Roads.Distance(road[i - 1], road[i]));
        Assert.Null(p.Expand("xxx", new(4, 5), 1).Next);
    }

    [Fact]
    public void PaidFreePinnedRotatedStoredAndSoldUseAtomicEdits()
    {
        var p = City.Start(42);
        var pin = p.Shop.First(o => !o.Free);
        var q = p.Pin(pin.Item.Id).Require().Roll().Require();
        Assert.Contains(pin with { Pin = true }, q.Shop);
        Assert.Equal(p.Gold - Book.Reroll, q.Gold);
        var bought = q.Buy(pin.Item.Id).Require();
        Assert.Equal(pin.Item, bought.Reserve.Single());
        var next = bought.Buy(bought.Shop.First(o => o.Free).Item.Id).Require();
        Assert.Equal(bought.Gold, next.Gold);
        Assert.DoesNotContain(next.Shop, o => o.Free);
        Assert.Equal(bought.Gold + pin.Item.Sell, next.Sell(pin.Item.Id).Require().Gold);
        Assert.Equal(18, p.Gold);
        Assert.Null(p.Place(1, new(1, 8), 0).Next);
        Assert.Null((p with { Gold = 0 }).Buy(pin.Item.Id).Next);
        Assert.Equal([1], new Layout(p.Place(5, new(0, 5), 1).Require()).Sites[5].Nearest());
        Assert.DoesNotContain(5, new Layout(p.Store(5).Require()).Sites.Keys);
    }

    [Fact]
    public void TiedFootprintsRotateIndividualRecruitsAndRedirectAfterCapture()
    {
        var p = Setup(new Item(1, "range", 10, new(3, 4)));
        var b = new Battle(p, Empty);
        Until(b, 69);
        Assert.All(b.Forts[0], f => Assert.Equal(2, f.Sent));
        b.Step();
        Assert.Equal([3, 3, 2], b.Forts[0].Select(f => f.Sent).ToArray());
        b.Forts[1][0].Hp = 0;
        Until(b, 140);
        Assert.Equal([3, 6, 3], b.Forts[0].Select(f => f.Sent).ToArray());
    }

    [Fact]
    public void AdjacencyDirectionAndSlotsChangeRealSpawnsAndCooldowns()
    {
        var p = Setup(new(1, "barracks", 9, new(3, 3)), new(2, "drum", 5, new(5, 3)), new(3, "smith", 5, new(5, 4), 1),
            new(4, "yard", 5, new(1, 3)), new(5, "officer", 4), new(6, "armor", 4), new(7, "watch", 4, new(0, 6)));
        var q = p.Attach(5, 1).Require();
        Assert.Null(q.Attach(5, 7).Next);
        var b = new Battle(q, Empty);
        Until(b, 29);
        Assert.Equal(1, b.Forts[0][0].Sent);
        b.Step();
        var soldiers = b.Troops[0].Where(u => u.Origin != null).ToList();
        Assert.Equal(2, soldiers.Count);
        Assert.All(soldiers, u => { Assert.Equal(48, u.Max); Assert.Equal(10, u.Hit); Assert.Equal(2, u.Origin!.Armor); });
        var swapped = q.Attach(6, 1).Require();
        Assert.Equal(0, swapped.Find(5)!.Host);
        Assert.Equal(5, new Layout(swapped).Sites[1].Armor);
        Assert.Equal(2, new Layout(swapped.Store(6).Require()).Sites[1].Armor);
        Assert.Equal(8, new Layout(q.Place(4, new(1, 3), 1).Require()).Sites[1].Hit);
        Assert.Equal(0, swapped.Sell(1).Require().Find(6)!.Host);
    }

    [Fact]
    public void SiegeNeedsAnActiveMineAndTowersCanCoverMultipleLanes()
    {
        var p = Setup(new(1, "siege", 11, new(3, 3)), new(2, "mine", 7, new(1, 3)),
            new(3, "watch", 6, new(0, 6)), new(4, "engineer", 4), new(5, "bell", 4, new(0, 5)));
        var layout = new Layout(p.Attach(4, 3).Require());
        var tower = layout.Sites[3];
        Assert.Equal(4, tower.Period);
        Assert.All(layout.Paths, path => Assert.Contains(path, c => tower.Covers(c.X, c.Y)));
        Assert.True(layout.Sites[1].Active);
        var inactive = new Battle(p.Store(2).Require(), Empty);
        Until(inactive, 150);
        Assert.DoesNotContain(inactive.Troops[0], u => u.Def.Key == "siege");
        var active = new Battle(p, Empty);
        Until(active, 150);
        Assert.Contains(active.Troops[0], u => u.Def.Key == "siege");
        Assert.Equal(8, active.Score(0).Stone);
    }

    [Fact]
    public void OnlyCompletedCurrentBattleGoodsScoreAndPurseIsBounded()
    {
        var p = Setup(new(1, "farm", 6, new(1, 3)), new(2, "mill", 4, new(3, 3)), new(3, "work", 5, new(1, 4)),
            new(4, "merchant", 4), new(5, "market", 8, new(3, 8))).Attach(4, 1).Require() with
        { Gold = 900 };
        var b = new Battle(p, Empty);
        Until(b, 49); Assert.Equal(3000, b.Score(0).Total);
        Until(b, 50); Assert.Equal(3026, b.Score(0).Total);
        Until(b, 60); Assert.Equal(3041, b.Score(0).Total);
        Assert.Equal(4, new Score(3, 1000, 0, 0).Purse);
        Assert.Equal(0, new Battle(p, Empty).Score(0).Food);
    }

    [Fact]
    public void FortsFallInOrderAndTwoCapturesTrumpAnyIncome()
    {
        var p = Setup(new(1, "barracks", 9, new(1, 3)), new(2, "barracks", 9, new(3, 3)),
            new(3, "barracks", 9, new(1, 8)), new(4, "barracks", 9, new(3, 8)));
        var q = Setup(new(1, "market", 8, new(1, 3)), new(2, "market", 8, new(3, 3)),
            new(3, "market", 8, new(1, 8)), new(4, "market", 8, new(3, 8)));
        var b = new Battle(p, q);
        Until(b, 50);
        Assert.All(b.Forts[1], f => Assert.Equal(Battle.GateHp, f.Gate));
        while (b.Result == null)
        {
            b.Step();
            foreach (var fort in b.Forts[1]) if (fort.Gate > 0) Assert.Equal(Battle.BastionHp, fort.Hp);
        }
        Assert.True(b.Result.Conquest);
        Assert.Equal(1, b.Result.Outcome);
        Assert.True(b.Tick < Battle.Limit);
        Assert.Equal(1, b.Result.Away.Bastions);
        Assert.True(b.Result.Away.Gold > 0);
        Assert.Equal(-1, new Battle(q, p).Finish().Outcome);
    }

    [Fact]
    public void EconomyCanActuallyComeBackFromOneLostBastionAndTiesCostALife()
    {
        var p = Setup(new(1, "market", 8, new(1, 3)), new(2, "market", 8, new(3, 3)),
            new(3, "market", 8, new(1, 8)), new(4, "market", 8, new(3, 8)), new(5, "farm", 6, new(0, 4), 1),
            new(6, "watch", 6, new(0, 7)), new(7, "watch", 6, new(0, 8)), new(8, "watch", 6, new(5, 9)));
        var attack = Setup(new Item(1, "barracks", 9, new(3, 3)));
        // The original 80-point comeback now loses to territorial pressure.
        Assert.Equal(1, new Battle(p, attack, false).Finish().Outcome);
        var original = new Battle(p, attack).Finish();
        Assert.Equal(-1, original.Outcome);
        Assert.True(original.Home.Economy > original.Away.Economy);
        Assert.True(original.Home.Territory < original.Away.Territory);
        var merchants = p with { Items = [.. p.Items, new(9, "merchant", 4, Host: 1),
            new(10, "merchant", 4, Host: 2), new(11, "merchant", 4, Host: 3)] };
        var r = new Battle(merchants, attack).Finish();
        Assert.True(r.Home.Territory < r.Away.Territory);
        Assert.Equal(2, r.Home.Bastions);
        Assert.Equal(3, r.Away.Bastions);
        Assert.Equal(Battle.Limit, r.Tick);
        Assert.Equal(1, r.Outcome);
        var draw = new Battle(p, p).Finish();
        Assert.Equal(0, draw.Outcome);
        Assert.Equal(1, p.Advance(draw.Outcome, 0).Losses);
        Assert.Equal(p.Advance(1, 0).Gold, p.Advance(-1, 0).Gold);
    }

    [Fact]
    public void FrozenRivalSurvivesEditsRestartRecoveryAndReplay()
    {
        var players = new MemorySnapshotStore();
        var archive = new Library(players);
        archive.Entries.Add(new("opponent", "Opponent", City.Start(19)));
        var files = new MemoryRunSaveStore();
        var saves = new Checkpoint(files, archive);
        var run = Campaign.Start(17, "player", archive);
        var frozen = JsonSerializer.Serialize(run.Rival);
        run = run with { City = run.City.Roll().Require().Store(1).Require() };
        saves.Save(run);
        archive.Entries.Clear();
        files.Replace(SaveFile.Active, "broken");
        run = saves.Load()!;
        Assert.Equal(frozen, JsonSerializer.Serialize(run.Rival));
        Assert.Empty(players.OccurrenceKeys());
        run = run.Commit();
        saves.Save(run);
        Assert.Single(new Library(players).Entries);
        Assert.Null(new Library(players).Entries.Single().City.Find(1)!.Pos);
        var b = run.Recover();
        Until(b, 111);
        saves.Save(run with { Tick = b.Tick });
        var resume = saves.Load()!.Recover();
        Assert.Equal(111, resume.Tick);
        Assert.Equal(b.Finish(), resume.Finish());
        var settled = run.Settle(b);
        saves.Save(settled);
        Assert.Equal(settled.Result, saves.Load()!.Recover().Result);
        Assert.Single(players.OccurrenceKeys());
        Assert.Throws<InvalidDataException>(() => Library.Read<Recording>("{}"));
    }

    [Fact]
    public void ExactRecordBeforeSameRoundFallbackAndNoRematches()
    {
        var lib = new Library(new MemorySnapshotStore());
        var p = City.Start(42) with { Wins = 1 };
        lib.Entries.Add(new("first1", "One", p with { Wins = 0, Losses = 1 }));
        Assert.Equal("first1", lib.Select(p, "player", []).Source);
        lib.Entries.Add(new("second", "Two", p));
        Assert.Equal("second", lib.Select(p, "player", []).Source);
        lib.Entries.Add(new("third3", "Three", p));
        Assert.Equal("third3", lib.Select(p, "player", ["second"]).Source);
    }

    [Fact]
    public void ShippedLibraryCoversAllRecordsAndCompleteRuns()
    {
        var lib = Pack();
        Assert.Equal(15, lib.Entries.GroupBy(s => (s.City.Wins, s.City.Losses)).Count());
        foreach (var s in lib.Entries) s.Validate();
        foreach (var style in Enum.GetValues<Strategy>())
        {
            var run = Campaign.Start(91, "player", lib);
            while (true)
            {
                Assert.DoesNotContain(run.History, h => h.Source == run.Rival.Source);
                Assert.Equal(run.City.Wins, run.Rival.City.Wins);
                Assert.Equal(run.City.Losses, run.Rival.City.Losses);
                run = (run with { City = Planner.Prepare(run.City, style) }).Commit();
                var b = run.Recover();
                b.Finish();
                run = run.Settle(b);
                if (run.City.Over) break;
                Assert.Equal(3, run.City.Expansion.Length);
                Assert.All(run.City.Expansion, shape => Assert.True(Roads.Fits(run.City.Land, shape).Any()));
                run = run.Continue(lib);
            }
            Assert.True(run.City.Wins == 5 || run.City.Losses == 3);
            Assert.InRange(run.History.Length, 3, 7);
        }
    }

    [Theory]
    [InlineData("watch", 1)]
    [InlineData("cannon", 1)]
    [InlineData("mortar", 4)]
    [InlineData("bolt", 3)]
    [InlineData("poison", 1)]
    [InlineData("frost", 1)]
    public void TowerTargetingAndStatusesApplyToEnemiesOnly(string key, int damaged)
    {
        var p = Setup(new Item(1, key, 5, new(3, 3)));
        var b = new Battle(p, Empty);
        var front = b.Troops[0];
        front.Clear();
        for (int i = 0; i < 4; i++) front.Add(new(1, 0, i % 3, b.Length(0) - 240 - i * 35, null));
        var victims = front.ToArray();
        if (key == "cannon") victims[2].Hp = 40;
        b.Step();
        Assert.Equal(damaged, victims.Count(u => u.Hp < u.Max));
        if (key == "cannon") Assert.Equal(8, victims[2].Hp);
        if (key == "poison") Assert.Equal(31, victims[0].Poison);
        if (key == "frost") Assert.Equal(21, victims[0].Slow);
        Assert.All(b.Troops[1], u => Assert.Equal(u.Max, u.Hp));
    }

    [Fact]
    public void EquipmentEffectsTransferAndSameTypeStackingIsBounded()
    {
        var p = Setup(new(1, "range", 10, new(2, 4)), new(2, "rack", 5, new(2, 3)), new(3, "rack", 5, new(3, 3)),
            new(4, "rack", 5, new(4, 3)), new(5, "fire", 4), new(6, "watch", 6, new(5, 4)));
        var q = p.Attach(5, 1).Require();
        var archer = new Layout(q).Sites[1];
        Assert.Equal(12, archer.Hit);
        Assert.True(archer.Burn);
        var after = new Layout(q.Attach(5, 6).Require());
        Assert.False(after.Sites[1].Burn);
        Assert.True(after.Sites[6].Burn);
        Assert.Equal(12, new Layout(p.Store(2).Require()).Sites[1].Hit);
        Assert.Equal(10, new Layout(p.Store(2).Require().Store(3).Require()).Sites[1].Hit);
    }

    [Fact]
    public void DrawingASetupFromDiskDoesNotDependOnLibraryChanges()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var lib = new Library(new DirectorySnapshotStore(path), Path.Combine(G07TestSupport.RepoRoot, Library.Pack));
            var slot = new Checkpoint(new DirectoryRunSaveStore(path), lib);
            var run = Campaign.Start(17, "player", lib);
            slot.Save(run);
            var offline = new Library(new DirectorySnapshotStore(path));
            var restored = new Checkpoint(new DirectoryRunSaveStore(path), offline).Load()!;
            Assert.Equal(JsonSerializer.Serialize(run), JsonSerializer.Serialize(restored));
            slot.Save(restored.Commit());
            var reopened = new Library(new DirectorySnapshotStore(path));
            Assert.Equal("player", Assert.Single(reopened.Entries).Source);
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
    }
}
