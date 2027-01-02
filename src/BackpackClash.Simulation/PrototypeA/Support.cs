using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.PrototypeA;

public sealed record Bonus(string Source, string Target, int Armor = 0, int Haste = 0, int Food = 0, int Power = 0,
    int Gold = 0, int Reach = 0, int Regen = 0, int Signals = 0, Gear? Item = null, int Relief = 0, int Speed = 0);

public sealed record Support(int Armor, int Haste, int Food, int Power, int Gold = 0, int Reach = 0,
    int Regen = 0, int Signals = 0, ulong Items = 0, int Relief = 0, int Speed = 0,
    double Recruitment = 1, double Vitality = 1, double Impact = 1, double Movement = 1, int Batch = 1)
{
    public const int ArmorCap = 70, HasteCap = 80, PowerCap = 40;
    public static readonly Support None = new(0, 0, 0, 0);
    public bool Has(Gear kind) => (Items & (1UL << (int)kind)) != 0;
    public double Reduction => Armor / (100d + Armor);
    public double Rate => Recruitment * Factor(Gear.Optics, .85) * (1 + Haste / 100d) / Factor(Gear.Elite, 1.35) / Factor(Gear.Drums, 2.5) * Factor(Gear.Turret, 2);
    public double Attack => Impact * (1 + Power / 100d) * Factor(Gear.Elite, 1.4) * Factor(Gear.Conscription, .65) * Factor(Gear.Banner, .9);
    public double StructureHit => Factor(Gear.Hammer, 1.8) * Factor(Gear.Powder, 1.75);
    public double UnitHit => Factor(Gear.Hammer, .9);
    public double BuildingDamage(UnitDefinition adjusted) =>
        adjusted.Damage * StructureHit * (adjusted.Role == UnitRoleKind.Siege ? 2 : 1);
    public double TowerDamage(BuildingDefinition tower, bool scarred, double yield) =>
        (scarred ? Math.Floor((tower.Damage ?? 0) * yield) : tower.Damage ?? 0) * TowerHit;
    public double TowerHit => Impact * Factor(Gear.Turret, .7);
    public int Wave => Batch * (Has(Gear.Conscription) ? 2 : 1) * (Has(Gear.Drums) ? 3 : 1);
    public int Delivery => Has(Gear.Granary) ? 3 : 0;
    private double Factor(Gear kind, double amount) => Has(kind) ? amount : 1;

    public UnitDefinition Apply(UnitDefinition unit)
    {
        int reach = Reach + (Has(Gear.Scope) ? 3 : 0);
        return unit with
        {
            Damage = unit.Damage * Attack,
            Hp = unit.Hp * Vitality * Factor(Gear.Conscription, .65) * Factor(Gear.Elite, 1.6) * Factor(Gear.Boots, .9) * Factor(Gear.Powder, .75),
            Speed = unit.Speed * Movement * Factor(Gear.Spurs, 1.25) * (1 + Speed / 100d) * Factor(Gear.Plating, .8) * Factor(Gear.Boots, 1.45),
            Interval = unit.Interval * Factor(Gear.Scope, 1.2),
            AttackRange = unit.AttackRange + reach,
            AcquisitionRange = unit.AcquisitionRange + reach
        };
    }
}

/// <summary>Always resolve in city coordinates, before projecting the right side into the field.</summary>
public sealed partial class SupportMap
{
    private readonly Dictionary<string, Support> _totals = [];
    private readonly List<Bonus> _links = [];
    public IReadOnlyList<Bonus> Links => _links;
    public Support this[string id] => _totals.GetValueOrDefault(id, Support.None);

    public static string Family(GameConfigRoot config, string kind) => config.Buildings[kind].UpgradeOf ?? kind;

