using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Siege.Rules;
using static BackpackClash.Simulation.Siege.Site;

namespace BackpackClash.Simulation.Siege;

public sealed record Settings(int Seed = 17, Rival Opponent = Rival.Raiders,
    Difficulty Level = Difficulty.Normal, bool Midgame = false);

public static class Scenarios
{
    public static Kingdom Start(Settings settings)
    {
        var k = Kingdom.Land(settings.Seed) with { City = [new(1, Keep, new(46, 8))], Allowance = 200, Walls = 20 };
        void Add(Site site, int x, int y)
        {
            var next = k.Build(site, new(x, y));
            if (next == k) throw new InvalidOperationException($"Illegal starting site {site} [{x},{y}]");
            k = next;
        }
        Add(Farm, 37, 16);
        Add(Woodcutter, 31, 3);
        Add(Mine, 10, 5);
        Add(Quarry, 16, 15);
        Add(Smith, 35, 7);
        Add(Barracks, 29, 10);
        Add(Bowyer, 39, 3);
        Add(Site.Range, 39, 11);
        if (settings.Midgame)
        {
            Add(Stables, 23, 8);
            Add(Workshop, 34, 12);
            Add(Tower, 41, 7);
            for (int y = 6; y < 14; y++) Add(y == 9 ? Gate : Wall, 38, y);
        }
        k = k with { City = [.. k.City.Select(b => b with { PaidStone = 0 })], Allowance = Budget, Walls = BasicWalls };
        k = Recruit(k, Product.Guard, settings.Midgame ? 3 : 2);
        k = Recruit(k, Product.Knight, 2);
        k = Recruit(k, Product.Archer, settings.Midgame ? 4 : 2);
        k = Recruit(k, Product.Ram, 1);
        k = Recruit(k, Product.Militia, settings.Midgame ? 3 : 4);
        return Deploy(k, 65, 6, 32);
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
        var l = new Ledger(k);
        // Keep ranged troops behind the front rank. Split melee escort first.
        foreach (var p in new[] { Product.Ram, Product.Guard, Product.Knight, Product.Militia, Product.Archer })
        {
            int n = l.Made(p);
            int invading = p == Product.Ram && percent > 0 ? n : (n * percent + 50) / 100;
            for (int i = 0; i < n; i++)
            {
                bool attack = i < invading;
                int x = attack ? Strip - p.Stats().Width : defense;
                if (p == Product.Archer) x = attack ? 0 : defense + 3;
                int y = attack ? lane : 9;
                var choices = Rectangle(new(attack ? 0 : defense - 5, 0), attack ? Strip : 12, Height)
                    .OrderBy(c => Math.Abs(c.Y - y) + 2 * Math.Abs(c.X - x));
                foreach (var at in choices)
                {
                    var next = k.Paint(new(p, at, attack));
                    if (next == k) continue;
                    k = next;
                    break;
                }
            }
        }
        return k;
    }

    public static Kingdom Plan(Kingdom k, Settings settings, int round, int? split = null)
    {
        bool rush = settings.Opponent == Rival.Raiders;
        int level = (int)settings.Level;
        k = k.Clear(null, null) with { City = [.. k.City.Select(b => b with { First = 0, Second = 0 })] };
        bool Missing(Site s) => k.City.All(b => b.Kind != s);
        // Easy deliberately leaves some of the same grant and production unused.
        if (level > 0 || round % 2 == 0)
        {
            if (!rush && Missing(Tower)) k = k.Build(Tower, new(41, 7));
            if (Missing(rush ? Stables : Workshop)) k = rush ? k.Build(Stables, new(23, 8)) : k.Build(Workshop, new(34, 12));
            if (Missing(Workshop)) k = k.Build(Workshop, new(34, 12));
            if (Missing(Stables)) k = k.Build(Stables, new(23, 8));
            if (round >= 2)
            {
                foreach (var kind in new[] { Farm, Woodcutter, Mine })
                {
                    if (k.City.Count(b => b.Kind == kind) >= 2 || k.Allowance < kind.Spec().Cost) continue;
                    for (int j = k.Map.Length - 1; j >= 0; j--)
                    {
                        if (k.Map[j] != kind.Spec().Node) continue;
                        var pos = new GridCoord(j % Width, j / Width);
                        if (kind.Shape(pos, 0).Count(c => c.Inside() && k.GroundAt(c) == kind.Spec().Node) < 4) continue;
                        var next = k.Build(kind, pos);
                        if (next == k) continue;
                        k = next;
                        break;
                    }
                }
            }
            if ((!rush && round >= 2) || round >= 4) k = k.Build(Tower, new(42, 12));
            if (!rush || round > 2)
                foreach (int y in new[] { 9, 8, 10, 7, 11, 6, 12, 5, 13, 4, 14 })
                    k = k.Build(y == 9 ? Gate : Wall, new(38, y));
        }

        int growth = Math.Min(4, round - 1 + (settings.Midgame ? 2 : 0));
        if (settings.Level != Difficulty.Hard && round > 1) growth--;
        k = Recruit(k, Product.Ram, Math.Min((growth + level) / 2, rush ? 2 : 1));
        k = Recruit(k, Product.Knight, rush ? 1 + level + growth / 2 : growth / 2);
        k = Recruit(k, Product.Guard, 1 + level + growth / 2);
        k = Recruit(k, Product.Archer, (rush ? 1 : 2) + level + growth);
        k = Recruit(k, Product.Militia, 2 + level + growth);
        var random = new Rng.Mulberry32Rng(Rng.Mulberry32Rng.BattleSeed(
            Rng.Mulberry32Rng.FormatSeed((uint)settings.Seed), round));
        int lane = rush && round == 1 ? 6 : new[] { 5, 10, 15 }[random.NextUint32() % 3];
        return Deploy(k, split ?? (rush ? 74 : 42 + growth * 4), lane, rush ? 29 : 37);
    }
}
