using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using BackpackClash.Simulation.Rng;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Race = BackpackClash.Simulation.PrototypeA.Race;
using static BackpackClash.Simulation.Kingdoms.Category;

namespace BackpackClash.Simulation.Kingdoms;

public static class Shapes
{
    static readonly ConcurrentDictionary<(string, int), Cell[]> Cache = new();
    public static readonly Cell[] Steps = [new(1, 0), new(0, 1), new(-1, 0), new(0, -1)];
    public static Cell[] Tiles(string shape, int turn = 0) => Cache.GetOrAdd((shape, turn), key =>
    {
        var cells = key.Item1.Split('/').SelectMany((row, y) => row.Select((c, x) => (c, x, y)))
            .Where(p => p.c == 'x').Select(p => new Cell(p.x, p.y)).ToArray();
        for (int i = 0; i < key.Item2; i++)
        {
            int bottom = cells.Max(p => p.Y);
            cells = cells.Select(p => new Cell(bottom - p.Y, p.X)).ToArray();
        }
        return cells.OrderBy(p => p.Y).ThenBy(p => p.X).ToArray();
    });
    public static Cell Shift(this Cell p, Cell d, int n = 1) => new(p.X + d.X * n, p.Y + d.Y * n);
    public static Cell[] At(string shape, int turn, Cell pos) => Tiles(shape, turn).Select(p => p.Shift(pos)).ToArray();
    public static bool Touches(this Cell p, HashSet<Cell> cells) => Steps.Any(d => cells.Contains(p.Shift(d)));
}

public record Piece(int Id, string Key, Pattern Word, int Value, int Paid, Cell? Pos = null, int Turn = 0,
    int Host = 0, int Lane = 1, int Level = 0)
{
    [JsonIgnore] public Definition Def => Catalogue.All[Key];
    [JsonIgnore] public Cell[] Cells => Pos is { } p ? Shapes.At(Def.Shape, Turn, p) : [];
    [JsonIgnore] public int Sell => Paid * 3 / 5;
    [JsonIgnore] public string Trait => Def.Kind == Overlay ? Def.Fits : $"{Word} +{Value}%";
    public int Slots(Chief leader) => (Def.Crafted || Def.Rarity == 3 || Level >= 2 ? 2 : 1) + (leader == Chief.Alchemist ? 1 : 0);
}
public record Offer(Piece Item, bool Free = false, bool Pin = false);
public record Post(int Id, int Copy, int Lane, int Column, int Row)
{
    [JsonIgnore] public int X => 4 + Column * 4;
    [JsonIgnore] public int Y => (Row - 1) * 4;
    public static bool Inside(Definition d, int column, int row) =>
        column is >= 0 and < 4 && row is >= 0 and < 3 && (d.Role is "wall" or "gate" || d.Id is "ice" or "spikes" ? row == 1 : row != 1);
}

public sealed class Plan
{
    public uint Seed { get; init; }
    public Race Race { get; init; }
    public Chief Leader { get; init; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int Gold { get; set; }
    public int Rolls { get; set; }
    public int Next { get; set; } = 1;
    public int Fallback { get; set; } = -1;
    public HashSet<Cell> Land { get; set; } = [];
    public List<Piece> Items { get; set; } = [];
    public List<Post> Posts { get; set; } = [];
    public List<Offer> Shop { get; set; } = [];
    public List<string[]> Expansions { get; set; } = [];
    [JsonIgnore] public int Round => Wins + Losses + 1;
    [JsonIgnore] public bool Over => Wins >= 5 || Losses >= 3;
    [JsonIgnore] public IEnumerable<Piece> Active => Items.Where(i => i.Pos != null);
    [JsonIgnore] public IEnumerable<Piece> Reserve => Items.Where(i => i.Pos == null && i.Host == 0);
    public IEnumerable<Piece> Gear(int id) => Items.Where(i => i.Host == id);
    public Piece? Find(int id) => Items.Find(i => i.Id == id);
    public void Replace(Piece item) => Items[Items.FindIndex(i => i.Id == item.Id)] = item;
    public Mulberry32Rng Stream(string name) => new Mulberry32Rng(Mulberry32Rng.FormatSeed(Seed)).Derive($"kingdoms:{name}:{Round}");
    public Plan Copy()
    {
        var p = (Plan)MemberwiseClone();
        p.Land = [.. Land]; p.Items = [.. Items]; p.Posts = [.. Posts]; p.Shop = [.. Shop]; p.Expansions = [.. Expansions];
        return p;
    }
    public static Plan Start(uint seed, Race race, Chief chief)
    {
        var p = new Plan { Seed = seed, Race = race, Leader = chief, Gold = Market.Budget };
        for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++)
                if (chief != Chief.Merchant || y != 4 || x == 0) p.Land.Add(new(x, y));
        Cell[] anchors = [new(0, 0), new(3, 0), new(0, 2), new(3, 2)];
        for (int i = 0; i < 4; i++)
        {
            var key = Catalogue.Kits[(int)race][i];
            int price = Catalogue.All[key].Price;
            p.Items.Add(Market.Make(p, key, price, $"kit{i}") with { Pos = anchors[i] });
            p.Gold -= price;
        }
        p.Posts.Add(new(4, 0, 0, 2, 0));
        Market.Refresh(p);
        return p;
    }
    public bool Fits(Cell[] cells, int skip = 0) => cells.All(Land.Contains) && !Active.Any(i => i.Id != skip && i.Cells.Any(cells.Contains));
}

