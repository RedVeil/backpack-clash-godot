using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Sim;

public sealed record CityState(
    double Gold,
    IReadOnlyList<PlacedBuilding> Buildings,
    int NextId,
    TerritoryState Territory);