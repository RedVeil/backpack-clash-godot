using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Siege.Rules;
using static BackpackClash.Simulation.Siege.Site;

namespace BackpackClash.Simulation.Siege;

public enum Scenario { Founding, Opening, Iron, Farmland, Fortress, River, Extended, GrandSiege, Intelligence }

public sealed record Settings(int Seed = 17, Rival Opponent = Rival.Raiders, Difficulty Level = Difficulty.Normal,
    Scenario Scenario = Scenario.Founding, bool SwapMaps = false, int Size = DefaultSide, bool Library = false, int Reinforcement = SnapshotPercent, Economy Economy = Economy.Budget)
{
    public int Seasons => Scenario switch
    {
        Scenario.Founding => 0,
        Scenario.Opening => 1,
        Scenario.GrandSiege or Scenario.Intelligence => 5,
        Scenario.Extended or Scenario.Farmland => 3,
        _ => 2
    };
    public int Season(int round) => round + Math.Max(0, Seasons - 1);
}

public static class Scenarios
{
    internal static int Seed(Settings settings, bool cpu) => cpu != settings.SwapMaps ? settings.Seed ^ 0x4ab3 : settings.Seed;

    public static Kingdom Start(Settings settings, bool cpu = false)
    {
        var k = Kingdom.Land(Seed(settings, cpu), settings.Scenario, settings.Size, settings.Economy);
        // The archived attack was planned against a third, independent world.
        k = k with { Target = Board.Create(cpu ? settings.Seed ^ 0x19cd : Seed(settings, true), settings.Size, settings.Scenario) };
        if (!cpu) settings = settings with
        {
            Level = Difficulty.Normal,
            Opponent = settings.Scenario switch
            {
                Scenario.Fortress or Scenario.GrandSiege => Rival.Wardens,
                Scenario.Farmland => Rival.Growers,
                Scenario.Iron => Rival.Legion,
                Scenario.Extended => Rival.Settlers,
                Scenario.Intelligence => Rival.Engineers,
                Scenario.River => Rival.Rangers,
                _ => Rival.Vanguard
            }
        };
        int seasons = Math.Max(cpu ? 1 : 0, settings.Seasons);
        for (int season = 1; season <= seasons; season++)
        {
            if (season > 1) k = Renew(k);
            k = PlanSeason(k, settings, season, cpu ? null : 60, !cpu);
        }
        return k;
    }

    public static Kingdom Renew(Kingdom k, Front? result = null, int life = Crown, Front? invasion = null)
    {
        var ledger = new Ledger(k);
        int tax = ledger.Tax;
        return (k with
        {
            TaxGrant = tax,
            Allowance = k.Stock == null ? Budget + tax : 0,
            Walls = k.Stock == null ? BasicWalls : 0,
            Stock = ledger.Settle(result, invasion),
            Surveys = 0,
            Life = life,
            City = [..k.City.Select(b=>b with {New=false,PaidStone=0,Investment=0,Upgrades=0,Surveyed=false,
                Scar=k.Stock==null&&b.Kind!=Keep&&result?.Health(b)==0})]
        }).Reflow();
    }

    // Place explicit orders, consuming any existing surplus before requesting more processing.
    public static Kingdom RecruitOne(Kingdom k, Product unit, out string? reason)
    {
        var next = k;
        string? Make(Product p)
        {
            var site = p.Craft().Maker;
            var maker = next.City.FirstOrDefault(b => b.Kind == site && b.First + b.Second < b.Limit);
            if (maker == null) return $"Build or free capacity at a {site.Title()}.";
            next = next.Set(maker.Id, p, maker.Order(p) + 1);
            foreach (var (input, _) in p.Craft().Needs)
            {
                int missing = -new Ledger(next).Net(input);
                if (missing <= 0) continue;
                if (input < Product.Weapons) return $"Need {missing} more {input}.";
                for (int i = 0; i < missing; i++)
                    if (Make(input) is { } problem) return problem;
            }
            return null;
        }
        if (k.Stock is { } stock)
        {
            var current = new Ledger(k);
            int count = current.Recruits(unit) + 1;
            foreach (var (input, amount) in unit.Craft().Needs.Where(x => x.Input >= Product.Weapons))
                if (current.Net(input) < amount && Make(input) is { } problem) { reason = problem; return k; }
            next = next.Aim(unit, stock.Auto ? current.Made(unit) + 1 : count);
            var revised = new Ledger(next);
            reason = revised.Errors.FirstOrDefault(e => e.Post == null)?.Message ??
                (revised.Recruits(unit) < count ? revised.Missing.GetValueOrDefault(unit, "No spare capacity.") : null);
            return reason == null ? next : k;
        }
        reason = Make(unit) ?? new Ledger(next).Errors.FirstOrDefault()?.Message;
        return reason == null ? next : k;
    }

