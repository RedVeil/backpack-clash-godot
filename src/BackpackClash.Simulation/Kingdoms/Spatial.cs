using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using static BackpackClash.Simulation.Kingdoms.Category;
using static BackpackClash.Simulation.Kingdoms.Pattern;
using static BackpackClash.Simulation.Kingdoms.Bonus;

namespace BackpackClash.Simulation.Kingdoms;

public sealed class Site(Piece item, HashSet<string> gear)
{
    public readonly Piece Item = item;
    public Definition Def => Item.Def;
    public readonly HashSet<string> Gear = gear;
    public readonly HashSet<Cell> Area = [], Field = [];
    public readonly List<int> Neighbors = [], Targets = [];
    public readonly List<string> Sources = [];
    public readonly Dictionary<Bonus, double> Added = [];
    public int Count, Copies, Demand, Hp, Hit, Reach, Armor, Delay;
    public double Word, Strength, Gold, Food, Speed, Rate;
    public double Get(Bonus b) => Added.GetValueOrDefault(b);
    public bool Has(string id) => Gear.Contains(id);
    public double Output(int wave, bool fallen = false) => Math.Min(10,
        Rate * (wave % 3 == 0 && Has("echo") ? 2 : 1) * (fallen ? 1 + Get(Rally) / 100 : 1)
        + (wave == 1 ? Get(First) + (Has("reserve") ? 2 : 0) : 0) + (wave % 3 == 0 ? Get(Third) : 0));
    public string Summary => Def.Kind switch
    {
        Army => $"{Rate:0.##}/wave · {Hp} HP · {Hit} hit",
        Defense => $"×{Copies} · {Hp} HP · {Hit} hit",
        Economy => $"+{Gold:0.#}g · {Food:0.#} food",
        _ => $"+{Effect:0.##}{Spatial.Unit(Def.Aura!.Stat)} {Def.Aura.Stat} × {Targets.Count}"
    };
    public double Effect => Math.Round(Def.Aura!.Value * Strength, 2);
}
public sealed class Readout
{
    public readonly Dictionary<int, Site> Sites = [];
    public int Demand, Food, Gold;
    public double Supply => Demand == 0 ? 1 : Math.Min(1, Food / (double)Demand);
    public IEnumerable<Site> Troops => Sites.Values.Where(s => s.Def.Kind == Army);
    public IEnumerable<Site> Defenses => Sites.Values.Where(s => s.Def.Kind == Defense);
    public double[] Lanes() => Enumerable.Range(0, 3).Select(l => Troops.Where(s => s.Item.Lane == l).Sum(s => s.Rate)).ToArray();
}

