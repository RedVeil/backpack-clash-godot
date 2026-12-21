using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.SandMovement;

/// <summary>Live state for the atomic execution phase. Intentions remain a read-only snapshot.</summary>
public sealed class SandExecutionState
{
    private readonly HashSet<SandUnitId> _submitted = [];
    public Dictionary<SandUnitId, double> Budgets { get; } = [];
    public Dictionary<SandUnitId, GridCoord> Anchors { get; } = [];
    public Dictionary<SandUnitId, GridCoord[]> OccupiedByUnit { get; } = [];

    public SandExecutionState(IReadOnlyList<SandMovementIntention> intentions)
    {
        foreach (var unit in intentions)
        {
            _submitted.Add(unit.Id);
            Budgets[unit.Id] = unit.MovementBudget;
            Anchors[unit.Id] = unit.Anchor;
            OccupiedByUnit[unit.Id] = unit.OccupiedCells.ToArray();
        }
    }

    /// <summary>Returns the executed displacements, or an empty list without writes on failure.</summary>
    public IReadOnlyList<SandResolvedMove> ExecuteSandMovements(IReadOnlyList<SandResolvedMove> accepted)
    {
        var seen = new HashSet<SandUnitId>();
        var moving = new List<SandResolvedMove>(accepted.Count);
        foreach (var move in accepted)
        {
            if (!seen.Add(move.Id)) return [];
            if (SameCells(move.FromCells, move.ToCells)) continue;
            if (!_submitted.Contains(move.Id) || move.ToCells.Count == 0 ||
                !OccupiedByUnit.TryGetValue(move.Id, out var current) || !SameCells(current, move.FromCells) ||
                !Budgets.TryGetValue(move.Id, out var budget) || move.MovementCost > budget)
                return [];
            moving.Add(move);
        }
        if (moving.Count == 0) return [];

        var occupancy = new Dictionary<GridCoord, SandUnitId>();
        foreach (var (id, cells) in OccupiedByUnit)
        foreach (var cell in cells)
            if (!occupancy.TryAdd(cell, id) && occupancy[cell] != id) return [];

        // Remove all departures before checking arrivals. Retained cells never become available.
        foreach (var move in moving)
        {
            for (var i = 0; i < move.FromCells.Count; i++)
            {
                var cell = move.FromCells[i];
                if (Contains(move.ToCells, cell)) continue;
                if (!occupancy.Remove(cell, out var owner) || owner != move.Id) return [];
            }
        }
        foreach (var move in moving)
        {
            for (var i = 0; i < move.ToCells.Count; i++)
            {
                var cell = move.ToCells[i];
                if (!Contains(move.FromCells, cell) && !occupancy.TryAdd(cell, move.Id)) return [];
            }
        }

        foreach (var move in moving)
        {
            var cells = move.ToCells.ToArray();
            var anchor = cells[0];
            foreach (var cell in cells)
                if (cell.X < anchor.X || (cell.X == anchor.X && cell.Y < anchor.Y))
                    anchor = cell;
            Budgets[move.Id] -= move.MovementCost;
            Anchors[move.Id] = anchor;
            OccupiedByUnit[move.Id] = cells;
        }
        return moving;
    }

    private static bool Contains(IReadOnlyList<GridCoord> cells, GridCoord cell)
    {
        for (var i = 0; i < cells.Count; i++)
            if (cells[i] == cell) return true;
        return false;
    }

    private static bool SameCells(IReadOnlyList<GridCoord> a, IReadOnlyList<GridCoord> b)
    {
        if (a.Count != b.Count) return false;
        for (var i = 0; i < a.Count; i++)
            if (!Contains(b, a[i])) return false;
        return true;
    }
}
