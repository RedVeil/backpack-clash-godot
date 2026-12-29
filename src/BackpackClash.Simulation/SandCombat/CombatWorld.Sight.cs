using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Terrain;

namespace BackpackClash.Simulation.SandCombat;

internal readonly record struct Obstruction(int Index, RangedRoleKind Role, string? Terrain);

internal sealed partial class CombatWorld
{
    // Terrain never changes in battle. Building occupancy is read live for every ray.
    private readonly record struct SightTile(string Terrain, bool Origin, bool Intermediate, bool Target)
    {
        internal bool Blocks(RangedRoleKind role) => role switch
        {
            RangedRoleKind.Origin => Origin,
            RangedRoleKind.Target => Target,
            _ => Intermediate
        };
    }

    // All v3 rays run from cell centre to cell centre. In half-tile units the
    // crossings are odd integers. Exact corner contacts include both flanks.
    internal Obstruction? Blocker(GridCoord from, GridCoord to, bool melee = false,
        Structure? target = null, Structure? tower = null)
    {
        int dx = Math.Abs(to.X - from.X), dy = Math.Abs(to.Y - from.Y);
        int sx = Math.Sign(to.X - from.X), sy = Math.Sign(to.Y - from.Y);
        int x = from.X, y = from.Y;
        int nextX = 1, nextY = 1;
        if (Visit(x, y, RangedRoleKind.Origin) is { } first) return first;
        while (x != to.X || y != to.Y)
        {
            int crossX = x == to.X ? int.MaxValue : nextX * dy;
            int crossY = y == to.Y ? int.MaxValue : nextY * dx;
            if (crossX == crossY)
            {
                var flank = Visit(x + sx, y, RangedRoleKind.Intermediate)
                    ?? Visit(x, y + sy, RangedRoleKind.Intermediate);
                if (flank != null) return flank;
            }
            if (crossX <= crossY) { x += sx; nextX += 2; }
            if (crossY <= crossX) { y += sy; nextY += 2; }
            if (x == to.X && y == to.Y) break;
            if (Visit(x, y, RangedRoleKind.Intermediate) is { } hit) return hit;
        }
        return Visit(x, y, RangedRoleKind.Target);

        Obstruction? Visit(int cx, int cy, RangedRoleKind role)
        {
            if (melee && role != RangedRoleKind.Intermediate) return null;
            int i = cy * Field.Width + cx;
            ref readonly var tile = ref _sight[i];
            if (melee ? tile.Terrain is "rock" or "water" : tile.Blocks(role))
                return new(i, role, tile.Terrain);
            var b = _buildingAt[i];
            if (b == null || b == tower || (!melee && b == target)) return null;
            if (tower?.Side == b.Side && PrototypeA.Armies.Wall(b.Spec.Id)) return null;
            return new(i, role, null);
        }
    }

    private bool CanStrike(Fighter u, GridCoord from, GridCoord to, Structure? target = null)
    {
        int reach = u.Spec.AttackRange!.Value;
        if (u.Spec.AttackKind == UnitAttackKind.Ranged)
            return Distance(from, to) <= reach * reach && Blocker(from, to, target: target) == null;

        int dx = to.X - from.X, dy = to.Y - from.Y;
        int steps = Math.Abs(dx) + Math.Abs(dy);
        if (steps == 0 || steps > reach || dx != 0 && dy != 0) return false;
        for (int n = 1; n < steps; n++)
        {
            var c = Shift(from, n * Math.Sign(dx), n * Math.Sign(dy));
            if (!Open(c) && (target == null || _buildingAt[Index(c)] != target)) return false;
            if (_unitAt[Index(c)] is { } other && other.Side != u.Side) return false;
        }
        return true;
    }

    private static int ComparePosition(BattleSide side, GridCoord a, GridCoord b) =>
        a.Y != b.Y ? a.Y - b.Y : side == BattleSide.Player ? a.X - b.X : b.X - a.X;

    internal void FireTower(Structure tower, int neutralReach, double scarYield, bool buildcraft = false)
    {
        var limit = tower.Side == BattleSide.Player ? Field.Neutral.X + neutralReach :
            Field.Neutral.X + Field.Neutral.W - neutralReach;
        var origin = tower.SightCells[0];
        Fighter? best = null;
        GridCoord hit = default;
        double radius = (tower.Spec.Range!.Value + tower.Bonus.Reach) * tower.Cells.Length;
        double bestDistance = radius * radius;
        foreach (var u in Units)
        {
            if (u.Side == tower.Side || u.Hp <= 0) continue;
            foreach (var c in u.Cells)
            {
                if (tower.Side == BattleSide.Player ? c.X + 0.5 > limit : c.X + 0.5 < limit) continue;
                long distance = tower.CentroidDistance(c);
                if (distance > bestDistance || distance == bestDistance && best != null &&
                    ComparePosition(tower.Side, c, hit) >= 0) continue;
                if (Blocker(origin, c, tower: tower) != null) continue;
                best = u;
                hit = c;
                bestDistance = distance;
            }
        }
        if (best == null) return;
        double damage = tower.Bonus.TowerDamage(tower.Spec, tower.Scarred, scarYield) * best.Incoming(true);
        if (buildcraft && best.Spec.Role == UnitRoleKind.Siege) damage *= 1.8;
        best.Hp -= damage;
        Attacks.Add(new(tower.Side, null, tower.Id, best.Id, null, UnitAttackKind.Ranged, origin, hit, damage));
    }
}