public static class Market
{
    public const int Budget = 110, Stipend = 42, Reroll = 5;
    public static readonly Category[] Mix = [Army, Army, Army, Defense, Defense, Economy, Support, Support, Overlay, Overlay];
    public static readonly string[] Small = ["xxxx", Catalogue.Box, "xx./.xx/..x", "x../xxx/x..", Catalogue.Cross, Catalogue.L, Catalogue.T];
    public static readonly string[] Large = ["xxxxxx", Catalogue.Big, "xx./.xx/..x/.xx", "x../xxx/x.x/x..", "..x../xxxxx/..x..", "x./x./x./x./xx", "xxxx/.xx."];
    public static int Price(Definition d, Chief chief) => (int)Math.Ceiling(d.Price * (chief switch
    {
        Chief.Architect when d.Kind != Overlay => 1.15m,
        Chief.General when d.Kind == Defense => 1.25m,
        Chief.Alchemist when d.Kind == Overlay => 1.4m,
        _ => 1m
    }));
    public static Piece Make(Plan p, string key, int price, string label)
    {
        var d = Catalogue.All[key];
        var rng = p.Stream("keyword:" + label);
        var options = Spatial.Words(d);
        var word = options[rng.NextUint32() % options.Length];
        return new(p.Next++, key, word, d.Kind == Overlay ? 0 : Spatial.Base(word) + (int)(rng.NextUint32() % 4), price);
    }
    public static void Refresh(Plan p, bool reroll = false)
    {
        if (!reroll) p.Rolls = 0;
        var held = p.Shop.Where(o => o.Pin || reroll && o.Free).ToList();
        p.Shop = held;
        void Deal(bool free, int count)
        {
            var rng = p.Stream(free ? "gift" : "shop" + p.Rolls);
            var needed = new Queue<Category>(new[] { Army, Economy, Defense, Support, Overlay }
                .Where(k => !held.Any(o => o.Free == free && o.Item.Def.Kind == k)));
            for (int i = held.Count(o => o.Free == free); i < count; i++)
            {
                var kind = needed.Count > 0 && (!free || i == 0) ? needed.Dequeue() : Mix[rng.NextUint32() % Mix.Length];
                var pool = Catalogue.Pools[kind];
                var d = pool[rng.NextUint32() % pool.Length];
                var piece = Make(p, d.Id, free ? 0 : Price(d, p.Leader), free ? "gift" + i : $"paid{p.Rolls}.{i}");
                p.Shop.Add(new(piece, free));
            }
        }
        if (!reroll) Deal(true, 4);
        Deal(false, p.Race == Race.Humans ? 9 : 8);
    }
    public static void Expand(Plan p)
    {
        var rng = p.Stream("land");
        var source = p.Leader == Chief.Architect ? Large : Small;
        p.Expansions.Add(source.OrderBy(_ => rng.NextUint32()).Take(p.Race == Race.Humans ? 4 : 3).ToArray());
    }
}

public enum Op { Move, Store, Buy, Sell, Equip, Pin, Roll, Expand, Craft, Improve, Assign, All, Fallback, Deploy, Recall }
public record Edit(Op Action, int Id = 0, int Other = 0, Cell Pos = default, int Turn = 0, int Lane = 0);
public record Preview(Plan? Next, string Message)
{
    public Plan Require() => Next ?? throw new InvalidOperationException(Message);
}

