using BackpackClash.Simulation.Terrain;

namespace BackpackClash.Simulation.Battlefield.Navigation;

/// <summary>
/// Owns navigation mask regeneration for one prepared battlefield. Building topology is fixed at
/// <see cref="Initialize"/>; only <see cref="NavigationBuilding.Alive"/> changes through removals.
/// Callers may keep passing the original <see cref="NavigationBuilding"/> list from preparation:
/// stale <c>Alive</c> flags are ignored so earlier destructions stay cumulative.
/// </summary>
public sealed class NavigationMaskManager
{
    private List<NavigationBuilding>? _buildings;

    public AssembledBattlefield Battlefield { get; }
    public TerrainTableRuntime Table { get; }
    public int Revision { get; private set; }
    public NavigationMaskLayers? Masks { get; private set; }

    /// <summary>Snapshot of buildings with cumulative alive state (read-only view).</summary>
    public IReadOnlyList<NavigationBuilding> Buildings =>
        _buildings ?? (IReadOnlyList<NavigationBuilding>)Array.Empty<NavigationBuilding>();

    public NavigationMaskManager(AssembledBattlefield battlefield, TerrainTableRuntime table)
    {
        Battlefield = battlefield;
        Table = table;
    }

    public NavigationMaskLayers Initialize(
        IReadOnlyList<NavigationBuilding> buildings,
        IReadOnlyList<int>? spawnIndices = null)
    {
        _buildings = buildings.Select(building => building with { Alive = true }).ToList();
        Revision = 0;
        return Publish(1, spawnIndices ?? []);
    }

    public NavigationMaskLayers Regenerate(
        IReadOnlyList<NavigationBuilding> buildings,
        int topologyRevision,
        IReadOnlyList<int>? spawnIndices = null)
    {
        EnsureInitialized();
        ValidateTopology(buildings);
        ValidateRevision(topologyRevision);
        return Publish(topologyRevision, spawnIndices ?? []);
    }

    /// <summary>Mark the listed buildings dead and rebuild masks once.</summary>
    public NavigationMaskLayers RegenerateAfterRemovals(
        IReadOnlyList<NavigationBuilding> buildings,
        IReadOnlyList<int> removedBuildingIndexes,
        int topologyRevision,
        IReadOnlyList<int>? spawnIndices = null)
    {
        EnsureInitialized();
        ValidateTopology(buildings);
        ValidateRevision(topologyRevision);
        ValidateRemovalIndexes(removedBuildingIndexes);
        foreach (var index in removedBuildingIndexes)
        {
            if (_buildings![index].Alive)
                _buildings[index] = _buildings[index] with { Alive = false };
        }

        return Publish(topologyRevision, spawnIndices ?? []);
    }

    private void EnsureInitialized()
    {
        if (_buildings is null)
            throw new InvalidOperationException("Navigation masks must be initialized before regeneration.");
    }

    private void ValidateTopology(IReadOnlyList<NavigationBuilding> buildings)
    {
        if (buildings.Count != _buildings!.Count)
        {
            throw new ArgumentException(
                "Navigation building count does not match the initialized battlefield.",
                nameof(buildings));
        }

        for (var i = 0; i < buildings.Count; i++)
        {
            var expected = _buildings[i];
            var actual = buildings[i];
            if (actual.Side != expected.Side || !actual.Cells.SequenceEqual(expected.Cells))
            {
                throw new ArgumentException(
                    $"Navigation building at index {i} does not match the initialized topology.",
                    nameof(buildings));
            }
        }
    }

    private void ValidateRevision(int nextRevision)
    {
        if (nextRevision < 0)
            throw new ArgumentOutOfRangeException(nameof(nextRevision), "Topology revision must be a nonnegative integer.");
        if (nextRevision < Revision)
            throw new ArgumentOutOfRangeException(nameof(nextRevision),
                "Navigation mask regeneration requires a nondecreasing topology revision.");
    }

    private void ValidateRemovalIndexes(IReadOnlyList<int> removedBuildingIndexes)
    {
        foreach (var index in removedBuildingIndexes)
        {
            if (index < 0 || index >= _buildings!.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(removedBuildingIndexes),
                    $"Navigation building index {index} is outside the prepared battlefield.");
            }
        }
    }

    private NavigationMaskLayers Publish(int nextRevision, IReadOnlyList<int> spawnIndices)
    {
        ValidateRevision(nextRevision);
        Revision = nextRevision;
        Masks = NavigationMaskGenerator.Generate(Battlefield, Table, _buildings!, Revision, spawnIndices);
        return Masks;
    }
}