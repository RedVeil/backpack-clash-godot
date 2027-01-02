namespace BackpackClash.Simulation.CityDefense;

/// <summary>One signed fraction of the invaded half. Positive is a home advance.
/// Distances use the battle's hundredths of a road segment, including half the bridge.</summary>
public sealed class Frontline(int homeLength, int awayLength)
{
    internal const decimal MaxShiftPerTick = .08m;
    decimal advance;
    readonly decimal[] earned = new decimal[2];

    public int BridgeDistance => homeLength;
    public int Distance => homeLength + (int)decimal.Round(advance * (advance > 0 ? awayLength : homeLength));
    public decimal Control(int side) => (1 + (side == 0 ? advance : -advance)) / 2;
    public decimal Income(int side) => Math.Max(0, side == 0 ? advance : -advance) * Battle.MaxLanePointsPerSecond;
    public decimal Earned(int side) => earned[side];

    // A lone leader cannot claim ground. No sorting or changes to the combat list.
    internal Func<int, int, bool>? Protected { get; set; }
    decimal Supported(List<Soldier> troops, int side, int own, int enemy)
    {
        int first = own, second = own;
        foreach (var u in troops)
        {
            if (u.Side != side || u.Hp <= 0 || u.Distance <= second) continue;
            second = Math.Min(first, u.Distance);
            first = Math.Max(first, u.Distance);
        }
        decimal pressure = decimal.Round(Math.Min(1, (second - own) / (decimal)enemy), 4);
        // Experimental only. Halve pressure at a protected front unless a third
        // live invader reinforces the pair within one tile. Coverage is binary.
        if (pressure > 0 && Protected?.Invoke(side, second) == true &&
            troops.Count(t => t.Side == side && t.Hp > 0 && t.Distance > own && t.Distance >= second - 100) < 3)
            return pressure / 2;
        return pressure;
    }

    internal void Update(List<Soldier> troops, bool homeAlive, bool awayAlive, int tick)
    {
        if (!homeAlive || !awayAlive)
            advance = homeAlive.CompareTo(awayAlive);
        else
        {
            decimal target = Supported(troops, 0, homeLength, awayLength) - Supported(troops, 1, awayLength, homeLength);
            advance += Math.Clamp(target - advance, -MaxShiftPerTick, MaxShiftPerTick);
        }
        if (tick > 0 && tick % Battle.Hz == 0)
            for (int side = 0; side < 2; side++) earned[side] += Income(side);
    }
}
