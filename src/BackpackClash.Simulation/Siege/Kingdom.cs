using System.Collections.Immutable;
using System.Text.Json.Serialization;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public sealed record Building(int Id, Site Kind, GridCoord At, int Rotation = 0, bool Scar = false,
    int First = 0, int Second = 0, int PaidStone = 0)
{
    [JsonIgnore] public GridCoord[] Cells => Kind.Shape(At, Rotation);
    [JsonIgnore]
    public IEnumerable<Product> Recipes =>
        Enum.GetValues<Product>().Where(p => p >= Product.Weapons && p.Craft().Maker == Kind);
    public int Order(Product p) => p is Product.Armor or Product.Guard ? Second : First;
    public int Adjust(int raw) => Scar ? raw * (100 - ScarPercent) / 100 : raw;
    [JsonIgnore] public int Limit => Adjust(Kind.Spec().Capacity);
    [JsonIgnore] public int MaxHealth => Kind.Barrier() || Kind == Site.Tower ? Adjust(Kind.Spec().Health) : Kind.Spec().Health;
    public int Count(Kingdom k) => Cells.Count(c => c.Inside() && k.GroundAt(c) == Kind.Spec().Node);
    public int Output(Kingdom k) => Adjust(Count(k) * Kind.Spec().Yield);
}

public sealed record Post(Product Unit, GridCoord At, bool Attack)
{
    [JsonIgnore] public IEnumerable<GridCoord> Cells => Rectangle(At, Unit.Stats().Width, Unit.Stats().Height);
}

public sealed record Quote(Building Candidate, int Cost, int Stone, string? Error);

/// <summary>Immutable planning snapshot. Nothing held here is a resource inventory.</summary>
public sealed record Kingdom(ImmutableArray<Ground> Map, ImmutableArray<Building> City,
    ImmutableArray<Post> Posts, int Allowance = Budget, int Walls = BasicWalls, int Life = Crown)
{
    public Ground GroundAt(GridCoord c) => Map[c.Index()];
    public Building? At(GridCoord c) => City.FirstOrDefault(b => b.Cells.Contains(c));

    public static Kingdom Land(int seed)
    {
        var map = new Ground[Width * Height];
        void Patch(int x, int y, Ground kind, int w = 2, int h = 2)
        {
            foreach (var c in Rectangle(new(x, y), w, h)) map[c.Index()] = kind;
        }
        // Identical terrain budgets on either side. Keep the two central approaches open.
        Patch(10, 5, Ground.Iron);
        Patch(16, 15, Ground.Rock);
        Patch(31, 3, Ground.Forest);
        Patch(37, 16, Ground.Fertile);
        var random = new Mulberry32Rng(Mulberry32Rng.FormatSeed((uint)seed));
        Ground[] nodes = [Ground.Forest, Ground.Fertile, Ground.Rock, Ground.Iron];
        foreach (var (x, y) in new[] { (6, 1), (7, 16), (18, 2), (22, 17), (25, 4), (29, 15), (43, 2), (47, 16) })
        {
            int i = (int)(random.NextUint32() % nodes.Length);
            var kind = nodes[i];
            Patch(x + (int)(random.NextUint32() % 2), y + (int)(random.NextUint32() % 2), kind, 3, 2);
            // Draw each node once per group of four.
            nodes[i] = nodes[^1];
            nodes = nodes[..^1];
            if (nodes.Length == 0) nodes = [Ground.Forest, Ground.Fertile, Ground.Rock, Ground.Iron];
            random = random.Derive($"{x}:{y}");
        }
        return new([.. map], [], []);
    }

    public Quote Preview(Site kind, GridCoord at, int rotation = 0, int? move = null)
    {
        var old = City.FirstOrDefault(b => b.Id == move);
        var b = old is null ? new Building(City.Length + 1, kind, at, rotation)
            : old with { At = at, Rotation = rotation };
        var spec = kind.Spec();
        int price = old is null ? spec.Cost : 0;
        int stone = old is null ? spec.Stone + (kind.Barrier() && Walls == 0 ? 1 : 0) : 0;
        string? error = null;
        if (kind == Site.Keep || (move.HasValue && old?.Kind != kind) || rotation is < 0 or > 3)
            return new(b, price, stone, "Cannot move this building.");
        var cells = b.Cells;
        if (cells.Any(c => !c.Inside() || c.X < Strip)) error = "Build inside your kingdom.";
        else if (City.Any(x => x.Id != move && x.Cells.Any(cells.Contains))) error = "Another building occupies this site.";
        else if (cells.Any(c => GroundAt(c) != Ground.Grass && GroundAt(c) != spec.Node))
            error = "Only matching collectors can cover a resource.";
        else if (spec.Yield > 0 && b.Count(this) == 0) error = $"Cover at least one {spec.Node} tile.";
        else if (price > Allowance) error = $"Need {price} build points.";
        else if (kind == Site.Tower && old is null && City.Count(x => x.Kind == kind) >= TowerLimit)
            error = $"Limit of {TowerLimit} towers.";
        else if (stone > 0 && new Ledger(this).Net(Product.Stone) < stone)
            error = $"Need {stone} more available stone. Build a quarry.";
        return new(old is null ? b with { PaidStone = stone } : b, price, stone, error);
    }

    public Kingdom Build(Site kind, GridCoord at, int rotation = 0, int? move = null)
    {
        var q = Preview(kind, at, rotation, move);
        if (q.Error != null) return this;
        return this with
        {
            City = move == null ? City.Add(q.Candidate) : City.SetItem(move.Value - 1, q.Candidate),
            Allowance = Allowance - q.Cost,
            Walls = !move.HasValue && kind.Barrier() ? Math.Max(0, Walls - 1) : Walls
        };
    }

    public Kingdom Set(int id, Product p, int amount)
    {
        var b = City[id - 1];
        // Allow a plan above damaged/shared capacity so the player can repair it in either order.
        if (!b.Recipes.Contains(p) || amount < 0 || amount > b.Kind.Spec().Capacity) return this;
        var next = p is Product.Armor or Product.Guard ? b with { Second = amount } : b with { First = amount };
        return this with { City = City.SetItem(id - 1, next) };
    }

    public string? Blocked(Post post)
    {
        foreach (var c in post.Cells)
        {
            if (!c.Inside() || post.Attack != (c.X < Strip))
                return post.Attack ? "Fit the unit inside the striped landing zone." : "Defend inside your kingdom.";
            if (!post.Attack && At(c) is { Kind: not Site.Gate }) return "Building blocks this post.";
        }
        return null;
    }

    public string? CanPaint(Post post)
    {
        if (!Troops.Contains(post.Unit)) return "Choose a troop.";
        if (Blocked(post) is { } reason) return reason;
        if (Posts.Any(x => x.Attack == post.Attack && x.Cells.Intersect(post.Cells).Any())) return "Post occupied.";
        return new Ledger(this).Left(post.Unit) <= 0 ? $"Recruit more {post.Unit} or erase a post." : null;
    }

    public Kingdom Paint(Post post) => CanPaint(post) == null ? this with { Posts = Posts.Add(post) } : this;
    public Kingdom Erase(GridCoord at, bool attack) =>
        this with { Posts = Posts.RemoveAll(p => p.Attack == attack && p.Cells.Contains(at)) };
    public Kingdom Clear(Product? type, bool? attack) => this with
    {
        Posts = Posts.RemoveAll(p => (!type.HasValue || type == p.Unit) && (!attack.HasValue || attack == p.Attack))
    };
}
