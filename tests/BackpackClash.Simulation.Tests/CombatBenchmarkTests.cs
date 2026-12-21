using System.Diagnostics;
using BackpackClash.Simulation.SandCombat;
using Xunit;
using Xunit.Abstractions;
using static BackpackClash.Simulation.Tests.CombatBattleFixtureTests;

namespace BackpackClash.Simulation.Tests;

public class CombatBenchmarkTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(Mixed, false)]
    [InlineData(Mixed, true)]
    [InlineData(Ranged, false)]
    [InlineData(Ranged, true)]
    public void MeasurePreparedBattle(string path, bool replay)
    {
        var fixture = G07TestSupport.LoadFixture(path);
        var battle = path == Ranged ? FrozenRangedProjection(fixture) : G07TestSupport.PrepareFixture(fixture);
        var options = new BattleOptions(replay, true);
        BattleResult Run() => new BattleSession(battle, options).RunToCompletion();
        var reference = Run();
        Run();
        double[] times = new double[7];
        for (int i = 0; i < times.Length; i++)
        {
            long start = Stopwatch.GetTimestamp();
            var result = Run();
            times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Assert.Equal(reference.Diagnostics, result.Diagnostics);
            Assert.Equal(reference.Ticks, result.Ticks);
        }
        Array.Sort(times);
        var d = reference.Diagnostics!;
        output.WriteLine($"{fixture.Id} replay={replay} ticks={reference.Ticks} duration={reference.Duration:F2}s " +
            $"median={times[3]:F2}ms peak={d.PeakLivingUnits} passes={d.Sand.ResolverPasses} " +
            $"rebuilds={d.Sand.MaskRegenerations} safeguards={d.Sand.OccupancySafeguardActivations} " +
            $"atomicFailures={d.Sand.AtomicExecutionFailures}");
    }
}
