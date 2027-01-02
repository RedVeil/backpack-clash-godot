using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Sim;

public static class ShopCatalog
{
    public static ShopState CatalogueShop(GameConfigRoot config)
    {
        var kinds = new List<string>();
        foreach (var kind in config.BuildingKindOrder)
        {
            if (config.Buildings.TryGetValue(kind, out var spec) && spec.Base == true)
                kinds.Add(kind);
        }
        return new ShopState(kinds);
    }

    // The G14 shop hides inactive support. Clash supplies its own effects.
    public static bool IsUnfinished(GameConfigRoot config, string kind) =>
        !config.IsClash && config.Food != null && config.Buildings.TryGetValue(kind, out var spec)
        && spec.Category == BuildingCategory.Support;

    public static bool CanBuy(GameConfigRoot config, string kind) =>
        IsShopKind(config, kind) && !IsUnfinished(config, kind);

    public static bool IsShopKind(GameConfigRoot config, string kind) =>
        config.Buildings.TryGetValue(kind, out var spec) && spec.Base == true;
}