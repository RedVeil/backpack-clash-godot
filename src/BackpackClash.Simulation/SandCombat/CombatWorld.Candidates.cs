using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandMovement;

namespace BackpackClash.Simulation.SandCombat;

internal sealed partial class CombatWorld
{
    private const int LaneHalfWidth = 2, CenterwardInterval = 3;

    // Global IDs identify replay objects. A simultaneous enemy spawn must not change lane choices.
    private int LaneOrder(Fighter u) => _reliableDeployment ? u.SpawnOrder : u.Id;

    private bool CanStand(Fighter u, GridCoord at)
    {
        foreach (var c in u.Cells)
        {
            var world = Shift(c, at.X - u.Cell.X, at.Y - u.Cell.Y);
            if (!Open(world) || ReservedOutputBlocks(u.Side, world)) return false;
        }
        return true;
    }

    private bool Occupied(Fighter u, GridCoord at)
    {
        foreach (var c in u.Cells)
            if (_unitAt[Index(Shift(c, at.X - u.Cell.X, at.Y - u.Cell.Y))] is { } other && other != u) return true;
        return false;
    }

    internal bool Permitted(Fighter u, GridCoord at)
    {
        var mask = Masks.Sides[(int)u.Side].AdvancePermitted;
        foreach (var c in u.Cells)
            if (mask[Index(Shift(c, at.X - u.Cell.X, at.Y - u.Cell.Y))] == 0) return false;
        return true;
    }

    private int Congestion(Fighter u, int dx, int dy)
    {
        int crowd = 0;
        for (int n = 1; n <= 3; n++)
        {
            var c = Shift(u.Cell, n * dx, n * dy);
            if (!Open(c)) break;
            if (_unitAt[Index(c)] is { } other && other != u) crowd++;
        }
        return crowd;
    }

    private bool LaneObjectiveAhead(Fighter u)
    {
        for (int y = Math.Max(0, u.Cell.Y - LaneHalfWidth); y <= Math.Min(Field.Height - 1, u.Cell.Y + LaneHalfWidth); y++)
        foreach (var (c, other, b) in _rows[y])
        {
            if ((c.X - u.Cell.X) * u.Forward <= 0) continue;
            if (other != null && other.Side != u.Side && TargetsUnits(u)) return true;
            if (b is { Alive: true } && b.Side != u.Side && u.Spec.AttackBuildings) return true;
        }
        return false;
    }

    private bool CenterwardClear(Fighter u, int dy)
    {
        var next = Shift(u.Cell, 0, dy);
        var beyond = Shift(next, u.Forward, 0);
        return CanStand(u, next) && Permitted(u, next) && !Occupied(u, next)
            && !(u.Memory.HasPrev && next == u.Memory.Previous)
            && CanStand(u, Shift(u.Cell, u.Forward, 0)) && CanStand(u, beyond) && Permitted(u, beyond)
            && Congestion(u, 0, dy) <= Congestion(u, u.Forward, 0);
    }

    private (int First, int Second) Laterals(Fighter u, bool unrestricted, HqBand? bias)
    {
        var mask = Masks.Sides[(int)u.Side];
        int i = Index(u.Cell);
        int up = mask.OpeningDistanceUp[i], down = mask.OpeningDistanceDown[i];
        bool canUp = unrestricted ? CanStand(u, Shift(u.Cell, 0, -1)) : up >= 0;
        bool canDown = unrestricted ? CanStand(u, Shift(u.Cell, 0, 1)) : down >= 0;
        if (!canUp || !canDown) return (canUp ? -1 : canDown ? 1 : 0, 0);

        int order = (up < 0 ? int.MaxValue : up).CompareTo(down < 0 ? int.MaxValue : down);
        if (order == 0) order = Congestion(u, 0, -1) - Congestion(u, 0, 1);
        if (order == 0 && bias is { } band && up >= 0 && down >= 0)
        {
            int center = band.MinRow + band.MaxRow;
            order = Math.Abs(2 * (u.Cell.Y - up) - center) - Math.Abs(2 * (u.Cell.Y + down) - center);
        }
        bool preferDown = order > 0 || order == 0 && ((LaneOrder(u) + Tick) & 1) == 1;
        return preferDown ? (1, -1) : (-1, 1);
    }

