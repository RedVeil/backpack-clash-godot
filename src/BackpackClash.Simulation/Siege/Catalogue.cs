using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Siege;

public enum Site { Farm, Woodcutter, Mine, Quarry, Smith, Bowyer, Barracks, Range, Stables, Workshop, Wall, Gate, Tower, Keep, Palisade, Ballista, Barricade }
public enum Product { Food, Wood, Iron, Stone, Weapons, Armor, Bows, Militia, Guard, Archer, Knight, Ram }
public enum Ground { Grass, Fertile, Forest, Iron, Rock, River, Bridge, Lake, Mountain }
public enum Rival { Raiders, Wardens, Legion, Rangers, Engineers }
public enum Difficulty { Easy, Normal, Hard }

public sealed record Blueprint(int Width, int Height, int Cost, int Health, int Capacity = 0,
    Ground Node = Ground.Grass, Product Source = Product.Food, int Yield = 0, int Stone = 0);
public sealed record Recipe(Site Maker, params (Product Input, int Amount)[] Needs);
public sealed record Soldier(int Width, int Height, int Health, int Damage, int Reach, int MoveTicks, int StrikeTicks);

public static class Rules
{
    public const int Width = 54, Height = 21, Strip = 8;
    public const int Opening = 60, Budget = 25, BasicWalls = 15, WallLimit = 60, TowerLimit = 8, ScarPercent = 25;
    public const int Rounds = 7, TickRate = 10, Seconds = 120, Crown = 100;
    public static readonly int[] Seeds = [17, 42, 91];
    public static readonly Product[] Goods = [.. Enum.GetValues<Product>().Where(p => p < Product.Militia)];
    public static readonly Product[] Troops = [.. Enum.GetValues<Product>().Where(p => p >= Product.Militia)];

    public static Blueprint Spec(this Site site) => site switch
    {
        Site.Farm => new(2, 2, 6, 95, Node: Ground.Fertile, Yield: 6),
        Site.Woodcutter => new(2, 2, 6, 95, Node: Ground.Forest, Source: Product.Wood, Yield: 6),
        Site.Mine => new(2, 2, 7, 115, Node: Ground.Iron, Source: Product.Iron, Yield: 4),
        Site.Quarry => new(2, 2, 5, 115, Node: Ground.Rock, Source: Product.Stone, Yield: 4),
        Site.Smith => new(2, 3, 7, 155, 32),
        Site.Bowyer => new(2, 3, 6, 125, 30),
        Site.Barracks => new(3, 3, 7, 170, 20),
        Site.Range => new(3, 3, 7, 150, 15),
        Site.Stables => new(4, 2, 8, 165, 10),
        Site.Workshop => new(4, 2, 8, 165, 6),
        Site.Palisade => new(1, 1, 0, 75),
        Site.Barricade => new(1, 1, 0, 42),
        Site.Wall => new(1, 1, 0, 165, Stone: 1),
        Site.Gate => new(1, 1, 0, 90),
        Site.Tower => new(2, 2, 2, 155, Stone: 3),
        Site.Ballista => new(2, 2, 2, 135, Stone: 3),
        Site.Keep => new(4, 4, 0, 850),
        _ => throw new ArgumentOutOfRangeException(nameof(site))
    };

    public static Recipe Craft(this Product item) => item switch
    {
        Product.Weapons => new(Site.Smith, (Product.Iron, 1)),
        Product.Armor => new(Site.Smith, (Product.Iron, 1)),
        Product.Bows => new(Site.Bowyer, (Product.Wood, 1)),
        Product.Militia => new(Site.Barracks, (Product.Food, 1), (Product.Wood, 1)),
        Product.Guard => new(Site.Barracks, (Product.Food, 1), (Product.Weapons, 1), (Product.Armor, 1)),
        Product.Archer => new(Site.Range, (Product.Food, 1), (Product.Bows, 1)),
        Product.Knight => new(Site.Stables, (Product.Food, 2), (Product.Weapons, 1)),
        Product.Ram => new(Site.Workshop, (Product.Food, 1), (Product.Wood, 3)),
        _ => throw new ArgumentOutOfRangeException(nameof(item))
    };

    // A timber kit equips a pair of militia at the same barracks.
    public static int Cost(this Product recipe, Product input, int amount, int orders) =>
        recipe == Product.Militia && input == Product.Wood ? (orders + 1) / 2 : amount * orders;

    public static Soldier Stats(this Product unit) => unit switch
    {
        Product.Militia => new(1, 1, 54, 9, 1, 7, 11),
        Product.Guard => new(1, 1, 125, 14, 1, 8, 10),
        Product.Archer => new(1, 1, 45, 10, 5, 7, 14),
        Product.Knight => new(2, 1, 94, 16, 1, 5, 10),
        Product.Ram => new(2, 2, 230, 6, 1, 8, 13),
        _ => throw new ArgumentOutOfRangeException(nameof(unit))
    };

    public static string Title(this Site site) => site switch
    {
        Site.Mine => "Iron mine",
        Site.Wall => "Stone wall",
        Site.Tower => "Archer tower",
        Site.Ballista => "Bolt tower",
        Site.Range => "Archery range",
        Site.Workshop => "Siege works",
        _ => site.ToString()
    };

    public static int Reach(this Site site) => site switch { Site.Tower or Site.Ballista => 7, Site.Keep => 5, _ => 0 };
    public static bool Barrier(this Site site) => site is Site.Wall or Site.Gate or Site.Palisade or Site.Barricade;
    public static bool Tower(this Site site) => site is Site.Tower or Site.Ballista;
    public static bool Passable(this Ground ground) => ground is not (Ground.River or Ground.Lake or Ground.Mountain);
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
