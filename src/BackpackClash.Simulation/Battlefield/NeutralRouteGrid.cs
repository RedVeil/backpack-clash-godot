using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Battlefield;

public sealed record NeutralRouteInputs(
    IReadOnlyList<GridCoord>? FrontageLeft = null,
    IReadOnlyList<GridCoord>? FrontageRight = null,
    IReadOnlyList<GridCoord>? EndpointsLeft = null,
    IReadOnlyList<GridCoord>? EndpointsRight = null,
    IReadOnlyList<GridCoord>? HeadquartersOutputsLeft = null,
    IReadOnlyList<GridCoord>? HeadquartersOutputsRight = null,
    IReadOnlyList<GridCoord>? HeadquartersApproachesLeft = null,
    IReadOnlyList<GridCoord>? HeadquartersApproachesRight = null,
    IReadOnlyList<GridCoord>? Occupied = null)
{
    public bool HasHeadquartersRoutes =>
        HeadquartersOutputsLeft is not null || HeadquartersOutputsRight is not null
        || HeadquartersApproachesLeft is not null || HeadquartersApproachesRight is not null;
}

public sealed class RouteGrid
{
    public required int Width { get; init; }
    public required int Size { get; init; }
    public required Func<int, int> ToWorld { get; init; }
    public required bool Flipped { get; init; }
    public required bool Tied { get; init; }
    public required byte[] Eligible { get; init; }
    public required byte[] Open { get; init; }
    public required byte[] OwnedBlock { get; init; }
    public required List<int>[] Fronts { get; init; }
    public required List<int>[] Ends { get; init; }
    public List<int>[]? HeadquartersOutputs { get; init; }
    public List<int>[]? HeadquartersApproaches { get; init; }
}

public abstract record RouteGridResult
{
    public sealed record Ok(RouteGrid Grid) : RouteGridResult;
    public sealed record Fail(string Message) : RouteGridResult;
}

public static class NeutralRouteGrid
{
    private const int FeatureFrontage = 1;
    private const int FeatureEndpoint = 4;
    private const int FeatureOccupied = 16;
    private const int FeatureOutput = 32;
    private const int FeatureApproach = 128;
    private const int LeftFeatures = FeatureFrontage | FeatureEndpoint | FeatureOutput | FeatureApproach;
    private const int RightFeatures = LeftFeatures << 1;

    public static IReadOnlyList<GridCoord> BattlefieldFrontage(AssembledBattlefield battlefield, BattleSide side)
    {
        var bounds = battlefield.Cities[(int)side].WorldBounds;
        var cells = new List<GridCoord>(bounds.H);
        for (var row = 0; row < bounds.H; row++)
        {
            cells.Add(new GridCoord(side == BattleSide.Player ? bounds.X + bounds.W - 1 : bounds.X, bounds.Y + row));
        }
        return cells;
    }

