using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.PrototypeA;

public static class SectorLand
{
    public const int Home = 12;
    public static GridCoord Anchor(int x, int y) => new(x - x % 3, y - y % 3);

    public static IEnumerable<FootprintCell> Cells(GridCoord origin)
    {
        for (int dy = 0; dy < 3; dy++)
        for (int dx = 0; dx < 3; dx++)
            yield return new(origin.X + dx, origin.Y + dy);
    }

    // Keep the crossing short. A 9×9 court and six seeded outlying sectors retain
    // the generator's terrain outside the court, including water, stone and forests.
    public static TerritoryState Opening(FullMap raw, bool armies = false)
    {
        var random = new Mulberry32Rng(raw.Seed).Derive("sector-court");
        var ownership = new string('0', raw.Ownership.Length).ToCharArray();
        var terrain = raw.Terrain.ToCharArray();
        var fringe = new List<GridCoord>();
        for (int x = -1; x <= 3; x++)
        for (int y = -1; y <= 3; y++)
        {
            var origin = new GridCoord(Home + x * 3, Home + y * 3);
            int edges = (x is -1 or 3 ? 1 : 0) + (y is -1 or 3 ? 1 : 0);
            if (edges == 1) fringe.Add(origin);
            if (edges > 0) continue;
            foreach (var c in Cells(origin))
            {
                ownership[c.Y * raw.Width + c.X] = '1';
                terrain[c.Y * (raw.Width + raw.NeutralWidth) + c.X] = '0';
            }
        }
        foreach (var sector in fringe.OrderBy(_ => random.NextUint32()).Take(6))
        foreach (var c in Cells(sector)) ownership[c.Y * raw.Width + c.X] = '1';
        // A patch at the back always gives a terrain build an accessible first choice.
        for (int x = Home; x < Home + 2; x++)
        for (int y = Home + 7; y < Home + 9; y++)
            terrain[y * (raw.Width + raw.NeutralWidth) + x] = '4';
        if (armies)
        {
            // Same sheltered edge for every race. Keep the two military exit lanes clear.
            int stride = raw.Width + raw.NeutralWidth;
            terrain[16 * stride + 12] = terrain[17 * stride + 12] = TerrainKinds.MapCodeFor("forest");
            terrain[12 * stride + 19] = terrain[13 * stride + 19] = TerrainKinds.MapCodeFor("mineral");
        }
        return new(135, [], raw with { Ownership = new(ownership), Terrain = new(terrain) });
    }

    public static int Reward(RunState run, bool loss) => Math.Min(
        run.FreeLandUnlocks + (loss && !run.Config.IsSnapshotRun || run.Round % 2 == 0 ? 1 : 0),
        (run.City.Territory.Map!.Ownership.Length - run.City.Territory.StartingTileCount -
            run.City.Territory.Map.Acquired) / 9);

    public static bool Frontier(FullMap map, GridCoord a) =>
        FullMapRuntime.MapTileAt(map, a)?.State == MapTileStateKind.Locked &&
        FullMapRuntime.MapDirections.Any(d =>
            FullMapRuntime.MapTileAt(map, new(a.X + 3 * d.X, a.Y + 3 * d.Y))?.State == MapTileStateKind.Owned);

    public static bool Valid(FullMap map)
    {
        // Flood locked sectors from all four edges. Reject purchases that strand a pocket.
        var open = new HashSet<GridCoord>();
        var queue = new Queue<GridCoord>();
        for (int y = 0; y < map.Height; y += 3)
        for (int x = 0; x < map.Width; x += 3)
        {
            var origin = new GridCoord(x, y);
            var code = map.Ownership[y * map.Width + x];
            if (Cells(origin).Any(c => map.Ownership[c.Y * map.Width + c.X] != code)) return false;
            if (code != '0') continue;
            if (x == 0 || y == 0 || x + 3 == map.Width || y + 3 == map.Height) queue.Enqueue(origin);
            else open.Add(origin);
        }
        while (queue.TryDequeue(out var a))
        foreach (var d in FullMapRuntime.MapDirections)
        {
            var next = new GridCoord(a.X + 3 * d.X, a.Y + 3 * d.Y);
            if (open.Remove(next)) queue.Enqueue(next);
        }
        return open.Count == 0;
    }

    internal static LandCommandOutcome Buy(RunState run, BuyTileLandCommand command)
    {
        var city = run.City;
        var map = city.Territory.Map!;
        var price = TileLand.LandPrice(city.Territory, run.Procedural.FullMap.Pricing, run.FreeLandUnlocks).Price;
        var origin = Anchor(command.X, command.Y);
        var cells = Cells(origin).ToArray();
        var quote = new LandQuote(-price, cells);
        LandCommandOutcome Fail(string code, string reason) => new LandCommandOutcome.Fail(code, reason, quote);
        if (command.X < 0 || command.Y < 0 || command.X >= map.Width || command.Y >= map.Height)
            return Fail("outside", "Choose a sector inside your city.");
        if (!Frontier(map, origin)) return Fail("frontier", "Choose a locked sector sharing an owned edge.");
        if (command.ExpectedPrice != price) return Fail("stale-price", "Sector price changed.");
        if (city.Gold < price) return Fail("insufficient-gold", $"This sector costs {price} gold.");
        var data = map.Ownership.ToCharArray();
        foreach (var c in cells) data[c.Y * map.Width + c.X] = '2';
        var next = map with { Ownership = new(data), Acquired = map.Acquired + 9 };
        if (!Valid(next)) return Fail("enclosed", "Buy the inner sector first to avoid enclosing a gap.");
        return new LandCommandOutcome.Ok(run with
        {
            City = city with { Gold = city.Gold - price, Territory = city.Territory with { Map = next } },
            FreeLandUnlocks = Math.Max(0, run.FreeLandUnlocks - 1)
        }, quote);
    }
}
