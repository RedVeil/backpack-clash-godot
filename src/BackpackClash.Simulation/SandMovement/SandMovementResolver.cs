using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;

namespace BackpackClash.Simulation.SandMovement;

/// <summary>
/// One instance per simulation. Buffers grow on demand and are reused across sequential ticks.
/// The caller supplies immutable intentions, including the ranked alternatives and their costs.
/// </summary>
public sealed partial class SandMovementResolver
{
    public const int DefaultMaxPasses = 64;

    private enum Status { Open, Moved, Stay }
    private enum Tag { None, Ready, Deferred, Stuck }
    private enum Label { Waiting, In, Out }
    private enum Reason { None, Blocked, Contest, Swap, Cycle }

    private struct Unit
    {
        public GridCoord EvaluationAnchor;
        public int Priority;
        public Range Origin;
        public int FirstCandidate, CandidateCount, Rank;
        public Status Status;
        public Range Dependencies, Dependents;
        public int Blocker;
        public Reason Reason;
        public Tag Tag;
        public Label Label;
        public bool Queued;
        public int Color, NextEdge;
    }

    private readonly record struct Candidate(Range Destination, Range Acquired, Range Vacated, bool Stay, string? Failure);
    private readonly record struct Edge(int Unit, int Cell);
    private readonly record struct ClaimLink(int Unit, int Next);

    private Unit[] _units = [];
    private int[] _order = [], _stack = [];
    private Candidate[] _candidates = [];
    private int[] _cells = [], _occupant = [], _claim = [], _head = [];
    private bool[] _member = [];
    private Edge[] _forward = [], _reverse = [];
    private ClaimLink[] _links = [];
    private readonly Queue<int> _queue = new();
    private readonly Queue<int> _deferred = new();
    private readonly HashSet<SandUnitId> _ids = [];

    private IReadOnlyList<SandMovementIntention> _input = [];
    private SandResolutionDiagnostics? _diagnostics;
    private int _width, _cellCount, _rejected, _stationary, _contested;

    private Candidate Current(int u) => _candidates[_units[u].FirstCandidate + _units[u].Rank];
    private ReadOnlySpan<int> Cells(Range range) => _cells.AsSpan(range);
    private GridCoord Coordinate(int cell) => new(cell % _width, cell / _width);

    public SandResolutionResult ResolveSandMovements(
        SandBattlefield field,
        IReadOnlyList<SandMovementIntention> intentions,
        SandResolverOptions? options = null)
    {
        _input = intentions;
        _diagnostics = options?.Diagnostics == true ? new(intentions) : null;
        _rejected = _stationary = _contested = 0;
        try
        {
            if (intentions.Count == 0 || field.Width <= 0 || field.Height <= 0)
                return new([], 0, Diagnostics: _diagnostics);
            _ids.Clear();
            foreach (var unit in intentions)
                if (!_ids.Add(unit.Id))
                    return new([], 0, "duplicate-id", Diagnostics: _diagnostics);

            PrepareBuffers(field);
            if (!PrepareGeometry(field, options?.SideRelativePriority == true))
                return new([], 0, "overlapping-start", Diagnostics: _diagnostics);
            SortByPriority(field.Tick);

            var passes = 0;
            while (passes < (options?.MaxPasses ?? DefaultMaxPasses))
            {
                passes++;
                if (!ResolveWave(options)) break;
            }
            return Finish(passes);
        }
        finally
        {
            _input = [];
            _diagnostics = null;
        }
    }

