using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Terrain;

public static class TerrainMovement
{
    public static bool IsTraversable(TerrainTableRuntime table, string kind)
    {
        if (!table.IsKnownKind(kind)) return false;
        if (!table[kind].Movement.BlocksMovement)
        {
            var speed = table[kind].Movement.SpeedModifier;
            return speed is > 0 and <= TerrainTableValidation.MaxSpeedModifier
                   && !double.IsNaN(speed) && !double.IsInfinity(speed);
        }
        return false;
    }

    public static bool BlocksMovement(TerrainTableRuntime table, string kind) => !IsTraversable(table, kind);

    public static double MovementSpeedModifier(TerrainTableRuntime table, string kind)
    {
        if (!IsTraversable(table, kind)) return 0;
        return table[kind].Movement.SpeedModifier;
    }
}