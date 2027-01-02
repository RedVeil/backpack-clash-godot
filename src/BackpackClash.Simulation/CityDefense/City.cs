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

public enum Shelf { Buildings, Upgrades }
public record Offer(Item Item, int Slot, bool Pin = false)
{
    [JsonIgnore] public Shelf Category => Item.Def.Kind == Kind.Upgrade ? Shelf.Upgrades : Shelf.Buildings;
}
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
    public int BuildingRolls { get; init; }
    public int UpgradeRolls { get; init; }
    // Disjoint IDs keep even interleaved redraws identical.
    public int NextUpgrade { get; init; } = 2;
    public int Next { get; init; } = 1;
    public Opening Starting { get; init; } = Opening.Default;
    public bool Locked { get; init; }
    [JsonIgnore] public bool CanDesign => Round == 1 && !Locked;
    public HashSet<Cell> Land { get; init; } = Opening.Default.Plots();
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
        new Mulberry32Rng(Mulberry32Rng.FormatSeed(Seed)).Derive($"city62:{Round}:{name}");
    public static City Start(uint seed) => new City(seed).Refresh(Shelf.Buildings).Refresh(Shelf.Upgrades);

    public Edit Design(Opening opening)
    {
        if (!CanDesign) return new(null, "The starting layout is locked after deployment.");
        if (Terrain.ValidateOpening(opening, out var land) is { } error) return new(null, error);
        return new(this with
        {
            Starting = opening, Land = land,
            Items = Items.Select(item => Starting.Carry(item, opening)).ToArray()
        });
    }

    public static int Capacity(Shelf shelf) => shelf == Shelf.Buildings ? 6 : 4;
    public static int Price(Shelf shelf) => shelf == Shelf.Buildings ? Book.BuildingRoll : Book.UpgradeRoll;
    public IEnumerable<Offer> Offers(Shelf shelf) => Shop.Where(o => o.Category == shelf);
    City Refresh(Shelf shelf)
    {
        bool gear = shelf == Shelf.Upgrades;
        int rolls = gear ? UpgradeRolls : BuildingRolls;
        int id = gear ? NextUpgrade : Next;
        var rng = Stream($"{shelf}:{rolls}");
        List<Offer> stock = Offers(shelf).Where(o => o.Pin).ToList();
        bool opening = Round == 1 && rolls == 0;
        Kind[] mix = [Army, Tower, Economy, Support];
        for (int slot = 0; slot < Capacity(shelf); slot++)
        {
            if (stock.Any(o => o.Slot == slot)) continue;
            var available = Book.All.Where(d => (d.Kind == Upgrade) == gear && stock.All(o => o.Item.Key != d.Key));
            if (!gear && stock.Count < mix.Length)
            {
                var wanted = mix.First(k => stock.All(o => o.Item.Def.Kind != k));
                available = available.Where(d => d.Kind == wanted && (!opening || d.Key != "siege"));
            }
            var pool = available.ToArray();
            var design = pool[rng.NextUint32() % pool.Length];
            stock.Add(new(new(id, design.Key, design.Cost), slot));
            id += 2;
        }
        return this with
        {
            Next = gear ? Next : id, NextUpgrade = gear ? id : NextUpgrade,
            Shop = Shop.Where(o => o.Category != shelf).Concat(stock).OrderBy(o => o.Category).ThenBy(o => o.Slot).ToArray()
        };
    }

    public Edit Buy(int id)
    {
        var o = Shop.FirstOrDefault(o => o.Item.Id == id);
        if (o == null) return new(null, "Offer taken.");
        if (o.Item.Paid > Gold) return new(null, $"Need {o.Item.Paid - Gold} more gold.");
        return new(this with
        {
            Gold = Gold - o.Item.Paid, Items = [.. Items, o.Item],
            Shop = Shop.Where(x => x != o).ToArray()
        });
    }

    public Edit Pin(int id) => Shop.Any(o => o.Item.Id == id)
        ? new(this with { Shop = Shop.Select(o => o.Item.Id == id ? o with { Pin = !o.Pin } : o).ToArray() })
        : new(null, "Offer taken.");

    public Edit Roll(Shelf shelf)
    {
        int price = Price(shelf);
        if (Gold < price) return new(null, $"Need {price} gold to reroll.");
        if (Offers(shelf).Count(o => o.Pin) == Capacity(shelf)) return new(null, "Unpin an offer first.");
        var paid = this with { Gold = Gold - price };
        var next = shelf == Shelf.Buildings ? paid with { BuildingRolls = BuildingRolls + 1 }
            : paid with { UpgradeRolls = UpgradeRolls + 1 };
        return new(next.Refresh(shelf));
    }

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
        string? error = Terrain.Check(this, Shapes.At(shape, turn, pos), out var land);
        return error != null ? new(null, error) : new(this with { Land = land, Expansion = [] });
    }
    internal City Advance(int outcome, int purse)
    {
        var p = outcome == 1 ? this with { Wins = Wins + 1 } : this with { Losses = Losses + 1 };
        if (p.Over) return p;
        var rng = p.Stream("land");
        var shapes = Terrain.Pieces.OrderBy(_ => rng.NextUint32()).Where(s => Terrain.Fits(this, s).Any()).Take(3).ToArray();
        return (p with { Gold = Gold + Book.Stipend + purse, Expansion = shapes }).Refresh(Shelf.Buildings).Refresh(Shelf.Upgrades);
    }
}
