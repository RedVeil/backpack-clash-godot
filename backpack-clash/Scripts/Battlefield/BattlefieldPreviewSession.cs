using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Battlefield;

public sealed record BattlefieldBuildingView(
    BattleSide Side,
    int Index,
    string Id,
    string Kind,
    Rect Bounds,
    IReadOnlyList<GridCoord> Cells,
    MilitaryOutput? Output,
    bool IsHeadquarters,
    bool IsMilitary);

/// <summary>
/// Preview-only view over a prepared battle. All geometry, ownership, outputs, and navigation masks
/// come from G07 simulation data; removals only mark copies of navigation building state dead.
/// </summary>
public sealed class BattlefieldPreviewSession
{
    private readonly List<BattlefieldBuildingView> _buildings;
    private readonly IReadOnlyList<NavigationBuilding> _navigationBuildings;
    private readonly NavigationMaskManager _maskManager;
    private readonly Dictionary<int, int> _cellToBuilding = [];
    private readonly Dictionary<int, int> _outputCellToBuilding = [];
    private readonly HashSet<int> _removed = [];

    public PreparedBattle Battle { get; }
    public AssembledBattlefield Battlefield => Battle.Battlefield;
    public IReadOnlyList<BattlefieldBuildingView> Buildings => _buildings;
    public IReadOnlyList<NavigationBuilding> OriginalNavigationBuildings => _navigationBuildings;
    public NavigationMaskLayers Masks => _maskManager.Masks
        ?? throw new InvalidOperationException("Battlefield preview masks are not initialized.");
    public int MaskRevision => Masks.Revision;
    public int MaskStateRevision { get; private set; } = 1;
    public int AliveBuildingCount => _buildings.Count - _removed.Count;
    public bool HasRemovals => _removed.Count > 0;
    public IReadOnlyCollection<int> RemovedBuildingIndexes => _removed;

    public BattlefieldPreviewSession(PreparedBattle battle)
    {
        Battle = battle;
        var table = TerrainTableRuntime.FromConfig(battle.Prepared.Procedural);
        _maskManager = new NavigationMaskManager(battle.Battlefield, table);
        _navigationBuildings = BattlePreparation.NavigationBuildings(battle);
        _buildings = [];

        var index = 0;
        for (var side = 0; side < 2; side++)
        {
            for (var i = 0; i < battle.Buildings[side].Count; i++)
            {
                var prepared = battle.Buildings[side][i];
                var source = battle.Cities[side].Buildings[i];
                if (source.Id != prepared.Id)
                {
                    throw new InvalidOperationException(
                        $"Prepared building order mismatch on side {side}: {prepared.Id} vs {source.Id}.");
                }

                var kind = source.Kind;
                _buildings.Add(new BattlefieldBuildingView(
                    (BattleSide)side,
                    index,
                    prepared.Id,
                    kind,
                    prepared.Bounds,
                    prepared.Cells.ToArray(),
                    prepared.Output,
                    BuildingCatalog.IsHeadquartersKind(kind),
                    BuildingCatalog.IsMilitaryKind(battle.Config, kind)));
                index++;
            }
        }

        _maskManager.Initialize(_navigationBuildings);
        RebuildLookups();
    }

    public bool IsAlive(int buildingIndex) =>
        buildingIndex >= 0 && buildingIndex < _buildings.Count && !_removed.Contains(buildingIndex);

    public IEnumerable<BattlefieldBuildingView> AliveBuildings =>
        _buildings.Where(building => !_removed.Contains(building.Index));

    public bool TryRemoveBuilding(int buildingIndex)
    {
        if (!IsAlive(buildingIndex)) return false;
        var building = _buildings[buildingIndex];
        if (building.IsHeadquarters) return false;

        _maskManager.RegenerateAfterRemovals(
            _navigationBuildings,
            [buildingIndex],
            Masks.Revision + 1);
        _removed.Add(buildingIndex);
        MaskStateRevision++;
        RebuildLookups();
        return true;
    }

    public bool TryRemoveBuildingAt(int worldX, int worldY)
    {
        var index = Battle.Battlefield.IndexOf(worldX, worldY);
        if (index is null || !_cellToBuilding.TryGetValue(index.Value, out var buildingIndex))
            return false;
        return TryRemoveBuilding(buildingIndex);
    }

    public bool ResetBuildings()
    {
        if (_removed.Count == 0 && Masks.Revision == 1) return false;
        _removed.Clear();
        _maskManager.Initialize(_navigationBuildings);
        MaskStateRevision++;
        RebuildLookups();
        return true;
    }

    public bool TryGetBuildingAtWorldCell(
        int worldX,
        int worldY,
        out BattlefieldBuildingView? building)
    {
        building = null;
        var index = Battle.Battlefield.IndexOf(worldX, worldY);
        if (index is null || !_cellToBuilding.TryGetValue(index.Value, out var buildingIndex))
            return false;
        building = _buildings[buildingIndex];
        return true;
    }

    public bool TryGetMilitaryOutputAtWorldCell(
        int worldX,
        int worldY,
        out BattlefieldBuildingView? building,
        out MilitaryOutput output)
    {
        building = null;
        output = default;
        var index = Battle.Battlefield.IndexOf(worldX, worldY);
        if (index is null || !_outputCellToBuilding.TryGetValue(index.Value, out var buildingIndex))
            return false;
        var candidate = _buildings[buildingIndex];
        if (candidate.Output is not { } candidateOutput) return false;
        building = candidate;
        output = candidateOutput;
        return true;
    }

    private void RebuildLookups()
    {
        _cellToBuilding.Clear();
        _outputCellToBuilding.Clear();
        foreach (var building in _buildings)
        {
            if (_removed.Contains(building.Index)) continue;
            foreach (var cell in building.Cells)
            {
                var index = Battle.Battlefield.IndexOf(cell);
                if (index is null)
                    throw new InvalidOperationException($"Building {building.Id} is outside the battlefield.");
                _cellToBuilding[index.Value] = building.Index;
            }

            if (building.Output is { } output)
            {
                var outputIndex = Battle.Battlefield.IndexOf(output.Cell);
                if (outputIndex is not null)
                    _outputCellToBuilding[outputIndex.Value] = building.Index;
            }
        }
    }
}