    // Cache by army and mask revision. Only the resolver deals with transient unit occupancy.
    private readonly int[]?[] _escapeDistance = new int[2][];

    private int[] EscapeDistances(BattleSide side)
    {
        var grid = NavigationGrid.Create(Field.Width, Field.Height);
        var open = new byte[grid.Size];
        for (int i = 0; i < grid.Size; i++)
            if (Masks.PhysicalBlocked[i] == 0 && _buildingAt[i] == null &&
                !ReservedOutputBlocks(side, new(i % Field.Width, i / Field.Width)))
                open[i] = 1;
        var distances = NavigationGrid.Distances(grid, open, Masks.Sides[(int)side].AdvancePermitted);

        // A lane must reach the far edge. An impassable strip *behind* an enemy town
        // can eliminate every lane even when physical approaches to that town exist.
        byte[]? approaches = null;
        foreach (var b in Buildings)
        {
            if (!b.Alive || b.Side == side) continue;
            foreach (var cell in b.Cells) MarkApproach(cell);
            if (b.Output is { } output) MarkApproach(output.Cell);
        }
        if (approaches != null)
        {
            var fallback = NavigationGrid.Distances(grid, open, approaches);
            for (int i = 0; i < distances.Length; i++)
                if (distances[i] < 0) distances[i] = fallback[i];
        }
        return distances;

        void MarkApproach(GridCoord cell)
        {
            foreach (int i in grid.Neighbors.AsSpan(Index(cell) * 4, 4))
            {
                if (i < 0 || open[i] == 0 || distances[i] >= 0) continue;
                approaches ??= new byte[grid.Size];
                approaches[i] = 1;
            }
        }
    }

    private void Escape(Fighter u, Plan p)
    {
        var distances = _escapeDistance[(int)u.Side] ??= EscapeDistances(u.Side);
        int distance = distances[Index(u.Cell)];
        if (distance <= 0) return;
        // Every accepted alternative must make progress. A congested unit can wait.
        Add(u.Forward, 0);
        int first = ((LaneOrder(u) + Tick) & 1) == 1 ? 1 : -1;
        Add(0, first);
        Add(0, -first);
        Add(-u.Forward, 0);
        if (p.Steps.Count > 0 && p.Steps[0].Y != u.Cell.Y)
            p.Bypass = p.Steps[0].Y > u.Cell.Y ? "down" : "up";

        void Add(int x, int y)
        {
            var next = Shift(u.Cell, x, y);
            if (CanStand(u, next) && distances[Index(next)] == distance - 1) p.Steps.Add(next);
        }
    }

    private void Advance(Fighter u, Plan p)
    {
        bool escape = u.Memory.Excluded;
        bool fallback = !escape && !Masks.Diagnostics.BySide[(int)u.Side].ForwardRouteExists;
        p.Behavior = escape ? "escape" : fallback ? "fallback" : "advance";
        if (_reliableDeployment && escape && u.Cells.Length == 1)
        {
            Escape(u, p);
            return;
        }
        var band = Bands[(int)u.Side];
        var city = Field.CellAt(u.Cell)!.CitySide;
        int dy = band?.Direction(u.Cell.Y) ?? 0;
        bool suppressed = band != null && LaneObjectiveAhead(u);
        bool bias = city.HasValue && city != u.Side && dy != 0 && !suppressed;
        var lateral = Laterals(u, fallback, bias ? band : null);
        if (escape && lateral.First == 0) lateral = Laterals(u, true, bias ? band : null);
        p.Bypass = lateral.First switch { -1 => "up", 1 => "down", _ => "none" };

        if (!escape && band != null)
        {
            p.BattlefieldRegion = city == null ? "neutral" : city == u.Side ? "own-town" : "enemy-town";
            p.LaneMin = u.Cell.Y - LaneHalfWidth;
            p.LaneMax = u.Cell.Y + LaneHalfWidth;
            p.LaneObjectiveSuppresses = suppressed;
            p.HqAttractionEligible = bias && u.Memory.OrdinarySteps % CenterwardInterval == LaneOrder(u) % CenterwardInterval;
            if (p.HqAttractionEligible == true && CenterwardClear(u, dy))
            {
                p.Centerward = true;
                p.Steps.Add(Shift(u.Cell, 0, dy));
            }
        }

        // Escape prefers permitted cells, then physically open alternatives.
        for (int pass = 0; pass <= (escape ? 1 : 0); pass++)
        {
            Add(u.Forward, 0, pass);
            if (lateral.First != 0) Add(0, lateral.First, pass);
            if (lateral.Second != 0) Add(0, lateral.Second, pass);
            if (escape) Add(-u.Forward, 0, pass);
        }
        if (!escape && u.Memory.HasPrev && p.Steps.Count > 1 && p.Steps.Remove(u.Memory.Previous))
            p.Steps.Add(u.Memory.Previous);

        void Add(int x, int y, int pass)
        {
            var next = Shift(u.Cell, x, y);
            if (CanStand(u, next) && (fallback || Permitted(u, next) == (pass == 0))) p.Steps.Add(next);
        }
    }