    public static Kingdom Recruit(Kingdom k, Product unit, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var next = RecruitOne(k, unit, out _);
            if (k == next) break;
            k = next;
        }
        return k;
    }

    public static Kingdom Deploy(Kingdom k, int percent, Edge edge, bool multi = false, int along = 50)
    {
        k = k.Clear(null, null);
        if (k.City.IsEmpty) return k;
        var ledger = new Ledger(k);
        var keep = k.City[0].At.Offset(1, 1);
        var garrison = Rectangle(new(Strip, Strip), k.Board.Side, k.Board.Side)
            .Where(c => k.Zone.At(c) != Service.Outside).OrderBy(c => c.Distance(keep)).ToArray();
        var sides = Enumerable.Range(0, 4).Select(i => (Edge)(((int)edge + new[] { 0, 2, 1, 3 }[i]) % 4)).ToArray();
        foreach (var p in new[] { Product.Ram, Product.Guard, Product.Knight, Product.Archer, Product.Militia })
        {
            int n = ledger.Made(p);
            if (n == 0) continue;
            int invading = p == Product.Ram && percent > 0 ? n : (n * percent + 50) / 100;
            foreach (var side in sides)
            {
                if (invading <= 0) break;
                var point = new Landing(p, side, along * 100, p == Product.Archer ? 3 : 0).Position(k.Enemy);
                int prior = k.Posts.Length;
                k = k.Formation(p, true, Deployment.StripCells(k.Enemy, side)
                    .OrderBy(c => Math.Abs(c.X - point.X) + Math.Abs(c.Y - point.Y)),
                    multi ? (invading + 3 - Array.IndexOf(sides, side)) / (4 - Array.IndexOf(sides, side)) : invading);
                invading -= k.Posts.Length - prior;
            }
            k = k.Formation(p, false, garrison);
        }
        return k;
    }

    public static Kingdom Plan(Kingdom k, Settings settings, int round, int? split = null) =>
        PlanSeason(k, settings, settings.Season(round), split, false);

    private static Kingdom PlanSeason(Kingdom k, Settings settings, int season, int? split, bool preset)
    {
        var style = settings.Opponent;
        bool easy = settings.Level == Difficulty.Easy, fort = style == Rival.Wardens, heavy = style == Rival.Legion,
            rush = style == Rival.Raiders, ranged = style == Rival.Rangers, siege = style == Rival.Engineers,
            settle = style == Rival.Settlers, grow = style == Rival.Growers, raid = style == Rival.Reavers;
        bool scout = preset && settings.Scenario == Scenario.Intelligence;
        bool grand = settings.Scenario == Scenario.GrandSiege;
        if (k.City.IsEmpty)
        {
            var sites = k.Board.Settlements;
            var at = sites[0];
            k = k.Build(Keep, at);
        }
        var keep = k.City[0].At;
        k = (k.Clear(null, null) with { Stock = k.Stock == null ? null : k.Stock with { Targets = Stores.Empty }, City = [.. k.City.Select(b => b with { First = 0, Second = 0, Staff = b.Staffing })] });
        int Count(Site s) => k.City.Count(b => b.Kind == s);
        var area = Rectangle(new(Strip, Strip), k.Board.Side, k.Board.Side).ToArray();
        void Want(Site s, int count = 1, GridCoord? near = null)
        {
            var spec = s.Spec();
            if (Count(s) >= count || (k.Stock != null ? k.Shortage(s.Price()) != null :
                spec.Cost > k.Allowance || spec.Stone > 0 && new Ledger(k).Net(Product.Stone) < spec.Stone)) return;
            var dest = near ?? keep;
            bool hub = s.Radius() > 0;
            // Look only at discovered opportunities. Extend the frontier
            // toward a visible seam before spreading toward new farmland.
            Dictionary<GridCoord,int> approach = [];
            if (hub)
            {
                var wanted = Count(Mine) == 0 ? Ground.Iron : Count(Farm) < season + 1 ? Ground.Fertile : Ground.Forest;
                // Reverse flood from all visible seams so a cliff between a
                // candidate and a deposit cannot look like a short approach.
                var queue = new Queue<GridCoord>();
                foreach (var c in area.Where(c => k.Discovered(c) == wanted && k.Zone.At(c) == Service.Outside))
                {
                    approach[c] = 0;
                    queue.Enqueue(c);
                }
                while (queue.TryDequeue(out var c))
                {
                    if (approach[c] >= s.Radius() + 2) continue;
                    foreach (var next in new[] { c.Offset(-1,0), c.Offset(1,0), c.Offset(0,1), c.Offset(0,-1) })
                        if (k.Discovered(next)?.Passable() == true && approach.TryAdd(next, approach[c]+1)) queue.Enqueue(next);
                }
            }
            int Score(GridCoord c)
            {
                int score = Math.Abs(c.X - dest.X) + Math.Abs(c.Y - dest.Y);
                if ((grow || settle) && season >= 2 && s == Farm) score -= 3 * c.Distance(keep);
                if (spec.Yield > 0) score -= Rectangle(c, 2, 2).Count(x => k.Discovered(x) == spec.Node) * 100;
                if (hub)
                {
                    int gap = k.City.Where(b => b.Kind.Radius() > 0).Min(b => b.At.Distance(c));
                    int distance = approach.GetValueOrDefault(c, 100);
                    score = 4 * distance - gap * (Count(Mine) == 0 ? 1 : 3);
                }
                if (s.Tower()) score -= Rectangle(c.Offset(-2,-2),6,6).Count(t => k.Discovered(t) is Ground.Mountain or Ground.River);
                return score;
            }
            foreach (var c in area.Where(c => k.Zone.At(c) != Service.Outside && k.At(c) == null &&
                (spec.Yield > 0 ? Rectangle(c,2,2).Any(x => k.Discovered(x) == spec.Node) : k.GroundAt(c) == Ground.Grass)).OrderBy(Score))
            {
                if (spec.Yield == 0 && s.Shape(c,0).Any(x => k.Discovered(x) != Ground.Grass)) continue;
                var built = k.Build(s, c);
                if (built == k && spec.Width != spec.Height) built = k.Build(s, c, 1);
                if (built == k) continue;
                k = built;
                break;
            }
        }
        Want(Farm); Want(Woodcutter); Want(Barracks);
        Want(House);
        Want(Quarry);
        if (season >= 2 || settle || heavy || siege || rush || raid || grand)
        {
            int posts = settle ? 2 * season : season;
            for (int j = Count(Outpost); j < posts; j++)
            {
                Want(Outpost, posts);
                if (Count(Outpost) <= j) break;
                if (Count(Mine) == 0) Want(Mine);
            }
        }
        if (k.Stock != null)
        {
            if (heavy || rush || raid) { Want(Smith); if (!heavy) Want(Stables); }
            if (fort && season >= 2) Want(Fortress);
            if (siege || grand) Want(Workshop);
            Want(Woodcutter, 2);
            if (season >= 2) { Want(Farm, season+1); Want(House, season+1); }
        }
        if (grand && k.Stock == null && season >= 3)
        {
            // Reserve room in the preset's normal grant for a large muster.
            if (new Ledger(k).Net(Product.Food) < 60) Want(Farm, Count(Farm) + 1);
            if (new Ledger(k).Net(Product.Wood) < 32) Want(Woodcutter, Count(Woodcutter) + 1);
        }
        if (grow || settle) Want(Village);
        if (settle) Want(Outpost, 2 * season);
        Want(House);
        if (grow) Want(Site.Market);
        if (scout || season >= 3) Want(Guild);
        if (scout) while (k.CanUpgrade) k = k.Upgrade();
        if (heavy || raid || rush) { Want(Mine); Want(Smith); }
        if (rush || raid) Want(Stables);
        if (siege || grand) Want(Workshop);
        if (ranged || fort || grand) { Want(Bowyer); Want(Site.Range); }
        Want(Quarry);
        if (grand && season >= 2) Want(Barracks, Math.Min(4, season));
        if (fort && season >= 2) Want(Fortress);
        if (season > 1 || grow || settle) Want(Outpost, settle ? 2 * season : season / 2);
        if (heavy && season > 2) Want(Mine, 2);
        if (season > 1)
        {
            Want(Village, 1 + season / 5);
            if (Count(Village) == 0) { Want(Outpost, 2); Want(House, 2); }
        }
        if (season > 1 || ranged || fort || grow) Want(Farm, season + 1);
        if (season > 2 || grow) Want(Site.Market);
        if (season >= 3) Want(House, season / 2 + 1);
        int targetTowers = Math.Min(TowerLimit, easy ? season / 2 : fort || ranged ? season + 1 : rush ? season - 1 : season);
        for (int i = k.City.Count(b => b.Kind.Tower()); i < targetTowers; i++)
        {
            var type = i % 3 == 2 ? Ballista : Tower;
            Want(type, Count(type) + 1, keep.Offset(i % 2 == 0 ? -3 : 5, i % 4 < 2 ? -2 : 4));
        }
        if (heavy || raid) Want(Mine, Math.Min(2,season));
        if (ranged) Want(Site.Range, season);
        if (siege || grand || season >= 3) Want(Workshop, 1 + season / 6);
        if (season > 1 || siege || ranged) Want(Woodcutter, 1 + season / 2);
        Want(Barracks, season + (!easy && !fort && !ranged ? 1 : 0));
        Want(Farm, season + 1);
        if (season > 1) { Want(Bowyer); Want(Site.Range); Want(Mine); Want(Smith); Want(Stables); }
        if (season > 2 && k.Intel > 0) k = k.Upgrade();
        Want(Outpost, season / 2);
        if (season >= 3) Want(Woodcutter, season);
        // Build successive defensive rings. Match the cost of each section
        // through the same quote as the player's brush.
        int segments = easy ? 5 : fort ? 18 : rush ? 7 : 12;
        int stone = k.Stock != null ? k.Purse.Stone : new Ledger(k).Net(Product.Stone);
        if (k.Stock != null) segments = Math.Min(segments, Math.Max(0, k.Purse.Wood - 4) + (fort ? stone : 0));
        foreach (var c in area.Where(c => c.Distance(keep.Offset(1, 1)) == 3 + 2 * ((season - 1) % 4)
            && k.Zone.At(c) != Service.Outside && k.At(c) == null && k.GroundAt(c) == Ground.Grass)
            .OrderByDescending(c => Rectangle(c.Offset(-1,-1),3,3).Count(x => k.Discovered(x) is Ground.Mountain or Ground.River or Ground.Lake))
            .ThenBy(c => (c.X + c.Y) * (season % 2 == 0 ? -1 : 1)))
        {
            if (segments <= 0 || Count(Wall) + Count(Palisade) + Count(Gate) >= WallLimit) break;
            var kind = c.X == keep.X + 1 || c.Y == keep.Y + 1 ? Gate : fort && stone > 0 ? Wall : Palisade;
            var next = k.Build(kind, c);
            if (next == k) continue;
            stone -= k.Stock == null ? next.City[^1].PaidStone : kind.Price().Stone;
            k = next;
            segments--;
        }
        // Leave hands free for processors and training, even in a dense
        // district where the next village cannot be placed.
        var supply = new Ledger(k);
        foreach (var site in k.City.Where(b => b.Kind.Spec().Yield > 0).Reverse())
        {
            if (supply.Jobs <= supply.Workforce * 3 / 5) break;
            if (k.City.First(b => b.Kind == site.Kind) == site) continue;
            if (site.Kind == Farm && supply.Net(Product.Food) - site.Output(k) < 30) continue;
            if (site.Kind == Woodcutter && supply.Net(Product.Wood) - site.Output(k) < 20) continue;
            k = k.Assign(site.Id, 0);
            supply = new Ledger(k);
        }
        if (k.Stock != null)
        {
            // Do not fill every house at the expense of the standing army.
            // Two residents eat as much as one militia. Balance spare beds
            // against rations before training, keeping the existing roster.
            foreach (var home in k.City.Reverse().Where(b => b.Residents > 0))
            {
                int spare = BaseWorkers + k.City.Sum(b => b.Residents) - supply.Army;
                int cut = Math.Min(spare, (spare - supply.Net(Product.Food)) * 2 / 3);
                if (cut <= 0) break;
                k = k.Assign(home.Id, Math.Max(0, home.Staff - cut));
                supply = new Ledger(k);
            }
            // If upkeep still exceeds supply, release inexpensive units first.
            foreach (var unit in Troops)
            {
                int deficit = Math.Max(supply.Army - supply.Workforce, -supply.Net(Product.Food));
                if (deficit <= 0) break;
                k = k.Disband(unit, Math.Min(deficit, k.Held(unit)));
                supply = new Ledger(k);
            }
        }
        k = supply.Trim();
        int target = (easy ? 16 : settings.Level == Difficulty.Hard ? 35 : 25) + (season - 1) * (easy ? 9 : 19);
        void Train(Product p, int n) => k = Recruit(k, p, Math.Min(n, Math.Max(0, target - Troops.Sum(new Ledger(k).Made))));
        Train(Product.Ram, siege ? season + 3 : season / 2);
        Train(Product.Knight, raid || rush ? 8 : 2);
        Train(Product.Guard, heavy ? 10 * season : season + 2);
        Train(Product.Archer, ranged || fort ? season * 15 : season * 4);
        Train(Product.Militia, target); Train(Product.Archer, target); Train(Product.Knight, target);
        if (k.Stock is { } stock)
        {
            var trained = new Ledger(k);
            foreach (var p in Troops) k = k.Aim(p, Math.Max(stock.Targets[(int)p], trained.Made(p)));
        }
        int percent = split ?? (rush ? 84 : fort ? 52 : heavy ? 68 : ranged ? 54 : grow ? 60 : 74);
        var side = (Edge)(((uint)settings.Seed + (uint)style + (uint)season) % 4);
        int along = raid ? 20 : style == Rival.Vanguard ? 50 : 20 + season % 3 * 30;
        // An offline rival scouts its own historical target. Even at level 5
        // this formation never has access to the active player's defenses.
        if (k.Intel > 0 && !preset && style is Rival.Vanguard or Rival.Reavers or Rival.Engineers)
        {
            var historical = k.Enemy.Settlements[0];
            var aim = Enum.GetValues<Edge>().SelectMany(e => new[] { 20, 40, 60, 80 }.Select(a =>
                (Edge: e, Along: a, At: new Landing(Product.Ram, e, a * 100, 0).Position(k.Enemy))))
                .MinBy(x => x.At.Distance(historical) + (Deployment.Entry(new(Product.Ram, x.At, true), k.Enemy) ? 0 : 6));
            side = aim.Edge;
            along = aim.Along;
        }
        return Deploy(k, percent, side, style == Rival.Pincers || grand, along);
    }
}
