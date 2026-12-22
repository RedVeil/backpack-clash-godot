using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;

namespace BackpackClash.UI;

public static class ShopBuildingDescriptions
{
    public static string TextFor(string kind, GameConfigRoot config)
    {
        var food = FoodView.Card(config, kind);
        if (food == "") return "";
        var def = config.Buildings[kind];
        var role = def.Spawns is { } unit ? $"Trains {config.Units[unit].Label}" : $"Produces {def.GoldPulse} gold per pulse";
        return $"{role}\n{food}";
    }
}
