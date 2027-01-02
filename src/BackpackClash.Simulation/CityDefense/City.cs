using System.Text.Json.Serialization;
using BackpackClash.Simulation.Rng;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Shapes = BackpackClash.Simulation.Kingdoms.Shapes;
using static BackpackClash.Simulation.CityDefense.Kind;

namespace BackpackClash.Simulation.CityDefense;

public record Item(int Id, string Key, int Paid, Cell? Pos = null, int Turn = 0, int Host = 0)
{
    [JsonIgnore] public Design Def => Book.ByKey[Key];
    [JsonIgnore] public Cell[] Cells => Pos is { } p ? Shapes.At(Def.Shape, Turn, p) : [];
    [JsonIgnore] public int Sell => Paid / 2;
}

public record Offer(Item Item, bool Free, bool Pin = false);
public record Edit(City? Next, string Error = "")
{
    public City Require() => Next ?? throw new InvalidOperationException(Error);
}

/// <summary>Each command returns a new preparation state. The same edit is used
/// for cursor previews, undo history, the planner and actual placement.</summary>
public record City(uint Seed)
{
    public int Wins { get; init; }
    public int Losses { get; init; }
    public int Gold { get; init; } = Book.Budget;
    public int Rolls { get; init; }
    public int Next { get; init; } = 1;
    public HashSet<Cell> Land { get; init; } = Terrain.Start();
    public Item[] Items { get; init; } = [];
    public Offer[] Shop { get; init; } = [];
    public string[] Expansion { get; init; } = [];
    [JsonIgnore] public int Round => Wins + Losses + 1;
    [JsonIgnore] public bool Over => Wins >= 5 || Losses >= 3;
    [JsonIgnore] public IEnumerable<Item> Active => Items.Where(i => i.Pos != null);
    [JsonIgnore] public IEnumerable<Item> Reserve => Items.Where(i => i.Pos == null && i.Host == 0);
    public Item? Find(int id) => Items.FirstOrDefault(i => i.Id == id);
    public Item? Gear(int id) => Items.FirstOrDefault(i => i.Host == id);
    public Item? At(Cell c) => Active.FirstOrDefault(i => i.Cells.Contains(c));
    public Mulberry32Rng Stream(string name) =>
        new Mulberry32Rng(Mulberry32Rng.FormatSeed(Seed)).Derive($"city6:{Round}:{name}");
    public static City Start(uint seed) => new City(seed)
    {
        Next = 6,
        Items = [new(1,"barracks",9,new(3,3)),new(2,"market",8,new(1,8)),new(3,"watch",6,new(5,4)),
                 new(4,"farm",6,new(3,9)),new(5,"range",10,new(3,8))]
    }.Refresh(true);

    City Refresh(bool newRound)
    {
        var rng = Stream($"shop:{Rolls}");
        List<Offer> shop = Shop.Where(o => o.Pin || !newRound && o.Free).ToList();
        int id = Next;
        void Draw(Kind kind, bool free)
        {
            var pool = Book.All.Where(d => d.Kind == kind && !shop.Any(o => o.Item.Key == d.Key)).ToArray();
            if (pool.Length == 0) pool = Book.All.Where(d => d.Kind == kind).ToArray();
            var d = pool[rng.NextUint32() % pool.Length];
            shop.Add(new(new(id++, d.Key, free ? 0 : d.Cost), free));
        }
        Kind[] mix = [Army, Tower, Economy, Support, Upgrade, Army, Tower, Support, Upgrade, Economy];
        if (newRound)
        {
            Draw(mix[rng.NextUint32() % 3], true);
            Draw(Support, true);
            Draw(Upgrade, true);
        }
        int count = shop.Count(o => !o.Free);
        for (int i = count; i < 6; i++) Draw(i < 5 ? mix[i] : mix[rng.NextUint32() % mix.Length], false);
        return this with { Next = id, Shop = [.. shop] };
    }

    public Edit Buy(int id)
    {
        var o = Shop.FirstOrDefault(o => o.Item.Id == id);
        if (o == null) return new(null, "Offer taken.");
        if (o.Item.Paid > Gold) return new(null, $"Need {o.Item.Paid - Gold} more gold.");
        return new(this with
        {
            Gold = Gold - o.Item.Paid,
            Items = [.. Items, o.Item],
            Shop = Shop.Where(x => x != o && !(o.Free && x.Free)).ToArray()
        });
    }

    public Edit Pin(int id) => Shop.Any(o => !o.Free && o.Item.Id == id)
        ? new(this with { Shop = Shop.Select(o => o.Item.Id == id ? o with { Pin = !o.Pin } : o).ToArray() })
        : new(null, "Only paid offers can be pinned.");

    public Edit Roll() => Gold < Book.Reroll ? new(null, "Need 3 gold to reroll.") :
        Shop.Count(o => o.Pin) == 6 ? new(null, "Unpin an offer first.") :
        new((this with { Gold = Gold - Book.Reroll, Rolls = Rolls + 1 }).Refresh(false));

    Edit Replace(Item item) => new(this with { Items = Items.Select(i => i.Id == item.Id ? item : i).ToArray() });
    public Edit Place(int id, Cell pos, int turn)
    {
        if (Find(id) is not { } i || i.Def.Kind == Upgrade || turn is < 0 or > 3) return new(null, "Select a building.");
        var moved = i with { Pos = pos, Turn = turn };
        var cells = moved.Cells;
        if (!cells.All(Land.Contains)) return new(null, "Build only on your raised plots.");
        if (Active.Any(x => x.Id != id && x.Cells.Any(cells.Contains))) return new(null, "That plot is occupied.");
        return Replace(moved);
    }
    public Edit Store(int id) => Find(id) is { } i ? Replace(i with { Pos = null, Host = 0 }) : new(null, "No item.");
    public Edit Sell(int id) => Find(id) is { } i ? new(this with
    {
        Gold = Gold + i.Sell,
        Items = Items.Where(x => x != i).Select(x => x.Host == id ? x with { Host = 0 } : x).ToArray()
    })
        : new(null, "No item.");
    public Edit Attach(int id, int host)
    {
        if (Find(id) is not { } gear || Find(host) is not { Pos: not null } target || !gear.Def.Fits(target.Def))
            return new(null, "Drop onto a compatible highlighted building.");
        var p = Gear(host) is { } old ? Store(old.Id).Require() : this;
        return p.Replace(gear with { Host = host });
    }
    public Edit Expand(string shape, Cell pos, int turn)
    {
        if (!Expansion.Contains(shape) || turn is < 0 or > 3) return new(null, "Choose a terrain piece.");
        string? error = Terrain.Check(Land, Shapes.At(shape, turn, pos), out var land);
        return error != null ? new(null, error) : new(this with { Land = land, Expansion = [] });
    }
    internal City Advance(int outcome, int purse)
    {
        var p = outcome == 1 ? this with { Wins = Wins + 1 } : this with { Losses = Losses + 1 };
        if (p.Over) return p;
        var rng = p.Stream("land");
        var shapes = Terrain.Pieces.OrderBy(_ => rng.NextUint32()).Where(s => Terrain.Fits(Land, s).Any()).Take(3).ToArray();
        return (p with { Gold = Gold + Book.Stipend + purse, Expansion = shapes }).Refresh(true);
    }
}
