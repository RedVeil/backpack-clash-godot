using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.SandMovement;

namespace BackpackClash.Simulation.SandCombat;

internal sealed partial class CombatWorld
{
    private const int FailureThreshold = 3, QuietTicks = 8;
    private readonly List<(Fighter Source, Aim Target)> _strikes = [];

    internal void Step(int tick)
    {
        Tick = tick;
        PruneMemory();
        IndexRows();
        _intentions.Clear();
        foreach (var u in Units) _intentions.Add(PlanMovement(u));

        var resolved = _resolver.ResolveSandMovements(new(Field.Width, Field.Height, tick, Navigable),
            _intentions, new(ShouldRemainStationary: RemainStationary,
                SideRelativePriority: _reliableDeployment));
        if (Stats != null)
        {
            Stats.OccupancySafeguardActivations += resolved.OccupancySafeguardActivations;
            if (resolved.Counts is { } counts)
            {
                Stats.ResolverPasses += counts.PassCount;
                Stats.RejectedIntentions += counts.Rejected;
                Stats.StationaryBlockers += counts.StationaryBlockers;
                Stats.ContestedDestinations += counts.Contested;
            }
        }

        bool success = Commit(resolved);
        if (!success && Stats != null) Stats.AtomicExecutionFailures++;
        foreach (var u in Units) Remember(u, success);
        if (success && resolved.Accepted.Count > 0) IndexRows();
        ChooseStrikes();
    }

    internal BattleDecision Decision(Fighter u)
    {
        var p = u.Plan;
        var band = Bands[(int)u.Side];
        return new(u.Id, u.Side, p.Origin, u.Cell, p.Behavior, p.Aim?.Key, p.Aim?.Cell,
            u.Spec.AcquisitionRange!.Value, u.Spec.AttackRange!.Value, [.. p.Steps], u.Moved,
            u.Memory.RepeatedFailures, u.Memory.Excluded, p.Centerward, p.BuildingFallback, p.Bypass,
            band?.MinRow ?? -1, band?.MaxRow ?? -1, p.BattlefieldRegion, p.HqAttractionEligible, p.LaneMin,
            p.LaneMax, p.LaneObjectiveSuppresses);
    }

    private bool Navigable(GridCoord cell, SandNavigationMover mover)
    {
        var unit = _byId[mover.Id];
        return Open(cell) && !ReservedOutputBlocks(unit.Side, cell)
            && unit.Plan.Steps.Contains(mover.Destination[0]);
    }

    private bool RemainStationary(SandRemainStationaryContext contest)
    {
        var self = _byId[contest.Unit.Id];
        var winner = _byId[contest.LostContestTo.Id];
        if (self.Side == winner.Side) return false;
        foreach (var from in self.Cells)
            if (CanStrike(self, from, contest.WinnerProjectedAnchor)) return true;
        return false;
    }

    private bool Commit(SandResolutionResult result)
    {
        foreach (var u in Units) u.Moved = false;
        if (result.InvalidReason != null || SandMovementResolver.PlacementOverlaps(_intentions, result.Accepted).Count > 0)
            return false;
        if (result.Accepted.Count == 0) return true;
        var state = new SandExecutionState(_intentions);
        var moves = state.ExecuteSandMovements(result.Accepted);
        if (moves.Count != result.Accepted.Count) return false;

        foreach (var move in moves)
        {
            var u = _byId[move.Id];
            if (Stats != null)
            {
                Stats.SuccessfulSteps++;
                if (move.CandidateIndex > 0) Stats.AlternativeMovements++;
                foreach (var c in move.ToCells)
                    if (_unitAt[Index(c)] is { } prior && prior != u) Stats.DependencyLinks++;
            }
            u.Moved = true;
            u.MoveAcc = state.Budgets[move.Id];
            u.Cells = state.OccupiedByUnit[move.Id];
        }
        foreach (var move in moves)
            foreach (var origin in move.FromCells) _unitAt[Index(origin)] = null;
        foreach (var move in moves)
            foreach (var cell in move.ToCells) _unitAt[Index(cell)] = _byId[move.Id];
        return true;
    }

    private void Remember(Fighter u, bool success)
    {
        var p = u.Plan;
        var m = u.Memory;
        if (u.Moved)
        {
            m.Previous = p.Origin;
            m.HasPrev = true;
            if (p.Behavior is "advance" or "fallback") m.OrdinarySteps++;
        }
        else if (!p.Ready || p.Steps.Count > 1) u.MoveAcc += u.Spec.Speed * Dt;

        if (success && p.Ready && p.Aim is { Immediate: false } aim)
        {
            if (Distance(u.Cell, aim.Cell) < Distance(p.Origin, aim.Cell)) m.FailStreak = 0;
            else if (++m.FailStreak >= FailureThreshold)
            {
                m.Quiet[aim.Key] = new(Tick + QuietTicks, aim.Cell, Approach(u, aim.Cell));
                m.FailStreak = 0;
                if (Stats != null) Stats.TargetDeprioritizations++;
            }
        }
        m.PursuitKey = p.Aim?.Key;
    }

