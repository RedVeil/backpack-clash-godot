using System.Text.Json.Serialization;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using static BackpackClash.Simulation.CityDefense.Kind;

namespace BackpackClash.Simulation.CityDefense;

public sealed record BattleRules(int TowerPercent = 100, bool Contest = false)
{
    public static readonly BattleRules Default = new(115);
    public int TowerHit(int hit) => (hit * TowerPercent + 50) / 100;
}

public sealed class Fort
{
    public int Gate = Battle.GateHp, Hp = Battle.BastionHp, Sent;
}

public readonly record struct LanePoints(decimal North, decimal Center, decimal South)
{
    public decimal this[int lane] => lane switch
    {
        0 => North, 1 => Center, 2 => South, _ => throw new ArgumentOutOfRangeException(nameof(lane))
    };
}

// Omitting default additions keeps checksums of pre-frontline reports verifiable.
public record Score(int Bastions, int Gold, int Stone, int Food,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] LanePoints Lanes = default)
{
    [JsonIgnore] public int Economy => Gold * 5 + Stone * 3 + Food * 2;
    [JsonIgnore] public decimal Territory => Lanes.North + Lanes.Center + Lanes.South;
    [JsonIgnore] public int BastionPoints => Bastions * 1000;
    [JsonIgnore] public int BasePoints => BastionPoints + Economy;
    public decimal Total => BasePoints + Territory;
    public int Purse => Math.Min(4, Gold / 20);
}
public record Report(int Outcome, int Tick, bool Conquest, Score Home, Score Away,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Territorial = false)
{
    [JsonIgnore] public bool DecidedByControl => !Conquest && Home.BasePoints.CompareTo(Away.BasePoints) != Outcome;
}

public sealed class Soldier(int side, int lane, int file, int distance, Site? site)
{
    public readonly int Side = side, Lane = lane, File = file;
    public readonly Site? Origin = site;
    public Design Def => Origin?.Def ?? Book.Militia;
    public int Max => Origin?.Health ?? Def.Health;
    public int Hit => Origin?.Hit ?? Def.Hit;
    public int Hp = site?.Health ?? Book.Militia.Health;
    public int Distance = distance, Next, Ready, Poison, Burn, Slow, Damage;
}

public record Shot(int Tick, int Side, double X, double Y, double ToX, double ToY, string Key);

/// <summary>One continuous distance coordinate per joined road. Movement uses
/// three files, attacks use the whole width. Resolve hits simultaneously.</summary>
public sealed class Battle
{
    public const int Hz = 10, Limit = 900, GateHp = 105, BastionHp = 190;
    public const decimal MaxLanePointsPerSecond = 5m;
    public readonly Frontline[] Fronts = new Frontline[3];
    public bool Territorial { get; }
    public readonly Layout[] Layouts;
    public readonly int[] TowerDamage = new int[2];
    readonly BattleRules rules;
    public City Home { get; }
    public City Away { get; }
    public readonly Fort[][] Forts = [[new(), new(), new()], [new(), new(), new()]];
    public readonly Cell[][] Roads = new Cell[3][];
    public readonly List<Soldier>[] Troops = [[], [], []];
    public readonly List<Shot> Shots = [];
    readonly Dictionary<int, int>[] ready = [[], []], rotation = [[], []];
    readonly int[,] goods = new int[2, 3], hits = new int[2, 3];
    public int Tick { get; private set; }
    public Report? Result { get; private set; }

    public Battle(City home, City away, BattleRules? settings = null) : this(home, away, true, settings) { }

    internal Battle(City home, City away, bool territorial, BattleRules? settings = null)
    {
        rules = settings ?? BattleRules.Default;
        Territorial = territorial;
        Home = home; Away = away;
        Layouts = [new(home), new(away)];
        for (int l = 0; l < 3; l++)
        {
            Roads[l] = [.. Layouts[0].Paths[l], .. Layouts[1].Paths[l].Reverse().Select(c => Terrain.World(1, c))];
            int bridge = Layouts[0].Paths[l].Length * 100 - 50;
            Fronts[l] = new(bridge, Length(l) - bridge);
            if (rules.Contest)
            {
                int lane = l;
                Fronts[l].Protected = (side, distance) =>
                {
                    var (x, y) = Point(lane, side == 0 ? distance : Length(lane) - distance);
                    if (side == 0) x = 2 * Terrain.RiverX - 1 - x;
                    return Layouts[1 - side].Sites.Values.Any(t => t.Active && t.Def.Kind == Tower && t.Covers(x, y));
                };
            }
            for (int s = 0; s < 2; s++) Spawn(s, l, null);
        }
    }