public static class Spatial
{
    static readonly Pattern[] Common = [Adjacent,Diagonal,Around,Row,Column,Forward,Ray,Radius,TwoAhead,Empty,Filled,
        Diverse,Twin,Boundary,Corner,Center,Depth,Alone,Enclosed,Crafted,Linked,Socket];
    static readonly Pattern[] ArmyWords = [.. Common, Lane];
    public static Pattern[] Words(Definition d) => d.Kind == Army ? ArmyWords : Common;
    public static int Base(Pattern w) => w switch
    {
        Alone or Enclosed or Corner => 42,
        Boundary or Center => 20,
        Twin or Crafted or TwoAhead or Socket => 24,
        Ray or Forward or Lane => 16,
        Filled or Empty or Around or Radius => 6,
        _ => 10
    };
    public static string Unit(Bonus b) => b is Recruit or Power or Health or Bonus.Speed or Haste or Boost or Rally ? "%" : "";
    public static string Rule(Pattern w) => w switch
    {
        Adjacent => "per side neighbor",
        Diagonal => "per diagonal neighbor",
        Around => "per surrounding item",
        Row => "per item in shared rows",
        Column => "per item in shared columns",
        Forward => "per item against front",
        Ray => "per first item on each front ray",
        Radius => "per item within 2 steps",
        TwoAhead => "per item 2 ahead",
        Empty => "per free side cell",
        Filled => "per occupied side cell",
        Diverse => "per surrounding category",
        Twin => "per adjacent duplicate",
        Boundary => "touch any locked edge",
        Corner => "touch perpendicular locked edges",
        Center => "cover a central cell of bounds",
        Depth => "per 2 cells from left bound",
        Alone => "no side neighbors",
        Enclosed => "all sides occupied, no locked edges",
        Lane => "per adjacent same-lane army",
        Crafted => "per surrounding crafted item",
        Linked => "per connected same-role item",
        _ => "per attached overlay"
    };
    static bool Direction(Pattern p) => p is Forward or Ray or TwoAhead;
    static bool Area(Pattern p) => p is Adjacent or Around or Radius or Diagonal or Forward or TwoAhead;
    static bool Attack(Definition d) => d.Body is { Hit: > 0 };
    public static bool Accepts(Piece p, Definition gear)
    {
        var d = p.Def;
        if (d.Kind == Overlay || gear.Kind != Overlay) return false;
        return gear.Fits switch
        {
            "Any" => true,
            "Gold" => d.Gold > 0,
            "Ranged" => d.Body?.Range >= 5,
            "Area" => Area(p.Word) || d.Aura != null && Area(d.Aura.Pattern),
            "Directional" => Direction(p.Word) || d.Aura != null && Direction(d.Aura.Pattern),
            "Attack" => Attack(d),
            _ => d.Kind.ToString() == gear.Fits
        } && !(gear.Id switch
        {
            "blood" => d.Role == "drain",
            "pierce" => d.Role == "pierce",
            "shell" => d.Role == "blast",
            "frost" => d.Role == "slow",
            _ => false
        });
    }

