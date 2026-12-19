using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;

namespace BackpackClash.Simulation;

/// <summary>Entry point for Godot and tests: wires library initialization without engine types.</summary>
public static class SimulationHost
{
    public static SimulationBootstrapResult BootstrapFromManifest(string repoRoot)
    {
        var manifest = Fixtures.GodotFixtureLoader.LoadManifest(repoRoot);
        var grid = manifest.ConfigDocument.GetProperty("config").GetProperty("grid").GetInt32();
        var rng = new Mulberry32Rng(Mulberry32Rng.DefaultRunSeed);
        return new SimulationBootstrapResult(grid, manifest.ConfigFingerprint, rng.Seed);
    }

    public static bool SmokeGridInBounds(int gridSide, int x, int y) =>
        GridIndex.InBounds(gridSide, x, y);
}

public sealed record SimulationBootstrapResult(int GridSide, string ConfigFingerprint, string RunSeed);