using BackpackClash.Simulation.Food;

namespace BackpackClash.Simulation.SandCombat;

public static class MilitaryProductionStatus
{
    public static string Describe(ConsumerSupply? food, double cycle, double spawnCharge, int queue,
        bool outputBlocked)
    {
        if (spawnCharge >= 1 - 1e-9)
            return outputBlocked ? "Spawn ready  •  Output blocked" : "Spawn ready";
        if (food is null) return cycle > 0 ? "Producing" : "";
        if (food.Consumer.Demand == 0) return "Producing";
        if (food.Received <= 0) return "No food";
        if (food.ProductionSpeed <= 0) return "No food";
        if (food.ProductionSpeed < 1 - 1e-9) return "Insufficient food";
        if (outputBlocked && cycle > 0) return "Producing  •  Output blocked";
        return "Producing";
    }
}

public readonly record struct MilitaryProductionView(double Cycle, double SpawnCharge, int Queue, bool OutputBlocked);