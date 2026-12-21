using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Terrain;

namespace BackpackClash.Simulation.Battlefield;

public readonly record struct RouteEndpoint(BattleSide Side, GridCoord Cell);

public sealed record RouteDiagnostics(
    bool Viable,
    int RequiredRoutes,
    int RoutesFound,
    IReadOnlyList<RouteEndpoint> UnreachableEndpoints,
    IReadOnlyList<RouteEndpoint>? OutputsWithoutHeadquartersRoute);

public sealed record NeutralTerrainComposition(
    int TileCount,
    IReadOnlyDictionary<string, int> Counts,
    IReadOnlyDictionary<string, double> Fractions,
    double TraversableFraction);

public abstract record NeutralRouteCheckResult
{
    public sealed record Ok(RouteDiagnostics Connectivity) : NeutralRouteCheckResult;
    public sealed record Fail(string Code, string Message) : NeutralRouteCheckResult;
}

public static class NeutralRoutes
{
    public static NeutralRouteCheckResult CheckNeutralRoutes(
        AssembledBattlefield battlefield,
        TerrainTableRuntime table,
        int minRoutes,
        NeutralRouteInputs? inputs = null)
    {
        if (minRoutes < 1 || minRoutes > BattlefieldLimits.MaxHeight)
            return new NeutralRouteCheckResult.Fail("invalid-parameters", "Invalid neutral terrain parameter: minRoutes.");
        var prepared = NeutralRouteGrid.Make(battlefield, table, inputs ?? new NeutralRouteInputs(), []);
        if (prepared is RouteGridResult.Fail fail)
            return new NeutralRouteCheckResult.Fail("invalid-route-input", fail.Message);
        var grid = ((RouteGridResult.Ok)prepared).Grid;
        return new NeutralRouteCheckResult.Ok(TraceRoutes(grid, grid.Open, minRoutes).Connectivity);
    }

    public static NeutralTerrainComposition MeasureNeutralTerrain(
        AssembledBattlefield battlefield,
        IReadOnlyList<string>? regions = null)
    {
        regions ??= ["central-neutral"];
        var counts = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["grass"] = 0, ["forest"] = 0, ["rock"] = 0, ["water"] = 0,
        };
        var eligible = regions.ToHashSet(StringComparer.Ordinal);
        var tileCount = 0;
        for (var y = 0; y < battlefield.Height; y++)
        {
            for (var x = 0; x < battlefield.Width; x++)
            {
                var cell = battlefield.CellAt(new GridCoord(x, y))!;
                if ((cell.Region is "central-neutral" or "extra-neutral") && eligible.Contains(cell.Region))
                {
                    counts[cell.Terrain] = counts.GetValueOrDefault(cell.Terrain) + 1;
                    tileCount++;
                }
            }
        }

