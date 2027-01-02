namespace BackpackClash.Simulation.Kingdoms;

public sealed class LaneScore
{
    public int Bastion { get; set; } = Battle.Hp;
    public int Sent { get; set; }
    public int Kills { get; set; }
    public int Damage { get; set; }
    public int Defense { get; set; }
    public int Redirected { get; set; }
    public int Fell { get; set; }
}
public record Report(int Outcome, int Ticks, LaneScore[][] Lanes, int Peak, int Stalled, Dictionary<int, int> Contributions);
public record Flash(int Tick, int Lane, int X, int Y, int ToX, int ToY, string Type, int Side);

/// <summary>Locations in hundredths of a field unit, always measured from the owner's end.</summary>
public sealed class Actor(int side, int lane, int x, int y, Site? site, int hp, bool structure, bool guard = false, int stationY = 0)
{
    public readonly int StationY = stationY;
    public readonly int Side = side, Lane = lane, Home = x, Max = hp;
    public int X = x, Y = y, Health = hp, Ready, Slow, Poison, Wait, NextX = x, NextY = y;
    public readonly Site? Site = site;
    public readonly bool Structure = structure, Guard = guard;
    public bool Bastion => Site == null;
    public bool Wall => Structure && Site?.Def.Role is "wall" or "gate";
    public bool Local => Guard || Structure;
    public int ScreenX => Side == 0 ? X : Battle.Length - X;
    public int Reach => Guard ? 200 : (Site?.Reach ?? 0) * 100;
    public int Distance(Actor b)
    {
        int dx = Math.Abs(X - (Side == b.Side ? b.X : Battle.Length - b.X));
        int dy = Bastion || b.Bastion || Wall || b.Wall ? 0 : Math.Abs(Y - b.Y);
        return Math.Max(dx, dy) + Math.Min(dx, dy) * 2 / 5;
    }
}

public sealed class Battle
{
    public const int Hz = 10, Interval = 140, Limit = 1080, Length = 6000, Hp = 460;
    public readonly LaneScore[][] Scores = [[new(), new(), new()], [new(), new(), new()]];
    public readonly List<Actor>[] Fronts = [[], [], []];
    public readonly List<Flash> Events = [];
    public readonly Readout[] Stats;
    public readonly Plan[] Plans;
    public int Tick { get; private set; }
    public int Wave { get; private set; }
    public Report? Result { get; private set; }
    public bool Closed(int lane) => Scores[0][lane].Bastion == 0 || Scores[1][lane].Bastion == 0;
    readonly Dictionary<int, double>[] stock = [[], []];
    readonly Dictionary<int, int> contributions = [];
    readonly List<(Actor From, Actor To, int Hit)> strikes = [];
    readonly int[,] arrivals = new int[2, 3];
    readonly int offset;
    readonly List<(Actor Target, bool Slow)> effects = [];
    int peak, stalled;

