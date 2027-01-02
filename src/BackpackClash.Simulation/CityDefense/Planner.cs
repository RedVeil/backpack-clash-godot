using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Shapes = BackpackClash.Simulation.Kingdoms.Shapes;
using static BackpackClash.Simulation.CityDefense.Kind;

namespace BackpackClash.Simulation.CityDefense;

public enum Strategy { Offensive, Defensive, Economic, Mixed, Turtle }

/// <summary>Greedy purchases from the same two shelves and placement commands as the player.</summary>
public static class Planner
{
    public static City Arrange(City city, Strategy style)
    {
        if (!city.CanDesign) return city;
        var rng = city.Stream("layout");
        int Pick(int first, int last) => first + (int)(rng.NextUint32() % (last + 1 - first));
        for (int attempt = 0; attempt < 24; attempt++)
        {
            int y = Pick(2, 4), x = Pick(-2, 0);
            bool north = Pick(0, 1) == 1;
            Opening layout = style switch
            {
                Strategy.Offensive => new(new(-2, y), Pick(0, 3), new(Pick(5, 7), y - 1),
                    new(Pick(6, 7), 6), new(Pick(5, 7), y + 8)),
                Strategy.Economic => new(new(-2, y), Pick(1, 3), new(5, y),
                    new(Pick(5, 6), y + 3), new(5, y + 6)),
                Strategy.Defensive => new(new(x, y), 0, new(Pick(-2, 0), y - 1),
                    new(x + 3, y + 3), new(Pick(-2, 0), y + 7)),
                Strategy.Turtle => new(new(x, y), 0, new(north ? x + 3 : -2, y - 1),
                    new(x + 3, y + (north ? 2 : 4)), new(north ? -2 : x + 3, y + 7)),
                _ => new(new(x, y), Pick(0, 3), new(north ? 6 : -1, y - 1),
                    new(Pick(1, 7), 6), new(north ? -1 : 6, y + 8))
            };
            if (city.Design(layout).Next is { } placed) return placed;
        }
        return city;
    }

    public static City Prepare(City p, Strategy style, bool custom = true)
    {
        var rng = p.Stream("planner");
        if (custom) p = Arrange(p, style);
        else if (p.CanDesign) p = p.Design(Opening.Classic).Require();
        bool defend = style is Strategy.Defensive or Strategy.Turtle;
        bool Want(Design d) => d.Kind switch
        {
            Army => style is Strategy.Offensive or Strategy.Mixed ||
                style == Strategy.Defensive && !p.Active.Any(i => i.Def.Kind == Army),
            Tower => defend,
            Economy => style is Strategy.Economic or Strategy.Turtle or Strategy.Mixed ||
                style == Strategy.Defensive && !p.Active.Any(i => i.Def.Kind == Economy),
            _ => true
        };
        double Rank(Design d) => (style, d.Kind) switch
        {
            (Strategy.Offensive, Army) or (Strategy.Defensive, Tower) or (Strategy.Economic, Economy) => 12,
            (Strategy.Turtle, Tower or Economy) or (Strategy.Mixed, Army or Economy) => 10,
            (_, Support or Upgrade) => 7,
            _ => 4
        };
        if (p.Expansion.Length > 0)
        {
            var roads = Terrain.Paths(p).SelectMany(l => l).ToHashSet();
            string shape = p.Expansion.MaxBy(s => Shapes.Tiles(s).Length + rng.NextFloat() * 2)!;
            var fit = Terrain.Fits(p, shape).MaxBy(t =>
            {
                var cells = Shapes.At(shape, t.Turn, t.Pos);
                return cells.Sum(c => p.Land.Count(a => Terrain.Distance(a, c) == 1)) + rng.NextFloat() * 3 +
                    (defend ? cells.Count(roads.Contains) * 3 : 0);
            });
            p = p.Expand(shape, fit.Pos, fit.Turn).Require();
        }
        var paths = Terrain.Paths(p);
        for (int pass = 0; pass < 5; pass++)
        {
            var offers = p.Shop.OrderByDescending(o => Rank(o.Item.Def) + rng.NextFloat() * 4).ToArray();
            foreach (var o in offers)
            {
                var i = o.Item;
                if (!Want(i.Def) || p.Buy(i.Id).Next is not { } bought) continue;
                if (i.Def.Kind == Upgrade)
                {
                    var host = p.Active.Where(x => i.Def.Fits(x.Def) && p.Gear(x.Id) == null)
                        .MaxBy(x => Rank(x.Def) + rng.NextFloat() * 2);
                    if (host != null) p = bought.Attach(i.Id, host.Id).Require();
                    continue;
                }
                if (i.Key == "siege" && !p.Active.Any(x => x.Key == "mine")) continue;
                var others = p.Active.ToArray();
                if (i.Def.Kind == Support && !others.Any(x => x.Def.Kind != Support)) continue;
                var layout = new Layout(p);
                var towers = layout.Sites.Values.Where(t => t.Def.Kind == Tower).ToArray();
                double best = double.NegativeInfinity;
                City? chosen = null;
                var vacant = p.Land.Except(others.SelectMany(x => x.Cells)).OrderBy(c => c.Y).ThenBy(c => c.X).ToArray();
                for (int turn = 0; turn < 4; turn++)
                    foreach (var c in vacant)
                    {
                        var a = Shapes.Tiles(i.Def.Shape, turn)[0];
                        if (bought.Place(i.Id, new(c.X - a.X, c.Y - a.Y), turn).Next is not { } placed) continue;
                        var item = placed.Find(i.Id)!;
                        int links = others.Count(x => Layout.Boosts(item, x) || Layout.Boosts(x, item));
                        if ((i.Key == "siege" || i.Def.Kind == Support) && links == 0) continue;
                        var cells = item.Cells;
                        double score = links * 7 + rng.NextFloat() * 4;
                        if (i.Def.Kind == Tower)
                        {
                            foreach (var road in paths)
                            {
                                int covered = road.Count(t => cells.Any(q =>
                                    (t.X - q.X) * (t.X - q.X) + (t.Y - q.Y) * (t.Y - q.Y) <= i.Def.Reach * i.Def.Reach / 10000.0));
                                if (covered > 0)
                                    score += covered + 3 - towers.Count(t => road.Any(q => t.Covers(q.X, q.Y))) * 2;
                            }
                        }
                        if (i.Def.Kind == Army)
                        {
                            var distances = paths.Select(path => cells.Min(q => path.Min(t => Terrain.Distance(t, q)))).ToArray();
                            double strength = Enumerable.Range(0, 3).Where(l => distances[l] == distances.Min())
                                .Average(l => layout.PerMinute[l]);
                            score -= Math.Min(9, strength * .4);
                        }
                        if (score > best) { best = score; chosen = placed; }
                    }
                if (chosen != null) p = chosen;
            }
            if (pass == 4 || p.Gold < 9) break;
            bool slot = p.Active.Any(i => i.Def.Slot && p.Gear(i.Id) == null);
            var shelf = slot && (p.Gold < 11 || !p.Offers(Shelf.Upgrades).Any()) ? Shelf.Upgrades : Shelf.Buildings;
            if (p.Roll(shelf).Next is not { } rolled) break;
            p = rolled;
        }
        return p;
    }
}
