namespace BackpackClash.Simulation.Config;

/// <summary>Catalogue gold totals during combat pulses and round settlement.</summary>
public static class GoldBalance
{
    public static double Clamp(double gold)
    {
        if (!double.IsFinite(gold) || gold > ConfigLimits.Gold.Max) return ConfigLimits.Gold.Max;
        return gold < ConfigLimits.Gold.Min ? ConfigLimits.Gold.Min : gold;
    }

    public static double Add(double balance, double delta) => Clamp(balance + delta);
}