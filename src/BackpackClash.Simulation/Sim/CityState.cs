using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public sealed record CityState(
    double Gold,
    IReadOnlyList<PlacedBuilding> Buildings,
    int NextId,
    TerritoryState Territory)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PrototypeA.Loadout? Kit { get; init; }
}