    public static RouteGridResult Make(
        AssembledBattlefield battlefield,
        TerrainTableRuntime table,
        NeutralRouteInputs inputs,
        IReadOnlyList<string> regions)
    {
        if (!TerrainMovement.IsTraversable(table, "grass") || !TerrainMovement.IsTraversable(table, "forest")
            || TerrainMovement.IsTraversable(table, "rock") || TerrainMovement.IsTraversable(table, "water"))
        {
            return new RouteGridResult.Fail("Route checks require traversable grass and forest and blocking rock and water.");
        }

        var width = battlefield.Width;
        var height = battlefield.Height;
        var size = width * height;
        int Reflect(int i) => i - i % width + BattlefieldGeometry.ReflectCell(i % width, width);

        var location = new byte[size];
        var features = new ushort[size];
        var open = new byte[size];
        var eligible = new byte[size];
        var ownedBlock = new byte[size];
        var regionSet = regions.ToHashSet(StringComparer.Ordinal);

        for (var i = 0; i < size; i++)
        {
            var cell = battlefield.CellAt(new GridCoord(i % width, i / width))!;
            var side = cell switch
            {
                BattlefieldCell.OwnedCity owned => (int)owned.Owner,
                BattlefieldCell.CentralNeutral => 0,
                _ => (int)(cell.CitySide ?? BattleSide.Player),
            };
            var region = cell.Region == "locked-city" ? "owned-city" : cell.Region;
            location[i] = (byte)(16 * RegionCode(region) + 8 * side + TerrainKinds.IndexOf(cell.Terrain));
            open[i] = (byte)(TerrainMovement.IsTraversable(table, cell.Terrain) ? 1 : 0);
            eligible[i] = (byte)(regionSet.Contains(cell.Region) ? 1 : 0);
            ownedBlock[i] = (byte)(region == "owned-city" && open[i] == 0 ? 1 : 0);
        }

        foreach (var coord in inputs.Occupied ?? [])
        {
            var i = battlefield.IndexOf(coord);
            if (i is null || battlefield.CellAt(coord)?.Region != "owned-city")
                return new RouteGridResult.Fail("Occupied cells must lie on owned city terrain.");
            open[i.Value] = 0;
            ownedBlock[i.Value] = 1;
            features[i.Value] |= FeatureOccupied;
        }

        var fronts = new IReadOnlyList<GridCoord>[]
        {
            inputs.FrontageLeft ?? BattlefieldFrontage(battlefield, BattleSide.Player),
            inputs.FrontageRight ?? BattlefieldFrontage(battlefield, BattleSide.Enemy),
        };
        var ends = new IReadOnlyList<GridCoord>[]
        {
            inputs.EndpointsLeft ?? [],
            inputs.EndpointsRight ?? [],
        };

        var groups = new List<(IReadOnlyList<GridCoord>[] BySide, int Flag)>
        {
            (fronts, FeatureFrontage),
            (ends, FeatureEndpoint),
        };
        if (inputs.HasHeadquartersRoutes)
        {
            groups.Add(([inputs.HeadquartersOutputsLeft ?? [], inputs.HeadquartersOutputsRight ?? []], FeatureOutput));
            groups.Add(([inputs.HeadquartersApproachesLeft ?? [], inputs.HeadquartersApproachesRight ?? []], FeatureApproach));
        }

        foreach (var (bySide, flag) in groups)
        {
            for (var side = 0; side < 2; side++)
            {
                foreach (var coord in bySide[side])
                {
                    var i = battlefield.IndexOf(coord);
                    var cell = i is null ? null : battlefield.CellAt(coord);
                    if (i is null || cell is null)
                        return new RouteGridResult.Fail("Frontage and endpoints must lie on the battlefield.");
                    BattleSide? cellSide = cell switch
                    {
                        BattlefieldCell.OwnedCity owned => owned.Owner,
                        BattlefieldCell.CityGap gap => gap.City,
                        BattlefieldCell.LockedCity locked => locked.City,
                        _ => null,
                    };
                    if (cellSide != (BattleSide)side && (flag == FeatureFrontage || cellSide is not null))
                        return new RouteGridResult.Fail("Frontage must lie inside its city. Endpoints may also lie in neutral space.");
                    features[i.Value] |= (ushort)(flag << side);
                }
            }
        }

        var comparison = 0;
        for (var i = 0; i < size && comparison == 0; i++)
        {
            var mirror = Reflect(i);
            var reflectedRegion = location[mirror] >> 4;
            var reflectedLocation = reflectedRegion == RegionCode("central-neutral")
                ? location[mirror]
                : location[mirror] ^ 8;
            var flags = features[mirror];
            var reflectedFlags = ((flags & LeftFeatures) << 1) | ((flags & RightFeatures) >> 1) | (flags & FeatureOccupied);
            comparison = location[i] - reflectedLocation != 0
                ? location[i] - reflectedLocation
                : features[i] - reflectedFlags;
        }

        var flipped = comparison > 0;
        Func<int, int> toWorld = flipped ? Reflect : index => index;
        var grid = new RouteGrid
        {
            Width = width,
            Size = size,
            Flipped = flipped,
            ToWorld = toWorld,
            Tied = comparison == 0,
            Eligible = new byte[size],
            Open = new byte[size],
            OwnedBlock = new byte[size],
            Fronts = [[], []],
            Ends = [[], []],
            HeadquartersOutputs = inputs.HasHeadquartersRoutes ? [[], []] : null,
            HeadquartersApproaches = inputs.HasHeadquartersRoutes ? [[], []] : null,
        };

        for (var i = 0; i < size; i++)
        {
            var world = toWorld(i);
            grid.Eligible[i] = eligible[world];
            grid.Open[i] = open[world];
            grid.OwnedBlock[i] = ownedBlock[world];
            for (var side = 0; side < 2; side++)
            {
                var worldSide = flipped ? 1 - side : side;
                var flags = features[world] >> worldSide;
                if ((flags & FeatureFrontage) != 0) grid.Fronts[side].Add(i);
                if ((flags & FeatureEndpoint) != 0) grid.Ends[side].Add(i);
                if ((flags & FeatureOutput) != 0) grid.HeadquartersOutputs?[side].Add(i);
                if ((flags & FeatureApproach) != 0) grid.HeadquartersApproaches?[side].Add(i);
            }
        }

        return new RouteGridResult.Ok(grid);
    }

    public static void ForEachNeighbor(RouteGrid grid, int i, Action<int> visit, int order = 0)
    {
        var width = grid.Width;
        var size = grid.Size;
        var x = i % width;
        var left = x > 0 ? i - 1 : -1;
        var right = x < width - 1 ? i + 1 : -1;
        var up = i >= width ? i - width : -1;
        var down = i + width < size ? i + width : -1;
        var first = (order & 1) != 0 ? right : left;
        var second = (order & 1) != 0 ? left : right;
        var third = (order & 2) != 0 ? down : up;
        var fourth = (order & 2) != 0 ? up : down;
        if (first >= 0) visit(first);
        if (second >= 0) visit(second);
        if (third >= 0) visit(third);
        if (fourth >= 0) visit(fourth);
    }

    private static int RegionCode(string region) => region switch
    {
        "owned-city" => 0,
        "city-gap" => 1,
        "central-neutral" => 2,
        "extra-neutral" => 3,
        "locked-city" => 4,
        _ => 0,
    };
}
