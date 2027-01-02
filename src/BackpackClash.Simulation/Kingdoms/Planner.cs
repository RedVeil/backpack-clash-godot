using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Race = BackpackClash.Simulation.PrototypeA.Race;
using static BackpackClash.Simulation.Kingdoms.Category;

namespace BackpackClash.Simulation.Kingdoms;

public enum Strategy { Balanced, Mass, Elite, Commerce, Fortress, Siege, Spatial, Craft, Two, Three }

public sealed class Planner(Strategy style)
{
    public readonly List<Edit> Log = [];
    public readonly List<Piece> Picks = [];
    public readonly List<string> Recipes = [];
    public readonly List<string> Expanded = [];
    public int Expensive, Blocked;
    Plan p = null!;
    Rng.Mulberry32Rng rng = null!;
    bool Do(Edit edit)
    {
        if (Planning.Try(p, edit).Next is not { } next) return false;
        Log.Add(edit); p = next; return true;
    }
    IEnumerable<Edit> Places(Piece piece)
    {
        var free = p.Land.Except(p.Active.Where(i => i.Id != piece.Id).SelectMany(i => i.Cells)).ToHashSet();
        for (int turn = 0; turn < 4; turn++)
        {
            var shape = Shapes.Tiles(piece.Def.Shape, turn);
            foreach (var cell in free)
            {
                var origin = cell.Shift(shape[0], -1);
                if (shape.All(d => free.Contains(origin.Shift(d)))) yield return new(Op.Move, piece.Id, Pos: origin, Turn: turn);
            }
        }
    }
    void Grow()
    {
        while (p.Expansions.Count > 0)
        {
            var choices = p.Expansions[0];
            var best = double.MinValue;
            Edit? pick = null;
            var border = p.Land.SelectMany(q => Shapes.Steps.Select(d => q.Shift(d))).Distinct().Where(q => !p.Land.Contains(q)).ToArray();
            for (int i = 0; i < choices.Length; i++) for (int t = 0; t < 4; t++)
                {
                    var shape = Shapes.Tiles(choices[i], t);
                    foreach (var c in border)
                    {
                        var pos = c.Shift(shape[0], -1);
                        if (shape.Any(d => p.Land.Contains(pos.Shift(d)))) continue;
                        double score = shape.Length + shape.Count(d => pos.Shift(d).Touches(p.Land)) * .8 + rng.NextFloat() * 2;
                        if (score <= best) continue;
                        best = score; pick = new(Op.Expand, i, Pos: pos, Turn: t);
                    }
                }
            if (pick == null || !Do(pick)) break;
            Expanded.Add(choices[pick.Id]);
        }
    }
    static double Value(Plan plan)
    {
        var all = Spatial.Resolve(plan);
        return all.Sites.Values.Sum(s => s.Def.Kind switch
        {
            Army => s.Def.Price * s.Rate / s.Def.Rate * Math.Sqrt((double)s.Hit * s.Hp / s.Def.Body!.Hit / s.Def.Body.Hp) *
                (1 + s.Armor / 200d) * s.Def.Body.Delay / s.Delay,
            Defense => s.Def.Price * s.Strength * s.Copies / s.Def.Copies,
            Economy => s.Gold * 1.6 + s.Food,
            _ => s.Targets.Count * 5 * s.Strength
        }) + Math.Min(0, all.Food - all.Demand) * 6;
    }
    bool Fit(Piece item)
    {
        var moves = Places(item).OrderBy(_ => rng.NextUint32()).Take(style == Strategy.Spatial ? 18 : 6);
        double best = item.Pos == null ? -1 : Value(p) + .1;
        Edit? choice = null;
        foreach (var move in moves)
        {
            var board = p.Copy();
            board.Replace(item with { Pos = move.Pos, Turn = move.Turn });
            double score = Value(board);
            if (score > best) { best = score; choice = move; }
        }
        return choice != null && Do(choice);
    }
    Edit? Combine(Piece item)
    {
        foreach (var a in p.Items.Where(x => x.Id != item.Id && x.Def.Kind != Overlay))
        {
            if (Catalogue.Recipes.Any(r => r.Primary == a.Key && r.Other == item.Key)) return new(Op.Craft, a.Id, item.Id);
            if (Catalogue.Recipes.Any(r => r.Primary == item.Key && r.Other == a.Key)) return new(Op.Craft, item.Id, a.Id);
            if (p.Race == Race.Dwarves && a.Key == item.Key && a.Level < 2) return new(Op.Improve, a.Id, item.Id);
        }
        return null;
    }
    IEnumerable<Piece> Hosts(Piece item) => p.Active.Where(a => Spatial.Accepts(a, item.Def) &&
        p.Gear(a.Id).Count() < a.Slots(p.Leader) && !p.Gear(a.Id).Any(g => g.Key == item.Key));
    double Rank(Piece item, Readout field, bool free)
    {
        var d = item.Def;
        bool combine = Combine(item) != null;
        if (!combine && (d.Kind == Overlay ? !Hosts(item).Any() : !Places(item).Any()))
        {
            if (p.Race == Race.Orks && d.Kind != Overlay && d.Price >= 12 && p.Active.Any(i => i.Level < 2 && (i.Def.Kind == d.Kind || d.Kind == Economy)))
                return free ? 5 : 1;
            return -1;
        }
        double score = d.Kind switch
        {
            Army => field.Troops.Count() < 2 ? 75 : 23,
            Defense => style == Strategy.Fortress ? 45 : 13,
            Economy => field.Demand + 2 > field.Food && d.Food > 0 ? 55 : style == Strategy.Commerce && p.Round < 4 ? 35 : 6,
            Overlay => p.Leader == Chief.Alchemist ? 21 : 13,
            _ => style == Strategy.Spatial ? 32 : 10
        };
        if (style == Strategy.Mass && d.Rate >= 1.8 || style == Strategy.Elite && d.Kind == Army && d.Rate <= 1.35 ||
            style == Strategy.Siege && d.Role == "siege") score += 30;
        if (combine) score += style == Strategy.Craft ? 65 : 18;
        if (p.Leader == Chief.Castellan && d.Kind == Defense) score += 8;
        if (p.Leader == Chief.General && d.Kind == Army) score += 6;
        return score + rng.NextFloat() * 20 + (free ? d.Price * .65 : -item.Paid * .35);
    }
    void Use(Piece item)
    {
        if (item.Def.Kind == Overlay)
        {
            var host = Hosts(item).OrderByDescending(i => i.Def.Price).FirstOrDefault();
            if (host != null) Do(new(Op.Equip, item.Id, host.Id));
            return;
        }
        var combo = Combine(item);
        if (combo != null && (style == Strategy.Craft || !Places(item).Any() || rng.NextFloat() < .72) && Do(combo))
        {
            var result = p.Find(combo.Id)!;
            if (combo.Action == Op.Craft) Recipes.Add(result.Key);
            Fit(result);
            return;
        }
        if (Fit(item)) return;
        if (p.Race == Race.Orks)
            foreach (var target in p.Active.OrderByDescending(a => a.Def.Price))
                if (Do(new(Op.Improve, target.Id, item.Id))) return;
    }
    void Deploy()
    {
        var field = Spatial.Resolve(p);
        int start = (int)(rng.NextUint32() % 3);
        double[] strength = [0, 0, 0];
        foreach (var s in field.Troops.OrderByDescending(s => s.Def.Price))
        {
            int lane = Enumerable.Range(0, style == Strategy.Two ? 2 : 3).Select(i => (i + start) % 3).MinBy(i => strength[i]);
            strength[lane] += s.Def.Price * s.Rate / s.Def.Rate;
            Do(new(Op.Assign, s.Item.Id, Lane: lane));
        }
        if (style == Strategy.Two) Do(new(Op.Fallback, Lane: start));
        int index = 0;
        foreach (var s in field.Defenses)
            for (int i = 0; i < s.Copies; i++)
            {
                int lane = (start + index++ + 2) % 3;
                bool placed = false;
                for (int n = 0; n < 3 && !placed; n++)
                    foreach (int x in new[] { 2, 1, 3, 0 })
                    {
                        foreach (int y in new[] { 0, 2, 1 })
                            if (Post.Inside(s.Def, x, y) && !p.Posts.Any(d => d.Lane == lane && d.Row == y && d.Column == x)
                                && Do(new(Op.Deploy, s.Item.Id, i, new(x, y), Lane: lane))) { placed = true; break; }
                        if (placed) break;
                        if (x == 0) lane = (lane + 1) % 3;
                    }
            }
    }
    public Plan Spend(Plan initial)
    {
        p = initial; rng = p.Stream("planner:" + style);
        Grow();
        foreach (var i in p.Reserve.ToArray()) if (p.Find(i.Id) is { } item && item.Host == 0) Use(item);
        foreach (var item in p.Active.OrderBy(_ => rng.NextUint32()).Take(style == Strategy.Spatial ? 5 : 2).ToArray()) Fit(item);
        foreach (var item in p.Reserve.Where(i => i.Sell > 0).ToArray()) Do(new(Op.Sell, item.Id));
        int rerolls = 0;
        var start = Spatial.Resolve(p);
        foreach (var offer in p.Shop.Where(o => !o.Free))
            if (offer.Item.Paid > p.Gold) Expensive++;
            else if (offer.Item.Def.Kind != Overlay && !Places(offer.Item).Any()) Blocked++;
        for (int k = 0; k < 12; k++)
        {
            var stats = k == 0 ? start : Spatial.Resolve(p);
            var choice = p.Shop.Where(o => o.Item.Paid <= p.Gold).Select(o => (o, score: Rank(o.Item, stats, o.Free)))
                .Where(x => x.score >= 0).OrderByDescending(x => x.score + (x.o.Free ? 1000 : 0)).FirstOrDefault().o;
            if (choice == null)
            {
                if (rerolls++ < 2 && p.Gold >= 16 && Do(new(Op.Roll))) continue;
                break;
            }
            if (!Do(new(Op.Buy, choice.Item.Id))) break;
            Picks.Add(choice.Item);
            Use(p.Find(choice.Item.Id)!);
        }
        Deploy();
        return p;
    }
}
