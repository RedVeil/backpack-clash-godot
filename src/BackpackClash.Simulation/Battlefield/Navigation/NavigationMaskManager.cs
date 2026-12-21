using BackpackClash.Simulation.Terrain;

namespace BackpackClash.Simulation.Battlefield.Navigation;

/// <summary>
/// Rebuilds navigation masks from the current building list. Combat can mark several
/// buildings dead and call <see cref="Regenerate"/> once.
/// </summary>
public sealed class NavigationMaskManager
{
    public AssembledBattlefield Battlefield { get; }
    public TerrainTableRuntime Table { get; }
    public int Revision { get; private set; }
    public NavigationMaskLayers? Masks { get; private set; }

    public NavigationMaskManager(AssembledBattlefield battlefield, TerrainTableRuntime table)
    {
        Battlefield = battlefield;
        Table = table;
    }

    public NavigationMaskLayers Initialize(
        IReadOnlyList<NavigationBuilding> buildings,
        IReadOnlyList<int>? spawnIndices = null) =>
        Publish(buildings, 1, spawnIndices ?? []);

    public NavigationMaskLayers Regenerate(
        IReadOnlyList<NavigationBuilding> buildings,
        int topologyRevision,
        IReadOnlyList<int>? spawnIndices = null)
    {
        if (topologyRevision < Revision)
            throw new ArgumentOutOfRangeException(nameof(topologyRevision),
                "Navigation mask regeneration requires a nondecreasing topology revision.");
        return Publish(buildings, topologyRevision, spawnIndices ?? []);
    }

    /// <summary>Mark the listed buildings dead and rebuild masks once.</summary>
    public NavigationMaskLayers RegenerateAfterRemovals(
        IReadOnlyList<NavigationBuilding> buildings,
        IReadOnlyList<int> removedBuildingIndexes,
        int topologyRevision,
        IReadOnlyList<int>? spawnIndices = null)
    {
        var next = buildings.Select((building, index) =>
            removedBuildingIndexes.Contains(index) ? building with { Alive = false } : building).ToList();
        return Regenerate(next, topologyRevision, spawnIndices);
    }

    private NavigationMaskLayers Publish(
        IReadOnlyList<NavigationBuilding> buildings,
        int nextRevision,
        IReadOnlyList<int> spawnIndices)
    {
        if (nextRevision < 0)
            throw new ArgumentOutOfRangeException(nameof(nextRevision), "Topology revision must be a nonnegative integer.");
        Revision = nextRevision;
        Masks = NavigationMaskGenerator.Generate(Battlefield, Table, buildings, Revision, spawnIndices);
        return Masks;
    }
}
