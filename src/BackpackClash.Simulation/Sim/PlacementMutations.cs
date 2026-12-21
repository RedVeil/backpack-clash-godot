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
        var cost = BuildingCatalog.RequireBuilding(config, kind).Cost;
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

    public static PlacementMutationResult MoveBuilding(
        CityState city,
        string buildingId,
        int originX,
        int originY,
        int rot,
        PreparedProceduralTerritory prepared,
        GameConfigRoot config)
    {
        var current = city.Buildings.FirstOrDefault(b => b.Id == buildingId);
        if (current is null) return new PlacementMutationResult.Fail("footprint");
        var blocked = PlacementRuntime.FootprintIssue(
            city.Buildings, city.Territory, current.Kind, originX, originY, rot, prepared, config, buildingId);
        if (blocked is not null) return new PlacementMutationResult.Fail(blocked);
        var fee = current.Locked ? PlacementRuntime.MoveFee(config, current.Kind) : 0;
        if (city.Gold < fee) return new PlacementMutationResult.Fail("gold");
        var footprint = config.Buildings[current.Kind].Footprint;
        var cells = BuildingPlacement.CellsFor(footprint, originX, originY, rot);
        var box = BuildingPlacement.FootprintBounds(cells);
        var nextFacing = BuildingPlacement.FacingAt(footprint, rot, current.Facing);
        var buildings = city.Buildings.Select(b =>
            b.Id == buildingId
                ? b with
                {
                    X = box.X,
                    Y = box.Y,
                    W = box.W,
                    H = box.H,
                    Rot = rot,
                    Facing = nextFacing,
                    Cells = cells,
                }
                : b).ToList();
        return new PlacementMutationResult.Ok(city with { Gold = city.Gold - fee, Buildings = buildings });
    }

    public static CityState? SetFacing(CityState city, string buildingId, int facing)
    {
        var current = city.Buildings.FirstOrDefault(b => b.Id == buildingId);
        if (current is null) return null;
        var buildings = city.Buildings.Select(b => b.Id == buildingId ? b with { Facing = facing } : b).ToList();
        return city with { Buildings = buildings };
    }
}