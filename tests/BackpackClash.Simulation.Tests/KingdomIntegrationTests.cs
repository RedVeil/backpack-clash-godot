using BackpackClash.Simulation.Kingdoms;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using Race = BackpackClash.Simulation.PrototypeA.Race;

namespace BackpackClash.Simulation.Tests;

public class KingdomIntegrationTests
{
    [Fact]
    public void FilesSurviveProcessBoundariesAndRejectMalformedOccurrences()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            Archive Open() => new(new DirectorySnapshotStore(path));
            var index = Open();
            var store = new Checkpoint(new DirectoryRunSaveStore(path), index);
            var p = Plan.Start(42, Race.Orks, Chief.Architect);
            var foe = Snapshot5.Freeze(Plan.Start(43, Race.Dwarves, Chief.Merchant), "first1");
            var run = new Campaign("player", p, []).Commit(foe);
            store.Write(run);
            var battle = run.Recover(); battle.Finish();
            var settled = run.Settle(battle);
            store.Write(settled);
            File.WriteAllText(Path.Combine(path, "active-run.json"), "broken");
            File.WriteAllText(Path.Combine(path, "v1", "record-broken.json"), "{}");
            var restarted = Open();
            Assert.Single(restarted.Errors);
            var load = new Checkpoint(new DirectoryRunSaveStore(path), restarted).Load()!;
            Assert.Single(load.History);
            Assert.Equal(settled.City.Gold, load.City.Gold);
            Assert.Equal(run.Source, Assert.Single(Open().Entries).Source);
            Assert.Equal("player", restarted.Select(p, "future", []).Source);
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
    }

    [Fact]
    public void EveryOverlayHasACompatibleHostAndAStableIdentity()
    {
        foreach (var gear in Catalogue.All.Values.Where(d => d.Kind == Category.Overlay))
        {
            var p = Plan.Start(91, Race.Humans, Chief.Alchemist);
            p.Items.Clear(); p.Posts.Clear();
            var token = Kingdoms.Market.Make(p, gear.Id, gear.Price, "gear");
            var item = Catalogue.All.Values.Where(d => d.Kind != Category.Overlay)
                .Select(d => new Piece(p.Next, d.Id, Pattern.Forward, 16, d.Price, new(0, 0)))
                .First(i => Spatial.Accepts(i, gear));
            p.Next++; p.Items.AddRange([token, item]);
            var equipped = Planning.Try(p, new(Op.Equip, token.Id, item.Id)).Require();
            var actual = Spatial.Resolve(equipped).Sites[item.Id];
            Assert.Contains(gear.Id, actual.Gear);
            Snapshot5.ValidatePlan(equipped);
            var detached = Planning.Try(equipped, new(Op.Store, token.Id)).Require();
            Assert.Equal(token, detached.Find(token.Id));
            Assert.Empty(Spatial.Resolve(detached).Sites[item.Id].Gear);
        }
    }

    [Fact]
    public void EveryDefinitionHasConnectedCellsAndLegalHomes()
    {
        foreach (var def in Catalogue.All.Values.Where(d => d.Kind != Category.Overlay))
            for (int turn = 0; turn < 4; turn++)
            {
                var footprint = Shapes.Tiles(def.Shape, turn);
                var seen = footprint.Take(1).ToHashSet();
                for (int j = 0; j < footprint.Length; j++)
                    foreach (var c in footprint) if (c.Touches(seen)) seen.Add(c);
                Assert.Equal(footprint.Length, seen.Count);
                var plan = Plan.Start(18, Race.Dwarves, Chief.Perfectionist);
                plan.Items.Clear(); plan.Posts.Clear();
                var item = Kingdoms.Market.Make(plan, def.Id, 0, "item");
                plan.Items.Add(item);
                plan = Planning.Try(plan, new(Op.Move, item.Id, Turn: turn)).Require();
                Snapshot5.ValidatePlan(plan);
                var site = Spatial.Resolve(plan).Sites[item.Id];
                Assert.True(site.Strength > 0);
                if (def.Kind == Category.Defense)
                    Assert.Contains(Enumerable.Range(0, 3), row => Post.Inside(def, 0, row));
            }
    }

    [Fact]
    public void RemovingExtraCapacityRecallsOnlyInvalidCopies()
    {
        var p = Plan.Start(17, Race.Orks, Chief.Merchant);
        var token = Kingdoms.Market.Make(p, "extra", 20, "upgrade");
        p.Items.Add(token);
        p = Planning.Try(p, new(Op.Equip, token.Id, 4)).Require();
        p = Planning.Try(p, new(Op.Deploy, 4, 1, new(1, 2))).Require();
        Assert.Equal(2, p.Posts.Count);
        p = Planning.Try(p, new(Op.Store, token.Id)).Require();
        Assert.Equal(0, Assert.Single(p.Posts).Copy);
    }

    [Fact]
    public void SettlementIncludesNoOutcomeOrTimeBonus()
    {
        var p = Plan.Start(100, Race.Humans, Chief.General);
        var idle = p.Copy();
        idle.Items.RemoveAll(i => i.Def.Kind == Category.Army);
        var opponent = idle.Copy();
        opponent.Items.Clear(); opponent.Posts.Clear();
        int Income(Plan board, out int outcome)
        {
            var run = new Campaign("city01", board, []).Commit(Snapshot5.Freeze(opponent, "city02"));
            var b = run.Recover();
            outcome = b.Finish().Outcome;
            return run.Settle(b).History[0].Income;
        }
        Assert.Equal(Income(p, out int won) - Spatial.Resolve(p).Gold, Income(idle, out int tied) - Spatial.Resolve(idle).Gold);
        Assert.Equal(1, won); Assert.Equal(0, tied);
    }
}
