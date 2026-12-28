using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public record Flow(Building Building, Product Product, int Change, Product? Recipe = null);
public record Problem(string Message, Building? Building = null, Product? Resource = null, Post? Post = null);

/// <summary>Derived afresh, including infeasible orders. Only a legal projection can enter combat.</summary>
public sealed class Ledger
{
    private readonly Kingdom _kingdom;
    public List<Flow> Entries { get; } = [];
    public List<Problem> Errors { get; } = [];
    public bool Legal => Errors.Count == 0;
    public int Made(Product p) => Entries.Where(x => x.Product == p && x.Change > 0).Sum(x => x.Change);
    public int Used(Product p) => -Entries.Where(x => x.Product == p && x.Change < 0).Sum(x => x.Change);
    public int Net(Product p) => Made(p) - Used(p);
    public int Assigned(Product p, bool attack) => _kingdom.Posts.Count(x => x.Unit == p && x.Attack == attack);
    public int Left(Product p) => Made(p) - Assigned(p, true) - Assigned(p, false);
    public int Idle => Troops.Sum(p => Math.Max(0, Left(p)));

    public Kingdom WithdrawMarked()
    {
        var marked = Errors.Select(e => e.Post).OfType<Post>().ToHashSet();
        return _kingdom with { Posts = _kingdom.Posts.RemoveAll(marked.Contains) };
    }

    public Ledger(Kingdom k)
    {
        _kingdom = k;
        foreach (var b in k.City)
        {
            var spec = b.Kind.Spec();
            if (spec.Yield > 0) Entries.Add(new(b, spec.Source, b.Output(k)));
            if (b.PaidStone > 0) Entries.Add(new(b, Product.Stone, -b.PaidStone));
            foreach (var p in b.Recipes)
            {
                Entries.Add(new(b, p, b.Order(p), p));
                foreach (var (input, amount) in p.Craft().Needs)
                    Entries.Add(new(b, input, -amount * b.Order(p), p));
            }
            if (b.First + b.Second > b.Limit)
                Errors.Add(new($"Cut {b.Kind.Title()} #{b.Id} to {b.Limit} total.", b));
        }
        foreach (var p in Goods.Where(p => Net(p) < 0))
            Errors.Add(new($"Short {-Net(p)} {p} • add supply or cut use.", Resource: p));

        var taken = new HashSet<int>();
        var remaining = Troops.ToDictionary(p => p, Made);
        foreach (var post in k.Posts)
        {
            bool excess = --remaining[post.Unit] < 0;
            if (k.Blocked(post) != null || post.Cells.Any(c => !taken.Add(c.Index())))
                Errors.Add(new($"Blocked {post.Unit} • erase or move.", Post: post));
            else if (excess)
                Errors.Add(new($"Excess {post.Unit} • erase or recruit.", Post: post));
        }
    }
}
