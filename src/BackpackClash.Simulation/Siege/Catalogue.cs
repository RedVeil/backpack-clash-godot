using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Siege;

public enum Site { Farm, Woodcutter, Mine, Quarry, Smith, Bowyer, Barracks, Range, Stables, Workshop, Wall, Gate, Tower, Keep }
public enum Product { Food, Wood, Iron, Stone, Weapons, Armor, Bows, Militia, Guard, Archer, Knight, Ram }
public enum Ground { Grass, Fertile, Forest, Iron, Rock }
public enum Rival { Raiders, Wardens }
public enum Difficulty { Easy, Normal, Hard }

public sealed record Blueprint(int Width, int Height, int Cost, int Health, int Capacity = 0,
    Ground Node = Ground.Grass, Product Source = Product.Food, int Yield = 0, int Stone = 0);
public sealed record Recipe(Site Maker, params (Product Input, int Amount)[] Needs);
public sealed record Soldier(int Width, int Height, int Health, int Damage, int Reach, int MoveTicks, int StrikeTicks);

public static class Rules
{
    public const int Width = 54, Height = 21, Strip = 4;
    public const int Budget = 10, BasicWalls = 3, TowerLimit = 4, ScarPercent = 50;
    public const int Rounds = 7, TickRate = 10, Seconds = 120, Crown = 100;
    public static readonly int[] Seeds = [17, 42, 91];
    public static readonly Product[] Goods = [.. Enum.GetValues<Product>().Where(p => p < Product.Militia)];
    public static readonly Product[] Troops = [.. Enum.GetValues<Product>().Where(p => p >= Product.Militia)];

    public static Blueprint Spec(this Site site) => site switch
    {
        Site.Farm => new(2, 2, 4, 70, Node: Ground.Fertile, Yield: 4),
        Site.Woodcutter => new(2, 2, 4, 70, Node: Ground.Forest, Source: Product.Wood, Yield: 4),
        Site.Mine => new(2, 2, 5, 85, Node: Ground.Iron, Source: Product.Iron, Yield: 2),
        Site.Quarry => new(2, 2, 4, 85, Node: Ground.Rock, Source: Product.Stone, Yield: 2),
        Site.Smith => new(2, 3, 5, 115, 10),
        Site.Bowyer => new(2, 3, 4, 95, 6),
        Site.Barracks => new(3, 3, 5, 130, 9),
        Site.Range => new(3, 3, 5, 115, 6),
        Site.Stables => new(4, 2, 6, 125, 4),
        Site.Workshop => new(4, 2, 6, 125, 3),
        Site.Wall => new(1, 1, 1, 145),
        Site.Gate => new(1, 1, 1, 100),
        Site.Tower => new(2, 2, 5, 150, Stone: 5),
        Site.Keep => new(4, 4, 0, 460),
        _ => throw new ArgumentOutOfRangeException(nameof(site))
    };

    public static Recipe Craft(this Product item) => item switch
    {
        Product.Weapons => new(Site.Smith, (Product.Iron, 1)),
        Product.Armor => new(Site.Smith, (Product.Iron, 1)),
        Product.Bows => new(Site.Bowyer, (Product.Wood, 2)),
        Product.Militia => new(Site.Barracks, (Product.Food, 1), (Product.Wood, 1)),
        Product.Guard => new(Site.Barracks, (Product.Food, 1), (Product.Weapons, 1), (Product.Armor, 1)),
        Product.Archer => new(Site.Range, (Product.Food, 1), (Product.Bows, 1)),
        Product.Knight => new(Site.Stables, (Product.Food, 2), (Product.Weapons, 1)),
        Product.Ram => new(Site.Workshop, (Product.Food, 1), (Product.Wood, 4)),
        _ => throw new ArgumentOutOfRangeException(nameof(item))
    };

    public static Soldier Stats(this Product unit) => unit switch
    {
        Product.Militia => new(1, 1, 54, 9, 1, 10, 14),
        Product.Guard => new(1, 1, 125, 14, 1, 11, 13),
        Product.Archer => new(1, 1, 45, 10, 5, 10, 17),
        Product.Knight => new(2, 1, 94, 16, 1, 6, 12),
        Product.Ram => new(2, 2, 180, 5, 1, 14, 18),
        _ => throw new ArgumentOutOfRangeException(nameof(unit))
    };

    public static string Title(this Site site) => site switch
    {
        Site.Mine => "Iron mine",
        Site.Range => "Archery range",
        Site.Workshop => "Siege works",
        _ => site.ToString()
    };

    public static int Reach(this Site site) => site switch { Site.Tower => 7, Site.Keep => 5, _ => 0 };
    public static bool Barrier(this Site site) => site is Site.Wall or Site.Gate;
    public static bool Inside(this GridCoord c) => c.X is >= 0 and < Width && c.Y is >= 0 and < Height;
    public static int Index(this GridCoord c) => c.Y * Width + c.X;
    public static int Distance(this GridCoord a, GridCoord b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    public static GridCoord Offset(this GridCoord c, int x, int y) => new(c.X + x, c.Y + y);

    public static IEnumerable<GridCoord> Rectangle(GridCoord origin, int width, int height)
    {
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                yield return origin.Offset(x, y);
    }

    public static GridCoord[] Shape(this Site site, GridCoord origin, int turns)
    {
        var spec = site.Spec();
        var cells = Rectangle(default, spec.Width, spec.Height)
            .Where(c => site != Site.Range || c != new GridCoord(2, 2)).ToArray();
        int h = spec.Height, w = spec.Width;
        for (int i = 0; i < turns; i++)
        {
            for (int j = 0; j < cells.Length; j++) cells[j] = new(h - cells[j].Y - 1, cells[j].X);
            (w, h) = (h, w);
        }
        return Array.ConvertAll(cells, c => origin.Offset(c.X, c.Y));
    }
}
