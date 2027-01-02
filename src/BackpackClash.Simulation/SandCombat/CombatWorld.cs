using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandMovement;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Terrain;

namespace BackpackClash.Simulation.SandCombat;

/// <summary>Session-owned occupancy. Changes only at spawn, atomic commit and cleanup boundaries.</summary>
internal sealed partial class CombatWorld
{
    internal readonly AssembledBattlefield Field;
    internal readonly Structure[] Buildings;
    internal readonly List<Fighter> Units = [];
    internal readonly HqBand?[] Bands;
    internal readonly List<BattleAttack> Attacks = [];
    internal readonly NavigationMaskManager Navigation;
    internal NavigationMaskLayers Masks => Navigation.Masks!;
    internal readonly double Dt;
    private readonly bool _reliableDeployment, _clash;
    internal int Tick;
    internal readonly Counters? Stats;

    private readonly SightTile[] _sight;
    private readonly Structure?[] _buildingAt;
    private readonly Fighter?[] _unitAt;
    private readonly Dictionary<SandUnitId, Fighter> _byId = [];
    private readonly HashSet<(BattleSide Side, string Key)> _livingKeys = [];
    private readonly int[] _travel;
    private readonly int _scale;
    private readonly SandMovementResolver _resolver = new();
    private readonly List<SandMovementIntention> _intentions = [];
    private readonly List<(GridCoord Cell, Fighter? Unit, Structure? Building)>[] _rows;
    private readonly HashSet<Structure> _nearby = [];
    private readonly HashSet<Fighter> _opponents = [];

    internal CombatWorld(AssembledBattlefield field, TerrainTableRuntime terrain, CombatConfig fight,
        Structure[] buildings, bool diagnostics, bool spawnProtection = false, bool reliableDeployment = false,
        bool clash = false)
    {
        _reliableDeployment = reliableDeployment;
        _clash = clash;
        _spawnProtection = spawnProtection;
        if (spawnProtection)
        {
            _playerOutputReserve = new int[field.Size];
            _enemyOutputReserve = new int[field.Size];
        }
        Field = field;
        _sight = new SightTile[field.Size];
        for (int i = 0; i < _sight.Length; i++)
        {
            var kind = field.TerrainAtIndex(i)!;
            _sight[i] = new(kind, TerrainRanged.RangedBlocks(terrain, kind, RangedRoleKind.Origin),
                TerrainRanged.RangedBlocks(terrain, kind, RangedRoleKind.Intermediate),
                TerrainRanged.RangedBlocks(terrain, kind, RangedRoleKind.Target));
        }
        Dt = fight.Tick;
        Buildings = buildings;
        Bands = OpposingBands(buildings);
        Stats = diagnostics ? new() : null;
        _buildingAt = new Structure[field.Size];
        _unitAt = new Fighter[field.Size];
        _rows = new List<(GridCoord, Fighter?, Structure?)>[field.Height];
        for (int i = 0; i < _rows.Length; i++) _rows[i] = [];
        (_travel, _scale) = BattlefieldMovementValidation.PrepareTravel(field, terrain,
            Math.Max(fight.SmashBreakCost, fight.AvoidBreakCost));
        Navigation = new(field, terrain);
        Navigation.Initialize(buildings.Select(b => new NavigationBuilding(b.Side, b.Cells.Select(Index).ToArray())).ToArray(),
            SpawnIndices());
        foreach (var b in buildings)
            foreach (var c in b.Cells) _buildingAt[Index(c)] = b;
        InitializeOutputProtection(buildings);
        NoteRoutes();
    }

    private int[] SpawnIndices() => Buildings.Where(b => b.Alive && b.Output.HasValue)
        .Select(b => Index(b.Output!.Value.Cell)).ToArray();

    private void NoteRoutes()
    {
        if (Stats != null && Masks.Diagnostics.BySide.Any(s => !s.ForwardRouteExists)) Stats.MissingForwardRoutes++;
    }

    internal void RemoveBuildings(List<int> removed)
    {
        foreach (var i in removed)
            foreach (var cell in Buildings[i].Cells) _buildingAt[Index(cell)] = null;
        Navigation.RegenerateAfterRemovals(Navigation.Buildings, removed, Navigation.Revision + 1, SpawnIndices());
        AfterBuildingRemovals();
        Array.Clear(_escapeDistance);
        if (Stats != null) Stats.MaskRegenerations++;
        NoteRoutes();
    }

    internal static HqBand?[] OpposingBands(IEnumerable<Structure> buildings)
    {
        var bands = new HqBand?[2];
        foreach (var building in buildings)
        {
            if (!building.Alive || building.Spec.Id != "keep") continue;
            ref var band = ref bands[1 - (int)building.Side];
            foreach (var c in building.Cells)
                band = new(Math.Min(c.Y, band?.MinRow ?? c.Y), Math.Max(c.Y, band?.MaxRow ?? c.Y));
        }
        return bands;
    }

    private int Index(GridCoord c) => c.Y * Field.Width + c.X;
    private bool Open(GridCoord c) => Field.IndexOf(c) is int i && Masks.PhysicalBlocked[i] == 0 && _buildingAt[i] == null;
    private static GridCoord Shift(GridCoord c, int dx, int dy) => new(c.X + dx, c.Y + dy);
    private static int Distance(GridCoord a, GridCoord b) =>
        (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    internal bool Free(ReadOnlySpan<GridCoord> cells)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            var c = cells[i];
            if (!Open(c) || _unitAt[Index(c)] != null || cells[..i].Contains(c)) return false;
        }
        return cells.Length > 0;
    }

    internal void Add(Fighter u)
    {
        if (!Free(u.Cells) || !CanStand(u, u.Cell) || Occupied(u, u.Cell))
            throw new InvalidOperationException("Blocked or occupied spawn.");
        _byId.Add(u.Id, u);
        Units.Add(u);
        foreach (var c in u.Cells) _unitAt[Index(c)] = u;
        if (Stats != null) Stats.Peak = Math.Max(Stats.Peak, Units.Count);
    }

    internal void RemoveDead()
    {
        foreach (var u in Units)
        {
            if (u.Hp > 0) continue;
            _byId.Remove(u.Id);
            foreach (var c in u.Cells) _unitAt[Index(c)] = null;
        }
        Units.RemoveAll(u => u.Hp <= 0);
    }

    private void IndexRows()
    {
        foreach (var row in _rows) row.Clear();
        foreach (var b in Buildings)
            if (b.Alive)
                foreach (var c in b.Cells) _rows[c.Y].Add((c, null, b));
        foreach (var u in Units)
            foreach (var c in u.Cells) _rows[c.Y].Add((c, u, null));
    }
}

internal sealed class Counters
{
    internal int Peak, SuccessfulSteps, RejectedIntentions, StationaryBlockers, ContestedDestinations,
        AlternativeMovements, DependencyLinks, ResolverPasses, OccupancySafeguardActivations,
        AtomicExecutionFailures, TargetDeprioritizations, TrappedExcluded, ExcludedSpawns,
        MissingForwardRoutes, MaskRegenerations;

    internal SandReport Snapshot() => new(SuccessfulSteps, RejectedIntentions, StationaryBlockers,
        ContestedDestinations, AlternativeMovements, DependencyLinks, ResolverPasses, OccupancySafeguardActivations,
        AtomicExecutionFailures, TargetDeprioritizations, TrappedExcluded, ExcludedSpawns, MissingForwardRoutes,
        MaskRegenerations);
}
