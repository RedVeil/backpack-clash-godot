using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public record Flow(Building Building, Product Product, int Change, Product? Recipe = null, string? Purpose = null);
public record Problem(string Message, Building? Building = null, Product? Resource = null, Post? Post = null, bool Labor = false);

/// <summary>Requested flows remain visible through deficits. Tax is a forecast
/// for the next construction grant, so changing housing never mints points.</summary>
public sealed class Ledger
{
    private readonly Kingdom _kingdom;
    public List<Flow> Entries { get; } = [];
    public List<Problem> Errors { get; } = [];
    public bool Legal => Errors.Count == 0;
    public int Made(Product p) => Entries.Where(x => x.Product == p && x.Change > 0).Sum(x => x.Change);
    public int Used(Product p) => -Entries.Where(x => x.Product == p && x.Change < 0).Sum(x => x.Change);
    public int Net(Product p) => (p < Product.Militia ? _kingdom.Held(p) : 0) + Made(p) - Used(p);
    public int Recruits(Product p) => Made(p) - _kingdom.Held(p);
    public int Army => Troops.Sum(Made);
    public int Room(Product p) => _kingdom.City.Where(b => b.Kind == p.Craft().Maker).Sum(b => b.Limit) -
        Troops.Where(u => u.Craft().Maker == p.Craft().Maker).Sum(Recruits);
    public int Training(Building b) => _kingdom.Stock == null ? b.First + b.Second :
        Entries.Where(x => x.Building.Id == b.Id && x.Product >= Product.Militia && x.Recipe != null).Sum(x => x.Change);
    public int Staffed(Building b) => b.Workers + (_kingdom.Stock != null && b.Recipes.Any(p => p >= Product.Militia) ? (Training(b)+4)/5 : 0);
    public Dictionary<Product, string> Missing { get; } = [];
    public int Income => Treasury.BaseGold + Tax;
    public int Assigned(Product p, bool attack) => _kingdom.Posts.Count(x => x.Unit == p && x.Attack == attack);
    public int Left(Product p) => Made(p) - Assigned(p, true) - Assigned(p, false);
    public int Idle => Troops.Sum(p => Math.Max(0, Left(p)));
    public int Capacity { get; }
    public int Population { get; }
    public int Workforce { get; }
    public int Jobs { get; }
    public int Tax { get; }
    public int HousingFood { get; }
    public int Markets { get; }
    public int Unsupported { get; }

    public Kingdom WithdrawMarked()
    {
        var marked = Errors.Select(e => e.Post).OfType<Post>().ToHashSet();
        return _kingdom with { Posts = _kingdom.Posts.RemoveAll(marked.Contains) };
    }

    public Kingdom Trim()
    {
        var next = _kingdom;
        foreach (var b in _kingdom.City)
        {
            foreach (var p in b.Recipes.Where(p => next.Stock == null || p < Product.Militia)) next = next.Set(b.Id, p, 0);
            if (b.Service == Service.Outside) next = next.Assign(b.Id, 0);
        }
        // Keep food producers first. Reduce housing if unsupported, then
        // close the least essential jobs. A Keep always supports a restart.
        foreach (var b in next.City.Reverse().Where(x => x.Residents > 0))
        {
            var l = new Ledger(next);
            if (l.Net(Product.Food) >= 0) break;
            next = next.Assign(b.Id, Math.Max(0, b.Staff + 2 * l.Net(Product.Food)));
        }
        foreach (var b in next.City.OrderByDescending(x => x.Kind).ThenByDescending(x => x.Id))
        {
            if (b.Workers == 0) continue;
            var l = new Ledger(next);
            if (l.Jobs <= l.Workforce) break;
            next = next.Assign(b.Id, Math.Max(0, b.Staff - l.Jobs + l.Workforce));
        }
        var supply = new Ledger(next);
        int workers = supply.Workforce - supply.Jobs;
        var net = Goods.ToDictionary(p => p, supply.Net);
        foreach (var b in _kingdom.City.OrderBy(b => b.Kind))
        {
            int room = b.Limit;
            foreach (var p in b.Recipes.Where(p => next.Stock == null || p < Product.Militia))
            {
                int n = Math.Min(room, b.Order(p));
                var inputs = p.Craft().Needs;
                int before = next.City[b.Id - 1].Workers;
                while (n > 0 && (inputs.Any(x => p.Cost(x.Input, x.Amount, n) > net[x.Input]) ||
                    next.Set(b.Id, p, n).City[b.Id - 1].Workers > workers + before)) n--;
                foreach (var (input, amount) in inputs) net[input] -= p.Cost(input, amount, n);
                if (p < Product.Militia) net[p] += n;
                next = next.Set(b.Id, p, n);
                workers -= next.City[b.Id - 1].Workers - before;
                room -= n;
            }
        }
        // Moving a quarry can invalidate stone already committed to new defenses.
        foreach (var b in next.City.Reverse().Where(x => x.PaidStone > 0))
        {
            if (net[Product.Stone] >= 0) break;
            next = next.Dismantle(b.At);
            net[Product.Stone] += b.PaidStone;
        }
        var final = new Ledger(next);
        // Losing a newly paid fortress can itself disconnect a producer.
        // Each further pass removes spending, staff or a stone commitment.
        return next.Stock == null && final.Errors.Any(e => e.Post == null) && !next.City.IsEmpty &&
            !_kingdom.City.SequenceEqual(next.City) ? final.Trim() : final.WithdrawMarked();
    }

