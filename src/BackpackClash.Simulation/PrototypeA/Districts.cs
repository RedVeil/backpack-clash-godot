using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.PrototypeA;

public sealed partial class SupportMap
{
    public static IReadOnlyList<GridCoord> TerrainArea(GameConfigRoot config, PlacedBuilding site, FullMap map) =>
        BuildingSpace.AffectedCells(SpatialBuilding.From(site, config),
            Family(config, site.Kind) == "hunter" ? 3 : 2, map.Width, map.Height);

    public static int Deposits(GameConfigRoot config, PlacedBuilding site, FullMap map) =>
        TerrainArea(config, site, map).Concat(site.Cells.Select(c => new GridCoord(c.X, c.Y)))
            .Count(c => FullMapRuntime.MapTileAt(map, c) is { State: MapTileStateKind.Owned, Terrain: "rock" or "mineral" });

    private void Districts(GameConfigRoot config, CityState city, Loadout kit, Army army)
    {
        var map = city.Territory.Map!;
        var leader = army.Commander;
        var space = new BuildingSpace(city.Buildings.Select(b => SpatialBuilding.From(b, config)));
        var sites = city.Buildings.ToDictionary(b => b.Id);
        string Root(SpatialBuilding s) => Family(config, s.Kind);
        var occupied = space.Buildings.SelectMany(b => b.Cells).ToHashSet();
        var wild = new Dictionary<GridCoord, List<string>>();
        foreach (var b in space.Buildings.Where(b => Root(b) == "hunter"))
        foreach (var c in TerrainArea(config, sites[b.Id], map))
        {
            if (occupied.Contains(c) || FullMapRuntime.MapTileAt(map, c) is not
                { State: MapTileStateKind.Owned, Terrain: "grass" or "fertile" or "forest" }) continue;
            if (!wild.TryGetValue(c, out var claims)) wild[c] = claims = [];
            claims.Add(b.Id);
        }

        // Snapshot personal factors first. No aura reads another site's effective stats.
        foreach (var b in space.Buildings)
        {
            bool advanced = kit.Level(b.Id) == 3;
            var spec = config.Buildings[b.Kind];
            var family = Root(b);
            var bonus = Support.None;
            if (spec.IsMilitary)
            {
                double rate = leader switch
                {
                    Commander.Beastmaster => .84, Commander.Warlord => .85,
                    Commander.Horde when family == "hut" => 1.3,
                    Commander.Engineer when family == "engine" => 1.2,
                    Commander.Engineer when family == "hall" => .8,
                    Commander.Mountain => .9,
                    _ => 1
                };
                bonus = bonus with
                {
                    Batch = (int)(spec.SpawnCount ?? 1),
                    Recruitment = rate * (advanced ? 1.1 : 1),
                    Movement = leader == Commander.Beastmaster ? 1.2 : 1,
                    Vitality = (advanced ? 1.3 : 1) * (leader == Commander.Horde ? .84 : 1),
                    Impact = (advanced ? 1.22 : 1) * (leader == Commander.Beastmaster && family == "pens" ? 1.12 : 1),
                    Armor = (leader == Commander.Warlord ? 10 : 0) + (Armies.Heavy(spec.Spawns!) ? 15 : 0)
                };
            }
            if (advanced && spec.IsTower) bonus = bonus with { Impact = 1.3, Recruitment = 1.15 };
            if (advanced && spec.IsEco) bonus = bonus with
            {
                Food = config.Food!.Producers[b.Kind].Capacity > 0 ? 2 : 0, Recruitment = 1.2
            };
            _totals[b.Id] = bonus;
        }
        foreach (var b in space.Buildings)
        {
            var spec = config.Buildings[b.Kind];
            string id = b.Id;
            string family = Root(b);
            if (family == "hunter")
            {
                // A shared tile contributes at most one tile's worth across the entire city.
                double points = wild.Where(p => p.Value.Contains(id)).Sum(p =>
                    (FullMapRuntime.MapTileAt(map, p.Key)?.Terrain == "forest" ? 6d : 1) / p.Value.Count);
                Add(new(id, id, Food: Math.Min(6, (int)Math.Floor(points / 6))));
            }
            if (family == "mine")
            {
                int n = Deposits(config, sites[id], map);
                Add(new(id, id, Gold: Math.Min(3, (n + 1) / 2) + (leader == Commander.Mountain && n > 0 ? 1 : 0)));
            }
            if (family == "mushroom")
                foreach (var adj in space.Within(b, 2).Where(x => Root(x) is "mine" or "forge").DistinctBy(Root))
                    Add(new(adj.Id, id, Food: 2));
            if (spec.IsMilitary)
            {
                var near = space.Within(b, 2);
                if (leader == Commander.Marshal)
                    foreach (var other in near.Where(x => config.Buildings[x.Kind].IsMilitary && Root(x) != family)
                                 .DistinctBy(Root).Take(2))
                        Add(new(other.Id, id, Haste: 9));
                if (leader == Commander.Castellan)
                    foreach (var fort in near.Where(x => x.Category == BuildingCategory.Defense).Take(3))
                        Add(new(fort.Id, id, Armor: 14));
                if (leader == Commander.Beastmaster && family == "pens" &&
                    space.Within(b, 3).FirstOrDefault(x => Root(x) == "hunter") is { } hunter)
                    Add(new(hunter.Id, id, Haste: 16));
                if (leader == Commander.Engineer && family == "engine" &&
                    space.Within(b, 3).FirstOrDefault(x => Root(x) == "forge") is { } forge)
                    Add(new(forge.Id, id, Haste: 25));
            }
            if (family is not ("house" or "forge" or "drum" or "pit" or "guild" or "shaman")) continue;
            var area = Area(config, sites[id], map.Width, map.Height, kit).ToHashSet();
            bool mine = family == "forge" && space.Within(b, 2).Any(x => Root(x) == "mine");
            bool advanced = kit.Level(id) == 3;
            foreach (var t in space.Buildings.Where(t => t.Cells.Any(area.Contains)))
            {
                if (family == "house")
                {
                    if (_links.Any(l => l.Target == t.Id && sites[l.Source].Kind == "house")) continue;
                    if (Root(t) == "farm") Add(new(id, t.Id, Food: 2));
                    if (Root(t) == "market") Add(new(id, t.Id, Gold: leader == Commander.Merchant ? 2 : 1));
                    if (config.Buildings[t.Kind].IsMilitary) Add(new(id, t.Id, Haste: 10));
                    continue;
                }
                if (!config.Buildings[t.Kind].IsMilitary) continue;
                var link = b.Kind switch
                {
                    "forge" or "steel" or "kiln" => new Bonus(id, t.Id,
                        Armor: (b.Kind == "steel" ? 28 : 15) + (mine ? 10 : 0) + (leader == Commander.Forge ? 12 : 0),
                        Haste: (mine ? 12 : 0) + (b.Kind == "kiln" ? 18 : 0) + (advanced ? 10 : 0),
                        Power: kit.Has(id, Gear.Furnace) ? 15 : 0),
                    "guild" when kit.Level(t.Id) >= 2 => new(id, t.Id, Power: kit.Level(t.Id) == 3 ? 25 : 15),
                    "drum" => new(id, t.Id, Haste: 20),
                    "march" => new(id, t.Id, Haste: advanced ? 40 : 30),
                    "rage" => new(id, t.Id, Power: advanced ? 32 : 22),
                    "pit" => new(id, t.Id, Power: 8 * Math.Min(3, space.Within(b, 2, category: BuildingCategory.Military).Count())),
                    "shaman" => new(id, t.Id, Regen: 2, Signals: 1),
                    _ => null
                };
                if (link != null) Add(link);
            }
        }
    }
}
