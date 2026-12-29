using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Sim;

public abstract record PlacementMutationResult
{
    public sealed record Ok(CityState City) : PlacementMutationResult;
    public sealed record Fail(string Reason) : PlacementMutationResult;
}

public static class PlacementMutations
{
    public static PlacementMutationResult PlaceBuilding(
        CityState city,
        string kind,
        int originX,
        int originY,
        int rot,
        int facing,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config)
    {
        if (config.IsArmies && (city.Kit?.Army is not { } army || !PrototypeA.Armies.Cards(army).Contains(kind)))
            return new PlacementMutationResult.Fail("roster");
        var cost = PrototypeA.Armies.Price(config, city, kind);
        if (city.Gold < cost) return new PlacementMutationResult.Fail("gold");
        var blocked = PlacementRuntime.FootprintIssue(
            city.Buildings, city.Territory, kind, originX, originY, rot, prepared, config);
        if (blocked is not null) return new PlacementMutationResult.Fail(blocked);
        var building = PlacedBuilding.Make(config, kind, $"{kind}-{city.NextId}", originX, originY, rot, facing);
        return new PlacementMutationResult.Ok(city with
        {
            Gold = city.Gold - cost,
            NextId = city.NextId + 1,
            Buildings = city.Buildings.Append(building).ToList(),
        });
    }

    public static CityState? SetFacing(CityState city, string buildingId, int facing)
    {
        var current = city.Buildings.FirstOrDefault(b => b.Id == buildingId);
        if (current is null) return null;
        var buildings = city.Buildings.Select(b => b.Id == buildingId ? b with { Facing = facing } : b).ToList();
        return city with { Buildings = buildings };
    }
}