    public static IReadOnlyList<GridCoord> Area(GameConfigRoot config, PlacedBuilding source, int width, int height, Loadout? kit = null)
    {
        int extra = kit?.Has(source.Id, Gear.Reach) == true ? 2 : 0;
        if (kit?.Army != null && kit.Level(source.Id) == 3 && config.Buildings[source.Kind].Category == BuildingCategory.Support) extra++;
        if (source.Kind == "academy")
        {
            var (dx, dy) = FootprintGeometry.FacingDelta(source.Rot);
            var cells = new List<GridCoord>();
            foreach (var edge in FootprintGeometry.ExposedEdges(source.Cells).Where(e => e.Facing == source.Rot))
            for (int distance = 1; distance <= 4 + extra; distance++)
            {
                var cell = new GridCoord(edge.X + dx * distance, edge.Y + dy * distance);
                if (cell.X >= 0 && cell.Y >= 0 && cell.X < width && cell.Y < height) cells.Add(cell);
            }
            return cells;
        }
        int range = Family(config, source.Kind) switch
        {
            "house" or "drum" or "pit" or "guild" or "mine" => 2,
            "forge" or "shaman" => 3,
            "smithy" => 1,
            "temple" => source.Kind == "warShrine" ? 5 : 3,
            "lookout" or "infirmary" or "quarry" => 3,
            "signal" or "toll" => 2,
            _ => (config.Food?.Producers.GetValueOrDefault(source.Kind)?.Range ?? 0) +
                (kit?.Has(source.Id, Gear.Granary) == true ? 3 : 0)
        };
        return BuildingSpace.AffectedCells(SpatialBuilding.From(source, config), range + extra, width, height);
    }

    private void Add(Bonus bonus)
    {
        _links.Add(bonus);
        var old = this[bonus.Target];
        _totals[bonus.Target] = new(Math.Min(Support.ArmorCap, old.Armor + bonus.Armor),
            Math.Min(Support.HasteCap, old.Haste + bonus.Haste), old.Food + bonus.Food,
            Math.Min(Support.PowerCap, old.Power + bonus.Power), Math.Min(4, old.Gold + bonus.Gold),
            Math.Min(4, old.Reach + bonus.Reach), Math.Min(6, old.Regen + bonus.Regen),
            Math.Min(2, old.Signals + bonus.Signals), old.Items,
            Math.Min(2, old.Relief + bonus.Relief), Math.Min(40, old.Speed + bonus.Speed),
            old.Recruitment, old.Vitality, old.Impact, old.Movement, old.Batch);
    }

    public SupportMap(GameConfigRoot config, CityState city)
    {
        if (!config.IsClash) return;
        var map = city.Territory.Map!;
        var kit = city.Kit;
        if (kit?.Army != null) Districts(config, city, kit, kit.Army);
        foreach (var source in city.Buildings)
        {
            if (config.Buildings[source.Kind].Category != BuildingCategory.Support) continue;
            if (Family(config, source.Kind) is "house" or "forge" or "drum" or "pit" or "guild" or "shaman") continue;
            var area = Area(config, source, map.Width, map.Height, kit).ToHashSet();
            int stone = source.Kind == "quarry" ? Math.Min(4, area.Count(c =>
                FullMapRuntime.MapTileAt(map, c)?.Terrain is "rock" or "mineral")) : 0;
            foreach (var b in city.Buildings)
            {
                var spec = config.Buildings[b.Kind];
                bool eligible = Family(config, source.Kind) switch
                {
                    "temple" => Family(config, b.Kind) == "farm",
                    "toll" => spec.IsEco,
                    "lookout" => spec.IsTower || spec.Spawns is { } unit && config.Units[unit].AttackKind == UnitAttackKind.Ranged,
                    _ => spec.IsMilitary
                };
                if (!eligible || !b.Cells.Any(c => area.Contains(new(c.X, c.Y)))) continue;
                var bonus = source.Kind switch
                {
                    "smithy" => new Bonus(source.Id, b.Id, Armor: 24),
                    "armoury" => new(source.Id, b.Id, Armor: 42),
                    "weaponsmith" => new(source.Id, b.Id, Armor: 20, Power: 20),
                    "engineeringWorkshop" => new(source.Id, b.Id, Armor: 20, Haste: 20),
                    "academy" => new(source.Id, b.Id, Haste: 32),
                    "hospital" => new(source.Id, b.Id, Food: 7),
                    "sanctuary" => new(source.Id, b.Id, Food: 5, Haste: 50),
                    "toll" => new(source.Id, b.Id, Gold: 1),
                    "lookout" => new(source.Id, b.Id, Reach: 2),
                    "infirmary" => new(source.Id, b.Id, Regen: 2),
                    "signal" => new(source.Id, b.Id, Signals: 1),
                    "quarry" => new(source.Id, b.Id, Armor: 6 * stone),
                    _ => new(source.Id, b.Id, Food: 4)
                };
                if (kit?.Army != null && kit.Level(source.Id) == 3)
                    bonus = bonus with { Armor = bonus.Armor > 0 ? bonus.Armor + 10 : 0,
                        Food = bonus.Food > 0 ? bonus.Food + 2 : 0, Haste = bonus.Haste > 0 ? bonus.Haste + 10 : 0,
                        Power = bonus.Power > 0 ? bonus.Power + 10 : 0 };
                Add(bonus);
                if (kit?.Has(source.Id, Gear.Furnace) == true)
                    Add(new(source.Id, b.Id, Power: 15, Item: Gear.Furnace));
            }
        }
        if (kit != null && kit.Items.Length > 0) ResolveItems(config, city, kit);
    }

