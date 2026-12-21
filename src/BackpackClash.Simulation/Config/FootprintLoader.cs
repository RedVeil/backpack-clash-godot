using System.Text.Json;
using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Config;

/// <summary>Loads building footprints exactly as authored in config JSON (before runtime materialization).</summary>
public static class FootprintLoader
{
    public static Footprint ReadAuthored(JsonElement buildingSpec, bool schema2) =>
        ConfigValidatorReading.ReadFootprint(buildingSpec, [], "buildings.fixture", schema2)
        ?? throw new InvalidOperationException("Footprint missing from building spec.");
}