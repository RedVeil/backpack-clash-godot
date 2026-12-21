using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Sim;

public static class BuildingCatalog
{
    public static BuildingDefinition RequireBuilding(GameConfigRoot config, string kind) =>
        config.Buildings.TryGetValue(kind, out var spec)
            ? spec
            : throw new InvalidOperationException($"Unknown building kind {kind}.");

    public static bool IsHeadquartersKind(string kind) => kind == ConfigVersion.HeadquartersKind;

    public static bool IsMilitaryKind(GameConfigRoot config, string kind) =>
        config.Buildings.TryGetValue(kind, out var spec) && spec.IsMilitary;

    public static bool HasAuthoredOutput(GameConfigRoot config, string kind) =>
        config.Buildings.TryGetValue(kind, out var spec) && spec.Footprint.Output is not null;
}