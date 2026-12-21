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

    public static bool IsShopKind(GameConfigRoot config, string kind) =>
        config.Buildings.TryGetValue(kind, out var spec) && spec.Base == true;
}