    private void ResolveItems(GameConfigRoot config, CityState city, Loadout kit)
    {
        var map = city.Territory.Map!;
        var space = new BuildingSpace(city.Buildings.Select(b => SpatialBuilding.From(b, config)));
        var transfers = new List<(string Source, string Target)>();
        foreach (var b in space.Buildings)
        {
            var items = kit.On(b.Id).ToArray();
            if (items.Length == 0) continue;
            var adjacent = space.Within(b, 1).ToArray();
            var military = adjacent.Where(a => config.Buildings[a.Kind].IsMilitary).ToArray();
            string FamilyOf(SpatialBuilding a) => Family(config, a.Kind);
            int Terrain(int d, string kind) => BuildingSpace.AffectedCells(b, d, map.Width, map.Height)
                .Count(c => FullMapRuntime.MapTileAt(map, c)?.Terrain == kind);
            foreach (var item in items)
            {
                _totals[b.Id] = this[b.Id] with { Items = this[b.Id].Items | (1UL << (int)item.Kind) };
                var link = new Bonus(b.Id, b.Id, Item: item.Kind);
                var value = item.Kind switch
                {
                    Gear.Office => link with { Haste = Math.Min(30, 10 * adjacent.Count(a => config.Buildings[a.Kind].IsEco)) },
                    Gear.Architects => link with { Armor = 10 * kit.Level(b.Id), Power = kit.Level(b.Id) == 3 ? 15 : 0 },
                    Gear.Overtime => link with { Haste = 65, Food = -3 },
                    Gear.Spurs => link with { Power = Math.Min(24, 12 * adjacent.Count(a => config.Food!.Producers.GetValueOrDefault(a.Kind)?.Capacity > 0)) },
                    Gear.Optics => link with { Reach = 4 },
                    Gear.Frontier => link with { Power = Math.Min(24, map.Acquired / 9 * 4) },
                    Gear.Plating => link with { Armor = 32 },
                    Gear.Forest => link with { Power = Math.Min(30, 6 * Terrain(1, "forest")) },
                    Gear.District => link with { Haste = Math.Min(36, 12 * military.Length) },
                    Gear.Training => link with { Power = 12 * military.Select(FamilyOf).Distinct().Count(f => f != FamilyOf(b)) },
                    Gear.Isolation when adjacent.Length == 0 => link with { Armor = 20, Power = 30 },
                    Gear.Rear => link with { Armor = Math.Min(32, 2 * (map.Width - 1 - b.Cells.Max(c => c.X))) },
                    Gear.Fertilizer => link with { Food = b.Cells.Count(c => FullMapRuntime.MapTileAt(map, c)?.Terrain == "fertile") },
                    Gear.Irrigation when Terrain(2, "water") > 0 => link with { Food = 5 },
                    Gear.Bazaar => link with { Gold = Math.Min(3, adjacent.Select(FamilyOf).Distinct().Count()) },
                    Gear.Granary => link with { Food = -1 },
                    Gear.Tax => link with { Food = -2, Gold = 2 },
                    _ => null
                };
                if (value != null) Add(value);
                if (item.Kind is Gear.Kitchen or Gear.Paths)
                    foreach (var m in military)
                        Add(item.Kind == Gear.Kitchen ? new(b.Id, m.Id, Relief: 1, Item: item.Kind)
                            : new(b.Id, m.Id, Speed: 20, Item: item.Kind));
                if (item.Kind == Gear.Armory)
                    transfers.AddRange(military.Select(m => (b.Id, m.Id)));
            }
        }
        // Freeze the source values before adding any transfers, including two-way links.
        foreach (var share in transfers.Select(t => new Bonus(t.Source, t.Target,
                     Armor: Math.Min(20, this[t.Source].Armor / 2), Item: Gear.Armory)).ToArray())
            Add(share);
    }
}
