using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Terrain;

namespace BackpackClash.Simulation.Sim;

public static class BattlePreparationRoutes
{
    public sealed record CityProjection(
        IReadOnlyList<PreparedBuilding> Buildings,
        PreparedBuilding Headquarters,
        HashSet<int> Occupied);

    public abstract record PermanentEndpointPlan
    {
        public sealed record Ok(
            IReadOnlyList<GridCoord> Approaches,
            IReadOnlyList<IReadOnlyList<GridCoord>> Endpoints,
            NeutralRouteInputs HeadquartersRoutes) : PermanentEndpointPlan;

        public sealed record Fail(IReadOnlyList<BattleSide> Sides) : PermanentEndpointPlan;
    }

    public static IReadOnlyList<GridCoord> OrthogonalNeighbors(IReadOnlyList<GridCoord> cells)
    {
        var owned = cells.Select(c => TerritoryKey(c.X, c.Y)).ToHashSet(StringComparer.Ordinal);
        var found = new Dictionary<string, GridCoord>(StringComparer.Ordinal);
        foreach (var cell in cells)
        {
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var x = cell.X + dx;
                var y = cell.Y + dy;
                var key = TerritoryKey(x, y);
                if (owned.Contains(key) || found.ContainsKey(key)) continue;
                found[key] = new GridCoord(x, y);
            }
        }
        return found.Values.ToList();
    }

    public static PermanentEndpointPlan PlanPermanentEndpoints(
        AssembledBattlefield field,
        TerrainTableRuntime table,
        IReadOnlyList<CityProjection> cities)
    {
        var candidates = new[]
        {
            Approaches(field, cities[0], BattleSide.Player),
            Approaches(field, cities[1], BattleSide.Enemy),
        };
        var selected = new GridCoord?[2];
        for (var side = 0; side < 2; side++)
        {
            var reached = ReachableFromOpposingFrontage(field, table, (BattleSide)side);
            var direction = side == 0 ? 1 : -1;
            selected[side] = candidates[side]
                .OrderBy(a => a.Y)
                .ThenBy(a => direction * a.X)
                .Cast<GridCoord?>()
                .FirstOrDefault(cell =>
                {
                    var index = field.IndexOf(cell!.Value);
                    return index is not null && reached[index.Value] != 0;
                });
        }

        if (selected[0] is null || selected[1] is null)
        {
            var missing = new List<BattleSide>();
            if (selected[0] is null) missing.Add(BattleSide.Player);
            if (selected[1] is null) missing.Add(BattleSide.Enemy);
            return new PermanentEndpointPlan.Fail(missing);
        }

        var deployment = new[] { Outputs(cities[0]), Outputs(cities[1]) };
        return new PermanentEndpointPlan.Ok(
            [selected[0]!.Value, selected[1]!.Value],
            [
                deployment[0].Concat([selected[0]!.Value]).ToList(),
                deployment[1].Concat([selected[1]!.Value]).ToList(),
            ],
            new NeutralRouteInputs(
                HeadquartersOutputsLeft: deployment[0],
                HeadquartersOutputsRight: deployment[1],
                HeadquartersApproachesLeft: deployment[1].Count > 0 ? candidates[0] : [],
                HeadquartersApproachesRight: deployment[0].Count > 0 ? candidates[1] : []));
    }

    public static object CheckDeploymentRoutes(
        AssembledBattlefield field,
        TerrainTableRuntime table,
        int requiredRoutes,
        IReadOnlyList<CityProjection> cities)
    {
        var occupied = cities[0].Occupied.Concat(cities[1].Occupied).ToHashSet();
        var occupiedCells = occupied.Select(index => field.CoordinateAt(index)!.Value).ToList();
        var check = NeutralRoutes.CheckNeutralRoutes(field, table, requiredRoutes, new NeutralRouteInputs(
            EndpointsLeft: Outputs(cities[0]),
            EndpointsRight: Outputs(cities[1]),
            Occupied: occupiedCells));
        if (check is NeutralRouteCheckResult.Fail fail) return fail;
        var routes = ((NeutralRouteCheckResult.Ok)check).Connectivity;
        var headquartersWithoutApproach = new List<BattleSide>();
        for (var side = 0; side < 2; side++)
        {
            var reached = ReachableFromOpposingFrontage(field, table, (BattleSide)side, occupied);
            if (!Approaches(field, cities[side], (BattleSide)side).Any(cell =>
                {
                    var index = field.IndexOf(cell);
                    return index is not null && reached[index.Value] != 0;
                }))
                headquartersWithoutApproach.Add((BattleSide)side);
        }

        var warnings = new List<string>();
        if (routes.RoutesFound == 0 || routes.UnreachableEndpoints.Count > 0 || headquartersWithoutApproach.Count > 0)
            warnings.Add("destructible-building-obstruction");
        if (routes.RoutesFound > 0 && routes.RoutesFound < requiredRoutes)
            warnings.Add("tactical-congestion");
        return new TacticalDeployment(routes, headquartersWithoutApproach, warnings);
    }

    private static List<GridCoord> Outputs(CityProjection city) =>
        city.Buildings.Where(building => building.Output is not null).Select(building => building.Output!.Value.Cell).ToList();

    private static List<GridCoord> Approaches(AssembledBattlefield field, CityProjection city, BattleSide side) =>
        OrthogonalNeighbors(city.Headquarters.Cells).Where(point =>
        {
            var cell = field.CellAt(point);
            if (cell is null) return false;
            if (cell is BattlefieldCell.OwnedCity owned) return owned.Owner == side;
            if (cell is BattlefieldCell.CityGap or BattlefieldCell.LockedCity)
                return cell.CitySide == side;
            return true;
        }).ToList();

    private static byte[] ReachableFromOpposingFrontage(
        AssembledBattlefield field,
        TerrainTableRuntime table,
        BattleSide side,
        HashSet<int>? occupied = null)
    {
        var size = field.Width * field.Height;
        var reached = new byte[size];
        var queue = new int[size];
        var length = 0;

        void Visit(int index)
        {
            if (reached[index] != 0 || occupied?.Contains(index) == true) return;
            var terrain = field.TerrainAtIndex(index);
            if (terrain is null || !TerrainMovement.IsTraversable(table, terrain)) return;
            reached[index] = 1;
            queue[length++] = index;
        }

        var opposing = side == BattleSide.Player ? BattleSide.Enemy : BattleSide.Player;
        foreach (var cell in NeutralRouteGrid.BattlefieldFrontage(field, opposing))
            Visit(field.IndexOf(cell)!.Value);

        for (var i = 0; i < length; i++)
        {
            var index = queue[i];
            var x = index % field.Width;
            if (x > 0) Visit(index - 1);
            if (x < field.Width - 1) Visit(index + 1);
            if (index >= field.Width) Visit(index - field.Width);
            if (index + field.Width < size) Visit(index + field.Width);
        }

        return reached;
    }

    private static string TerritoryKey(int x, int y) => $"{x},{y}";
}
