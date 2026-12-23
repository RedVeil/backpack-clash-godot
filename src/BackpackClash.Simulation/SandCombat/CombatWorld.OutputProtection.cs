using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;

namespace BackpackClash.Simulation.SandCombat;

internal sealed partial class CombatWorld
{
    private readonly bool _spawnProtection;
    private readonly int[]? _playerOutputReserve;
    private readonly int[]? _enemyOutputReserve;

    private void InitializeOutputProtection(Structure[] buildings)
    {
        if (!_spawnProtection) return;
        RefreshOutputReservations(buildings);
    }

    private void RefreshOutputReservations(Structure[] buildings)
    {
        if (_playerOutputReserve is null || _enemyOutputReserve is null) return;
        Array.Clear(_playerOutputReserve, 0, _playerOutputReserve.Length);
        Array.Clear(_enemyOutputReserve, 0, _enemyOutputReserve.Length);
        foreach (var building in buildings)
        {
            if (!building.Alive || building.Output is not { } output) continue;
            var index = Index(output.Cell);
            if (building.Side == BattleSide.Player) _playerOutputReserve[index]++;
            else _enemyOutputReserve[index]++;
        }
    }

    internal bool ReservedOutputBlocks(BattleSide side, GridCoord cell)
    {
        if (!_spawnProtection || _playerOutputReserve is null || _enemyOutputReserve is null) return false;
        if (!Field.IndexOf(cell).HasValue) return false;
        var index = Index(cell);
        return side != BattleSide.Player && _playerOutputReserve[index] > 0
            || side != BattleSide.Enemy && _enemyOutputReserve[index] > 0;
    }

    internal Structure? OutputMeleeTarget(GridCoord cell)
    {
        if (!_spawnProtection || _playerOutputReserve is null) return null;
        if (!Field.IndexOf(cell).HasValue) return null;
        var index = Index(cell);
        if (_playerOutputReserve[index] == 0 && _enemyOutputReserve![index] == 0) return null;
        foreach (var building in Buildings)
        {
            if (!building.Alive || building.Output is not { } output || output.Cell != cell) continue;
            return building;
        }
        return null;
    }

    internal void AfterBuildingRemovals()
    {
        if (!_spawnProtection) return;
        RefreshOutputReservations(Buildings);
    }
}