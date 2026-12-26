using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;

namespace BackpackClash.Simulation.SandMovement;

public sealed partial class SandMovementResolver
{
    private void Advance(int u, SandResolverOptions? options)
    {
        ref var unit = ref _units[u];
        var id = _input[u].Id;
        var acquired = Cells(Current(u).Acquired);
        if (unit.Reason == Reason.Contest && options?.ShouldRemainStationary is { } shouldStay)
        {
            foreach (var cell in acquired)
            {
                var rival = _claim[cell];
                if (rival < 0 || rival == u) continue;
                // The callback consumes a world coordinate, even when priority uses forward depth.
                bool reflect = options.SideRelativePriority && _input[rival].Side == BattleSide.Enemy;
                var projected = EvaluationAnchor(_input[rival].Candidates[_units[rival].Rank].DestinationCells, 0,
                    reflect ? _width : 0);
                if (reflect) projected = new(_width - 1 - projected.X, projected.Y);
                if (!shouldStay(new(_input[u], _input[rival], _input[u].Candidates[unit.Rank], projected))) break;
                unit.Status = Status.Stay;
                _rejected++;
                _diagnostics?.Rejected.Add(new(id, unit.Rank, "behavior_remain_stationary"));
                return;
            }
        }

        // Reference diagnostics attribute both counts to the first acquired cell only.
        if (unit.Reason == Reason.Blocked && unit.Blocker >= 0)
        {
            _stationary++;
            var blocker = _input[unit.Blocker].Id;
            _diagnostics?.StationaryBlockers.Add(new(id,
                acquired.IsEmpty ? _input[u].Anchor : Coordinate(acquired[0]), blocker));
            _diagnostics?.DependencyFailures.Add(new(id, blocker));
        }
        if (unit.Reason == Reason.Contest && !acquired.IsEmpty)
        {
            var winner = _claim[acquired[0]];
            if (winner >= 0 && winner != u)
            {
                _contested++;
                _diagnostics?.Contested.Add(new(Coordinate(acquired[0]), _input[winner].Id, id));
            }
        }
        RecordRejection(u, unit.Reason switch
        {
            Reason.Contest => "contested_destination",
            Reason.Swap => "direct_swap",
            Reason.Cycle => "dependency_cycle",
            _ => "stationary_blocker",
        }, unit.Blocker);
        if (++unit.Rank == unit.CandidateCount) unit.Status = Status.Stay;
    }

    private void RecordRejection(int u, string reason, int blocker = -1)
    {
        _rejected++;
        if (_diagnostics == null) return;
        var id = _input[u].Id;
        var rank = _units[u].Rank;
        _diagnostics.Rejected.Add(new(id, rank, reason, blocker < 0 ? null : _input[blocker].Id.ToString()));
        _diagnostics.AlternativeAttempts.Add(new(id, rank));
    }

    private SandResolutionResult Finish(int passes)
    {
        var drops = SeparateFinalOccupancy();
        var accepted = new List<SandResolvedMove>();
        foreach (var u in _order.AsSpan(0, _input.Count))
        {
            ref var unit = ref _units[u];
            if (unit.Status != Status.Moved) continue;
            var input = _input[u];
            var candidate = input.Candidates[unit.Rank];
            accepted.Add(new(input.Id, unit.Rank, input.OccupiedCells, candidate.DestinationCells, candidate.MovementCost));
        }

        if (_diagnostics != null)
        {
            _diagnostics.PassCount = passes;
            _diagnostics.Accepted = accepted;
            for (var u = 0; u < _input.Count; u++)
            {
                ref var unit = ref _units[u];
                if (unit.Status == Status.Moved) continue;
                foreach (var candidate in _candidates.AsSpan(unit.FirstCandidate, unit.CandidateCount))
                {
                    if (candidate.Stay || candidate.Failure != null) continue;
                    _diagnostics.CouldNotMove.Add(_input[u].Id);
                    break;
                }
            }
        }
        return new(accepted, drops, Counts: new(passes, _rejected, _stationary, _contested), Diagnostics: _diagnostics);
    }

    // A dropped mover returns to its origin, so any drop requires another complete check.
    private int SeparateFinalOccupancy()
    {
        var drops = 0;
        while (drops < _input.Count)
        {
            Array.Fill(_head, -1, 0, _cellCount);
            var drop = -1;
            for (var u = 0; u < _input.Count && drop < 0; u++)
            {
                ref var unit = ref _units[u];
                var moved = unit.Status == Status.Moved;
                foreach (var cell in Cells(moved ? Current(u).Destination : unit.Origin))
                {
                    var other = _head[cell];
                    if (other < 0 || other == u)
                    {
                        _head[cell] = u;
                        continue;
                    }
                    var otherMoved = _units[other].Status == Status.Moved;
                    var dropCurrent = moved != otherMoved ? moved : unit.Priority > _units[other].Priority;
                    drop = dropCurrent ? u : other;
                    break;
                }
            }
            if (drop < 0) break;
            _units[drop].Status = Status.Stay;
            drops++;
        }
        return drops;
    }

    public static IReadOnlyDictionary<GridCoord, SandUnitId> ProjectOccupancy(
        IReadOnlyList<SandMovementIntention> intentions, IReadOnlyList<SandResolvedMove> accepted) =>
        Project(intentions, accepted, null);

    public static IReadOnlyList<GridCoord> PlacementOverlaps(
        IReadOnlyList<SandMovementIntention> intentions, IReadOnlyList<SandResolvedMove> accepted)
    {
        var overlaps = new List<GridCoord>();
        Project(intentions, accepted, overlaps);
        return overlaps;
    }

    private static Dictionary<GridCoord, SandUnitId> Project(
        IReadOnlyList<SandMovementIntention> intentions, IReadOnlyList<SandResolvedMove> accepted,
        List<GridCoord>? overlaps)
    {
        var destinations = new Dictionary<SandUnitId, IReadOnlyList<GridCoord>>(accepted.Count);
        foreach (var move in accepted) destinations[move.Id] = move.ToCells;
        var occupancy = new Dictionary<GridCoord, SandUnitId>();
        foreach (var unit in intentions)
        {
            var cells = destinations.GetValueOrDefault(unit.Id, unit.OccupiedCells);
            foreach (var cell in cells)
            {
                if (overlaps != null && occupancy.TryGetValue(cell, out var owner) && owner != unit.Id)
                    overlaps.Add(cell);
                else occupancy[cell] = unit.Id;
            }
        }
        return occupancy;
    }
}
