using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Terrain;

namespace BackpackClash.Simulation.Battlefield.Navigation;

public static class NavigationMaskGenerator
{
    public static byte[] ForwardAdvanceReachable(GridNeighborhood grid, byte[] traversable, BattleSide side)
    {
        var width = grid.Width;
        var reachable = new byte[grid.Size];
        var queue = new int[grid.Size];
        var length = 0;
        var forwardEdge = side == BattleSide.Player ? width - 1 : 0;
        var forwardDelta = side == BattleSide.Player ? 1 : -1;
        for (var row = 0; row < grid.Height; row++)
        {
            var index = row * width + forwardEdge;
            if (traversable[index] != 0)
            {
                reachable[index] = 1;
                queue[length++] = index;
            }
        }

        for (var head = 0; head < length; head++)
        {
            var index = queue[head];
            var col = index % width;
            var row = index / width;
            var up = row > 0 ? index - width : -1;
            var down = row + 1 < grid.Height ? index + width : -1;
            var backCol = col - forwardDelta;
            var fromForward = backCol >= 0 && backCol < width ? index - forwardDelta : -1;
            foreach (var neighbor in new[] { up, down, fromForward })
            {
                if (neighbor < 0 || traversable[neighbor] == 0 || reachable[neighbor] != 0) continue;
                reachable[neighbor] = 1;
                queue[length++] = neighbor;
            }
        }

        return reachable;
    }

    public static NavigationMaskLayers Generate(
        AssembledBattlefield battlefield,
        TerrainTableRuntime table,
        IReadOnlyList<NavigationBuilding> buildings,
        int revision = 0,
        IReadOnlyList<int>? spawnIndices = null)
    {
        spawnIndices ??= [];
        var width = battlefield.Width;
        var height = battlefield.Height;
        var grid = NavigationGrid.Create(width, height);
        var size = grid.Size;
        var physicalOpen = BuildPhysicalOpen(battlefield, table, size);
        var physicalBlocked = new byte[size];
        for (var index = 0; index < size; index++)
            physicalBlocked[index] = (byte)(physicalOpen[index] == 0 ? 1 : 0);

        var general = BuildGeneralMask(grid, physicalOpen);
        var friendly = new[] { new byte[size], new byte[size] };
        PaintFriendlyBuildings(friendly[0], buildings, BattleSide.Player, size);
        PaintFriendlyBuildings(friendly[1], buildings, BattleSide.Enemy, size);

        var sides = new SideNavigationLayer[2];
        var diagnosticsBySide = new SideNavigationDiagnostics[2];
        for (var side = 0; side < 2; side++)
        {
            var built = BuildSideLayer(grid, general.Navigable, friendly[side], (BattleSide)side, spawnIndices);
            sides[side] = built.Layer;
            diagnosticsBySide[side] = built.Diagnostics;
        }

        var generalStrategicExclusionCount = 0;
        for (var index = 0; index < size; index++)
            if (general.StrategicExclusion[index] != 0) generalStrategicExclusionCount++;

        return new NavigationMaskLayers
        {
            Revision = revision,
            Width = width,
            Height = height,
            PhysicalBlocked = physicalBlocked,
            Enclosed = general.Enclosed,
            GeneralStrategicExclusion = general.StrategicExclusion,
            GeneralNavigable = general.Navigable,
            Sides = sides,
            Diagnostics = new NavigationDiagnostics(
                diagnosticsBySide,
                generalStrategicExclusionCount,
                general.EnclosedCount),
        };
    }

    public static byte[] OrdinaryAdvancePermitted(NavigationMaskLayers masks, BattleSide side) =>
        masks.Sides[(int)side].AdvancePermitted;

    private static byte[] BuildPhysicalOpen(AssembledBattlefield battlefield, TerrainTableRuntime table, int size)
    {
        var open = new byte[size];
        for (var index = 0; index < size; index++)
        {
            var terrain = battlefield.TerrainAtIndex(index);
            if (terrain is not null && !TerrainMovement.BlocksMovement(table, terrain)) open[index] = 1;
        }
        return open;
    }

    private static (byte[] Navigable, byte[] StrategicExclusion, byte[] Enclosed, int EnclosedCount) BuildGeneralMask(
        GridNeighborhood grid,
        byte[] physicalOpen)
    {
        var enclosed = new byte[grid.Size];
        var borderSeeds = new List<int>();
        borderSeeds.AddRange(NavigationGrid.CollectEdgeSeeds(grid, physicalOpen, "west"));
        borderSeeds.AddRange(NavigationGrid.CollectEdgeSeeds(grid, physicalOpen, "east"));
        borderSeeds.AddRange(NavigationGrid.CollectEdgeSeeds(grid, physicalOpen, "north"));
        borderSeeds.AddRange(NavigationGrid.CollectEdgeSeeds(grid, physicalOpen, "south"));
        var exterior = new byte[grid.Size];
        NavigationGrid.FloodOpen(grid, physicalOpen, borderSeeds, exterior);
        var enclosedCount = 0;
        var terrainExterior = new byte[grid.Size];
        for (var index = 0; index < grid.Size; index++)
        {
            if (physicalOpen[index] != 0 && exterior[index] == 0)
            {
                enclosed[index] = 1;
                enclosedCount++;
            }
            else if (physicalOpen[index] != 0)
            {
                terrainExterior[index] = 1;
            }
        }

        var playerAdvance = ForwardAdvanceReachable(grid, terrainExterior, BattleSide.Player);
        var enemyAdvance = ForwardAdvanceReachable(grid, terrainExterior, BattleSide.Enemy);
        var navigable = new byte[grid.Size];
        var strategicExclusion = new byte[grid.Size];
        for (var index = 0; index < grid.Size; index++)
        {
            if (physicalOpen[index] == 0) continue;
            if (enclosed[index] != 0)
            {
                strategicExclusion[index] = 1;
                continue;
            }

            if (playerAdvance[index] != 0 || enemyAdvance[index] != 0) navigable[index] = 1;
            else strategicExclusion[index] = 1;
        }

        return (navigable, strategicExclusion, enclosed, enclosedCount);
    }

