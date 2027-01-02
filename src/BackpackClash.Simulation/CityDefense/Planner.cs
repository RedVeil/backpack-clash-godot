using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Shapes = BackpackClash.Simulation.Kingdoms.Shapes;
using static BackpackClash.Simulation.CityDefense.Kind;

namespace BackpackClash.Simulation.CityDefense;

public enum Strategy { Offensive, Defensive, Economic, Mixed }

/// <summary>Small greedy player for recording the starter pool and exercising controls.</summary>
public static class Planner
{
    public static City Prepare(City p, Strategy style)
    {
        var rng = p.Stream("planner");
        if (p.Round == 1 && style == Strategy.Offensive && rng.NextFloat() < .72)
            p = p.Place(5, new(0, 5), 1).Require();
        double Rank(Design d) => (style, d.Kind) switch
        {
            (Strategy.Offensive, Army) or (Strategy.Defensive, Tower) or (Strategy.Economic, Economy) => 12,
            (Strategy.Mixed, Army or Economy or Tower) => 7,
            (_, Support) when style == Strategy.Offensive && d.Key is "rack" or "smith" or "banner" or "drum" => 9,
            (_, Support) when style == Strategy.Economic && d.Key is "mill" or "work" => 10,
            (_, Upgrade) => 5,
            _ => 4
        };
        if (p.Expansion.Length > 0)
        {
            string shape = p.Expansion.MaxBy(s => Shapes.Tiles(s).Length + rng.NextFloat() * 2)!;
            var fit = Terrain.Fits(p.Land, shape).MaxBy(t =>
            {
                var cells = Shapes.At(shape, t.Turn, t.Pos);
                return cells.Sum(c => p.Land.Count(a => Terrain.Distance(a, c) == 1)) + rng.NextFloat() * 3 +
                    (style == Strategy.Defensive ? cells.Count(c => c.Y is 2 or 6 or 10) * 3 : 0);
            });
            p = p.Expand(shape, fit.Pos, fit.Turn).Require();
        }
        for (int pass = 0; pass < 3; pass++)
        {
            var offers = p.Shop.OrderByDescending(o => o.Free).ThenByDescending(o => Rank(o.Item.Def) + rng.NextFloat() * 4).ToArray();
            foreach (var o in offers)
            {
                if (p.Buy(o.Item.Id).Next is not { } bought) continue;
                var i = o.Item;
                if (i.Def.Kind == Upgrade)
                {
                    var host = p.Active.Where(x => i.Def.Fits(x.Def) && p.Gear(x.Id) == null)
                        .MaxBy(x => Rank(x.Def) + rng.NextFloat() * 2);
                    if (host != null) p = bought.Attach(i.Id, host.Id).Require();
                    continue;
                }
                if (i.Key == "siege" && !p.Active.Any(x => x.Key == "mine")) continue;
                int best = -1;
                City? chosen = null;
                var free = p.Land.Except(p.Active.SelectMany(x => x.Cells)).OrderBy(c => c.Y).ThenBy(c => c.X).ToArray();
                for (int turn = 0; turn < 4; turn++)
                    foreach (var c in free)
                    {
                        var a = Shapes.Tiles(i.Def.Shape, turn)[0];
                        if (bought.Place(i.Id, new(c.X - a.X, c.Y - a.Y), turn).Next is not { } placed) continue;
                        var item = placed.Find(i.Id)!;
                        int links = p.Active.Count(x => Layout.Boosts(item, x) || Layout.Boosts(x, item));
                        if ((i.Key == "siege" || i.Def.Kind == Support) && links == 0) continue;
                        int score = links * 10 + (int)(rng.NextUint32() % 6) + (i.Def.Kind == Tower ? c.X : 0);
                        if (score > best) { best = score; chosen = placed; }
                    }
                if (chosen != null) p = chosen;
            }
            if (pass == 2 || p.Gold < 8 || p.Roll().Next is not { } rolled) break;
            p = rolled;
        }
        return p;
    }
}
