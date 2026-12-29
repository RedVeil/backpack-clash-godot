using System.Collections.Immutable;
using System.Text.Json.Serialization;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public enum Economy { Budget, Persistent }

public readonly record struct Materials(int Gold = 0, int Wood = 0, int Stone = 0, int Iron = 0)
{
    public int Amount(Product item) => item switch
    {
        Product.Gold => Gold, Product.Wood => Wood, Product.Stone => Stone, Product.Iron => Iron, _ => 0
    };
    public static Materials operator +(Materials a, Materials b) =>
        new(a.Gold + b.Gold, a.Wood + b.Wood, a.Stone + b.Stone, a.Iron + b.Iron);
    public static Materials operator -(Materials a, Materials b) =>
        new(a.Gold - b.Gold, a.Wood - b.Wood, a.Stone - b.Stone, a.Iron - b.Iron);
    public static Materials operator *(Materials a, int n) => new(a.Gold * n, a.Wood * n, a.Stone * n, a.Iron * n);
    public string Describe(bool compact = false)
    {
        var v = this;
        return string.Join(" ", Treasury.BuildGoods.Where(p => v.Amount(p) > 0)
            .Select(p => compact ? $"{v.Amount(p)}{p.ToString()[0]}" : $"{v.Amount(p)} {p}"));
    }
}

public static class Treasury
{
    public const int BaseGold = 22, BaseWood = 2, SurveyPoints = 2;
    public static readonly Materials Survey = new(2, 1);
    public static readonly Product[] BuildGoods = [Product.Gold, Product.Wood, Product.Stone, Product.Iron];
    public static readonly Product[] Resources = [Product.Gold, .. Goods];
    public static readonly Product[] Priority = [Product.Ram, Product.Knight, Product.Guard, Product.Archer, Product.Militia];
    public static Materials Price(this Site kind) => kind switch
    {
        Site.Keep => default,
        Site.Woodcutter => new(5),
        Site.Farm => new(5, 3),
        Site.House => new(3, 3),
        Site.Market => new(5, 4),
        Site.Quarry => new(5, 3),
        Site.Mine => new(6, 4, 2),
        Site.Smith => new(6, 3, 4),
        Site.Bowyer => new(5, 4),
        Site.Barracks or Site.Range => new(6, 5),
        Site.Stables => new(7, 5, 3),
        Site.Workshop => new(7, 5, 4, 3),
        Site.Guild or Site.Outpost => new(4, 3),
        Site.Village => new(8, 6, 2),
        Site.Fortress => new(10, 7, 10),
        Site.Wall => new(Stone: 1),
        Site.Barricade or Site.Palisade => new(Wood: 1),
        Site.Gate => new(Wood: 2),
        Site.Tower => new(3, 3, 4),
        Site.Ballista => new(3, 3, 4, 2),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
    public static Materials IntelPrice(int level) => new(GuildCost[level], 2);
    public static int Pay(Product p, int count) => p switch
    {
        Product.Militia => (count + 1) / 2,
        Product.Ram => count * 2,
        _ => count
    };
    public static IEnumerable<(Product Input, int Cost)> RecruitCost(Product p, int count)
    {
        yield return (Product.Gold, Pay(p, count));
        foreach (var (input, amount) in p.Craft().Needs) yield return (input, p.Cost(input, amount, count));
    }
}

// One immutable opening balance. Troop slots in Opening hold healthy survivors.
// Manual orders expire at settlement. Targets survive even a lost garrison.
public sealed record Stores(ImmutableArray<int> Opening, ImmutableArray<int> Targets, ImmutableArray<int> Manual,
    bool Auto = true)
{
    public static readonly ImmutableArray<int> Empty = [.. new int[Enum.GetValues<Product>().Length]];
    public static readonly Stores Start = new(Empty.SetItem((int)Product.Gold, 54).SetItem((int)Product.Wood, 38)
        .SetItem((int)Product.Stone, 5).SetItem((int)Product.Food, 12), Empty, Empty);
    public int Held(Product p) => Opening[(int)p];
    public int Requested(Product p) => Auto ? Math.Max(0, Targets[(int)p] - Held(p)) : Manual[(int)p];
    public Stores Aim(Product p, int n) => Auto ? this with { Targets = Targets.SetItem((int)p, n) }
        : this with { Manual = Manual.SetItem((int)p, n) };
    public bool Valid() => new[] { Opening, Targets, Manual }.All(a => !a.IsDefault && a.Length == Empty.Length && a.All(n => n >= 0))
        && Treasury.Resources.All(p => Targets[(int)p] == 0 && Manual[(int)p] == 0);
}

public sealed partial record Kingdom
{
    [JsonIgnore] public Economy Mode => Stock == null ? Economy.Budget : Economy.Persistent;
    public int Held(Product p) => Stock?.Held(p) ?? 0;
    [JsonIgnore] public Materials Construction => City.Aggregate(Treasury.Survey * Surveys, (total, b) => total + b.Spent);
    [JsonIgnore] public Materials Purse => new Materials(Held(Product.Gold), Held(Product.Wood), Held(Product.Stone), Held(Product.Iron)) - Construction;
    public string? Shortage(Materials price)
    {
        string missing = (price - Purse).Describe();
        return missing.Length == 0 ? null : $"Need {missing} in opening stock.";
    }

    public Kingdom Replenish(bool enabled) => Stock == null || Stock.Auto == enabled ? this :
        this with { Stock = Stock with { Auto = enabled, Manual = Stores.Empty } };
    public Kingdom Aim(Product p, int count) => Stock == null || !Troops.Contains(p) || count < 0 ? this :
        this with { Stock = Stock.Aim(p, count) };
    public Kingdom Disband(Product p, int count)
    {
        if (Stock == null || !Troops.Contains(p) || count <= 0 || count > Held(p)) return this;
        return this with { Stock = Stock with
        {
            Opening = Stock.Opening.SetItem((int)p, Held(p) - count),
            Targets = Stock.Targets.SetItem((int)p, Math.Min(Stock.Targets[(int)p], Held(p) - count)),
            Manual = Stock.Manual.SetItem((int)p, 0)
        } };
    }
}
