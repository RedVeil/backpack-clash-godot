using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Siege;

public enum Site { Farm, Woodcutter, Mine, Quarry, Smith, Bowyer, Barracks, Range, Stables, Workshop, House, Market, Guild, Outpost, Village, Wall, Gate, Tower, Keep, Palisade, Ballista, Barricade, Fortress }
public enum Product { Gold, Food, Wood, Iron, Stone, Weapons, Armor, Bows, Militia, Guard, Archer, Knight, Ram }
public enum Ground { Grass, Fertile, Forest, Iron, Rock, River, Bridge, Lake, Mountain }
public enum Rival { Raiders, Wardens, Legion, Rangers, Engineers, Growers, Settlers, Pincers, Vanguard, Reavers }
public enum Difficulty { Easy, Normal, Hard }

public sealed record Blueprint(int Width, int Height, int Cost, int Health, int Capacity = 0,
    Ground Node = Ground.Grass, Product Source = Product.Food, int Yield = 0, int Stone = 0);
public sealed record Recipe(Site Maker, params (Product Input, int Amount)[] Needs);
public sealed record Soldier(int Width, int Height, int Health, int Damage, int Reach, int MoveTicks, int StrikeTicks);

public static class Rules
{
    public const int DefaultSide = 72, Strip = 5;
    public const int BaseWorkers = 12, BaseFood = 6, TaxCap = 12, ResidentsPerTax = 4;
    public const int SnapshotPercent = 100;
    public static readonly int[] GuildCost = [0, 4, 3, 4, 5, 6];
    public static readonly string[] Reports = ["Terrain and entries", "Territory and Keep", "Walls and defenses", "Economy and military sites", "Regional garrisons", "Exact defenders"];
    public static int Radius(this Site s) => s switch { Site.Keep => 15, Site.Outpost => 10, Site.Village => 13, Site.Fortress => 11, _ => 0 };
    public static bool Civic(this Site s) => s is Site.House or Site.Village or Site.Market;
    public static int Seats(this Site s) => s switch { Site.House => 8, Site.Village => 12, Site.Market => 1, _ => 0 };
    public const int Opening = 60, Budget = 24, BasicWalls = 15, WallLimit = 90, TowerLimit = 8, ScarPercent = 25;
    public const int Rounds = 9, TickRate = 10, Seconds = 120, Crown = 150;
    public static readonly int[] Seeds = [17, 42, 91];
    public static readonly Product[] Goods = [.. Enum.GetValues<Product>().Where(p => p is > Product.Gold and < Product.Militia)];
    public static readonly Product[] Troops = [.. Enum.GetValues<Product>().Where(p => p >= Product.Militia)];

    private static readonly Blueprint[] Buildings = Enum.GetValues<Site>().Select(BlueprintFor).ToArray();
    public static Blueprint Spec(this Site site) => Buildings[(int)site];
    private static Blueprint BlueprintFor(Site site) => site switch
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
        Site.Outpost => new(2, 2, 4, 115),
        Site.House => new(2, 2, 4, 90),
        Site.Village => new(3, 3, 9, 195),
        Site.Fortress => new(3, 3, 10, 360, Stone: 5),
        Site.Market => new(3, 2, 5, 120),
        Site.Guild => new(2, 2, GuildCost[1], 120),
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
        Site.Guild => "Scout guild",
        Site.Village => "Village hall",
        Site.Wall => "Stone wall",
        Site.Tower => "Archer tower",
        Site.Ballista => "Bolt tower",
        Site.Range => "Archery range",
        Site.Workshop => "Siege works",
        _ => site.ToString()
    };

    public static int Reach(this Site site) => site switch { Site.Tower or Site.Ballista => 7, Site.Fortress => 8, Site.Keep => 5, _ => 0 };
    public static bool Barrier(this Site site) => site is Site.Wall or Site.Gate or Site.Palisade or Site.Barricade;
    public static bool Tower(this Site site) => site is Site.Tower or Site.Ballista;
    public static bool Passable(this Ground ground) => ground is not (Ground.River or Ground.Lake or Ground.Mountain);
    public static bool Inside(this GridCoord c, int width) => c.X >= 0 && c.X < width && c.Y >= 0 && c.Y < width;
    public static int Index(this GridCoord c, int width) => c.Y * width + c.X;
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
