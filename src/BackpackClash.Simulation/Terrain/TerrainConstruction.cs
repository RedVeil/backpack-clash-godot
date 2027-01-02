using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Terrain;

public enum TerrainBlockReasonKind { Blocked, RequiresClearing, NotAllowed }

public enum ConstructionIssueCode
{
    InvalidFootprint,
    InvalidRequirements,
    NotOwned,
    TerrainBlocked,
    InsufficientMineral,
}

public abstract record ConstructionCheck
{
    public sealed record Ok() : ConstructionCheck;

    public sealed record Fail(
        ConstructionIssueCode Code,
        string Message,
        Coord? At = null,
        string? Terrain = null,
        TerrainBlockReasonKind? Reason = null,
        MineralEligibility? Mineral = null) : ConstructionCheck;
}

public sealed record ConstructionRequirements(
    IReadOnlyList<string>? AllowedTerrain = null,
    MineralRequirement? Minerals = null, bool EmbedRock = false);

public static class TerrainConstruction
{
    public static ConstructionCheck CheckConstruction(
        OccupancyIndex index,
        IReadOnlyList<Coord> cells,
        TerrainTableRuntime table,
        ConstructionRequirements? requirements = null)
    {
        requirements ??= new ConstructionRequirements();

        if (cells.Count == 0)
            return new ConstructionCheck.Fail(ConstructionIssueCode.InvalidFootprint, "footprint has no cells");

        HashSet<string>? allowed = null;
        if (requirements.AllowedTerrain is not null)
        {
            if (requirements.AllowedTerrain.Any(k => !TerrainKinds.IsKind(k)))
                return new ConstructionCheck.Fail(ConstructionIssueCode.InvalidRequirements, "allowedTerrain must list terrain kinds");
            allowed = requirements.AllowedTerrain.ToHashSet(StringComparer.Ordinal);
        }

        var mineralProblem = TerrainFootprint.MineralRequirementProblem(requirements.Minerals);
        if (mineralProblem is not null)
            return new ConstructionCheck.Fail(ConstructionIssueCode.InvalidRequirements, mineralProblem);

        var extraAllowed = requirements.Minerals is not null ? "mineral" : null;

        var seen = new HashSet<string>();
        foreach (var c in cells)
        {
            if (!TerritoryParcelGeometry.IsCoordinate(c.X) || !TerritoryParcelGeometry.IsCoordinate(c.Y))
                return new ConstructionCheck.Fail(ConstructionIssueCode.InvalidFootprint, "footprint cell is not a valid coordinate");
            var key = TerritoryGeometry.CoordKey(c.X, c.Y);
            if (!seen.Add(key))
                return new ConstructionCheck.Fail(ConstructionIssueCode.InvalidFootprint, $"footprint repeats cell {key}", c);
        }

        foreach (var c in cells)
        {
            var tile = index.TileAt(c.X, c.Y);
            if (tile is null)
                return new ConstructionCheck.Fail(ConstructionIssueCode.NotOwned, $"tile {c.X},{c.Y} is not owned", c);
            if (requirements.EmbedRock && tile.Value.Terrain == "rock") continue;
            var reason = BlockReason(table, tile.Value.Terrain, allowed, extraAllowed);
            if (reason is not null)
            {
                return new ConstructionCheck.Fail(
                    ConstructionIssueCode.TerrainBlocked,
                    $"tile {c.X},{c.Y} is {tile.Value.Terrain} ({ReasonLabel(reason.Value)})",
                    c,
                    tile.Value.Terrain,
                    reason);
            }
        }

        if (requirements.Minerals is { } minerals)
        {
            var profile = TerrainFootprint.FootprintProfile(index, cells);
            var result = TerrainFootprint.MineralEligibility(profile, minerals);
            if (!result.Eligible)
            {
                return new ConstructionCheck.Fail(
                    ConstructionIssueCode.InsufficientMineral,
                    "footprint has too little mineral",
                    Mineral: result);
            }
        }

        return new ConstructionCheck.Ok();
    }

    public static ConstructionIssueCode? ConstructionIssue(
        OccupancyIndex index,
        IReadOnlyList<Coord> cells,
        TerrainTableRuntime table,
        ConstructionRequirements? requirements = null) =>
        CheckConstruction(index, cells, table, requirements) switch
        {
            ConstructionCheck.Ok => null,
            ConstructionCheck.Fail f => f.Code,
            _ => null,
        };

    public static ConstructionRequirements RequirementsForBuilding(
        string buildingId,
        ProceduralTerritoryConfig territory,
        MineralRequirement? mineRequirement = null)
    {
        IReadOnlyList<string>? allowed = null;
        if (territory.ConstructionRules.TryGetValue(buildingId, out var rule))
            allowed = rule.AllowedTerrain;
        return new ConstructionRequirements(allowed, mineRequirement,
            territory.Battlefield.CombatRules is PrototypeA.ArmyCatalogue.Version or PrototypeA.ArmyCatalogue.SnapshotVersion && buildingId is "mine" or "silo" or "vein");
    }

    private static TerrainBlockReasonKind? BlockReason(
        TerrainTableRuntime table,
        string kind,
        HashSet<string>? allowed,
        string? extraAllowed)
    {
        if (!TerrainKinds.IsKind(kind) || !table.IsKnownKind(kind))
            return TerrainBlockReasonKind.Blocked;
        var rule = table[kind].Construction;
        if (rule == ConstructionRuleKind.Blocked) return TerrainBlockReasonKind.Blocked;
        if (extraAllowed is not null && kind == extraAllowed) return null;
        if (allowed is not null) return allowed.Contains(kind) ? null : TerrainBlockReasonKind.NotAllowed;
        return rule == ConstructionRuleKind.Allowed ? null : TerrainBlockReasonKind.RequiresClearing;
    }

    private static string ReasonLabel(TerrainBlockReasonKind reason) => reason switch
    {
        TerrainBlockReasonKind.Blocked => "blocked",
        TerrainBlockReasonKind.RequiresClearing => "requires-clearing",
        _ => "not-allowed",
    };
}