using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Sim;

public sealed record PlacedBuilding(
    string Id,
    string Kind,
    int X,
    int Y,
    int W,
    int H,
    int Rot,
    int Facing,
    IReadOnlyList<FootprintCell> Cells,
    bool Scarred,
    bool Locked,
    FoodPriority Priority = FoodPriority.Normal)
{
    public static PlacedBuilding Make(
        GameConfigRoot config,
        string kind,
        string id,
        int originX,
        int originY,
        int rot,
        int requestedFacing = 0,
        bool scarred = false,
        bool locked = false,
        FoodPriority? priority = null)
    {
        var footprint = config.Buildings[kind].Footprint;
        var cells = BuildingPlacement.CellsFor(footprint, originX, originY, rot);
        var box = BuildingPlacement.FootprintBounds(cells);
        var facing = BuildingPlacement.FacingAt(footprint, rot, requestedFacing);
        return new PlacedBuilding(id, kind, box.X, box.Y, box.W, box.H, rot, facing, cells, scarred, locked,
            priority ?? (config.Buildings[kind].IsMilitary ? config.Food?.DefaultPriority : null) ?? FoodPriority.Normal);
    }
}