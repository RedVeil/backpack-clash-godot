using System.Collections.Immutable;
using System.Text.Json.Serialization;
using BackpackClash.Simulation.Geometry;
using System.Runtime.CompilerServices;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public sealed record Building(int Id, Site Kind, GridCoord At, int Rotation = 0, bool Scar = false,
    int First = 0, int Second = 0, int PaidStone = 0, bool New = false, int Staff = 0, int Level = 0, int Investment = 0, Service Service = Service.Linked,
    bool Surveyed = false, int Upgrades = 0)
{
    [JsonIgnore] public GridCoord[] Cells => Kind.Shape(At, Rotation);
    private static readonly ILookup<Site,Product> RecipesBySite = Enum.GetValues<Product>()
        .Where(p => p >= Product.Weapons).ToLookup(p => p.Craft().Maker);
    [JsonIgnore] public IEnumerable<Product> Recipes => RecipesBySite[Kind];
    public int Order(Product p) => p is Product.Armor or Product.Guard ? Second : First;
    [JsonIgnore] public bool PaidForIntel => Kind == Site.Guild && (New || Investment > 0);
    [JsonIgnore] public Materials Spent => (New ? Kind.Price() : default) + new Materials(Investment, Upgrades * Treasury.IntelPrice(2).Wood);
    [JsonIgnore] public bool Reduced => Scar || Service == Service.Disrupted;
    [JsonIgnore] public int Staffing => Kind.Spec().Yield > 0 ? 2 : Kind.Seats();
    [JsonIgnore] public int Residents => Kind is Site.House or Site.Village ? Adjust(Staff) : 0;
    [JsonIgnore]
    public int Workers => Kind.Spec().Yield > 0 || Kind == Site.Market ? Staff :
        (First + Second + (Kind is Site.Smith or Site.Bowyer ? 7 : 4)) / (Kind is Site.Smith or Site.Bowyer ? 8 : 5);
    public int Adjust(int raw) => Service == Service.Outside ? 0 : Reduced ? raw * (100 - ScarPercent) / 100 : raw;
    [JsonIgnore] public int Limit => Adjust(Kind.Spec().Capacity);
    [JsonIgnore] public int MaxHealth => Kind.Barrier() || Kind.Tower() || Kind == Site.Fortress ? Math.Max(1, Adjust(Kind.Spec().Health)) : Kind.Spec().Health;
    public int Count(Kingdom k) => Cells.Count(c => c.Inside(k.Width) && k.Discovered(c) == Kind.Spec().Node);
    public int Output(Kingdom k) => Adjust(Count(k) * Kind.Spec().Yield * Staff / 2);
}

public sealed record Post(Product Unit, GridCoord At, bool Attack)
{
    [JsonIgnore] public IEnumerable<GridCoord> Cells => Rectangle(At, Unit.Stats().Width, Unit.Stats().Height);
}

public sealed record WallPlan(Kingdom Result, GridCoord[] Cells, int Edits, int Stone, string? Error);
public sealed record Quote(Building Candidate, int Cost, int Stone, string? Error);