    sealed class Layout(Plan plan, Readout result)
    {
        readonly Dictionary<Cell, Site> map = result.Sites.Values.SelectMany(s => s.Item.Cells.Select(c => (c, s))).ToDictionary(t => t.c, t => t.s);
        readonly int x0 = plan.Land.Min(c => c.X), x1 = plan.Land.Max(c => c.X), y0 = plan.Land.Min(c => c.Y), y1 = plan.Land.Max(c => c.Y);
        static bool Match(Site s, string target, Bonus b)
        {
            if (b is Power or Haste && s.Def.Body is not { Hit: > 0 }) return false;
            return target switch
            {
                "Any" => true,
                "Equipped" => s.Gear.Count > 0,
                "Fighters" => s.Def.Body != null,
                "Horse" => s.Def.Role == "horse",
                "Siege" => s.Def.Role == "siege",
                "Ranged" => s.Def.Body?.Range >= 5,
                _ => target == s.Def.Kind.ToString()
            };
        }
        public void Select(Site s, bool aura)
        {
            var a = s.Def.Aura;
            var w = aura ? a!.Pattern : s.Item.Word;
            var cells = s.Item.Cells;
            var region = aura ? s.Field : s.Area;
            var matches = aura ? s.Targets : s.Neighbors;
            int extra = s.Has("mag") && Area(w) ? 1 : 0;
            bool boundary = false, corner = false;
            foreach (var p in cells)
            {
                if (w is Row or Column)
                {
                    if (w == Row) for (int x = x0; x <= x1; x++) region.Add(new(x, p.Y));
                    else for (int y = y0; y <= y1; y++) region.Add(new(p.X, y));
                }
                else if (Direction(w))
                {
                    var dir = Shapes.Steps[s.Item.Turn];
                    for (int sign = 1; sign >= (s.Has("mirror") ? -1 : 1); sign -= 2)
                    {
                        if (cells.Contains(p.Shift(dir, sign))) continue;
                        int start = w == TwoAhead ? 2 : 1;
                        for (int n = start; n <= (w == Ray ? x1 - x0 + y1 - y0 : start + extra); n++)
                        {
                            var q = p.Shift(dir, n * sign);
                            region.Add(q);
                            if (w == Ray && map.ContainsKey(q)) break;
                        }
                    }
                }
                else
                {
                    int r = (w == Radius ? 2 : 1) + extra;
                    for (int dx = -r; dx <= r; dx++) for (int dy = -r; dy <= r; dy++)
                        {
                            if (w switch
                            {
                                Diagonal => dx * dy != 0,
                                Around or Diverse or Crafted => true,
                                _ => Math.Abs(dx) + Math.Abs(dy) <= r
                            }) region.Add(new(p.X + dx, p.Y + dy));
                        }
                }
                bool bx = !plan.Land.Contains(new(p.X - 1, p.Y)) || !plan.Land.Contains(new(p.X + 1, p.Y));
                bool by = !plan.Land.Contains(new(p.X, p.Y - 1)) || !plan.Land.Contains(new(p.X, p.Y + 1));
                boundary |= bx || by; corner |= bx && by;
            }
            region.ExceptWith(cells);
            region.IntersectWith(plan.Land);
            if (w == Linked)
            {
                var visit = new Queue<Cell>(region);
                while (visit.TryDequeue(out var q))
                    if (map.TryGetValue(q, out var neighbor) && (neighbor.Def.Kind == s.Def.Kind || neighbor.Has("wild")))
                        foreach (var c in neighbor.Item.Cells) foreach (var step in Shapes.Steps)
                            {
                                var next = c.Shift(step);
                                if (plan.Land.Contains(next) && !cells.Contains(next) && region.Add(next)) visit.Enqueue(next);
                            }
            }
            int occupied = 0;
            HashSet<Category> kinds = [];
            foreach (var q in region)
            {
                if (!map.TryGetValue(q, out var t)) continue;
                occupied++;
                if (aura ? !Match(t, a!.Target, a.Stat) : w switch
                {
                    Twin => t.Item.Key != s.Item.Key,
                    Lane => t.Def.Kind != Army || t.Item.Lane != s.Item.Lane,
                    Crafted => !t.Def.Crafted,
                    Linked => t.Def.Kind != s.Def.Kind && !t.Has("wild"),
                    _ => false
                }) continue;
                if (!matches.Contains(t.Item.Id)) matches.Add(t.Item.Id);
                kinds.Add(t.Def.Kind);
                if (t.Has("wild")) kinds.UnionWith([Army, Defense, Economy]);
            }
            if (aura) return;
            s.Count = w switch
            {
                Empty => region.Count - occupied,
                Filled => occupied,
                Boundary => boundary ? 1 : 0,
                Corner => corner ? 1 : 0,
                Alone => occupied == 0 ? 1 : 0,
                Enclosed => !boundary && occupied == region.Count ? 1 : 0,
                Center => cells.Any(c => Math.Abs(2 * c.X - x0 - x1) <= 1 && Math.Abs(2 * c.Y - y0 - y1) <= 1) ? 1 : 0,
                Depth => (s.Item.Pos!.Value.X - x0) / 2,
                Diverse => kinds.Count,
                Socket => s.Gear.Count,
                _ => matches.Count
            };
            // Only highlight cells and neighbors relevant to this condition. The
            // bounding box includes locked cells, which never qualify as empty.
            if (w == Empty) { region.RemoveWhere(map.ContainsKey); matches.Clear(); }
            if (w == Filled) region.RemoveWhere(q => !map.ContainsKey(q));
            if (w is Boundary or Corner or Center or Depth or Socket)
            {
                matches.Clear();
                region.Clear();
                if (w == Center) region.UnionWith(plan.Land.Where(q => Math.Abs(2 * q.X - x0 - x1) <= 1 && Math.Abs(2 * q.Y - y0 - y1) <= 1));
                if (w == Depth) region.UnionWith(plan.Land.Where(q => q.X < s.Item.Pos!.Value.X && cells.Any(c => c.Y == q.Y)));
                if (w is Boundary or Corner)
                    region.UnionWith(cells.Where(q => Shapes.Steps.Any(d => !plan.Land.Contains(q.Shift(d)))));
            }
        }
    }

