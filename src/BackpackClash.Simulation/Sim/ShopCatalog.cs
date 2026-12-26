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

    // Saved catalogues and building IDs still include support families. Only the
    // frozen gold-upkeep game allows buying them before their effects ship.
    public static bool IsUnfinished(GameConfigRoot config, string kind) =>
        config.Food != null && config.Buildings.TryGetValue(kind, out var spec)
        && spec.Category == BuildingCategory.Support;

    public static bool CanBuy(GameConfigRoot config, string kind) =>
        IsShopKind(config, kind) && !IsUnfinished(config, kind);

    public static bool IsShopKind(GameConfigRoot config, string kind) =>
        config.Buildings.TryGetValue(kind, out var spec) && spec.Base == true;
}