    public int Length(int lane) => (Roads[lane].Length - 1) * 100;
    public bool Open(int lane) => Forts[0][lane].Hp > 0 && Forts[1][lane].Hp > 0;
    public Score Score(int side) => new(Forts[side].Count(f => f.Hp > 0), goods[side, 0], goods[side, 1], goods[side, 2],
        new(Fronts[0].Earned(side), Fronts[1].Earned(side), Fronts[2].Earned(side)));
    public double Progress(int side, Site site) => !site.Active || site.Period == 0 ? 0 :
        site.Def.Kind == Tower ? Math.Clamp(1.0 - (ready[side].GetValueOrDefault(site.Item.Id) - Tick) / (double)site.Period, 0, 1)
        : (Tick % site.Period) / (double)site.Period;

    public (double X, double Y) Point(int lane, int distance)
    {
        var path = Roads[lane];
        int d = Math.Clamp(distance, 0, Length(lane)), i = Math.Min(path.Length - 2, d / 100);
        double t = (d - i * 100) / 100.0;
        return (path[i].X + (path[i + 1].X - path[i].X) * t, path[i].Y + (path[i + 1].Y - path[i].Y) * t);
    }
    public (double X, double Y) Position(Soldier u) => Point(u.Lane, u.Side == 0 ? u.Distance : Length(u.Lane) - u.Distance);

    void Spawn(int side, int lane, Site? site)
    {
        var fort = Forts[side][lane];
        int file = fort.Sent++ % 3;
        int d = 100;
        foreach (var u in Troops[lane])
            if (u.Side == side && u.File == file) d = Math.Min(d, u.Distance - 45);
        Troops[lane].Add(new(side, lane, file, d, site));
    }
    void Produce(int side)
    {
        if (Tick % Book.Militia.Period == 0)
            for (int lane = 0; lane < 3; lane++) if (Open(lane)) Spawn(side, lane, null);
        foreach (var site in Layouts[side].Sites.Values)
        {
            if (!site.Active || site.Period <= 0) continue;
            int id = site.Item.Id;
            if (site.Def.Kind == Tower)
            {
                if (ready[side].GetValueOrDefault(id) <= Tick && Fire(side, site)) ready[side][id] = Tick + site.Period;
                continue;
            }
            if (Tick % site.Period != 0) continue;
            if (site.Def.Kind == Economy)
                goods[side, site.Item.Key switch { "market" => 0, "mine" => 1, _ => 2 }] += site.Yield;
            else
            {
                int[] lanes = site.Nearest(Open);
                if (lanes.Length == 0) continue;
                int cursor = rotation[side].GetValueOrDefault(id);
                for (int i = 0; i < site.Yield; i++) Spawn(side, lanes[cursor++ % lanes.Length], site);
                rotation[side][id] = cursor;
            }
        }
    }
    void Strike(Soldier target, int hit, Site? source)
    {
        bool tower = source?.Def.Kind == Tower;
        int damage = Math.Max(1, (tower ? rules.TowerHit(hit) : hit) - (target.Origin?.Armor ?? 0));
        if (tower) TowerDamage[1 - target.Side] += Math.Clamp(target.Hp - target.Damage, 0, damage);
        target.Damage += damage;
        if (source?.Poison == true) target.Poison = Tick + 30;
        if (source?.Slow == true) target.Slow = Tick + 20;
        if (source?.Burn == true) target.Burn = Tick + 20;
    }
    bool Fire(int side, Site site)
    {
        Soldier? target = null;
        int best = int.MinValue;
        foreach (var group in Troops)
            foreach (var u in group)
            {
                if (u.Side == side || !Open(u.Lane)) continue;
                var (x, y) = Position(u);
                if (!site.Covers(side == 0 ? x : Terrain.RiverX * 2 - 1 - x, y)) continue;
                int priority = site.Item.Key == "cannon" ? u.Hp : u.Distance - Length(u.Lane);
                if (priority > best) { best = priority; target = u; }
            }
        if (target == null) return false;
        var origin = Terrain.World(side, site.Cells[0]);
        var end = Position(target);
        Shots.Add(new(Tick, side, origin.X, origin.Y, end.X, end.Y, site.Item.Key));
        Strike(target, site.Hit, site);
        if (site.Item.Key is "mortar" or "bolt")
        {
            int pierced = 0;
            foreach (var other in Troops[target.Lane])
            {
                if (other.Side == side || other == target) continue;
                int gap = target.Distance - other.Distance;
                if (site.Item.Key == "mortar" ? Math.Abs(gap) <= 120 : gap is >= 0 and <= 200 && pierced++ < 2)
                    Strike(other, site.Hit, site);
            }
        }
        return true;
    }

