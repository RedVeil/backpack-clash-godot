namespace BackpackClash.Simulation.Terrain;

public enum RangedRoleKind { Origin, Intermediate, Target }

public abstract record RangedShotEvaluation
{
    public sealed record Permitted() : RangedShotEvaluation;
    public sealed record Blocked(int Index, RangedRoleKind Role, string Terrain) : RangedShotEvaluation;
    public sealed record Unresolved(RangedUnresolvedReason Reason, int Index) : RangedShotEvaluation;
    public sealed record Invalid() : RangedShotEvaluation;
}

public enum RangedUnresolvedReason { OriginAndTargetDirectional, ConsecutiveDirectional }

public static class TerrainRanged
{
    public static bool RangedBlocks(TerrainTableRuntime table, string kind, RangedRoleKind role)
    {
        if (!table.IsKnownKind(kind)) return true;
        var r = table[kind].Ranged;
        return role switch
        {
            RangedRoleKind.Origin => r.BlocksOutgoing,
            RangedRoleKind.Target => r.BlocksIncoming,
            _ => r.BlocksThrough,
        };
    }

    public static bool IsDirectionalCover(TerrainTableRuntime table, string kind)
    {
        if (!table.IsKnownKind(kind)) return false;
        var r = table[kind].Ranged;
        return !r.BlocksOutgoing && (r.BlocksIncoming || r.BlocksThrough);
    }

    public static RangedShotEvaluation EvaluateRangedShot(TerrainTableRuntime table, IReadOnlyList<string> kinds)
    {
        var n = kinds.Count;
        if (n < 2) return new RangedShotEvaluation.Invalid();

        var last = n - 1;
        RangedRoleKind RoleAt(int i) => i == 0 ? RangedRoleKind.Origin : i == last ? RangedRoleKind.Target : RangedRoleKind.Intermediate;

        var directional = new List<int>();
        for (var i = 0; i < n; i++)
        {
            if (IsDirectionalCover(table, kinds[i]))
            {
                directional.Add(i);
                continue;
            }
            var role = RoleAt(i);
            if (RangedBlocks(table, kinds[i], role))
                return new RangedShotEvaluation.Blocked(i, role, kinds[i]);
        }

        if (directional.Count > 0)
        {
            if (directional[0] == 0 && directional[^1] == last)
                return new RangedShotEvaluation.Unresolved(RangedUnresolvedReason.OriginAndTargetDirectional, last);
            for (var k = 1; k < directional.Count; k++)
            {
                if (directional[k] == directional[k - 1] + 1)
                    return new RangedShotEvaluation.Unresolved(RangedUnresolvedReason.ConsecutiveDirectional, directional[k]);
            }
            foreach (var i in directional)
            {
                var role = RoleAt(i);
                if (RangedBlocks(table, kinds[i], role))
                    return new RangedShotEvaluation.Blocked(i, role, kinds[i]);
            }
        }
        return new RangedShotEvaluation.Permitted();
    }
}