using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandMovement;

namespace BackpackClash.Simulation.SandCombat;

internal sealed partial class CombatWorld
{
    private const int LaneHalfWidth = 2, CenterwardInterval = 3;

    private bool CanStand(Fighter u, GridCoord at)
    {
        foreach (var c in u.Cells)
            if (!Open(Shift(c, at.X - u.Cell.X, at.Y - u.Cell.Y))) return false;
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
            // laneObjectives.buildingById uses the first match across both cities.
            // Physical occupancy and damage still distinguish side-local IDs.
            if (b != null && u.Spec.AttackBuildings && _firstBuilding[b.Id] is { Alive: true } first &&
                first.Side != u.Side) return true;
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
        bool preferDown = order > 0 || order == 0 && ((u.Id + Tick) & 1) == 1;
        return preferDown ? (1, -1) : (-1, 1);
    }

    private void Advance(Fighter u, Plan p)
    {
        bool escape = u.Memory.Excluded;
        bool fallback = !escape && !Masks.Diagnostics.BySide[(int)u.Side].ForwardRouteExists;
        p.Behavior = escape ? "escape" : fallback ? "fallback" : "advance";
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
            p.HqAttractionEligible = bias && u.Memory.OrdinarySteps % CenterwardInterval == u.Id % CenterwardInterval;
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