    private void PrepareBuffers(SandBattlefield field)
    {
        _width = field.Width;
        _cellCount = checked(field.Width * field.Height);
        var candidateCount = 0;
        var poolSize = 0;
        var edgeCapacity = 0;
        foreach (var unit in _input)
        {
            candidateCount += unit.Candidates.Count;
            poolSize += unit.OccupiedCells.Count;
            var largestDestination = 0;
            for (var c = 0; c < unit.Candidates.Count; c++)
            {
                var size = unit.Candidates[c].DestinationCells.Count;
                poolSize += 2 * size + unit.OccupiedCells.Count;
                largestDestination = Math.Max(largestDestination, size);
            }
            // Only one candidate per unit contributes edges and claim links in any wave.
            edgeCapacity += largestDestination;
        }

        static void Grow<T>(ref T[] buffer, int required)
        {
            if (required > buffer.Length)
                buffer = new T[Math.Max(required, Math.Max(16, 2 * buffer.Length))];
        }

        Grow(ref _units, _input.Count);
        Grow(ref _order, _input.Count);
        Grow(ref _stack, _input.Count);
        Grow(ref _candidates, candidateCount);
        Grow(ref _cells, poolSize);
        Grow(ref _forward, edgeCapacity);
        Grow(ref _reverse, edgeCapacity);
        Grow(ref _links, edgeCapacity);
        Grow(ref _occupant, _cellCount);
        Grow(ref _claim, _cellCount);
        Grow(ref _head, _cellCount);
        Grow(ref _member, _cellCount);
        Array.Fill(_occupant, -1, 0, _cellCount);
        Array.Fill(_claim, -1, 0, _cellCount);
        Array.Clear(_member, 0, _cellCount);
    }

    private bool PrepareGeometry(SandBattlefield field, bool relative)
    {
        var cursor = 0;
        var next = 0;
        var overlap = false;
        for (var u = 0; u < _input.Count; u++)
        {
            var input = _input[u];
            var start = cursor;
            for (var i = 0; i < input.OccupiedCells.Count; i++)
            {
                var cell = input.OccupiedCells[i];
                if ((uint)cell.X >= field.Width || (uint)cell.Y >= field.Height) continue;
                var index = cell.Y * _width + cell.X;
                if (_occupant[index] != -1) overlap = true;
                _occupant[index] = u;
                _cells[cursor++] = index;
            }
            var origin = start..cursor;
            _units[u] = new Unit
            {
                Origin = origin,
                FirstCandidate = next,
                CandidateCount = input.Candidates.Count,
                EvaluationAnchor = EvaluationAnchor(input.OccupiedCells, field.Tick,
                    relative && input.Side == BattleSide.Enemy ? field.Width : 0),
            };
            for (var c = 0; c < input.Candidates.Count; c++)
            {
                var candidate = input.Candidates[c];
                var destination = candidate.DestinationCells;
                start = cursor;
                var bounds = false;
                for (var i = 0; i < destination.Count; i++)
                {
                    var cell = destination[i];
                    if ((uint)cell.X >= field.Width || (uint)cell.Y >= field.Height)
                    {
                        bounds = true;
                        continue;
                    }
                    _cells[cursor++] = cell.Y * _width + cell.X;
                }
                var dest = start..cursor;
                start = cursor;
                foreach (var cell in Cells(dest))
                {
                    _member[cell] = true;
                    if (_occupant[cell] != u) _cells[cursor++] = cell;
                }
                var acquired = start..cursor;
                start = cursor;
                foreach (var cell in Cells(origin))
                    if (!_member[cell]) _cells[cursor++] = cell;
                var vacated = start..cursor;
                foreach (var cell in Cells(dest)) _member[cell] = false;

                var stay = !bounds && Cells(origin).Length == destination.Count && Cells(acquired).IsEmpty;
                string? failure = null;
                if (!stay)
                {
                    if (candidate.MovementCost > input.MovementBudget) failure = "insufficient_budget";
                    else if (bounds) failure = "out_of_bounds";
                    else
                    {
                        var mover = new SandNavigationMover(input.Id, input.Side, input.OccupiedCells, destination);
                        for (var i = 0; i < destination.Count; i++)
                        {
                            if (field.IsNavigable(destination[i], mover)) continue;
                            failure = "not_navigable";
                            break;
                        }
                    }
                }
                _candidates[next++] = new(dest, acquired, vacated, stay, failure);
            }
        }
        return !overlap;
    }

