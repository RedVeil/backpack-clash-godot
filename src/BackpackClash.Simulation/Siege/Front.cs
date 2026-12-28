using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public enum Finish { Fighting, Repelled, Fallen, Timeout }
public record Hit(GridCoord From, GridCoord To, int Damage, bool Invader, int Tick, bool Ranged);
public record Incident(int Tick, Building Site, bool Destroyed);

public sealed class Fighter(Post order)
{
    public Post Order { get; } = order;
    public Soldier Stats { get; } = order.Unit.Stats();
    public bool Invader => Order.Attack;
    public GridCoord At { get; internal set; } = order.At;
    public GridCoord From { get; internal set; } = order.At;
    public int Health { get; internal set; } = order.Unit.Stats().Health;
    public int Moved { get; internal set; } = -100;
    public int Wounded { get; internal set; } = -100;
    public int Ready { get; internal set; }
    internal int Waiting;
    internal int RaidId;
    internal int Damage;
    public GridCoord? Aim { get; internal set; }

    internal int Gap(GridCoord c, int w = 1, int h = 1) =>
        Math.Max(0, Math.Max(At.X - c.X - w + 1, c.X - At.X - Stats.Width + 1)) +
        Math.Max(0, Math.Max(At.Y - c.Y - h + 1, c.Y - At.Y - Stats.Height + 1));
}

/// <summary>One field, one direction of invasion. No playback state or references to the other field.</summary>
public sealed partial class Front
{
    public Kingdom Land { get; }
    public IReadOnlyList<Fighter> Units { get; }
    private readonly List<Hit> _hits = [];
    private readonly List<Incident> _events = [];
    public IReadOnlyList<Hit> Hits => _hits;
    public IReadOnlyList<Incident> Events => _events;
    public Finish Result { get; private set; }
    public int Tick { get; private set; }
    public int Raiders => Units.Count(u => u.Invader && u.Health > 0);
    public int Defenders => Units.Count(u => !u.Invader && u.Health > 0);
    public int Health(Building b) => _hp[b.Id];
    public int Keep => _hp[1];
    public int KeepDamage => Site.Keep.Spec().Health - Keep;
    public int Raids => Land.City.Count(b => b.Kind < Site.Wall && Health(b) == 0);
    public int Breaches => Land.City.Count(b => b.Kind.Barrier() && Health(b) == 0);
    public int KeepLoss => (KeepDamage * 22 + Site.Keep.Spec().Health - 1) / Site.Keep.Spec().Health;
    public int RaidLoss => Math.Min(16, Raids * 3);
    public int Loss => Math.Min(42, KeepLoss + RaidLoss + Pressure);
    public int Pressure { get; }
    private readonly int[] _hp, _damage;
    private readonly int[] _structures = new int[Width * Height];
    private readonly Fighter?[] _occupied = new Fighter?[Width * Height];
    private readonly GridCoord[][] _cells;

    internal Front(Kingdom land, Kingdom opponent, int round)
    {
        Land = land;
        Pressure = (opponent.Posts.Any(p => p.Attack) ? round : 0)
            + (!land.Posts.Any(p => p.Attack) ? 8 : 0);
        _hp = new int[land.City.Length + 1];
        _damage = new int[_hp.Length];
        _cells = new GridCoord[_hp.Length][];
        foreach (var b in land.City)
        {
            _hp[b.Id] = b.MaxHealth;
            _cells[b.Id] = b.Cells;
            foreach (var c in _cells[b.Id]) _structures[c.Index()] = b.Id;
        }
        Units = opponent.Posts.Where(p => p.Attack).Concat(land.Posts.Where(p => !p.Attack)).Select(p => new Fighter(p)).ToArray();
        foreach (var u in Units) Occupy(u, u);
        if (Raiders == 0) Result = Finish.Repelled;
    }

    private void Occupy(Fighter u, Fighter? occupant)
    {
        for (int y = 0; y < u.Stats.Height; y++)
            for (int x = 0; x < u.Stats.Width; x++)
                _occupied[u.At.Offset(x, y).Index()] = occupant;
    }