    void March(int lane, int side)
    {
        int length = Length(lane);
        var defenders = Forts[side][lane];
        var opposing = Forts[1 - side][lane];
        var units = Troops[lane];
        Soldier? front = null;
        foreach (var u in units)
            if (u.Side != side && (front == null || u.Distance > front.Distance)) front = u;
        int enemy = length - (front?.Distance ?? -1000);
        int fort = length - (opposing.Gate > 0 ? 100 : 0);
        if (front != null && enemy <= 320 && Tick % 12 == 0)
        {
            Strike(front, defenders.Gate > 0 ? 7 : 4, null);
            var from = Point(lane, side == 0 ? 0 : length);
            var to = Position(front);
            Shots.Add(new(Tick, side, from.X, from.Y, to.X, to.Y, "fort"));
        }
        Span<int> space = stackalloc int[3];
        space.Fill(Math.Min(fort - 36, enemy - 42));
        foreach (var u in units)
        {
            if (u.Side != side) continue;
            u.Next = u.Distance;
            int reach = u.Def.Reach;
            bool duel = enemy - u.Distance <= reach;
            if (duel || fort - u.Distance <= reach)
            {
                if (u.Ready > Tick) { space[u.File] = u.Distance - 45; continue; }
                u.Ready = Tick + u.Def.Delay;
                if (duel) Strike(front!, u.Hit, u.Origin);
                else hits[1 - side, lane] += u.Hit * (u.Def.Key == "siege" ? 3 : 1);
                var a = Position(u);
                var b = duel ? Position(front!) : Point(lane, side == 0 ? fort : length - fort);
                Shots.Add(new(Tick, side, a.X, a.Y, b.X, b.Y, u.Def.Key));
            }
            else
            {
                int step = u.Slow > Tick ? u.Def.Speed / 2 : u.Def.Speed;
                u.Next = Math.Max(u.Distance, Math.Min(space[u.File], u.Distance + step));
            }
            space[u.File] = u.Next - 45;
        }
    }

    public void Step()
    {
        if (Result != null) return;
        Tick++;
        Shots.RemoveAll(e => Tick - e.Tick >= 4);
        Array.Clear(hits);
        Produce(0);
        Produce(1);
        for (int lane = 0; lane < 3; lane++)
        {
            if (!Open(lane)) continue;
            var units = Troops[lane];
            units.Sort((a, b) => b.Distance != a.Distance ? b.Distance.CompareTo(a.Distance) :
                a.File != b.File ? a.File.CompareTo(b.File) : a.Side.CompareTo(b.Side));
            March(lane, 0);
            March(lane, 1);
            foreach (var u in units)
            {
                u.Distance = u.Next;
                u.Hp -= u.Damage;
                if (Tick % 10 == 0) u.Hp -= (u.Poison > Tick ? 4 : 0) + (u.Burn > Tick ? 6 : 0);
                u.Damage = 0;
            }
            units.RemoveAll(u => u.Hp <= 0);
            for (int s = 0; s < 2; s++)
            {
                var f = Forts[s][lane];
                if (f.Gate > 0) f.Gate = Math.Max(0, f.Gate - hits[s, lane]);
                else f.Hp = Math.Max(0, f.Hp - hits[s, lane]);
            }
            if (!Open(lane)) units.Clear();
        }
        // Sample after all damage and lane closures, even on the final whole second.
        if (Territorial)
            for (int lane = 0; lane < 3; lane++)
                Fronts[lane].Update(Troops[lane], Forts[0][lane].Hp > 0, Forts[1][lane].Hp > 0, Tick);
        var a = Score(0);
        var b = Score(1);
        bool conquest = a.Bastions <= 1 || b.Bastions <= 1;
        if (conquest || Tick >= Limit || !Enumerable.Range(0, 3).Any(Open))
            Result = new(conquest ? a.Bastions.CompareTo(b.Bastions) : a.Total.CompareTo(b.Total), Tick, conquest, a, b, Territorial);
    }

    public Report Finish()
    {
        while (Result == null) Step();
        return Result;
    }
}