    private static void PaintFriendlyBuildings(
        byte[] friendlyBlock,
        IReadOnlyList<NavigationBuilding> buildings,
        BattleSide side,
        int size)
    {
        Array.Clear(friendlyBlock);
        foreach (var building in buildings)
        {
            if (!building.Alive || building.Side != side) continue;
            foreach (var index in building.Cells)
            {
                if (index < 0 || index >= size)
                    throw new ArgumentOutOfRangeException(nameof(buildings), $"Invalid building footprint index {index}.");
                friendlyBlock[index] = 1;
            }
        }
    }

    private static (short[] Up, short[] Down) ComputeOpeningDistances(
        GridNeighborhood grid,
        byte[] sideNavigable,
        byte[] advance,
        BattleSide side)
    {
        var width = grid.Width;
        var height = grid.Height;
        var up = new short[grid.Size];
        var down = new short[grid.Size];
        Array.Fill(up, NavigationConstants.NoOpeningDistance);
        Array.Fill(down, NavigationConstants.NoOpeningDistance);
        var forwardDelta = side == BattleSide.Player ? 1 : -1;

        bool IsOpening(int index)
        {
            if (advance[index] == 0) return false;
            var col = index % width;
            var forwardCol = col + forwardDelta;
            if (forwardCol < 0 || forwardCol >= width) return true;
            var forwardIndex = (index / width) * width + forwardCol;
            return advance[forwardIndex] != 0;
        }

        for (var col = 0; col < width; col++)
        {
            for (var row = 0; row < height; row++)
            {
                var index = row * width + col;
                if (sideNavigable[index] == 0) continue;
                var seen = NavigationConstants.NoOpeningDistance;
                for (int probe = row - 1, distance = 1; probe >= 0; probe--, distance++)
                {
                    var target = probe * width + col;
                    if (sideNavigable[target] == 0) break;
                    if (IsOpening(target)) { seen = (short)distance; break; }
                }
                up[index] = seen;
                seen = NavigationConstants.NoOpeningDistance;
                for (int probe = row + 1, distance = 1; probe < height; probe++, distance++)
                {
                    var target = probe * width + col;
                    if (sideNavigable[target] == 0) break;
                    if (IsOpening(target)) { seen = (short)distance; break; }
                }
                down[index] = seen;
            }
        }

        return (up, down);
    }

    private static (SideNavigationLayer Layer, SideNavigationDiagnostics Diagnostics) BuildSideLayer(
        GridNeighborhood grid,
        byte[] generalNavigable,
        byte[] friendlyBlock,
        BattleSide side,
        IReadOnlyList<int> spawnIndices)
    {
        var width = grid.Width;
        var height = grid.Height;
        var navigable = new byte[grid.Size];
        var friendlyBuildingBlocked = new byte[grid.Size];
        for (var index = 0; index < grid.Size; index++)
        {
            if (generalNavigable[index] != 0 && friendlyBlock[index] != 0)
                friendlyBuildingBlocked[index] = 1;
            else if (generalNavigable[index] != 0)
                navigable[index] = 1;
        }

        var advancePermitted = ForwardAdvanceReachable(grid, navigable, side);
        var directionalExclusion = new byte[grid.Size];
        for (var index = 0; index < grid.Size; index++)
            directionalExclusion[index] = (byte)(navigable[index] != 0 && advancePermitted[index] == 0 ? 1 : 0);
        var openings = ComputeOpeningDistances(grid, navigable, advancePermitted, side);

        var startEdge = side == BattleSide.Player ? 0 : width - 1;
        var forwardEdge = side == BattleSide.Player ? width - 1 : 0;
        var startEdgeNavigable = 0;
        var forwardFrontierReachable = 0;
        var directionalExclusionCount = 0;
        var friendlyBuildingBlockedCount = 0;
        var spawnExcludedCount = 0;
        for (var row = 0; row < height; row++)
        {
            var start = row * width + startEdge;
            var frontier = row * width + forwardEdge;
            if (navigable[start] != 0) startEdgeNavigable++;
            if (navigable[frontier] != 0 && advancePermitted[frontier] != 0) forwardFrontierReachable++;
        }

        for (var index = 0; index < grid.Size; index++)
        {
            if (directionalExclusion[index] != 0) directionalExclusionCount++;
            if (friendlyBuildingBlocked[index] != 0) friendlyBuildingBlockedCount++;
        }

        foreach (var index in spawnIndices)
            if (index < 0 || index >= advancePermitted.Length || advancePermitted[index] == 0) spawnExcludedCount++;

        var forwardRouteExists = false;
        for (var row = 0; row < height; row++)
        {
            var start = row * width + startEdge;
            if (navigable[start] != 0 && advancePermitted[start] != 0)
            {
                forwardRouteExists = true;
                break;
            }
        }

        return (
            new SideNavigationLayer
            {
                Navigable = navigable,
                FriendlyBuildingBlocked = friendlyBuildingBlocked,
                DirectionalExclusion = directionalExclusion,
                AdvancePermitted = advancePermitted,
                OpeningDistanceUp = openings.Up,
                OpeningDistanceDown = openings.Down,
            },
            new SideNavigationDiagnostics(
                forwardRouteExists,
                startEdgeNavigable,
                forwardFrontierReachable,
                directionalExclusionCount,
                friendlyBuildingBlockedCount,
                spawnExcludedCount));
    }
}