    private void ChooseStrikes()
    {
        _strikes.Clear();
        foreach (var u in Units)
        {
            var aim = SelectAim(u, true);
            u.Trace = aim ?? u.Plan.Aim;
            if (aim == null) continue;
            u.Cooldown -= Dt * u.AttackSpeed;
            if (u.Cooldown > 0) continue;
            u.Cooldown += u.Spec.Interval;
            _strikes.Add((u, aim.Value));
        }
    }

    // Every strike is already committed. A lethal hit cannot cancel another
    // strike. The replay lists hits on units before hits on structures.
    internal void ApplyStrikes()
    {
        foreach (var (u, aim) in _strikes)
        {
            if (aim.Unit is not { } target) continue;
            double damage = StrikeUnit(u, target);
            Attacks.Add(new(u.Side, u.Id, null, target.Id, null, u.Spec.AttackKind!.Value,
                aim.From, aim.Cell, damage));
        }
        foreach (var (u, aim) in _strikes)
        {
            if (aim.Building is not { } target) continue;
            double damage = _clash ? u.Kit.BuildingDamage(u.Spec) * u.Fury : u.Spec.Damage;
            target.Hp -= damage;
            Attacks.Add(new(u.Side, u.Id, null, null, target.Id, u.Spec.AttackKind!.Value,
                aim.From, aim.Cell, damage));
        }
    }

    internal double StrikeUnit(Fighter u, Fighter target)
    {
        double damage = u.Damage * u.Kit.UnitHit * target.Incoming(u.Spec.AttackKind == Config.UnitAttackKind.Ranged);
        if (u.Kit.Has(Gear.Lance) && !u.Charged)
        {
            damage *= 3;
            u.Charged = true;
        }
        if (_clash)
        {
            if (u.Spec.Role == Config.UnitRoleKind.AntiCav && Armies.Cavalry(target.Spec.Id)) damage *= 2;
            if (Armies.Breaker(u.Spec.Id) && (Armies.Heavy(target.Spec.Id) || target.Kit.Armor >= 25)) damage *= 1.65;
            if (Armies.Cavalry(u.Spec.Id) && u.Spec.AttackKind == Config.UnitAttackKind.Melee && target.Spec.Role is Config.UnitRoleKind.Ranged or Config.UnitRoleKind.Siege) damage *= 1.7;
        }
        if (u.Kit.Has(Gear.Poison))
        {
            target.Poison = Math.Min(3, target.Poison + 1);
            target.PoisonLeft = 3;
        }
        if (u.Kit.Has(Gear.Blade) && u.Hp > 0)
            u.Hp = Math.Min(u.Spec.Hp, u.Hp + .3 * Math.Clamp(target.Hp, 0, damage));
        target.Hp -= damage;
        if (u.Kit.Has(Gear.Explosive) || u.Kit.Has(Gear.Piercing)) SecondaryHits(u, target);
        return damage;
    }

    // Secondary hits never cause another proc. Resolve ties in side-relative coordinates.
    private void SecondaryHits(Fighter u, Fighter target)
    {
        Fighter? behind = null;
        int nearest = 10;
        int dx = target.Cell.X - u.Cell.X, dy = target.Cell.Y - u.Cell.Y;
        foreach (var other in Units)
        {
            if (other.Side == u.Side || other == target || other.Hp <= 0) continue;
            int x = other.Cell.X - target.Cell.X, y = other.Cell.Y - target.Cell.Y;
            int distance = x * x + y * y;
            if (distance <= 2 && u.Kit.Has(Gear.Explosive)) Hit(other, .4);
            if (!u.Kit.Has(Gear.Piercing) || distance > 9 || x * dx + y * dy <= 0 ||
                distance > nearest || distance == nearest && ComparePosition(u.Side, other.Cell, behind!.Cell) >= 0) continue;
            nearest = distance;
            behind = other;
        }
        if (behind != null) Hit(behind, .7);

        void Hit(Fighter victim, double fraction)
        {
            double damage = u.Damage * fraction * victim.Incoming(true);
            victim.Hp -= damage;
            Attacks.Add(new(u.Side, u.Id, null, victim.Id, null, Config.UnitAttackKind.Ranged, target.Cell, victim.Cell, damage));
        }
    }
}