    public static Readout Resolve(Plan p)
    {
        var r = new Readout();
        foreach (var i in p.Active.OrderBy(i => i.Id))
            r.Sites.Add(i.Id, new(i, p.Gear(i.Id).Select(g => g.Key).ToHashSet()));
        var layout = new Layout(p, r);
        var chief = p.Leader;
        foreach (var s in r.Sites.Values)
        {
            layout.Select(s, false);
            if (s.Def.Aura != null) layout.Select(s, true);
            s.Word = Math.Min(80, s.Count * s.Item.Value * (chief == Chief.Perfectionist ? 1.5 : 1));
        }
        // Boost links read only the source's native keyword. No modifier reads another modifier.
        foreach (bool boosting in new[] { true, false })
            foreach (var s in r.Sites.Values)
            {
                var a = s.Def.Aura;
                if (boosting != (a?.Stat == Boost)) continue;
                double level = 1 + s.Item.Level * (p.Race == PrototypeA.Race.Dwarves ? .35 : .22);
                s.Strength = level * (chief == Chief.Perfectionist ? .85 : 1) * (1 + Math.Min(120, s.Word * (1 + Math.Min(100, s.Get(Boost)) / 100)) / 100)
                    * (s.Has("amp") ? 1.6 : 1);
                if (a == null) continue;
                foreach (var id in s.Targets)
                {
                    var target = r.Sites[id];
                    target.Added[a.Stat] = target.Get(a.Stat) + s.Effect;
                    target.Sources.Add($"{s.Def.Name} +{s.Effect:0.#}{Unit(a.Stat)} {a.Stat}");
                }
            }
        double food = 3, gold = 0;
        foreach (var s in r.Sites.Values)
        {
            var d = s.Def;
            s.Gold = (d.Gold * s.Strength + s.Get(Profit)) * (chief == Chief.Merchant ? 1.25 : 1) * (s.Has("tax") ? 1.6 : 1) + (s.Has("coin") ? 4 : 0);
            s.Food = d.Food * s.Strength + s.Get(Bonus.Food) + (s.Has("salt") ? 4 : 0);
            food += s.Food; gold += s.Gold;
            if (d.Body is not { } body) continue;
            s.Demand = Math.Max(0, d.Demand - (int)s.Get(Supply));
            r.Demand += s.Demand;
            double factor = d.Kind == Defense ? s.Strength * (chief == Chief.Castellan ? 1.35 : 1) : 1;
            double Mod(Bonus key) => 1 + Math.Min(150, s.Get(key)) / 100;
            s.Copies = d.Kind == Army ? 0 : Math.Min(5, d.Copies + (int)s.Get(Capacity) + (s.Has("extra") ? 1 : 0));
            s.Hp = (int)Math.Round(body.Hp * (d.Kind == Defense ? 1.30 : 1) * factor * Mod(Health) * (s.Has("reinforce") ? 1.65 : 1) * (s.Has("draft") ? .7 : 1)
                * (s.Has("elite") ? 1.6 : 1) * (s.Has("boots") ? .9 : 1));
            s.Hit = (int)Math.Round(body.Hit * (d.Kind == Defense ? 1.12 : 1) * factor * Mod(Power) * (s.Has("draft") ? .7 : 1) * (s.Has("elite") ? 1.4 : 1));
            s.Armor = Math.Min(120, body.Armor + (int)s.Get(Armor) + (s.Has("plate") ? 32 : 0));
            s.Speed = body.Speed * Mod(Bonus.Speed) * (s.Has("plate") ? .8 : 1) * (s.Has("boots") ? 1.45 : 1);
            s.Reach = Math.Min(20, body.Range + (int)s.Get(Reach) + (s.Has("scope") ? 3 : 0));
            s.Delay = Math.Max(3, (int)Math.Round(body.Delay / Mod(Haste) / (s.Has("rapid") ? 1.4 : 1) / (s.Has("scope") ? .85 : 1)));
        }
        r.Food = (int)Math.Floor(food); r.Gold = Math.Min(35, (int)Math.Floor(gold));
        foreach (var s in r.Troops)
            s.Rate = Math.Min(8, s.Def.Rate * s.Strength * (1 + Math.Min(125, s.Get(Recruit)) / 100) *
                (chief == Chief.General ? 1.25 : chief == Chief.Castellan ? .85 : 1) * (s.Has("draft") ? 1.7 : 1) *
                (s.Has("elite") ? .75 : 1) * (s.Has("clock") ? 1.35 : 1) * (s.Demand > 0 ? r.Supply : 1));
        return r;
    }
}
