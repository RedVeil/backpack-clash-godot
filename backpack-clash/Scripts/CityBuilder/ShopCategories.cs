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
    public static ShopToolbarCategory CategoryFor(BuildingDefinition definition)
    {
        if (definition.IsMilitary) return ShopToolbarCategory.Military;
        if (definition.IsTower) return ShopToolbarCategory.Defense;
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
            if (!config.Buildings.TryGetValue(kind, out var def)) continue;
            if (CategoryFor(def) == category)
                list.Add(kind);
        }

        return list;
    }
}