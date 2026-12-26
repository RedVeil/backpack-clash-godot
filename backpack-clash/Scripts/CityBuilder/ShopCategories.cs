using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.CityBuilder;

public enum ShopToolbarCategory
{
    Economy,
    Military,
    Defense,
    Land,
}

public static class ShopCategories
{
    public static ShopToolbarCategory CategoryFor(BuildingDefinition definition, string kind)
    {
        if (definition.IsMilitary) return ShopToolbarCategory.Military;
        if (definition.IsTower || kind == "wall") return ShopToolbarCategory.Defense;
        return ShopToolbarCategory.Economy;
    }

    public static IReadOnlyList<string> KindsInCategory(
        GameConfigRoot config,
        ShopState shop,
        ShopToolbarCategory category)
    {
        var list = new List<string>();
        foreach (var kind in shop.Kinds)
        {
            if (!ShopCatalog.CanBuy(config, kind)) continue;
            var def = config.Buildings[kind];
            if (CategoryFor(def, kind) == category)
                list.Add(kind);
        }

        return list;
    }
}