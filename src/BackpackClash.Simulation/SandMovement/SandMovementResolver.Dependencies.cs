namespace BackpackClash.Simulation.SandMovement;

public sealed partial class SandMovementResolver
{
    private bool LaterVacates(int u, int cell)
    {
        ref var unit = ref _units[u];
        for (var rank = unit.Rank + 1; rank < unit.CandidateCount; rank++)
        {
            var candidate = _candidates[unit.FirstCandidate + rank];
            if (!candidate.Stay && candidate.Failure == null && Cells(candidate.Vacated).Contains(cell))
                return true;
        }
        return false;
    }

    private void BuildDependencies()
    {
        var cursor = 0;
        for (var u = 0; u < _input.Count; u++)
        {
            ref var unit = ref _units[u];
            unit.Color = 0;
            unit.NextEdge = 0;
            unit.Dependencies = 0..0;
            if (unit.Status != Status.Open) continue;

            unit.Tag = Tag.Ready;
            var start = cursor;
            foreach (var cell in Cells(Current(u).Acquired))
            {
                if (_claim[cell] >= 0 && _claim[cell] != u)
                {
                    unit.Tag = Tag.Stuck;
                    unit.Reason = Reason.Contest;
                    unit.Blocker = _claim[cell];
                    break;
                }
                var owner = _occupant[cell];
                if (owner < 0 || owner == u) continue;
                var status = _units[owner].Status;
                if (status != Status.Stay && Cells(Current(owner).Vacated).Contains(cell))
                {
                    if (status == Status.Open) _forward[cursor++] = new(owner, cell);
                    continue;
                }
                if (status == Status.Open && LaterVacates(owner, cell))
                {
                    unit.Tag = Tag.Deferred;
                    continue;
                }
                unit.Tag = Tag.Stuck;
                unit.Reason = Reason.Blocked;
                unit.Blocker = owner;
                break;
            }
            unit.Dependencies = start..cursor;
        }

        // Prefix sums keep reverse edges contiguous and in the same order as the forward scan.
        for (var i = 0; i < cursor; i++) _units[_forward[i].Unit].NextEdge++;
        var offset = 0;
        for (var u = 0; u < _input.Count; u++)
        {
            ref var unit = ref _units[u];
            var end = offset + unit.NextEdge;
            unit.Dependents = offset..end;
            unit.NextEdge = offset;
            offset = end;
        }
        for (var u = 0; u < _input.Count; u++)
        foreach (var edge in _forward.AsSpan(_units[u].Dependencies))
            _reverse[_units[edge.Unit].NextEdge++] = new(u, edge.Cell);
    }

    // Iterative depth-first traversal. A back edge closes a swap or longer cycle on the active path.
    private void MarkCycles()
    {
        for (var start = 0; start < _input.Count; start++)
        {
            if (_units[start].Tag != Tag.Ready || _units[start].Color != 0) continue;
            var depth = 0;
            _stack[0] = start;
            _units[start].Color = 1;
            _units[start].NextEdge = _units[start].Dependencies.Start.Value;
            while (depth >= 0)
            {
                ref var unit = ref _units[_stack[depth]];
                if (unit.NextEdge >= unit.Dependencies.End.Value)
                {
                    unit.Color = 2;
                    depth--;
                    continue;
                }
                var v = _forward[unit.NextEdge++].Unit;
                ref var next = ref _units[v];
                if (next.Tag != Tag.Ready || next.Color == 2) continue;
                if (next.Color == 0)
                {
                    next.Color = 1;
                    next.NextEdge = next.Dependencies.Start.Value;
                    _stack[++depth] = v;
                    continue;
                }
                var from = depth;
                while (_stack[from] != v) from--;
                var size = depth - from + 1;
                var ids = _diagnostics == null ? null : new SandUnitId[size];
                for (var i = from; i <= depth; i++)
                {
                    ref var node = ref _units[_stack[i]];
                    node.Tag = Tag.Stuck;
                    node.Reason = size <= 2 ? Reason.Swap : Reason.Cycle;
                    if (ids != null) ids[i - from] = _input[_stack[i]].Id;
                }
                _diagnostics?.Cycles.Add(new(ids!));
            }
        }
    }