    internal void Step()
    {
        if (Result != Finish.Fighting) return;
        Tick++;
        _hits.RemoveAll(h => Tick - h.Tick > 6);
        if (Tick % 18 == 1)
        {
            foreach (var b in Land.City)
            {
                if (b.Kind is not (Site.Keep or Site.Tower) || Health(b) == 0) continue;
                bool tower = b.Kind == Site.Tower;
                var origin = _cells[b.Id].First();
                var victim = Units.Where(u => u.Invader && u.Health > 0)
                    .MinBy(u => _cells[b.Id].Min(c => u.Gap(c)));
                if (victim == null || _cells[b.Id].Min(c => victim.Gap(c)) > b.Kind.Reach()) continue;
                int dmg = tower ? 14 : 12;
                victim.Damage += dmg;
                _hits.Add(new(origin, victim.At, dmg, false, Tick, true));
            }
        }

        // All strikes due this tick land together, including mutual kills.
        foreach (var u in Units)
            if (u.Health > 0 && u.Ready <= Tick) Act(u);
        foreach (var u in Units)
        {
            if (u.Damage == 0) continue;
            u.Wounded = Tick;
            u.Health = Math.Max(0, u.Health - u.Damage);
            u.Damage = 0;
            if (u.Health == 0) Occupy(u, null);
        }
        for (int i = 1; i < _hp.Length; i++)
        {
            if (_damage[i] == 0) continue;
            var b = Land.City[i - 1];
            if (!Events.Any(e => e.Site.Id == i)) _events.Add(new(Tick, b, false));
            _hp[i] = Math.Max(0, _hp[i] - _damage[i]);
            _damage[i] = 0;
            if (_hp[i] > 0) continue;
            _events.Add(new(Tick, b, true));
            foreach (var c in _cells[i]) _structures[c.Index()] = 0;
        }
        Result = Keep == 0 ? Finish.Fallen : Raiders == 0 ? Finish.Repelled :
            Tick >= Seconds * TickRate ? Finish.Timeout : Finish.Fighting;
    }

    private void Act(Fighter u)
    {
        var stats = u.Stats;
        u.Aim = null;
        u.Ready = Tick + 3;
        Fighter? enemy = null;
        int closest = int.MaxValue;
        foreach (var other in Units)
        {
            if (other.Invader == u.Invader || other.Health == 0) continue;
            int d = u.Gap(other.At, other.Stats.Width, other.Stats.Height);
            if (d >= closest || d > (u.Invader ? 5 : 8)) continue;
            if (!u.Invader && other.At.Distance(u.Order.At) > 8 && d > stats.Reach) continue;
            if (d <= stats.Reach && !ClearShot(u.At, other.At, !u.Invader)) continue;
            if (u.Order.Unit == Product.Ram && u.Invader && d > 1) continue;
            closest = d;
            enemy = other;
        }
        if (enemy != null && closest <= stats.Reach && (u.Order.Unit != Product.Ram || !u.Invader))
        {
            Strike(u, enemy.At, stats.Damage);
            enemy.Damage += stats.Damage;
            return;
        }

        if (!u.Invader)
        {
            var destination = enemy?.At ?? u.Order.At;
            if (u.At != destination)
            {
                var step = Route(u, destination, false);
                if (step.Distance(u.Order.At) <= 8) Advance(u, step);
            }
            return;
        }

        // A column in an exposed pocket raids one site en route. Rams prioritize the Keep.
        if (u.RaidId == 0 && u.Order.Unit != Product.Ram)
        {
            int best = 7;
            foreach (var b in Land.City)
            {
                if (b.Kind >= Site.Wall || Health(b) == 0 || b.At.X + 2 < u.At.X) continue;
                int d = _cells[b.Id].Min(c => u.Gap(c));
                if (d >= best) continue;
                best = d;
                u.RaidId = b.Id;
            }
        }
        int target = u.RaidId > 0 && _hp[u.RaidId] > 0 ? u.RaidId : 1;
        var goal = _cells[target].MinBy(c => u.Gap(c));
        if (enemy != null && u.Order.Unit != Product.Ram) goal = enemy.At;
        else if (u.Gap(goal) <= stats.Reach && ClearShot(u.At, goal, false))
        {
            Bash(u, target, goal);
            return;
        }
        if (enemy != null && closest <= stats.Reach && u.Gap(goal) > 1)
        {
            Strike(u, enemy.At, stats.Damage);
            enemy.Damage += stats.Damage;
            return;
        }
        var next = Route(u, goal, true);
        int obstacle = Obstacle(u, next);
        if (obstacle > 0) Bash(u, obstacle, _cells[obstacle].MinBy(c => u.Gap(c)));
        else Advance(u, next);
    }

    private void Bash(Fighter u, int id, GridCoord target)
    {
        int damage = u.Order.Unit switch { Product.Ram => id == 1 ? 34 : 65, Product.Archer => 5, _ => u.Stats.Damage };
        _damage[id] += damage;
        Strike(u, target, damage);
    }

    private void Strike(Fighter u, GridCoord c, int damage)
    {
        u.Aim = c;
        u.Ready = Tick + u.Stats.StrikeTicks;
        _hits.Add(new(u.At, c, damage, u.Invader, Tick, u.Stats.Reach > 1));
    }

    private void Advance(Fighter u, GridCoord next)
    {
        if (next == u.At || Obstacle(u, next) != 0 || Traffic(u, next))
        {
            u.Waiting++;
            return;
        }
        Occupy(u, null);
        u.Waiting = 0;
        u.From = u.At;
        u.At = next;
        Occupy(u, u);
        u.Moved = Tick;
        u.Ready = Tick + u.Stats.MoveTicks;
    }
}