    public Ledger(Kingdom k)
    {
        _kingdom = k;
        if (k.City.IsEmpty) Errors.Add(new("Place your free Keep first."));
        int residents = 0;
        foreach (var b in k.City)
        {
            var spec = b.Kind.Spec();
            if (b.Kind == Site.Keep) Entries.Add(new(b, Product.Food, BaseFood));
            if (spec.Yield > 0) Entries.Add(new(b, spec.Source, b.Output(k)));
            if (k.Stock != null && (b.New || b.Investment > 0 || b.Kind == Site.Keep))
            {
                var spent = b.Spent + (b.Kind == Site.Keep ? Treasury.Survey * k.Surveys : default);
                foreach (var good in Treasury.BuildGoods)
                    if (spent.Amount(good) != 0) Entries.Add(new(b, good, -spent.Amount(good), Purpose: "Construction / survey"));
            }
            if (b.PaidStone > 0) Entries.Add(new(b, Product.Stone, -b.PaidStone));
            Jobs += b.Workers;
            if (b.Kind == Site.Market && b.Adjust(b.Staff) > 0) Markets++;
            if (b.Kind is Site.House or Site.Village)
            {
                Capacity += b.Adjust(b.Staffing);
                residents += b.Residents;
                int food = (b.Residents + 1) / 2;
                HousingFood += food;
                Entries.Add(new(b, Product.Food, -food));
            }
            foreach (var p in b.Recipes)
            {
                if (k.Stock != null && p >= Product.Militia) continue;
                Entries.Add(new(b, p, b.Order(p), p));
                foreach (var (input, amount) in p.Craft().Needs)
                    Entries.Add(new(b, input, -p.Cost(input, amount, b.Order(p)), p));
            }
            if (b.First + b.Second > b.Limit)
                Errors.Add(new($"Cut {b.Kind.Title()} #{b.Id} to {b.Limit} total.", b));
        }
        Unsupported = Math.Min(residents, Math.Max(0, HousingFood - Made(Product.Food) - k.Held(Product.Food)) * 2);
        Population = residents - Unsupported;
        Workforce = (k.City.IsEmpty ? 0 : BaseWorkers) + Population;
        Tax = Math.Min(TaxCap, Population / ResidentsPerTax + Math.Min(Markets * 2, Population / 8));
        if (k.Stock != null && !k.City.IsEmpty)
        {
            var keep = k.City[0];
            Entries.Add(new(keep, Product.Gold, Income, Purpose: $"Keep + tax ({Tax})"));
            Entries.Add(new(keep, Product.Wood, Treasury.BaseWood, Purpose: "Keep supply"));
            foreach (var p in Troops.Where(p => k.Held(p) > 0))
            {
                Entries.Add(new(keep, p, k.Held(p), Purpose: "Survivors"));
                Entries.Add(new(keep, Product.Food, -k.Held(p) * p.Craft().Needs.Single(x => x.Input == Product.Food).Amount,
                    Purpose: $"{p} upkeep"));
            }
            if (Army > Workforce) Errors.Add(new("Army needs homes or disbanding.", Labor: true));
            Jobs += Recruit(k);
        }
        foreach (var p in Treasury.Resources.Where(p => Net(p) < 0)) Errors.Add(new($"Short {-Net(p)} {p} • adjust orders.", Resource: p));
        if (Jobs > Workforce) Errors.Add(new($"Short {Jobs - Workforce} workers • open labor.", Labor: true));
        var taken = new HashSet<(bool, Geometry.GridCoord)>();
        var remaining = Troops.ToDictionary(p => p, Made);
        foreach (var post in k.Posts)
        {
            if (k.Blocked(post) != null || post.Cells.Any(c => !taken.Add((post.Attack, c))))
                Errors.Add(new($"Blocked {post.Unit} • erase or move.", Post: post));
            else if (--remaining[post.Unit] < 0) Errors.Add(new($"Excess {post.Unit} • erase or recruit.", Post: post));
        }
    }

