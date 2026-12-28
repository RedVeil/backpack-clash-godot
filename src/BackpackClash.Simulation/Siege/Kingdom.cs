using System.Collections.Immutable;
using System.Text.Json.Serialization;
using BackpackClash.Simulation.Geometry;
using System.Runtime.CompilerServices;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public sealed record Building(int Id, Site Kind, GridCoord At, int Rotation = 0, bool Scar = false,
    int First = 0, int Second = 0, int PaidStone = 0, bool New = false)
{
    [JsonIgnore] public GridCoord[] Cells => Kind.Shape(At, Rotation);
    [JsonIgnore]
    public IEnumerable<Product> Recipes =>
        Enum.GetValues<Product>().Where(p => p >= Product.Weapons && p.Craft().Maker == Kind);
    public int Order(Product p) => p is Product.Armor or Product.Guard ? Second : First;
    public int Adjust(int raw) => Scar ? raw * (100 - ScarPercent) / 100 : raw;
    [JsonIgnore] public int Limit => Adjust(Kind.Spec().Capacity);
    [JsonIgnore] public int MaxHealth => Kind.Barrier() || Kind.Tower() ? Adjust(Kind.Spec().Health) : Kind.Spec().Health;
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
    ImmutableArray<Post> Posts, int Allowance = Opening, int Walls = BasicWalls, int Life = Crown)
{
    public Ground GroundAt(GridCoord c) => Map[c.Index()];
    private static readonly ConditionalWeakTable<Kingdom, Building?[]> Layouts = new();
    public Building? At(GridCoord c) => !c.Inside() ? null : Layouts.GetValue(this, static k =>
    {
        var index = new Building?[Width * Height];
        foreach (var b in k.City)
            foreach (var tile in b.Cells) index[tile.Index()] = b;
        return index;
    })[c.Index()];

    public static Kingdom Land(int seed, Scenario scenario = Scenario.Founding) => new Geography(seed, scenario).Generate();

    public Quote Preview(Site kind, GridCoord at, int rotation = 0, int? move = null)
    {
        var old = City.FirstOrDefault(b => b.Id == move);
        var b = old is null ? new Building(City.Length + 1, kind, at, rotation)
            : old with { At = at, Rotation = rotation };
        var spec = kind.Spec();
        int price = old is null ? spec.Cost : 0;
        int stone = old is null ? Math.Max(spec.Stone, kind.Barrier() && Walls == 0 ? 1 : 0) : 0;
        string? error = null;
        if (City.IsEmpty && kind != Site.Keep)
            return new(b, price, stone, "Place your free Keep first.");
        if (kind == Site.Keep && !City.IsEmpty || (move.HasValue && old?.Kind != kind) || rotation is < 0 or > 3)
            return new(b, price, stone, "Cannot move this building.");
        var cells = b.Cells;
        if (cells.Any(c => !c.Inside() || c.X < Strip)) error = "Build inside your kingdom.";
        else if (cells.Any(c => At(c) is { } x && x.Id != move)) error = "Another building occupies this site.";
        else if (cells.Any(c => GroundAt(c) >= Ground.River && !(kind == Site.Barricade && GroundAt(c) == Ground.Bridge)))
            error = "Keep water, crossings and peaks clear.";
        else if (cells.Any(c => GroundAt(c) is > Ground.Grass and < Ground.River && GroundAt(c) != spec.Node))
            error = "Only matching collectors can cover a resource.";
        else if (spec.Yield > 0 && b.Count(this) == 0) error = $"Cover at least one {spec.Node} tile.";
        else if (price > Allowance) error = $"Need {price} build points.";
        else if (kind.Barrier() && old is null && City.Count(x => x.Kind.Barrier()) >= WallLimit)
            error = $"Limit of {WallLimit} sections. Right-drag to remove.";
        else if (kind.Tower() && old is null && City.Count(x => x.Kind.Tower()) >= TowerLimit)
            error = $"Limit of {TowerLimit} towers.";
        else if (stone > 0 && new Ledger(this).Net(Product.Stone) < stone)
            error = $"Need {stone} more available stone. Build a quarry.";
        return new(old is null ? b with { PaidStone = stone, New = true } : b, price, stone, error);
    }

    public Kingdom Build(Site kind, GridCoord at, int rotation = 0, int? move = null)
    {
        var q = Preview(kind, at, rotation, move);
        if (q.Error != null) return this;
        return this with
        {
            City = move == null ? City.Add(q.Candidate) : City.SetItem(move.Value - 1, q.Candidate),
            Allowance = Allowance - q.Cost,
            Walls = !move.HasValue && kind.Barrier() && q.Stone == 0 ? Math.Max(0, Walls - 1) : Walls
        };
    }

    public Kingdom Dismantle(GridCoord at)
    {
        var b = At(at);
        if (b == null || !(b.Kind.Barrier() || b.Kind.Tower())) return this;
        return this with
        {
            City = [.. City.RemoveAt(b.Id - 1).Select((item, index) => item with { Id = index + 1 })],
            Allowance = Allowance + (b.New ? b.Kind.Spec().Cost : 0),
            Walls = Walls + (b.New && b.Kind.Barrier() && b.PaidStone == 0 ? 1 : 0)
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
            if (!GroundAt(c).Passable()) return "Water and peaks are impassable.";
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
    // Fill an ordered formation in one edit. Use the same footprint and terrain
    // checks as the single-unit brush, with a scratch occupancy mask for speed.
    public Kingdom Formation(Product unit, bool attack, IEnumerable<GridCoord> cells, int limit = int.MaxValue)
    {
        if (!Troops.Contains(unit)) return this;
        int available = Math.Min(limit, new Ledger(this).Left(unit));
        if (available <= 0) return this;
        var used = Posts.Where(p => p.Attack == attack).SelectMany(p => p.Cells).ToHashSet();
        var next = Posts.ToBuilder();
        foreach (var c in cells)
        {
            var post = new Post(unit, c, attack);
            if (Blocked(post) != null || post.Cells.Any(used.Contains)) continue;
            next.Add(post);
            used.UnionWith(post.Cells);
            if (--available == 0) break;
        }
        return next.Count == Posts.Length ? this : this with { Posts = next.ToImmutable() };
    }

    public Kingdom Erase(GridCoord at, bool attack) =>
        this with { Posts = Posts.RemoveAll(p => p.Attack == attack && p.Cells.Contains(at)) };
    public Kingdom Clear(Product? type, bool? attack) => this with
    {
        Posts = Posts.RemoveAll(p => (!type.HasValue || type == p.Unit) && (!attack.HasValue || attack == p.Attack))
    };
}
