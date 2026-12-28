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
    internal int BestDistance = int.MaxValue;
    internal int LastProgress;
    internal int RaidId;
    internal int Damage;
    public int TravelTicks { get; internal set; } = 1;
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
    public int RaidLoss => Math.Min(14, Raids * 2);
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
        if (Tick % 14 == 1)
        {
            foreach (var b in Land.City)
            {
                if (b.Kind.Reach() == 0 || Health(b) == 0) continue;
                var origin = b.At;
                Fighter? victim = null;
                int best = int.MaxValue;
                bool bolt = b.Kind == Site.Ballista;
                foreach (var other in Units)
                {
                    if (!other.Invader || other.Health <= 0) continue;
                    int distance = Gap(other, b.Id);
                    int score = distance - (bolt && other.Order.Unit is Product.Guard or Product.Knight or Product.Ram ? 10 : 0);
                    if (distance > b.Kind.Reach() || score >= best || !ClearShot(origin, other.At, true)) continue;
                    victim = other;
                    best = score;
                }
                if (victim == null) continue;
                int dmg = bolt ? victim.Order.Unit == Product.Ram ? 42 : best < 0 ? 24 : 6 : b.Kind == Site.Tower ? 11 : 17;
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
            _fields.Clear();
            foreach (var c in _cells[i]) _structures[c.Index()] = 0;
        }
        Result = Keep == 0 ? Finish.Fallen : Raiders == 0 ? Finish.Repelled :
            Tick >= Seconds * TickRate ? Finish.Timeout : Finish.Fighting;
    }

    private int Gap(Fighter u, int id)
    {
        int distance = int.MaxValue;
        foreach (var c in _cells[id]) distance = Math.Min(distance, u.Gap(c));
        return distance;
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
            if (d >= closest || d > (u.Invader ? 4 : 7)) continue;
            if (!u.Invader && other.At.Distance(u.Order.At) > 8 && d > stats.Reach) continue;
            if (d > 1 && !ClearShot(u.At, other.At, !u.Invader)) continue;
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

        // Do not chase a unit indefinitely along the other bank. If this
        // column has made no progress, resume the direct siege until contact.
        if (u.Invader && Tick - u.LastProgress > 100 && closest > stats.Reach)
        {
            enemy = null;
            u.RaidId = -1;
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
            int best = 5;
            foreach (var b in Land.City)
            {
                if (b.Kind >= Site.Wall || Health(b) == 0 || b.At.X + 2 < u.At.X || b.At.Distance(u.At) > 10) continue;
                int d = Gap(u, b.Id);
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
        var next = enemy == null && target == 1 || u.Order.Unit == Product.Ram
            ? March(u) : Route(u, goal, true);
        if (next == u.At || u.Waiting > 5)
        {
            u.RaidId = -1;
            next = March(u);
        }
        if (enemy != null && u.Order.Unit == Product.Ram && Traffic(u, next) && Obstacle(u, next) == 0)
        {
            Strike(u, enemy.At, stats.Damage);
            enemy.Damage += stats.Damage;
            return;
        }
        int obstacle = Obstacle(u, next);
        if (obstacle > 0) Bash(u, obstacle, _cells[obstacle].MinBy(c => u.Gap(c)));
        else Advance(u, next);
    }

    private void Bash(Fighter u, int id, GridCoord target)
    {
        int damage = u.Order.Unit switch
        {
            Product.Ram => id == 1 ? 55 : Land.City[id - 1].Kind < Site.Wall ? 45 : 90,
            Product.Archer => 5,
            _ => u.Stats.Damage
        };
        _damage[id] += damage;
        Strike(u, target, damage);
    }

    private void Strike(Fighter u, GridCoord c, int damage)
    {
        u.LastProgress = Tick;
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
        if (u.Invader && Gap(u, 1) < u.BestDistance)
        {
            u.BestDistance = Gap(u, 1);
            u.LastProgress = Tick;
        }
        Occupy(u, u);
        u.Moved = Tick;
        u.TravelTicks = u.Stats.MoveTicks + Terrain(u, next);
        u.Ready = Tick + u.TravelTicks;
    }
}