    private static GridCoord EvaluationAnchor(IReadOnlyList<GridCoord> cells, int tick, int reflectWidth = 0)
    {
        GridCoord Local(GridCoord c) => reflectWidth == 0 ? c : new(reflectWidth - 1 - c.X, c.Y);
        var best = cells.Count > 0 ? Local(cells[0]) : default;
        for (var i = 1; i < cells.Count; i++)
        {
            var cell = Local(cells[i]);
            if (cell.X > best.X || (cell.X == best.X && ((tick & 1) == 0 ? cell.Y < best.Y : cell.Y > best.Y)))
                best = cell;
        }
        return best;
    }

    private void SortByPriority(int tick)
    {
        var order = _order.AsSpan(0, _input.Count);
        for (var u = 0; u < order.Length; u++) order[u] = u;
        order.Sort((a, b) =>
        {
            var left = _units[a].EvaluationAnchor;
            var right = _units[b].EvaluationAnchor;
            if (left.X != right.X) return right.X.CompareTo(left.X);
            if (left.Y != right.Y)
                return (tick & 1) == 0 ? left.Y.CompareTo(right.Y) : right.Y.CompareTo(left.Y);
            // Equal relative depth and row put opposing single-cell units an odd
            // distance apart on an even-width field. They cannot claim one cardinal
            // destination. Keep the final ordering stable for generic fixture input.
            return string.CompareOrdinal(_input[a].Id.ToString(), _input[b].Id.ToString());
        });
        for (var rank = 0; rank < order.Length; rank++) _units[order[rank]].Priority = rank;
    }

    private bool ResolveWave(SandResolverOptions? options)
    {
        var changed = false;
        var open = 0;
        for (var u = 0; u < _input.Count; u++)
        {
            ref var unit = ref _units[u];
            unit.Tag = Tag.None;
            unit.Reason = Reason.None;
            unit.Blocker = -1;
            if (unit.Status != Status.Open) continue;
            while (unit.Rank < unit.CandidateCount && Current(u).Failure is { } failure)
            {
                RecordRejection(u, failure);
                unit.Rank++;
                changed = true;
            }
            if (unit.Rank == unit.CandidateCount || Current(u).Stay)
            {
                unit.Status = Status.Stay;
                changed = true;
            }
            else open++;
        }
        if (open == 0) return false;

        BuildDependencies();
        MarkCycles();
        Cascade();
        SelectWinners();

        foreach (var u in _order.AsSpan(0, _input.Count))
        {
            ref var unit = ref _units[u];
            if (unit.Label != Label.In) continue;
            changed = true;
            var destination = Cells(Current(u).Destination);
            var conflict = false;
            foreach (var cell in destination)
                if (_claim[cell] >= 0 && _claim[cell] != u) conflict = true;
            if (conflict)
            {
                unit.Label = Label.Out;
                unit.Reason = Reason.Contest;
                Advance(u, options);
                continue;
            }
            foreach (var cell in destination) _claim[cell] = u;
            unit.Status = Status.Moved;
        }

        for (var u = 0; u < _input.Count; u++)
        {
            ref var unit = ref _units[u];
            if (unit.Status != Status.Open || unit.Tag is not (Tag.Stuck or Tag.Ready)) continue;
            Advance(u, options);
            changed = true;
        }

        // If only mutually deferred choices remain, promote all together without counting rejections.
        if (!changed)
        {
            for (var u = 0; u < _input.Count; u++)
            {
                ref var unit = ref _units[u];
                if (unit.Status != Status.Open || unit.Tag != Tag.Deferred) continue;
                if (++unit.Rank == unit.CandidateCount) unit.Status = Status.Stay;
                changed = true;
            }
        }
        return changed;
    }
}