/// <summary>Immutable planning snapshot. Stock is present only for a persistent settlement.</summary>
public sealed partial record Kingdom(Board Board, ImmutableArray<Building> City,
    ImmutableArray<Post> Posts, int Allowance = Opening, int Walls = BasicWalls, int Life = Crown, Board? Target = null, int TaxGrant = 0,
    [property: JsonIgnore] Territory? Domain = null, Stores? Stock = null, ImmutableArray<byte> Explored = default, int Surveys = 0)
{
    [JsonIgnore] public int Width => Board.Width;
    [JsonIgnore] public ImmutableArray<Ground> Map => Board.Tiles;
    [JsonIgnore] public Board Enemy => Target ?? Board;
    [JsonIgnore] public Territory Zone => Domain ?? new Territory(Board, City);
    [JsonIgnore] public int Intel => City.FirstOrDefault(b => b.Kind == Site.Guild && b.Service != Service.Outside)?.Level ?? 0;
    public Ground GroundAt(GridCoord c) => Board.At(c);
    public Kingdom Reflow()
    {
        var zone = new Territory(Board, City);
        return this with { Domain = zone, City = [.. City.Select(b => b with { Service = zone.Status(b) })] };
    }
    private static readonly ConditionalWeakTable<Kingdom, Building?[]> Layouts = new();
    public Building? At(GridCoord c) => !c.Inside(Width) ? null : Layouts.GetValue(this, static k =>
    {
        var index = new Building?[k.Map.Length];
        foreach (var b in k.City)
            foreach (var tile in b.Cells) index[tile.Index(k.Width)] = b;
        return index;
    })[c.Index(Width)];

    public static Kingdom Land(int seed, Scenario scenario = Scenario.Founding, int side = DefaultSide, Economy economy = Economy.Budget) =>
        new Kingdom(Board.Create(seed, side, scenario), [], [], economy == Economy.Budget ? Opening : 0,
            economy == Economy.Budget ? BasicWalls : 0, Stock: economy == Economy.Persistent ? Stores.Start : null,
            Explored: []).Reflow().Discover();

    public static bool Fits(Site kind, Ground tile) => tile switch
    {
        Ground.Bridge => kind == Site.Barricade,
        Ground.Forest => kind == Site.Woodcutter,
        _ => tile.Passable()
    };
    public bool CoversDeposit(Building b) => b.Cells.Any(c => Discovered(c) is { } tile &&
        tile is Ground.Iron or Ground.Fertile or Ground.Rock && tile != b.Kind.Spec().Node);
    public bool PaidMove(Site kind) => Reveals(kind) && !Board.Settlements.IsEmpty;


    public Quote Preview(Site kind, GridCoord at, int rotation = 0, int? move = null)
    {
        var old = City.FirstOrDefault(b => b.Id == move);
        var b = old is null ? new Building(City.Length + 1, kind, at, rotation, Staff: kind.Spec().Yield > 0 ? 2 : kind.Seats(), Level: kind == Site.Guild ? 1 : 0)
            : old with { At = at, Rotation = rotation };
        var spec = kind.Spec();
        bool survey = old != null && PaidMove(kind);
        int price = Stock != null ? 0 : old is null ? spec.Cost : survey ? Treasury.SurveyPoints : 0;
        int stone = Stock == null && old is null ? Math.Max(spec.Stone, kind.Barrier() && Walls == 0 ? 1 : 0) : 0;
        string? error = null;
        if (City.IsEmpty && kind != Site.Keep)
            return new(b, price, stone, "Place your free Keep first.");
        if (kind == Site.Keep && !City.IsEmpty || (move.HasValue && old?.Kind != kind) || rotation is < 0 or > 3)
            return new(b, price, stone, "Cannot move this building.");
        if (kind == Site.Guild && old == null && City.Any(x => x.Kind == Site.Guild))
            return new(b, price, stone, "Upgrade the existing Scout guild.");
        var cells = b.Cells;
        var zone = old?.Kind.Radius() > 0 ? new Territory(Board, City.Where(x => x.Id != move)) : Zone;
        if (cells.Any(c => !Board.Interior(c))) error = "Build inside your kingdom.";
        else if (cells.Any(c => !Known(c))) error = "Unexplored land.";
        else if (kind == Site.Keep && !Board.CanFound(at)) error = "Choose a highlighted Keep origin.";
        else if (kind != Site.Keep && cells.Any(c => zone.At(c) == Service.Outside)) error = "Outside control. Extend with an outpost.";
        else if (cells.Any(c => At(c) is { } x && x.Id != move)) error = "Another building occupies this site.";
        else if (cells.Any(c => !Fits(kind, GroundAt(c)))) error = "Keep peaks and water clear. Only woodcutters fit forests.";
        else if (Stock != null && (old == null || survey) && Shortage(survey ? Treasury.Survey : kind.Price()) is { } missing) error = missing;
        else if (price > Allowance) error = $"Need {price} build points.";
        else if (kind.Barrier() && old is null && City.Count(x => x.Kind.Barrier()) >= WallLimit)
            error = $"Limit of {WallLimit} sections. Right-drag to remove.";
        else if (kind.Tower() && old is null && City.Count(x => x.Kind.Tower()) >= TowerLimit)
            error = $"Limit of {TowerLimit} towers.";
        else if (stone > 0 && new Ledger(this).Net(Product.Stone) < stone)
            error = $"Need {stone} more available stone. Build a quarry.";
        b = b with { Service = zone.Status(b) };
        return new(old is null ? b with { PaidStone = stone, New = true } : b, price, stone, error);
    }

    public Kingdom PreviewInfluence(Quote quote)
    {
        if (quote.Error != null) return this;
        var b = quote.Candidate;
        var city = b.Id > City.Length ? City.Add(b) : City.SetItem(b.Id-1,b);
        var zone = new Territory(Board, city, Known);
        return this with { Domain = zone, City = [..city.Select(x => x with { Service = zone.Status(x) })] };
    }

    public Kingdom Build(Site kind, GridCoord at, int rotation = 0, int? move = null)
    {
        var q = Preview(kind, at, rotation, move);
        if (q.Error != null) return this;
        var result = this with
        {
            City = move == null ? City.Add(q.Candidate) : City.SetItem(move.Value - 1, q.Candidate),
            Allowance = Allowance - q.Cost,
            Surveys = Surveys + (move != null && PaidMove(kind) ? 1 : 0),
            Walls = !move.HasValue && kind.Barrier() && q.Stone == 0 ? Math.Max(0, Walls - 1) : Walls
        };
        if (!Reveals(kind)) return result;
        result = result.Reflow().Discover();
        if (result.Explored != Explored && q.Candidate.New)
            result = result with { City = result.City.SetItem(q.Candidate.Id - 1, result.City[q.Candidate.Id - 1] with { Surveyed = true }) };
        return result;
    }

    [JsonIgnore] public bool CanUpgrade => Intel is > 0 and < 5 && (Stock == null ?
        Allowance >= GuildCost[Intel + 1] : Shortage(Treasury.IntelPrice(Intel + 1)) == null);
    public Kingdom Upgrade()
    {
        var b = City.FirstOrDefault(x => x.Kind == Site.Guild);
        if (b == null || Intel == 0 || Intel >= 5 || !CanUpgrade) return this;
        int cost = GuildCost[Intel + 1];
        return this with { Allowance = Stock == null ? Allowance - cost : 0, City = City.SetItem(b.Id - 1, b with { Level = Intel + 1, Investment = b.Investment + cost, Upgrades = b.Upgrades + 1 }) };
    }

    public Kingdom Assign(int id, int amount)
    {
        var b = City[id - 1];
        return amount < 0 || amount > b.Staffing || b.Staff == amount ? this :
            this with { City = City.SetItem(id - 1, b with { Staff = amount }) };
    }

    // A continuous orthogonal run. Stop at the first obstruction, so dragging
    // through a lake cannot silently start a second, disconnected segment.
    public WallPlan WallStroke(Site kind, GridCoord start, GridCoord end, bool erase = false)
    {
        if (!kind.Barrier() || !Board.Interior(start)) return new(this, [], 0, 0, "Start inside the kingdom.");
        var k = this;
        var cells = new List<GridCoord>();
        int edits = 0;
        string? error = null;
        bool horizontal = Math.Abs(end.X - start.X) >= Math.Abs(end.Y - start.Y);
        for (var c = start; ;)
        {
            var old = k.At(c);
            if (!Board.Interior(c)) { error = "Map edge"; break; }
            if (erase)
            {
                if (old?.Kind.Barrier() == true) { k = k.Dismantle(c); edits++; cells.Add(c); }
            }
            else
            {
                if (old?.Kind != kind)
                {
                    var before = old?.Kind.Barrier() == true ? k.Dismantle(c) : k;
                    var next = before.Build(kind, c);
                    if (next == before) { error = before.Preview(kind, c).Error; break; }
                    k = next; edits++;
                }
                cells.Add(c);
            }
            if (c == end) break;
            c = c.X != end.X && (horizontal || c.Y == end.Y) ? c.Offset(Math.Sign(end.X - c.X), 0) : c.Offset(0, Math.Sign(end.Y - c.Y));
        }
        return new(k, [.. cells], edits, k.City.Sum(b => b.PaidStone) - City.Sum(b => b.PaidStone), error);
    }

    public Kingdom Dismantle(GridCoord at)
    {
        var b = At(at);
        if (b == null || b.Kind == Site.Keep || b.PaidForIntel || b.Surveyed && b.PaidStone == 0) return this;
        // A newly surveyed tower or fortress can lose its quarry. Let the
        // player release the stone, retaining the non-refundable survey fee.
        int survey = b.Surveyed ? 1 : 0;
        return (this with
        {
            Surveys = Surveys + survey,
            City = [.. City.RemoveAt(b.Id - 1).Select((item, index) => item with { Id = index + 1 })],
            Allowance = Stock != null ? 0 : Allowance + (b.New ? b.Kind.Spec().Cost : 0) + b.Investment - survey * Treasury.SurveyPoints,
            Walls = Stock != null ? 0 : Walls + (b.New && b.Kind.Barrier() && b.PaidStone == 0 ? 1 : 0)
        }).Reflow();
    }

    public Kingdom Set(int id, Product p, int amount)
    {
        var b = City[id - 1];
        if (Stock != null && p >= Product.Militia && b.Recipes.Contains(p)) return Aim(p, amount);
        // Allow a plan above damaged/shared capacity so the player can repair it in either order.
        if (!b.Recipes.Contains(p) || amount < 0 || amount > b.Kind.Spec().Capacity) return this;
        var next = p is Product.Armor or Product.Guard ? b with { Second = amount } : b with { First = amount };
        return this with { City = City.SetItem(id - 1, next) };
    }

    public string? Blocked(Post post)
    {
        if (post.Attack) return Deployment.Entry(post, Enemy) ? null : "Fit inside an open entry lane, clear of corners.";
        foreach (var c in post.Cells)
        {
            if (!Board.Interior(c) || Zone.At(c) == Service.Outside) return "Defend controlled land.";
            if (!GroundAt(c).Passable()) return "Water and peaks are impassable.";
            if (At(c) is { Kind: not Site.Gate }) return "Building blocks this post.";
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
