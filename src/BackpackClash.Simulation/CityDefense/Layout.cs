using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Shapes = BackpackClash.Simulation.Kingdoms.Shapes;
using static BackpackClash.Simulation.CityDefense.Kind;

namespace BackpackClash.Simulation.CityDefense;

public record Site(Item Item, Item? Gear, Cell[] Cells, int[] Sources, int[] Distances,
    int Period, int Yield, int Health, int Hit, int Armor, int Reach, bool Active)
{
    public Design Def => Item.Def;
    public int[] Nearest(Func<int, bool>? open = null)
    {
        var lanes = Enumerable.Range(0, 3).Where(i => open?.Invoke(i) ?? true).ToArray();
        return lanes.Where(i => Distances[i] == lanes.Min(j => Distances[j])).ToArray();
    }
    public bool Covers(double x, double y) => Cells.Any(c => (x - c.X) * (x - c.X) + (y - c.Y) * (y - c.Y) <= Reach * Reach / 10000.0);
    public bool Poison => Item.Key == "poison" || Gear?.Key == "flask";
    public bool Slow => Item.Key == "frost" || Gear?.Key == "ice";
    public bool Burn => Gear?.Key == "fire";
}

public sealed class Layout
{
    public Cell[][] Paths { get; }
    public Dictionary<int, Site> Sites { get; } = [];
    public double[] PerMinute { get; } = new double[3];
    public static bool Boosts(Item source, Item target)
    {
        if (source.Id == target.Id) return false;
        bool fits = source.Key switch
        {
            "mine" => target.Key == "siege",
            "mill" => target.Key == "farm",
            "work" => target.Def.Kind == Economy,
            "bell" => target.Def.Kind == Tower,
            "drum" or "rack" or "yard" or "banner" or "smith" => target.Def.Kind == Army,
            _ => false
        };
        if (!fits) return false;
        var a = source.Cells;
        var b = target.Cells;
        if (source.Key != "yard") return a.Any(x => b.Any(y => Terrain.Distance(x, y) == 1));
        var dir = Shapes.Steps[source.Turn];
        return a.Any(x => b.Contains(new(x.X + dir.X, x.Y + dir.Y)));
    }

    public Layout(City city)
    {
        Paths = Terrain.Paths(city.Land);
        foreach (var item in city.Active)
        {
            var d = item.Def;
            var cells = item.Cells;
            var sources = city.Active.Where(i => Boosts(i, item)).ToArray();
            int Bonus(string key) => Math.Min(2, sources.Count(i => i.Key == key));
            var gear = city.Gear(item.Id);
            int Has(string key) => gear?.Key == key ? 1 : 0;
            int[] distances = Paths.Select(path => cells.Min(c => path.Min(t => Terrain.Distance(c, t)))).ToArray();
            int period = d.Kind switch
            {
                Army => Math.Max(30, d.Period - 10 * (Bonus("drum") + Has("officer"))),
                Tower => Math.Max(4, d.Period - 2 * Bonus("bell")),
                _ => d.Period
            };
            var site = new Site(item, gear, cells, sources.Select(i => i.Id).ToArray(), distances, period,
                d.Yield + 3 * Bonus("mill") + 2 * Bonus("work") + 3 * Has("merchant"),
                d.Health + 10 * Bonus("banner") + 12 * Bonus("yard") + 18 * Has("veteran"),
                d.Hit + 2 * (Bonus("rack") + Bonus("yard")), 2 * Bonus("smith") + 3 * Has("armor"),
                d.Reach + 150 * Has("engineer"), item.Key != "siege" || Bonus("mine") > 0);
            Sites[item.Id] = site;
            if (site.Active && d.Kind == Army)
            {
                var lanes = site.Nearest();
                foreach (int i in lanes) PerMinute[i] += 600.0 * site.Yield / period / lanes.Length;
            }
        }
    }
}
