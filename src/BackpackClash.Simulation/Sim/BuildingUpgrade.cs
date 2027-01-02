using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Sim;

public sealed record UpgradeOption(string Into, double Cost, string Label);

public static class BuildingUpgrade
{
    public static IReadOnlyList<UpgradeOption> UpgradeOptions(GameConfigRoot config, string kind)
    {
        if (!config.Upgrades.TryGetValue(kind, out var rows)) return [];
        return rows.Select(row => new UpgradeOption(
            row.Into,
            row.Cost,
            BuildingCatalog.RequireBuilding(config, row.Into).Label)).ToList();
    }

    public static CityState? UpgradeBuilding(
        CityState city,
        string buildingId,
        string into,
        GameConfigRoot config)
    {
        var building = city.Buildings.FirstOrDefault(b => b.Id == buildingId);
        if (building is null) return null;
        var option = PrototypeA.Armies.Options(config, city, building.Kind).FirstOrDefault(o => o.Into == into);
        if (option is null || city.Gold < option.Cost) return null;
        var buildings = city.Buildings
            .Select(b => b.Id == buildingId ? b with { Kind = into } : b)
            .ToList();
        return city with { Gold = city.Gold - option.Cost, Buildings = buildings };
    }
}