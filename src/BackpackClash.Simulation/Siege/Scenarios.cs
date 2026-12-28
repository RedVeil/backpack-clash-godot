using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Siege.Rules;
using static BackpackClash.Simulation.Siege.Site;

namespace BackpackClash.Simulation.Siege;

public enum Scenario { Founding, Opening, Iron, Farmland, Fortress, River, GrandSiege }

public sealed record Settings(int Seed = 17, Rival Opponent = Rival.Raiders,
    Difficulty Level = Difficulty.Normal, Scenario Scenario = Scenario.Founding, bool SwapMaps = false)
{
    public int Seasons => Scenario switch
    {
        Scenario.Founding => 0,
        Scenario.Opening => 1,
        Scenario.GrandSiege => 4,
        _ => 2
    };
}

public static class Scenarios
{
    public static Kingdom Start(Settings settings, bool cpu = false)
    {
        var k = Kingdom.Land(cpu != settings.SwapMaps ? settings.Seed ^ 0x4ab3 : settings.Seed, settings.Scenario);
        int seasons = Math.Max(cpu ? 1 : 0, settings.Seasons);
        if (!cpu)
            settings = settings with
            {
                Level = Difficulty.Normal,
                Opponent = settings.Scenario switch
                {
                    Scenario.Fortress => Rival.Wardens,
                    Scenario.Farmland => Rival.Rangers,
                    Scenario.Iron => Rival.Legion,
                    Scenario.GrandSiege => Rival.Engineers,
                    _ => Rival.Raiders
                }
            };
        for (int i = 1; i <= seasons; i++)
        {
            if (i > 1) k = Renew(k);
            k = Plan(k, settings, i, cpu ? null : 63, !cpu, setup: true);
        }
        // Both sides get the same number of legal construction seasons.
        return k;
    }

    private static Kingdom Renew(Kingdom k) => k with
    {
        Allowance = Budget,
        Walls = BasicWalls,
        City = [.. k.City.Select(b => b with { New = false, PaidStone = 0 })]
    };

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

    public static Kingdom Deploy(Kingdom k, int percent, int lane, int defense)
    {
        k = k.Clear(null, null);
        if (k.City.IsEmpty) return k;
        var l = new Ledger(k);
        foreach (var p in new[] { Product.Ram, Product.Guard, Product.Knight, Product.Militia, Product.Archer })
        {
            int n = l.Made(p);
            if (n == 0) continue;
            int invading = p == Product.Ram && percent > 0 ? n : (n * percent + 50) / 100;
            int x = p == Product.Archer ? 0 : Strip - p.Stats().Width;
            k = k.Formation(p, true, Rectangle(default, Strip, Height)
                .OrderBy(c => Math.Abs(c.Y - lane) + 2 * Math.Abs(c.X - x)), invading);
            int y = k.City[0].At.Y + 1;
            x = defense + (p == Product.Archer ? 3 : 0);
            k = k.Formation(p, false, Rectangle(new(Strip, 0), Width - Strip, Height)
                .OrderBy(c => Math.Abs(c.Y - y) + 2 * Math.Abs(c.X - x)));
        }
        return k;
    }

    private static Kingdom Place(Kingdom k, Site site, GridCoord target)
    {
        var spec = site.Spec();
        if (spec.Cost > k.Allowance) return k;
        if (site.Tower() && (k.City.Count(b => b.Kind.Tower()) >= TowerLimit || new Ledger(k).Net(Product.Stone) < spec.Stone)) return k;
        var candidates = Rectangle(new(Strip, 0), Width - Strip, Height)
            .OrderBy(c => Math.Abs(target.X - c.X) + Math.Abs(target.Y - c.Y));
        Kingdom best = k;
        int covered = 0;
        foreach (var c in candidates)
        {
            if (spec.Yield > 0 && k.GroundAt(c) != spec.Node) continue;
            if (spec.Yield == 0 && (k.GroundAt(c) != Ground.Grass || k.At(c) != null)) continue;
            var next = k.Build(site, c);
            if (next == k) continue;
            if (spec.Yield == 0) return next;
            int count = next.City[^1].Count(next);
            if (count == 4) return next;
            if (count > covered) { best = next; covered = count; }
        }
        return best;
    }

    public static Kingdom Plan(Kingdom k, Settings settings, int round, int? split = null) =>
        Plan(k, settings, round, split, preset: false, setup: false);

