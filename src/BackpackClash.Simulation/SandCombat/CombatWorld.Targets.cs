using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;

namespace BackpackClash.Simulation.SandCombat;

internal sealed partial class CombatWorld
{
    private static readonly GridCoord[] Cardinals = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];

    private static bool TargetsUnits(Fighter u) => u.Spec.Order == UnitOrderKind.Hunt || u.Spec.PeelToUnits;

    private int BuildingRank(Fighter u, Structure b) => u.Spec.Order switch
    {
        UnitOrderKind.Hunt => 1,
        UnitOrderKind.Siege => u.Spec.PeelToUnits ? 1 : 0,
        UnitOrderKind.Loot => b.LootTarget ? 0 : 2,
        _ => Field.IndexOf(Shift(u.Cell, u.Forward, 0)) is int i && _buildingAt[i] == b ? 1 : 2
    };

    private Access Approach(Fighter u, GridCoord aim)
    {
        var access = Access.Persistent;
        foreach (var d in Cardinals)
        {
            var next = Shift(u.Cell, d.X, d.Y);
            if (Distance(next, aim) >= Distance(u.Cell, aim) || !CanStand(u, next)) continue;
            if (!Occupied(u, next)) return Access.Open;
            access = Access.Temporary;
        }
        return access;
    }

    private static bool Better(Fighter u, Aim candidate, Aim prior)
    {
        if (candidate.Immediate != prior.Immediate) return candidate.Immediate;
        if (candidate.Rank != prior.Rank) return candidate.Rank < prior.Rank;
        if (candidate.Access != prior.Access) return candidate.Access < prior.Access;
        if (candidate.Distance != prior.Distance) return candidate.Distance < prior.Distance;
        return ComparePosition(u.Side, candidate.Cell, prior.Cell) < 0;
    }

    private Aim? SelectAim(Fighter u, bool attackOnly)
    {
        int range = u.Spec.AttackRange!.Value;
        double radius = attackOnly ? range : Math.Max(u.Spec.AcquisitionRange!.Value, range);
        double radiusSquared = radius * radius;
        bool melee = u.Spec.AttackKind == UnitAttackKind.Melee;
        bool targetOutputs = melee && _spawnProtection && u.Spec.AttackBuildings;
        Aim? best = null;
        _nearby.Clear();
        _opponents.Clear();
        foreach (var from in u.Cells)
        {
            // Keep interaction points out of ranged and movement row queries.
            if (targetOutputs)
                foreach (var b in _protectedOutputs)
                    if (b.Alive && b.Side != u.Side && Distance(from, b.Output!.Value.Cell) <= radiusSquared)
                        _nearby.Add(b);

            int extent = (int)Math.Min(radius, Field.Height);
            for (int y = Math.Max(0, from.Y - extent); y <= Math.Min(Field.Height - 1, from.Y + extent); y++)
            foreach (var (cell, other, building) in _rows[y])
            {
                if (Distance(from, cell) > radiusSquared) continue;
                if (other != null && other.Side != u.Side && TargetsUnits(u)) _opponents.Add(other);
                if (building != null && building.Side != u.Side && u.Spec.AttackBuildings) _nearby.Add(building);
            }
        }

        foreach (var other in _opponents)
        foreach (var from in u.Cells)
        foreach (var cell in other.Cells)
        {
            int d = Distance(from, cell);
            if (d > radiusSquared || Blocker(from, cell, melee) != null) continue;
            bool immediate = melee ? CanStrike(u, from, cell) : d <= range * range;
            Consider(other.Key, from, cell, immediate, other, null, u.Spec.Order == UnitOrderKind.Loot ? 1 : 0, d);
        }

        foreach (var b in _nearby)
        foreach (var from in u.Cells)
        {
            // Acquisition uses the nearest visible tile. A ranged strike uses
            // the first visible in-range endpoint in centroid order instead.
            int nearest = int.MaxValue;
            GridCoord acquired = default;
            foreach (var c in b.Cells)
            {
                int d = Distance(from, c);
                if (d >= nearest || d > radiusSquared || Blocker(from, c, melee, b) != null) continue;
                nearest = d;
                acquired = c;
            }
            if (targetOutputs && b.Output is { } door)
            {
                int d = Distance(from, door.Cell);
                if (d < nearest && d <= radiusSquared && Blocker(from, door.Cell, melee, b) == null)
                {
                    nearest = d;
                    acquired = door.Cell;
                }
            }
            if (nearest == int.MaxValue) continue;
            GridCoord? strike = null;
            if (melee)
            {
                foreach (var c in b.Cells)
                    if ((strike == null || Distance(from, c) < Distance(from, strike.Value)) && CanStrike(u, from, c, b))
                        strike = c;
                if (targetOutputs && b.Output is { } output && (strike == null || Distance(from, output.Cell) < Distance(from, strike.Value))
                    && CanStrike(u, from, output.Cell, b))
                    strike = output.Cell;
            }
            else
            {
                foreach (var c in b.SightCells)
                    if (CanStrike(u, from, c, b)) { strike = c; break; }
            }
            Consider(b.Key, from, strike ?? acquired, strike.HasValue, null, b, BuildingRank(u, b), nearest);
        }
        return best;

        void Consider(string key, GridCoord from, GridCoord cell, bool immediate,
            Fighter? other, Structure? building, int rank, int distance)
        {
            if (attackOnly && !immediate) return;
            var access = immediate ? Access.Open : Approach(u, cell);
            if (access == Access.Persistent) return;
            if (!immediate && u.Memory.Quiet.TryGetValue(key, out var quiet))
            {
                if (quiet.Cell == cell && !(access == Access.Open && quiet.Access != Access.Open)) return;
                u.Memory.Quiet.Remove(key);
            }
            var candidate = new Aim(key, from, cell, immediate, other, building, rank, access, distance);
            if (best == null || Better(u, candidate, best.Value)) best = candidate;
        }
    }

    private void PruneMemory()
    {
        _livingKeys.Clear();
        foreach (var b in Buildings) if (b.Alive) _livingKeys.Add((b.Side, b.Key));
        foreach (var u in Units) _livingKeys.Add((u.Side, u.Key));
        foreach (var u in Units)
        {
            // Pursuit and quiet keys are local to one fighter and always refer
            // to its opponent. Keep the portable b:<id> trace format.
            var enemy = u.Side == BattleSide.Player ? BattleSide.Enemy : BattleSide.Player;
            foreach (var (key, quiet) in u.Memory.Quiet)
                if (Tick >= quiet.Until || !_livingKeys.Contains((enemy, key))) u.Memory.Quiet.Remove(key);
        }
    }
}