        var divisor = tileCount == 0 ? 1 : tileCount;
        return new NeutralTerrainComposition(
            tileCount,
            counts,
            counts.ToDictionary(pair => pair.Key, pair => pair.Value / (double)divisor, StringComparer.Ordinal),
            (counts["grass"] + counts["forest"]) / (double)divisor);
    }

    internal static (byte[] Reserved, RouteDiagnostics Connectivity) TraceRoutes(
        RouteGrid grid,
        byte[] open,
        int requiredRoutes,
        int order = 0)
    {
        var (reserved, routesFound) = DisjointRoutes(grid, open, requiredRoutes, order);
        var unreachableEndpoints = new List<RouteEndpoint>();
        var outputsWithoutHeadquartersRoute = new List<RouteEndpoint>();
        for (var side = 0; side < 2; side++)
        {
            ReservePaths(grid, open, grid.Fronts[1 - side], grid.Ends[side], order, reserved, side, unreachableEndpoints);
        }

        if (grid.HeadquartersOutputs is not null && grid.HeadquartersApproaches is not null)
        {
            for (var side = 0; side < 2; side++)
            {
                var outputs = grid.HeadquartersOutputs[side];
                if (outputs.Count == 0) continue;
                var roots = grid.HeadquartersApproaches[1 - side];
                var protectedOpen = open.Select((passable, i) =>
                    (byte)(passable != 0 && (grid.Eligible[i] == 0 || reserved[i] != 0) ? 1 : 0)).ToArray();
                var protectedTree = PathTree(grid, protectedOpen, roots, order);
                var unconnected = outputs.Where(index => protectedTree[index] < 0).ToList();
                ReservePaths(grid, open, roots, unconnected, order, reserved, side, outputsWithoutHeadquartersRoute);
            }
        }

        unreachableEndpoints.Sort(CompareEndpoints);
        outputsWithoutHeadquartersRoute.Sort(CompareEndpoints);
        var connectivity = new RouteDiagnostics(
            routesFound >= requiredRoutes && unreachableEndpoints.Count == 0 && outputsWithoutHeadquartersRoute.Count == 0,
            requiredRoutes,
            routesFound,
            unreachableEndpoints,
            grid.HeadquartersOutputs is not null ? outputsWithoutHeadquartersRoute : null);
        return (reserved, connectivity);
    }

    private static int CompareEndpoints(RouteEndpoint a, RouteEndpoint b) =>
        a.Side != b.Side ? a.Side - b.Side : a.Cell.Y != b.Cell.Y ? a.Cell.Y - b.Cell.Y : a.Cell.X - b.Cell.X;

    private static void ReservePaths(
        RouteGrid grid,
        byte[] open,
        IReadOnlyList<int> roots,
        IReadOnlyList<int> endpoints,
        int order,
        byte[] reserved,
        int side,
        List<RouteEndpoint> unreachable)
    {
        if (endpoints.Count == 0) return;
        var parent = PathTree(grid, open, roots, order);
        var worldSide = (BattleSide)(grid.Flipped ? 1 - side : side);
        foreach (var endpoint in endpoints)
        {
            if (parent[endpoint] < 0)
            {
                var world = grid.ToWorld(endpoint);
                unreachable.Add(new RouteEndpoint(worldSide, new GridCoord(world % grid.Width, world / grid.Width)));
                continue;
            }

            var i = endpoint;
            while (reserved[i] != 2)
            {
                reserved[i] = 2;
                if (parent[i] == i) break;
                i = parent[i];
            }
        }

        for (var i = 0; i < reserved.Length; i++)
            if (reserved[i] == 2) reserved[i] = 1;
    }

    private static int[] PathTree(RouteGrid grid, byte[] open, IReadOnlyList<int> roots, int order)
    {
        var parent = Enumerable.Repeat(-1, grid.Size).ToArray();
        var queue = new int[grid.Size];
        var length = 0;
        for (var r = 0; r < roots.Count; r++)
        {
            var i = roots[(order & 4) != 0 ? roots.Count - 1 - r : r];
            if (open[i] == 0) continue;
            parent[i] = i;
            queue[length++] = i;
        }

        for (var k = 0; k < length; k++)
        {
            var i = queue[k];
            NeutralRouteGrid.ForEachNeighbor(grid, i, j =>
            {
                if (open[j] == 0 || parent[j] >= 0) return;
                parent[j] = i;
                queue[length++] = j;
            }, order);
        }

        return parent;
    }

    private static (byte[] Reserved, int RoutesFound) DisjointRoutes(
        RouteGrid grid,
        byte[] open,
        int required,
        int order)
    {
        var reserved = new byte[grid.Size];
        var left = grid.Fronts[0].Where(i => open[i] != 0).ToList();
        var right = grid.Fronts[1].Where(i => open[i] != 0).ToList();
        if (left.Count == 0 || right.Count == 0) return (reserved, 0);

        var source = grid.Size * 2;
        var sink = source + 1;
        var first = Enumerable.Repeat(-1, sink + 1).ToArray();
        var to = new int[10 * grid.Size + 2 * (left.Count + right.Count)];
        var next = new int[to.Length];
        var capacity = new byte[to.Length];
        var vertexEdge = Enumerable.Repeat(-1, grid.Size).ToArray();
        var count = 0;

        void Add(int from, int dest)
        {
            to[count] = dest;
            next[count] = first[from];
            capacity[count] = 1;
            first[from] = count++;
            to[count] = from;
            next[count] = first[dest];
            first[dest] = count++;
        }

        for (var i = 0; i < grid.Size; i++)
        {
            if (open[i] == 0) continue;
            vertexEdge[i] = count;
            Add(i * 2, i * 2 + 1);
            NeutralRouteGrid.ForEachNeighbor(grid, i, j =>
            {
                if (open[j] != 0) Add(i * 2 + 1, j * 2);
            }, order);
        }

        if ((order & 4) != 0) left.Reverse();
        foreach (var i in left) Add(source, 2 * i);
        foreach (var i in right) Add(2 * i + 1, sink);

        var parent = new int[sink + 1];
        var queue = new int[sink + 1];
        var routesFound = 0;
        while (routesFound < required)
        {
            Array.Fill(parent, -1);
            parent[source] = -2;
            queue[0] = source;
            var length = 1;
            for (var k = 0; k < length && parent[sink] < 0; k++)
            {
                for (var edge = first[queue[k]]; edge >= 0; edge = next[edge])
                {
                    var j = to[edge];
                    if (capacity[edge] == 0 || parent[j] != -1) continue;
                    parent[j] = edge;
                    queue[length++] = j;
                    if (j == sink) break;
                }
            }

            if (parent[sink] < 0) break;
            for (var i = sink; i != source;)
            {
                var edge = parent[i];
                capacity[edge] = 0;
                capacity[edge ^ 1] = 1;
                i = to[edge ^ 1];
            }

            routesFound++;
        }

        for (var i = 0; i < grid.Size; i++)
        {
            if (vertexEdge[i] >= 0 && capacity[vertexEdge[i]] == 0) reserved[i] = 1;
        }

        return (reserved, routesFound);
    }
}