    public Battle(Plan player, Plan enemy)
    {
        Plans = [player, enemy];
        Stats = [Spatial.Resolve(player), Spatial.Resolve(enemy)];
        offset = (int)(player.Stream("combat").NextUint32() % 7);
        for (int side = 0; side < 2; side++)
        {
            for (int lane = 0; lane < 3; lane++) Fronts[lane].Add(new(side, lane, 0, 0, null, Hp, true));
            foreach (var d in Plans[side].Posts.OrderBy(x => x.Id).ThenBy(x => x.Copy))
            {
                var s = Stats[side].Sites[d.Id];
                Fronts[d.Lane].Add(new(side, d.Lane, d.X * 100, d.Y * 100, s, s.Hp, true));
            }
        }
        Reinforce();
    }
    void Reinforce()
    {
        Wave++;
        int[] open = Enumerable.Range(0, 3).Where(i => !Closed(i)).ToArray();
        if (open.Length == 0) return;
        Array.Clear(arrivals);
        for (int side = 0; side < 2; side++)
        {
            int balance = Wave % open.Length;
            foreach (var s in Stats[side].Troops)
            {
                int id = s.Item.Id;
                double total = stock[side].GetValueOrDefault(id) + s.Output(Wave, open.Length < 3);
                int number = (int)Math.Floor(total + 1e-8);
                stock[side][id] = total - number;
                for (int n = 0; n < number; n++)
                {
                    int lane = s.Item.Lane;
                    if (Closed(lane))
                    {
                        int preferred = Plans[side].Fallback;
                        lane = preferred >= 0 && !Closed(preferred) ? preferred : open[balance++ % open.Length];
                        Scores[side][lane].Redirected++;
                    }
                    int i = arrivals[side, lane]++;
                    int row = ((i * 3 + offset + Wave) % 7) - 3;
                    var u = new Actor(side, lane, Math.Max(0, 300 - i / 7 * 85), row * 91, s, s.Hp, false);
                    Fronts[lane].Add(u);
                    Scores[side][lane].Sent++;
                    Flash(u, u, "wave");
                }
            }
        }
        foreach (int lane in open)
        {
            var line = Fronts[lane];
            foreach (var fort in line.Where(a => a.Structure && a.Site?.Def.Role == "guard").ToArray())
            {
                int count = line.Count(a => a.Guard && a.Site == fort.Site && a.Home == fort.X && a.StationY == fort.Y && a.Side == fort.Side);
                for (int j = count; j < 2; j++)
                {
                    line.Add(new(fort.Side, lane, fort.X, 100 - j * 200, fort.Site!, fort.Max / 2, false, true, fort.Y));
                    Scores[fort.Side][lane].Sent++;
                }
            }
        }
    }
    void Flash(Actor a, Actor b, string type) => Events.Add(new(Tick, a.Lane, a.ScreenX, a.Y, b.ScreenX, b.Y, type, a.Side));
    public static int? Verdict(LaneScore[][] scores, bool timeout)
    {
        int left = scores[0].Count(s => s.Bastion > 0), right = scores[1].Count(s => s.Bastion > 0);
        if (left <= 1 || right <= 1) return left <= 1 && right <= 1 ? 0 : left <= 1 ? -1 : 1;
        if (!timeout) return null;
        return left != right ? left.CompareTo(right) : scores[0].Sum(s => s.Bastion).CompareTo(scores[1].Sum(s => s.Bastion));
    }
    public void Step()
    {
        if (Result != null) return;
        if (Tick > 0 && Tick % Interval == 0) Reinforce();
        Tick++;
        Events.RemoveAll(e => Tick - e.Tick > 9);
        int alive = 0;
        for (int l = 0; l < 3; l++)
        {
            if (Closed(l)) continue;
            var line = Fronts[l];
            alive += line.Count;
            strikes.Clear(); effects.Clear();
            foreach (var u in line) Act(u, line);
            foreach (var (target, slow) in effects)
                if (slow) target.Slow = Tick + 20; else target.Poison = Tick + 30;
            foreach (var u in line) { u.X = u.NextX; u.Y = u.NextY; }
            foreach (var (a, b, hit) in strikes)
            {
                var score = Scores[a.Side][l];
                int actual = Math.Min(Math.Max(0, b.Health), hit);
                score.Damage += actual;
                if (a.Local) score.Defense += actual;
                if (a.Side == 0 && a.Site != null)
                    contributions[a.Site.Item.Id] = contributions.GetValueOrDefault(a.Site.Item.Id) + actual;
                b.Health -= hit;
            }
            foreach (var u in line)
            {
                if (u.Health > 0) continue;
                if (u.Bastion) Scores[u.Side][l].Fell = Tick;
                else if (!u.Structure) Scores[1 - u.Side][l].Kills++;
                Flash(u, u, u.Bastion ? "fall" : "death");
            }
            foreach (var u in line) if (u.Bastion) Scores[u.Side][l].Bastion = Math.Max(0, u.Health);
            line.RemoveAll(u => u.Health <= 0);
        }
        peak = Math.Max(peak, alive);
        if (Verdict(Scores, Tick >= Limit) is int outcome)
            Result = new(outcome, Tick, Scores, peak, stalled, contributions);
    }
    public Report Finish()
    {
        while (Result == null) Step();
        return Result;
    }
    void Act(Actor u, List<Actor> line)
    {
        if (u.Bastion) return;
        var s = u.Site!;
        if (!u.Structure && u.Poison >= Tick && Tick % 10 == 0)
            strikes.Add((line.First(b => b.Side != u.Side && b.Bastion), u, 4));
        if (u.Structure && (s.Hit == 0 || s.Def.Role == "guard")) return;
        Actor? target = null, patient = null;
        int best = int.MaxValue, block = Length;
        bool inspired = false;
        foreach (var b in line)
        {
            if (u.Side == b.Side)
            {
                if (b.Structure && b.Site?.Def.Role == "beacon" && b != u && u.Distance(b) <= b.Reach) inspired = true;
                if (s.Def.Role == "heal" && !b.Structure && b.Health < b.Max && u.Distance(b) <= u.Reach &&
                    (patient == null || b.Max - b.Health > patient.Max - patient.Health)) patient = b;
                continue;
            }
            if (u.Local && b.Structure) continue;
            if (u.Guard && Math.Abs(Length - b.X - u.Home) > s.Reach * 100) continue;
            int distance = u.Distance(b);
            if (b.Wall && Length - b.X >= u.X) block = Math.Min(block, Length - b.X - 65);
            if (u.Structure && distance > u.Reach) continue;
            int rank = distance;
            if (s.Def.Role == "siege" && b.Structure && distance <= u.Reach) rank -= 2000;
            if (rank < best) { target = b; best = rank; }
        }
        if (patient != null)
        {
            if (u.Ready <= Tick)
            {
                patient.Health = Math.Min(patient.Max, patient.Health + s.Hit);
                Flash(u, patient, "heal"); u.Ready = Tick + s.Delay;
            }
            return;
        }
        if (target == null) return;
        if (u.Distance(target) > u.Reach)
        {
            Move(u, target, block, line);
            return;
        }
        u.Wait = 0;
        if (u.Ready > Tick) return;
        u.Ready = Tick + (s.Has("axe") && u.Health * 2 < u.Max ? s.Delay * 6 / 10 : s.Delay);
        Flash(u, target, u.Reach >= 500 ? "bolt" : "strike");
        double hit = s.Hit * (inspired ? 1.3 : 1);
        if (s.Def.Role == "pike" && target.Site?.Def.Role == "horse") hit *= 2;
        if (s.Def.Role == "horse" && target.Reach >= 500 && !target.Structure) hit *= 1.7;
        if (s.Def.Role == "siege") hit *= target.Structure ? 2.8 : .65;
        if (s.Has("hammer")) hit *= target.Structure ? 1.8 : .9;
        if (s.Def.Role != "breaker") hit *= 100d / (100 + (target.Site?.Armor ?? 0));
        int damage = Math.Max(1, (int)Math.Round(hit));
        strikes.Add((u, target, damage));
        if (!target.Structure)
        {
            if (s.Def.Role == "slow" || s.Has("frost")) effects.Add((target, true));
            if (s.Has("venom")) effects.Add((target, false));
            if (s.Has("blood") || s.Def.Role == "drain")
                u.Health = Math.Min(u.Max, u.Health + Math.Min(target.Health, damage) * 3 / 10);
        }
        bool blast = s.Def.Role == "blast" || s.Has("shell"), pierce = s.Def.Role == "pierce" || s.Has("pierce");
        if (!blast && !pierce) return;
        Actor? behind = null;
        foreach (var other in line)
        {
            if (other == target || other.Side == u.Side || other.Structure || target.Distance(other) > 300) continue;
            if (blast) strikes.Add((u, other, damage * 4 / 10));
            if (pierce && other.X < target.X && (behind == null || other.X > behind.X)) behind = other;
        }
        if (behind != null) strikes.Add((u, behind, damage * 7 / 10));
    }
    void Move(Actor u, Actor goal, int block, List<Actor> line)
    {
        int dx = Length - goal.X - u.X, dy = goal.Bastion || goal.Wall ? 0 : goal.Y - u.Y;
        int speed = (int)Math.Round((u.Guard ? 28 : u.Site!.Speed) * 1.16 * (u.Slow >= Tick ? .5 : 1));
        int scale = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
        int nx = Math.Clamp(u.X + speed * dx / scale, 0, Length);
        int ny = u.Y + speed * dy / scale;
        if (block < Length) nx = Math.Min(nx, Math.Max(u.X, block));
        if (u.Guard) nx = Math.Clamp(nx, Math.Max(0, u.Home - u.Site!.Reach * 100), u.Home + u.Site!.Reach * 100);
        // Repel along the transverse axis. Allies can pass in a crush instead of queuing indefinitely.
        int push = 0;
        foreach (var b in line)
        {
            if (b == u || b.Structure || b.Side != u.Side) continue;
            if (Math.Abs(nx - b.X) < 80 && Math.Abs(ny - b.Y) < 77) push += ny >= b.Y ? 1 : -1;
        }
        u.NextX = nx;
        u.NextY = Math.Clamp(ny + Math.Sign(push) * Math.Min(12, speed / 2), -325, 325);
        if (u.NextX == u.X && u.NextY == u.Y) { if (++u.Wait == 30) stalled++; }
        else u.Wait = 0;
    }
}
