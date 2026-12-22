using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Battlefield;

public sealed class MovementCostOverflowException : InvalidOperationException
{
    public const string ErrorCode = "movement-cost-overflow";

    public MovementCostOverflowException(string message) : base(message) { }
}

/// <summary>Overflow check from <c>validateBattlefieldMovement</c> without flow-field search.</summary>
public static class BattlefieldMovementValidation
{
    private const int MaxCostScale = 1024;
    private const int Blocked = -1;

    public static void Validate(AssembledBattlefield battlefield, TerrainTableRuntime table, double smashBreakCost, double avoidBreakCost)
    {
        PrepareTravel(battlefield, table, Math.Max(smashBreakCost, avoidBreakCost));
    }

    internal static (int[] Travel, int Scale) PrepareTravel(AssembledBattlefield battlefield, TerrainTableRuntime table, double breakCost)
    {
        var width = battlefield.Width;
        var height = battlefield.Height;
        if (width < 2 || width > BattlefieldLimits.MaxWidth || height < 1 || height > BattlefieldLimits.MaxHeight)
            throw new ArgumentOutOfRangeException(nameof(battlefield), "Invalid terrain movement battlefield dimensions.");

        var speeds = TerrainKinds.All.Select(kind => TerrainMovement.MovementSpeedModifier(table, kind)).ToArray();
        var travel = new int[width * height];
        var slowest = 1.0;
        for (var index = 0; index < travel.Length; index++)
        {
            var terrain = battlefield.TerrainAtIndex(index);
            var code = terrain is null ? -1 : TerrainKinds.IndexOf(terrain);
            if (code < 0) throw new InvalidOperationException($"Missing battlefield terrain at index {index}.");
            travel[index] = code;
            var speed = speeds[code];
            if (speed > 0 && speed < slowest) slowest = speed;
        }

        var maxStep = (int)Math.Floor((ConfigLimits.FlowUnreachable - 1) / (double)(travel.Length - 1));
        var unscaledBound = Math.Ceiling(1 / slowest) + breakCost - ConfigLimits.OpenTileCost;
        var scale = slowest == 1 ? 1 : Math.Min(MaxCostScale, (int)Math.Floor(maxStep / unscaledBound));
        if (scale < 1 || unscaledBound > maxStep)
        {
            throw new MovementCostOverflowException(
                "Terrain and building costs exceed the flow distance limit for this battlefield.");
        }

        while (Math.Ceiling(scale / slowest) + scale * (breakCost - ConfigLimits.OpenTileCost) > maxStep) scale--;

        var encoded = speeds.Select(speed => speed > 0 ? (int)Math.Ceiling(scale / speed) : Blocked).ToArray();
        for (var index = 0; index < travel.Length; index++) travel[index] = encoded[travel[index]];
        return (travel, scale);
    }
}
