using System.Text.Json;
using BackpackClash.Simulation.Kingdoms;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Xunit;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Race = BackpackClash.Simulation.PrototypeA.Race;
using static BackpackClash.Simulation.Kingdoms.Category;
using static BackpackClash.Simulation.Kingdoms.Pattern;

namespace BackpackClash.Simulation.Tests;

public class KingdomTests
{
    static Plan Start(Race race = Race.Humans, Chief c = Chief.General, uint seed = 42) => Plan.Start(seed, race, c);
    static Plan EmptyBoard(Chief c = Chief.Alchemist)
    {
        var p = Start(c: c);
        p.Items.Clear(); p.Posts.Clear(); return p;
    }
    static int Add(Plan p, string key, int x = -1, int y = 0, Pattern word = Socket, int turn = 0)
    {
        var a = Kingdoms.Market.Make(p, key, Catalogue.All[key].Price, "test" + p.Next);
        p.Items.Add(a with { Pos = x < 0 ? null : new Cell(x, y), Word = word, Value = a.Def.Kind == Overlay ? 0 : Spatial.Base(word), Turn = turn });
        return a.Id;
    }
    static Plan Edit(Plan p, Op op, int id = 0, int other = 0, int x = 0, int y = 0, int turn = 0, int lane = 0) =>
        Planning.Try(p, new(op, id, other, new(x, y), turn, lane)).Require();
    static Site Site(Plan p, int id) => Spatial.Resolve(p).Sites[id];
    [Fact]
    public void StartsAndSharedPool()
    {
        foreach (var c in Enum.GetValues<Chief>())
            foreach (var race in Enum.GetValues<Race>())
            {
                var p = Start(race, c);
                Snapshot5.ValidatePlan(p);
                Assert.Equal(4, p.Active.Count());
                Assert.Equal(c == Chief.Merchant ? 21 : 25, p.Land.Count);
                Assert.Equal(4, p.Shop.Count(o => o.Free));
                Assert.Equal(race == Race.Humans ? 9 : 8, p.Shop.Count(o => !o.Free));
                Assert.Equal(Start().Shop.Take(12).Select(o => o.Item.Key), p.Shop.Take(12).Select(o => o.Item.Key));
                Assert.Equal(1, Spatial.Resolve(p).Supply);
                Assert.Single(Spatial.Resolve(p).Troops);
                Assert.Single(p.Posts);
            }
        Assert.Equal(107, Catalogue.All.Count);
        Assert.Equal(20, Catalogue.Recipes.Count);
        Assert.All(Catalogue.All.Values.Where(d => !d.Crafted), d => Assert.Contains(d, Catalogue.Pools[d.Kind]));
    }
    [Theory]
    [InlineData("x./x./xx")]
    [InlineData(".xx/xx.")]
    [InlineData("xxx/.x.")]
    public void QuarterTurnsAndIrregularPlacement(string shape)
    {
        Assert.Equal(Shapes.Tiles(shape), Shapes.Tiles(shape, 4));
        Assert.NotEqual(Shapes.Tiles(shape), Shapes.Tiles(shape, 1));
        var p = EmptyBoard();
        p.Land.Remove(new(1, 0)); p.Land.Remove(new(1, 1));
        int a = Add(p, "shield");
        p = Edit(p, Op.Move, a);
        Assert.Equal(4, p.Find(a)!.Cells.Length);
        Assert.Null(Planning.Try(p, new(Op.Move, a, Pos: new(0, 0), Turn: 1)).Next);
        int b = Add(p, "post");
        Assert.Null(Planning.Try(p, new(Op.Move, b)).Next);
        var moved = Edit(p, Op.Move, a, x: 2, y: 2, turn: 1);
        Assert.Equal(p.Gold, moved.Gold);
        Assert.Equal(new Cell(0, 0), p.Find(a)!.Pos);
        Assert.Equal(1, moved.Find(a)!.Turn);
    }
    [Fact]
    public void OffersPinsAndUndoHaveOneOwner()
    {
        var p = Start(); var offer = p.Shop.First(o => !o.Free);
        var pinned = Edit(p, Op.Pin, offer.Item.Id);
        var rolled = Edit(pinned, Op.Roll);
        Assert.Equal(JsonSerializer.Serialize(rolled), JsonSerializer.Serialize(Edit(pinned, Op.Roll)));
        Assert.Contains(rolled.Shop, o => o.Pin && o.Item == offer.Item);
        Assert.Equal(p.Shop.Where(o => o.Free), rolled.Shop.Where(o => o.Free));
        Assert.Equal(p.Gold - 5, rolled.Gold);
        var bought = Edit(rolled, Op.Buy, offer.Item.Id);
        Assert.Null(Planning.Try(bought, new(Op.Buy, offer.Item.Id)).Next);
        Assert.Equal(offer.Item.Word, bought.Find(offer.Item.Id)!.Word);
        var sold = Edit(bought, Op.Sell, offer.Item.Id);
        Assert.True(sold.Gold < rolled.Gold);
        var gift = p.Shop[0].Item;
        Assert.Equal(p.Gold, Edit(Edit(p, Op.Buy, gift.Id), Op.Sell, gift.Id).Gold);
        Assert.DoesNotContain(Edit(p, Op.Buy, gift.Id).Shop, o => o.Free);
        Assert.Equal(4, p.Items.Count);
    }
    [Fact]
    public void ExpansionsStayConnectedAndCanBeDeferred()
    {
        foreach (var leader in new[] { Chief.General, Chief.Architect })
        {
            var p = Start(c: leader);
            Kingdoms.Market.Expand(p); Kingdoms.Market.Expand(p);
            Assert.Equal(4, p.Expansions[0].Distinct().Count());
            Assert.Null(Planning.Try(p, new(Op.Expand, 0, Pos: new(9, 8))).Next);
            Assert.Null(Planning.Try(p, new(Op.Expand, 0)).Next);
            for (int i = 0; i < 4; i++)
            {
                var next = Edit(p, Op.Expand, i, x: 5, turn: 1);
                Assert.Single(next.Expansions);
                Assert.Equal(25 + Shapes.Tiles(p.Expansions[0][i]).Length, next.Land.Count);
            }
        }
        for (int i = 0; i < Kingdoms.Market.Small.Length; i++)
            Assert.Equal(Shapes.Tiles(Kingdoms.Market.Small[i]).Length + 2, Shapes.Tiles(Kingdoms.Market.Large[i]).Length);
    }
    [Theory]
    [InlineData(Adjacent, 1)]
    [InlineData(Diagonal, 2)]
    [InlineData(Filled, 2)]
    [InlineData(Empty, 2)]
    [InlineData(Row, 1)]
    [InlineData(Column, 0)]
    [InlineData(Corner, 1)]
    [InlineData(Boundary, 1)]
    [InlineData(Alone, 0)]
    [InlineData(Ray, 1)]
    [InlineData(Forward, 1)]
    [InlineData(TwoAhead, 1)]
    public void CountsArePerItemExceptExplicitCells(Pattern pattern, int expected)
    {
        var p = EmptyBoard();
        int a = Add(p, "barracks", 0, 0, pattern);
        Add(p, "clan", 2, 0);
        Add(p, "post", 2, 2);
        Assert.Equal(expected, Site(p, a).Count);
        Assert.DoesNotContain(a, Site(p, a).Neighbors);
    }
    [Fact]
    public void DirectionReflectionAreaAndContributions()
    {
        var p = EmptyBoard();
        int west = Add(p, "barracks", 0, 0), east = Add(p, "watch", 3, 1), rack = Add(p, "smith", 2, 1, Adjacent, 1);
        Assert.Empty(Site(p, rack).Targets);
        p = Edit(p, Op.Move, rack, x: 2, y: 1, turn: 1);
        int mirror = Add(p, "mirror"), mag = Add(p, "mag");
        p = Edit(Edit(p, Op.Equip, mirror, rack), Op.Equip, mag, rack);
        Assert.True(Site(p, rack).Field.Count > 2);
        var q = EmptyBoard();
        int a = Add(q, "barracks", 0, 0), b = Add(q, "smith", 2, 0, Adjacent), c = Add(q, "post", 4, 0);
        int g = Add(q, "mirror");
        Assert.DoesNotContain(a, Site(q, b).Targets);
        q = Edit(q, Op.Equip, g, b);
        Assert.Contains(a, Site(q, b).Targets);
        Assert.True(Site(q, a).Armor > 8);
        Assert.Equal(8, Site(Edit(q, Op.Store, b), a).Armor);
        Assert.Equal(c, q.Find(c)!.Id);
        Assert.NotEqual(west, east);
    }
    [Fact]
    public void BoostsAreBoundedAndIndependentOfListOrder()
    {
        var p = EmptyBoard();
        int a = Add(p, "spire", 0, 0, Around), b = Add(p, "spire", 2, 2, Around);
        int c = Add(p, "barracks", 3, 0, Around);
        var read = Spatial.Resolve(p);
        Assert.Contains(b, read.Sites[a].Targets);
        Assert.Contains(a, read.Sites[b].Targets);
        Assert.True(read.Sites[c].Get(Bonus.Boost) > 0);
        p.Items.Reverse();
        Assert.Equal(read.Sites[c].Rate, Site(p, c).Rate);
        Assert.InRange(Site(p, c).Rate, 2, 8);
        Assert.InRange(Site(p, a).Strength, 1, 2.2);
    }
    [Fact]
    public void AllRecipesAreAtomicAndPreservePrimaryRoll()
    {
        foreach (var r in Catalogue.Recipes)
        {
            var p = EmptyBoard();
            int a = Add(p, r.Primary, 0, 0, Adjacent), b = Add(p, r.Other), gear = Add(p, "coin"), second = Add(p, "coin");
            p = Edit(Edit(p, Op.Equip, gear, a), Op.Equip, second, b);
            var result = Edit(p, Op.Craft, a, b);
            Assert.Equal(r.Result, result.Find(a)!.Key);
            Assert.Equal(Adjacent, result.Find(a)!.Word);
            Assert.Equal(a, result.Find(gear)!.Host);
            Assert.Equal(0, result.Find(second)!.Host);
            Assert.Null(result.Find(b));
            Assert.Null(Planning.Try(result, new(Op.Craft, a, b)).Next);
            Assert.NotNull(p.Find(b));
            Assert.True(result.Find(a)!.Sell < p.Find(a)!.Paid + p.Find(b)!.Paid);
            Snapshot5.ValidatePlan(result);
        }
    }
    [Fact]
    public void CraftingIntoReserveAndOwnership()
    {
        var p = Start();
        int a = Add(p, "spears"), b = Add(p, "shield"), g = Add(p, "blood"), h = Add(p, "plate");
        p = Edit(p, Op.Equip, g, 1);
        Assert.Null(Planning.Try(p, new(Op.Equip, h, 1)).Next);
        Assert.Null(Planning.Try(p, new(Op.Equip, g, 2)).Next);
        p = Edit(p, Op.Equip, g, a);
        Assert.Empty(p.Gear(1));
        p = Edit(Edit(p, Op.Equip, g, 1), Op.Store, 1);
        Assert.DoesNotContain(1, Spatial.Resolve(p).Sites.Keys);
        Assert.Equal(1, p.Find(g)!.Host);
        p = Edit(Edit(p, Op.Craft, 1, a), Op.Craft, 1, b);
        Assert.Equal("phalanx", p.Find(1)!.Key);
        Assert.Equal(1, p.Find(g)!.Host);
        Assert.Null(p.Find(1)!.Pos);
    }
    [Theory]
    [InlineData(Race.Dwarves)]
    [InlineData(Race.Orks)]
    public void ImprovementsHaveACapAndCannotRecycle(Race race)
    {
        var p = Start(race);
        var initial = Site(p, 1);
        for (int i = 0; i < 3; i++)
        {
            int b = Add(p, p.Find(1)!.Key);
            var command = new Edit(Op.Improve, 1, b);
            if (i == 2) { Assert.Null(Planning.Try(p, command).Next); break; }
            p = Planning.Try(p, command).Require();
            Assert.Null(Planning.Try(p, command).Next);
            Assert.Equal(initial.Item.Word, p.Find(1)!.Word);
        }
        Assert.True(Site(p, 1).Rate > initial.Rate);
        Assert.Equal(2, p.Find(1)!.Level);
    }
    [Fact]
    public void AllTradeoffsReachStatsOrPurchases()
    {
        var d = Catalogue.All;
        Assert.True(Kingdoms.Market.Price(d["watch"], Chief.General) > d["watch"].Price);
        Assert.True(Kingdoms.Market.Price(d["house"], Chief.Architect) > d["house"].Price);
        Assert.True(Kingdoms.Market.Price(d["plate"], Chief.Alchemist) > d["plate"].Price);
        Site Read(Chief chief, string key, Pattern word = Socket)
        {
            var p = EmptyBoard(chief);
            return Site(p, Add(p, key, 0, 0, word));
        }
        Assert.Equal(2.5, Read(Chief.General, "barracks").Rate);
        Assert.Equal(1.7, Read(Chief.Castellan, "barracks").Rate);
        Assert.True(Read(Chief.Castellan, "watch").Hit > Read(Chief.General, "watch").Hit);
        Assert.True(Read(Chief.Merchant, "house").Gold > Read(Chief.General, "house").Gold);
        Assert.True(Read(Chief.Perfectionist, "clan", Corner).Word > Read(Chief.General, "clan", Corner).Word);
        Assert.Equal(1.7, Read(Chief.Perfectionist, "barracks").Rate);
        Assert.Equal(2, Read(Chief.Alchemist, "clan").Item.Slots(Chief.Alchemist));
    }
    [Fact]
    public void ShortageAndLocalEfficiencyUseOneAuthoritativeRate()
    {
        var p = EmptyBoard();
        int a = Add(p, "barracks", 0, 0), b = Add(p, "barracks", 2, 0);
        Assert.Equal(.75, Spatial.Resolve(p).Supply);
        Assert.Equal(1.5, Site(p, b).Rate);
        Add(p, "kitchen", 1, 2);
        var battle = new Battle(p, EmptyBoard());
        Assert.Equal(2, Site(p, b).Rate);
        Assert.Equal(Site(p, a).Rate, battle.Stats[0].Sites[a].Rate);
    }
}
