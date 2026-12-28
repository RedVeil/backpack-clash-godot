using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.PrototypeA;

public sealed record Bonus(string Source, string Target, int Armor = 0, int Haste = 0, int Food = 0, int Power = 0);

public sealed record Support(int Armor, int Haste, int Food, int Power)
{
    public const int ArmorCap = 70, HasteCap = 80, PowerCap = 40;
    public double Reduction => Armor / (100d + Armor);
    public double Rate => 1 + Haste / 100d;
    public double Attack => 1 + Power / 100d;
    public static readonly Support None = new(0, 0, 0, 0);
}

/// <summary>Always resolve in city coordinates, before projecting the right side into the field.</summary>
public sealed class SupportMap
{
    private readonly Dictionary<string, Support> _totals = [];
    public IReadOnlyList<Bonus> Links { get; }
    public Support this[string id] => _totals.GetValueOrDefault(id, Support.None);

    public static string Family(GameConfigRoot config, string kind) => config.Buildings[kind].UpgradeOf ?? kind;

    public static IReadOnlyList<GridCoord> Area(GameConfigRoot config, PlacedBuilding source, int width, int height)
    {
        if (source.Kind == "academy")
        {
            var (dx, dy) = FootprintGeometry.FacingDelta(source.Rot);
            var cells = new List<GridCoord>();
            foreach (var edge in FootprintGeometry.ExposedEdges(source.Cells).Where(e => e.Facing == source.Rot))
            for (int distance = 1; distance <= 4; distance++)
            {
                var cell = new GridCoord(edge.X + dx * distance, edge.Y + dy * distance);
                if (cell.X >= 0 && cell.Y >= 0 && cell.X < width && cell.Y < height) cells.Add(cell);
            }
            return cells;
        }
        int range = Family(config, source.Kind) switch
        {
            "smithy" => 1,
            "temple" => source.Kind == "warShrine" ? 5 : 3,
            _ => config.Food?.Producers.GetValueOrDefault(source.Kind)?.Range ?? 0
        };
        return BuildingSpace.AffectedCells(SpatialBuilding.From(source, config), range, width, height);
    }

    public SupportMap(GameConfigRoot config, CityState city)
    {
        var links = new List<Bonus>();
        Links = links.AsReadOnly();
        if (!config.IsClash) return;
        var map = city.Territory.Map!;
        foreach (var source in city.Buildings)
        {
            string family = Family(config, source.Kind);
            if (family is not ("academy" or "temple" or "smithy")) continue;
            var area = Area(config, source, map.Width, map.Height).ToHashSet();
            foreach (var b in city.Buildings)
            {
                if (family == "temple" ? Family(config, b.Kind) != "farm" : !config.Buildings[b.Kind].IsMilitary)
                    continue;
                if (!b.Cells.Any(c => area.Contains(new(c.X, c.Y)))) continue;
                var bonus = source.Kind switch
                {
                    "smithy" => new Bonus(source.Id, b.Id, Armor: 24),
                    "armoury" => new(source.Id, b.Id, Armor: 42),
                    "weaponsmith" => new(source.Id, b.Id, Armor: 20, Power: 20),
                    "engineeringWorkshop" => new(source.Id, b.Id, Armor: 20, Haste: 20),
                    "academy" => new(source.Id, b.Id, Haste: 32),
                    "hospital" => new(source.Id, b.Id, Food: 7),
                    "sanctuary" => new(source.Id, b.Id, Food: 5, Haste: 50),
                    _ => new(source.Id, b.Id, Food: 4)
                };
                links.Add(bonus);
                var old = this[b.Id];
                _totals[b.Id] = new(Math.Min(Support.ArmorCap, old.Armor + bonus.Armor),
                    Math.Min(Support.HasteCap, old.Haste + bonus.Haste), old.Food + bonus.Food,
                    Math.Min(Support.PowerCap, old.Power + bonus.Power));
            }
        }
    }
}