    private void Cascade()
    {
        _queue.Clear();
        _deferred.Clear();
        for (var u = 0; u < _input.Count; u++)
            if (_units[u].Tag == Tag.Stuck) _queue.Enqueue(u);

        // A failed preference is only permanent for a cell if no later candidate leaves it.
        while (_queue.TryDequeue(out var v))
        {
            foreach (var edge in _reverse.AsSpan(_units[v].Dependents))
            {
                ref var dependent = ref _units[edge.Unit];
                // Deferral is provisional until every permanent block has propagated.
                if (dependent.Tag is not (Tag.Ready or Tag.Deferred)) continue;
                if (LaterVacates(v, edge.Cell))
                {
                    if (dependent.Tag == Tag.Deferred) continue;
                    dependent.Tag = Tag.Deferred;
                    _deferred.Enqueue(edge.Unit);
                }
                else
                {
                    dependent.Tag = Tag.Stuck;
                    dependent.Reason = Reason.Blocked;
                    dependent.Blocker = v;
                    _queue.Enqueue(edge.Unit);
                }
            }
        }
        while (_deferred.TryDequeue(out var v))
        {
            if (_units[v].Tag != Tag.Deferred) continue; // Superseded by a permanent block.
            foreach (var edge in _reverse.AsSpan(_units[v].Dependents))
            {
                ref var dependent = ref _units[edge.Unit];
                if (dependent.Tag != Tag.Ready) continue;
                dependent.Tag = Tag.Deferred;
                _deferred.Enqueue(edge.Unit);
            }
        }
    }

    private void SelectWinners()
    {
        // Link all viable claimants by acquired cell, including those waiting for a later candidate.
        Array.Fill(_head, -1, 0, _cellCount);
        var link = 0;
        for (var u = 0; u < _input.Count; u++)
        {
            ref var unit = ref _units[u];
            unit.Label = Label.Waiting;
            unit.Queued = false;
            if (unit.Tag is not (Tag.Ready or Tag.Deferred)) continue;
            foreach (var cell in Cells(Current(u).Acquired))
            {
                _links[link] = new(u, _head[cell]);
                _head[cell] = link++;
            }
            Enqueue(u);
        }

        // Each label settles once. Wake both rivals and followers when a claim succeeds or fails.
        while (_queue.TryDequeue(out var u))
        {
            ref var unit = ref _units[u];
            unit.Queued = false;
            var dependencies = DependencyState(u);
            if (HigherClaims(u, includeWaiting: false))
            {
                unit.Label = Label.Out;
                unit.Reason = Reason.Contest;
            }
            else if (dependencies == Label.Out)
            {
                unit.Label = Label.Out;
                unit.Reason = Reason.Blocked;
            }
            else if (dependencies == Label.In && !HigherClaims(u, includeWaiting: true))
                unit.Label = Label.In;
            else continue;

            foreach (var cell in Cells(Current(u).Acquired))
                for (var i = _head[cell]; i != -1; i = _links[i].Next)
                    Enqueue(_links[i].Unit);
            foreach (var edge in _reverse.AsSpan(unit.Dependents)) Enqueue(edge.Unit);
        }

        for (var u = 0; u < _input.Count; u++)
            if (_units[u].Tag == Tag.Ready && _units[u].Label == Label.Waiting)
                _units[u].Tag = Tag.Deferred;
    }

    private void Enqueue(int u)
    {
        ref var unit = ref _units[u];
        if (unit.Tag != Tag.Ready || unit.Label != Label.Waiting || unit.Queued) return;
        unit.Queued = true;
        _queue.Enqueue(u);
    }

    private bool HigherClaims(int u, bool includeWaiting)
    {
        foreach (var cell in Cells(Current(u).Acquired))
        {
            for (var i = _head[cell]; i != -1; i = _links[i].Next)
            {
                ref var other = ref _units[_links[i].Unit];
                if (other.Priority >= _units[u].Priority) continue;
                if (other.Tag == Tag.Deferred || other.Label == Label.In ||
                    (includeWaiting && other.Label == Label.Waiting)) return true;
            }
        }
        return false;
    }

    private Label DependencyState(int u)
    {
        var state = Label.In;
        foreach (var edge in _forward.AsSpan(_units[u].Dependencies))
        {
            var label = _units[edge.Unit].Label;
            if (label == Label.In) continue;
            if (label == Label.Out && !LaterVacates(edge.Unit, edge.Cell))
            {
                _units[u].Blocker = edge.Unit;
                return Label.Out;
            }
            state = Label.Waiting;
        }
        return state;
    }
}