    private void Pursue(Fighter u, Plan p, Aim aim)
    {
        int current = Distance(u.Cell, aim.Cell);
        int reducing = 0;
        foreach (var d in Cardinals)
        {
            var next = Shift(u.Cell, d.X, d.Y);
            if (!CanStand(u, next)) continue;
            p.Steps.Add(next);
            if (Distance(next, aim.Cell) < current) reducing++;
        }
        bool reverseAllowed = u.Memory.PursuitKey != aim.Key || u.Memory.Excluded ||
            !CanStand(u, Shift(u.Cell, u.Forward, 0));
        int Score(GridCoord next)
        {
            int distance = Distance(next, aim.Cell);
            int score = distance * 10 + (Occupied(u, next) ? 4 : 0);
            int dx = (next.X - u.Cell.X) * u.Forward;
            if (dx == -1 && distance >= current) score += 3;
            if (u.Spec.Order == UnitOrderKind.Rush && dx == 1 && distance <= current) score -= 5;
            if (u.Memory.HasPrev && next == u.Memory.Previous && !reverseAllowed &&
                !(reducing == 1 && distance < current)) score += 30;
            return score;
        }
        p.Steps.Sort((a, b) =>
        {
            int order = Score(a) - Score(b);
            return order != 0 ? order : ComparePosition(u.Side, a, b);
        });
    }

    private SandMovementIntention PlanMovement(Fighter u)
    {
        var p = u.Plan;
        p.Origin = u.Cell;
        p.Steps.Clear();
        p.Bypass = "none";
        p.Centerward = false;
        p.BattlefieldRegion = null;
        p.LaneMax = p.LaneMin = null;
        p.HqAttractionEligible = p.LaneObjectiveSuppresses = null;
        p.Aim = SelectAim(u, false);
        if (u.Memory.PursuitKey != p.Aim?.Key) u.Memory.FailStreak = 0;
        u.Memory.Excluded = !Permitted(u, u.Cell);
        p.BuildingFallback = p.Aim is { Building: not null } target && u.Spec.Order != UnitOrderKind.Siege &&
            (u.Spec.Order == UnitOrderKind.Hunt || target.Rank >= 2);
        double cost = (double)_travel[Index(u.Cell)] / _scale;
        double budget = u.MoveAcc + u.Spec.Speed * Dt;
        p.Ready = budget + 1e-9 >= cost;

        if (p.Aim is { } aim)
        {
            p.Behavior = aim.Immediate ? "attack" : "aggro";
            if (!aim.Immediate && p.Ready) Pursue(u, p, aim);
        }
        else Advance(u, p);

        if (!p.Ready)
        {
            p.Behavior += "-charging";
            p.Steps.Clear();
            p.Centerward = false;
        }
        if (p.Behavior == "escape" && p.Steps.Count == 0)
        {
            p.Behavior = "trapped";
            if (Stats != null) Stats.TrappedExcluded++;
        }
        p.Steps.Add(u.Cell);
        var candidates = p.Candidates;
        candidates.Clear();
        for (int i = 0; i < p.Steps.Count; i++)
        {
            var c = p.Steps[i];
            // A centerward correction can also be the preferred lateral.
            if (p.Steps.IndexOf(c) == i) candidates.Add(new(u.At(c), c == u.Cell ? 0 : cost));
        }
        return new(u.Id, u.Side, u.Cell, u.Cells, budget, candidates);
    }
}