/// <summary>Copy on edit. The same transaction is used for preview, undo boundaries, bots and play.</summary>
public static class Planning
{
    public static Preview Try(Plan before, Edit e)
    {
        if (before.Over) return new(null, "Run complete");
        var p = before.Copy();
        string? error = Apply(p, e);
        if (error != null) return new(null, error);
        if (p.Posts.Count > 0 && e.Action is not (Op.Deploy or Op.Recall or Op.Pin or Op.Buy or Op.Roll or Op.Fallback))
        {
            var stats = Spatial.Resolve(p);
            p.Posts.RemoveAll(d => !stats.Sites.TryGetValue(d.Id, out var s) || d.Copy >= s.Copies);
        }
        return new(p, "");
    }
    static string? Apply(Plan p, Edit e)
    {
        if (e.Turn is < 0 or > 3 || e.Lane is < 0 or > 2) return "Invalid direction or lane";
        var a = p.Find(e.Id);
        var b = p.Find(e.Other);
        var offer = p.Shop.Find(o => o.Item.Id == e.Id);
        void Release(int id)
        {
            foreach (var gear in p.Gear(id).ToArray()) p.Replace(gear with { Host = 0 });
            p.Posts.RemoveAll(d => d.Id == id);
        }
        switch (e.Action)
        {
            case Op.Roll:
                if (p.Gold < Market.Reroll) return "Need 5 gold";
                p.Gold -= Market.Reroll; p.Rolls++; Market.Refresh(p, true); return null;
            case Op.Pin:
                if (offer == null || offer.Free) return "Only paid offers can be pinned";
                p.Shop[p.Shop.IndexOf(offer)] = offer with { Pin = !offer.Pin }; return null;
            case Op.Buy:
                if (offer == null || offer.Item.Paid > p.Gold) return "Offer unavailable or too expensive";
                p.Gold -= offer.Item.Paid;
                int lane = Enumerable.Range(0, 3).OrderBy(l => p.Items.Count(i => i.Def.Kind == Army && i.Lane == l)).First();
                p.Items.Add(offer.Item with { Lane = lane });
                p.Shop.RemoveAll(o => o == offer || offer.Free && o.Free); return null;
            case Op.Expand:
                if (p.Expansions.Count == 0 || e.Id < 0 || e.Id >= p.Expansions[0].Length) return "Choose a piece";
                var extra = Shapes.At(p.Expansions[0][e.Id], e.Turn, e.Pos);
                if (extra.Any(p.Land.Contains) || !extra.Any(c => c.Touches(p.Land))) return "Touch an edge without overlapping";
                p.Land.UnionWith(extra); p.Expansions.RemoveAt(0); return null;
            case Op.All:
                int index = 0;
                foreach (var unit in p.Items.Where(i => i.Def.Kind == Army).ToArray())
                    p.Replace(unit with { Lane = e.Other == 1 ? index++ % 3 : e.Lane });
                return null;
            case Op.Fallback: p.Fallback = e.Other == 1 ? -1 : e.Lane; return null;
        }
        if (a == null) return "Select an owned item";
        switch (e.Action)
        {
            case Op.Move:
                if (a.Def.Kind == Overlay) return "Place on a compatible site";
                var moved = a with { Pos = e.Pos, Turn = e.Turn };
                if (!p.Fits(moved.Cells, a.Id)) return "Needs free unlocked cells";
                p.Replace(moved); break;
            case Op.Store: p.Replace(a with { Host = 0, Pos = null }); break;
            case Op.Sell: Release(a.Id); p.Items.Remove(a); p.Gold += a.Sell; break;
            case Op.Equip:
                if (b == null || !Spatial.Accepts(b, a.Def)) return "Incompatible sockets";
                if (p.Gear(b.Id).Count() >= b.Slots(p.Leader)) return "All sockets occupied";
                if (p.Gear(b.Id).Any(i => i.Key == a.Key)) return "Already equipped";
                p.Replace(a with { Host = b.Id }); break;
            case Op.Craft:
            case Op.Improve:
                if (b == null || a == b || a.Def.Kind == Overlay || b.Def.Kind == Overlay) return "Choose two different physical items";
                Piece result;
                if (e.Action == Op.Craft)
                {
                    var r = Catalogue.Recipes.Find(r => r.Primary == a.Key && r.Other == b.Key);
                    if (r == null) return "No recipe";
                    result = a with { Key = r.Result, Paid = a.Paid + b.Paid };
                }
                else
                {
                    if (p.Race == Race.Humans || a.Level >= 2) return "Maximum improvement";
                    if (p.Race == Race.Orks && (b.Def.Price < 12 || a.Def.Kind != b.Def.Kind && b.Def.Kind != Economy))
                        return "Sacrifice a 12g+ site of same type or economy";
                    if (p.Race == Race.Dwarves && a.Key != b.Key) return "Fuse identical sites";
                    result = a with { Level = a.Level + 1 };
                }
                Release(b.Id); p.Items.Remove(b);
                if (result.Key != a.Key) p.Posts.RemoveAll(d => d.Id == a.Id);
                if (!p.Fits(result.Cells, a.Id)) result = result with { Pos = null };
                p.Replace(result);
                foreach (var gear in p.Gear(a.Id).Where(g => !Spatial.Accepts(result, g.Def)).ToArray()) p.Replace(gear with { Host = 0 });
                break;
            case Op.Assign:
                if (a.Def.Kind != Army) return "Choose a troop site";
                p.Replace(a with { Lane = e.Lane }); break;
            case Op.Recall: p.Posts.RemoveAll(d => d.Id == a.Id && d.Copy == e.Other); break;
            case Op.Deploy:
                if (a.Def.Kind != Defense || a.Pos == null || e.Other < 0 || e.Other >= Spatial.Resolve(p).Sites[a.Id].Copies)
                    return "No deployment available";
                if (!Post.Inside(a.Def, e.Pos.X, e.Pos.Y)) return "Barriers and traps use the road. Towers use the banks.";
                p.Posts.RemoveAll(d => d.Id == a.Id && d.Copy == e.Other);
                if (p.Posts.Any(d => d.Lane == e.Lane && d.Column == e.Pos.X && d.Row == e.Pos.Y)) return "Position occupied";
                p.Posts.Add(new(a.Id, e.Other, e.Lane, e.Pos.X, e.Pos.Y)); break;
            default: return "Unknown edit";
        }
        return null;
    }
}
