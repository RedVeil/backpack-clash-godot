using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Sim;

public static class BuildingOutputResolution
{
    public static (FootprintCell Cell, int Facing)? PlacedOutput(
        GameConfigRoot config,
        string kind,
        int originX,
        int originY,
        int rot) =>
        FootprintGeometry.PlacedOutput(config.Buildings[kind].Footprint, rot, originX, originY);

    public static int FacingForPlacement(GameConfigRoot config, string kind, int rot) =>
        BuildingPlacement.FacingAt(config.Buildings[kind].Footprint, rot, 0);
}