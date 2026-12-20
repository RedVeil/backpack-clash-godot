namespace BackpackClash.Simulation.Config;

public static class ConfigLimits
{
    public const long FlowUnreachable = 1_000_000_000;
    public const long FlowInt32Max = 2_147_483_647;
    public const int OpenTileCost = 1;
    public const int MaxSimTicks = 100_000;

    public static readonly IntRange Grid = new(1, 128);
    public static readonly IntRange Origin = new(0, 128);
    public static readonly LongRange Gold = new(0, 1_000_000_000);
    public static readonly DoubleRange Fraction = new(0, 1);
    public static readonly IntRange Caps = new(1, 10_000);
    public static readonly ExclusiveDoubleRange Tick = new(0);
    public static readonly ExclusiveDoubleRange Duration = new(0);
    public static readonly LongRange StepCost = new(1, FlowInt32Max);
    public static readonly IntRange NeutralTiles = new(0, 64);
    public static readonly ExclusiveDoubleRange UnitSize = new(0, 10);
    public static readonly ExclusiveDoubleRange Distance = new(0, 10_000);
    public static readonly IntRange Reach = new(0, 64);
    public static readonly LongRange Stat = new(0, 1_000_000_000);
    public static readonly ExclusiveDoubleRange Hp = new(0, 1_000_000_000);
    public static readonly ExclusiveDoubleRange Speed = new(0, 1_000);
    public static readonly ExclusiveDoubleRange Interval = new(0, 100_000);
    public static readonly IntRange Footprint = new(1, 128);
    public const int Label = 64;
    public static readonly IntRange SpawnCount = new(1, 100);
}

public readonly record struct IntRange(int Min, int Max);
public readonly record struct LongRange(long Min, long Max);
public readonly record struct DoubleRange(double Min, double Max);
public readonly record struct ExclusiveDoubleRange(double MinExclusive, double Max = double.PositiveInfinity);