    private static Kingdom Plan(Kingdom k, Settings settings, int round, int? split, bool preset, bool setup)
    {
        var style = settings.Opponent;
        bool easy = settings.Level == Difficulty.Easy;
        bool rush = style == Rival.Raiders, fort = style == Rival.Wardens;
        bool heavy = style == Rival.Legion, ranged = style == Rival.Rangers, siege = style == Rival.Engineers;
        int season = setup ? round : round + Math.Max(0, settings.Seasons - 1);
        k = k.Clear(null, null) with { City = [.. k.City.Select(b => b with { First = 0, Second = 0 })] };
        if (k.City.IsEmpty)
            k = Place(k, Keep, new(48, (settings.Seed + (int)style * 3) % 14 + 2));
        var keep = k.City[0].At;
        int Count(Site s) => k.City.Count(b => b.Kind == s);
        void Want(Site s, int count = 1)
        {
            if (Count(s) >= count) return;
            var at = s.Spec().Yield > 0 ? new GridCoord(43 - Count(s) * 9, 10) : new GridCoord(37 + (int)s % 3 * 3, (int)s * 7 % 17 + Count(s) * 4);
            if (preset && Count(s) == 0 && (s == Mine && settings.Scenario == Scenario.Iron || s == Farm && settings.Scenario == Scenario.Farmland))
                at = new(10, 9);
            k = Place(k, s, at);
        }
        Want(Farm);
        Want(Woodcutter);
        Want(Barracks);
        if (heavy || rush || siege) { Want(Mine); Want(Smith); }
        if (rush) Want(Stables);
        if (siege) Want(Workshop);
        if (fort || ranged) { Want(Bowyer); Want(Site.Range); }
        Want(Quarry);
        if (season == 1 && !easy)
        {
            // Invest the remaining opening grant in the main supply constraint.
            if (heavy) Want(Mine, 2);
            if (siege) Want(Woodcutter, 2);
            if (rush || ranged) Want(Farm, 2);
        }
        if (season >= 2 && !easy)
        {
            Want(Farm, season);
            if (ranged) Want(Site.Range, (season + 2) / 2);
            if (heavy) Want(Mine, season);
            if (siege || ranged || season >= 3) Want(Woodcutter, 1 + season / 2);
            Want(Barracks, season - (ranged || fort ? 1 : 0));
        }
        if (season >= 2)
        {
            if (ranged || fort) Want(Site.Range, 2);
            if (!heavy) Want(Workshop);
            if (siege || ranged) Want(Woodcutter, 2);
            if (heavy) { Want(Smith, 2); Want(Workshop); }
            Want(Farm, season);
            Want(Barracks, season - (ranged || fort ? 1 : 0));
        }
        int wallX = keep.X - (season <= 2 ? 3 : season <= 4 ? 9 : 14);
        if (!easy || season % 2 == 0)
        {
            int towers = fort || ranged ? season + 1 : season - (rush ? 1 : 0);
            for (int i = k.City.Count(b => b.Kind.Tower()); i < Math.Min(towers, TowerLimit); i++)
            {
                var old = k;
                k = Place(k, i % 3 == (ranged ? 1 : 2) ? Ballista : Tower, new(wallX + 1, keep.Y + (i % 2 == 0 ? -2 : 4)));
                if (old == k) break;
            }
        }
        if (season >= 2 || !rush && !fort && !ranged)
        {
            Want(Bowyer);
            Want(Site.Range);
            Want(Mine);
            Want(Smith);
            Want(Workshop);
            Want(Stables);
            Want(Woodcutter, 1 + season / 3);
            Want(Mine, 1 + season / 3);
            if (season > 2) Want(Woodcutter, season);
            if (season > 2) Want(Farm, season + 1);
        }

        // Assemble a line around the chosen Keep, leaving a friendly sally port.
        int segments = easy ? 5 : rush ? 8 : 15;
        int stone = new Ledger(k).Net(Product.Stone);
        foreach (int y in Enumerable.Range(0, Height).OrderBy(y => Math.Abs(y - keep.Y - 1)))
        {
            if (segments == 0 || k.City.Count(b => b.Kind.Barrier()) >= WallLimit) break;
            var c = new GridCoord(wallX, y);
            var kind = y == keep.Y + 1 ? Gate : fort && stone > 0 ? Wall : Palisade;
            var next = k.Build(kind, c);
            if (next == k) continue;
            if (kind == Wall) stone--;
            k = next;
            segments--;
        }

        int target = 24 + 19 * (season - 1);
        if (easy) target = target * 2 / 3;
        if (settings.Level == Difficulty.Hard) target += 9;
        void Train(Product p, int n) => k = Recruit(k, p, Math.Min(n, Math.Max(0, target - Troops.Sum(new Ledger(k).Made))));
        Train(Product.Ram, siege ? Math.Min(season + 2, 6) : rush ? season : season / 2);
        Train(Product.Archer, ranged ? 15 * season : fort ? 11 * season : season * 3);
        Train(Product.Knight, rush ? 4 + season : 2);
        Train(Product.Guard, heavy ? 10 * season : 4 + season);
        Train(Product.Militia, target);
        Train(Product.Archer, target);
        Train(Product.Knight, target);
        int percent = split ?? (rush ? 83 : fort ? 56 : heavy ? 66 : ranged ? 55 : 73);
        int lane = new[] { 3, 10, 17 }[(int)(((uint)settings.Seed % 17 + (uint)season) % 3)];
        return Deploy(k, percent, lane, keep.X - 5);
    }
}
