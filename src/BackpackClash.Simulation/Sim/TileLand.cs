using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public sealed record BuyTileCommand(int X, int Y, int ExpectedPrice);

public sealed record LandPriceQuote(int Acquired, int FreeUnlocks, int Price, int Remaining);

public abstract record BuyTileOutcome
{
    public sealed record Ok(TerritoryState Territory, double Gold, int FreeLandUnlocks) : BuyTileOutcome;

    public sealed record Fail(string Code, string Message) : BuyTileOutcome;
}

public static class TileLand
{
    public static LandPriceQuote LandPrice(
        TerritoryState territory,
        FullMapPricingConfig pricing,
        int freeLandUnlocks)
    {
        var acquired = territory.Map!.Acquired;
        var freeUnlocks = Math.Max(0, freeLandUnlocks);
        var price = freeUnlocks > 0
            ? 0
            : pricing.BasePrice + acquired / pricing.PriceIncreaseInterval * pricing.PriceIncreaseAmount;
        var remaining = pricing.PriceIncreaseInterval - acquired % pricing.PriceIncreaseInterval;
        return new LandPriceQuote(acquired, freeUnlocks, price, remaining);
    }

    public static int CountPurchaseFrontier(FullMap map) =>
        FullMapRuntime.MapTiles(map).Count(t => FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(t.X, t.Y)));

    public static BuyTileOutcome BuyTile(
        TerritoryState territory,
        double gold,
        int freeLandUnlocks,
        FullMapPricingConfig pricing,
        BuyTileCommand command)
    {
        var map = territory.Map;
        if (map is null)
            return new BuyTileOutcome.Fail("not-full-map", "Tile purchases require a complete map.");
        var cell = new GridCoord(command.X, command.Y);
        var tile = FullMapRuntime.MapTileAt(map, cell);
        var quote = LandPrice(territory, pricing, freeLandUnlocks);
        if (tile is null)
            return new BuyTileOutcome.Fail("invalid-coordinate", "Choose a tile on the map.");
        if (tile.Value.State == MapTileStateKind.Neutral)
            return new BuyTileOutcome.Fail("neutral-tile", "Neutral territory cannot be purchased.");
        if (tile.Value.State == MapTileStateKind.Owned)
            return new BuyTileOutcome.Fail("already-owned", "You already own this tile.");
        if (!FullMapRuntime.IsPurchaseFrontier(map, cell))
            return new BuyTileOutcome.Fail("not-adjacent", "Choose a locked tile that shares an edge with owned land.");
        if (quote.Price != command.ExpectedPrice)
            return new BuyTileOutcome.Fail("stale-price", $"The tile now costs {quote.Price} gold. Try the purchase again.");
        if (gold < quote.Price)
            return new BuyTileOutcome.Fail("insufficient-gold", $"This tile costs {quote.Price} gold.");

        var index = FullMapRuntime.MapIndex(map.Width, map.Height, cell)!.Value;
        var ownership = FullMapRuntime.ReplaceMapCode(map.Ownership, index, '2');
        var nextMap = map with { Ownership = ownership, Acquired = map.Acquired + 1 };
        var nextTerritory = territory with { Map = nextMap };
        var nextGold = gold - quote.Price;
        var nextFree = quote.FreeUnlocks > 0 ? freeLandUnlocks - 1 : freeLandUnlocks;
        return new BuyTileOutcome.Ok(nextTerritory, nextGold, nextFree);
    }

    public static int GrantLandUnlocks(
        TerritoryState territory,
        int freeLandUnlocks,
        int freeUnlocksPerReward,
        bool canGrant)
    {
        if (!canGrant || territory.Map is not { } map || freeUnlocksPerReward <= 0)
            return freeLandUnlocks;
        var unowned = map.Ownership.Length - territory.StartingTileCount - map.Acquired;
        return Math.Min(unowned, freeLandUnlocks + freeUnlocksPerReward);
    }
}