    // Reserve all upkeep and manual processing before allocating training
    // slots. A recruit's food ingredient is its first season of upkeep.
    private int Recruit(Kingdom k)
    {
        var balance = Treasury.Resources.ToDictionary(p => p, Net);
        var used = new int[k.City.Length+1];
        int jobs = 0, seats = Workforce - Army;
        foreach (var p in Treasury.Priority)
        {
            int need = k.Stock!.Requested(p);
            if (need <= 0) continue;
            var site = p.Craft().Maker;
            int trained = 0;
            foreach (var b in k.City.Where(b => b.Kind == site))
            {
                int room = b.Limit - used[b.Id];
                int priorJobs = (used[b.Id]+4)/5;
                int available = 5 * (Workforce - Jobs - jobs + priorJobs) - used[b.Id];
                int n = Math.Min(need, Math.Min(seats, Math.Min(room, available)));
                if (n <= 0) continue;
                int Delta(Product good, int total) => total - (good == Product.Gold ? Treasury.Pay(p, trained) :
                    p.Cost(good, p.Craft().Needs.First(x => x.Input == good).Amount, trained));
                while (n > 0 && Treasury.RecruitCost(p, trained+n).Any(x => Delta(x.Input,x.Cost) > balance[x.Input])) n--;
                if (n == 0) break;
                Entries.Add(new(b, p, n, p));
                foreach (var (good, cost) in Treasury.RecruitCost(p, trained+n))
                {
                    int expense = Delta(good,cost);
                    balance[good] -= expense;
                    if (expense > 0) Entries.Add(new(b, good, -expense, p, "Recruitment"));
                }
                used[b.Id] += n;
                jobs += (used[b.Id]+4)/5 - priorJobs;
                need -= n; trained += n; seats -= n;
                if (need == 0) break;
            }
            if (need == 0) continue;
            var missing = Treasury.RecruitCost(p, need + trained).Zip(Treasury.RecruitCost(p, trained),
                (all, paid) => (all.Input, Amount: all.Cost - paid.Cost - balance[all.Input])).Where(x => x.Amount > 0);
            string goods = string.Join(" ", missing.Select(x => $"{x.Amount} {x.Input}"));
            Missing[p] = seats <= 0 ? "Need housing" : Room(p) <= 0 ? $"Need {site.Title()} capacity" :
                goods.Length > 0 ? $"Need {goods}" : "Need workers";
        }
        return jobs;
    }

    public int Casualties(Product p, Front? home, Front? away) =>
        (home?.Units.Count(u => !u.Invader && u.Order.Unit == p && u.Health == 0) ?? 0)
        + (away?.Units.Count(u => u.Invader && u.Order.Unit == p && u.Health == 0) ?? 0);

    public Stores? Settle(Front? home, Front? away)
    {
        if (_kingdom.Stock == null) return null;
        if (!Legal) throw new InvalidOperationException("Cannot settle a deficit.");
        var next = Stores.Empty.ToBuilder();
        foreach (var good in Treasury.Resources) next[(int)good] = Net(good);
        foreach (var p in Troops) next[(int)p] = Made(p) - Casualties(p, home, away);
        return _kingdom.Stock with { Opening = next.ToImmutable(), Manual = Stores.Empty };
    }
}
