namespace BackpackClash.Simulation.Battlefield.Navigation;

public sealed class GridNeighborhood
{
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required int Size { get; init; }
    public required int[] Neighbors { get; init; }
}

public static class NavigationGrid
{
    public static GridNeighborhood Create(int width, int height)
    {
        var size = width * height;
        var neighbors = new int[4 * size];
        Array.Fill(neighbors, -1);
        for (var row = 0; row < height; row++)
        {
            for (var col = 0; col < width; col++)
            {
                var index = row * width + col;
                var b = index * 4;
                if (col + 1 < width) neighbors[b] = index + 1;
                if (col > 0) neighbors[b + 1] = index - 1;
                if (row + 1 < height) neighbors[b + 2] = index + width;
                if (row > 0) neighbors[b + 3] = index - width;
            }
        }

        return new GridNeighborhood { Width = width, Height = height, Size = size, Neighbors = neighbors };
    }

    public static void ForEachOpenNeighbor(GridNeighborhood grid, int index, byte[] open, Action<int> visit)
    {
        var b = index * 4;
        for (var slot = 0; slot < 4; slot++)
        {
            var neighbor = grid.Neighbors[b + slot];
            if (neighbor >= 0 && open[neighbor] != 0) visit(neighbor);
        }
    }

    /// <summary>Shortest cardinal distance to any open goal. Unreachable cells stay at -1.</summary>
    internal static int[] Distances(GridNeighborhood grid, byte[] open, byte[] goals)
    {
        var distance = new int[grid.Size];
        Array.Fill(distance, -1);
        var queue = new int[grid.Size];
        int length = 0;
        for (int i = 0; i < grid.Size; i++)
        {
            if (open[i] == 0 || goals[i] == 0) continue;
            distance[i] = 0;
            queue[length++] = i;
        }
        for (int head = 0; head < length; head++)
        {
            int cell = queue[head];
            foreach (int next in grid.Neighbors.AsSpan(cell * 4, 4))
            {
                if (next < 0 || open[next] == 0 || distance[next] >= 0) continue;
                distance[next] = distance[cell] + 1;
                queue[length++] = next;
            }
        }
        return distance;
    }

    public static void FloodOpen(GridNeighborhood grid, byte[] open, IReadOnlyList<int> seeds, byte[] mark)
    {
        var queue = new int[grid.Size];
        var length = 0;
        foreach (var index in seeds)
        {
            if (open[index] == 0 || mark[index] != 0) continue;
            mark[index] = 1;
            queue[length++] = index;
        }

        for (var head = 0; head < length; head++)
        {
            var index = queue[head];
            ForEachOpenNeighbor(grid, index, open, neighbor =>
            {
                if (mark[neighbor] != 0) return;
                mark[neighbor] = 1;
                queue[length++] = neighbor;
            });
        }
    }

    public static List<int> CollectEdgeSeeds(GridNeighborhood grid, byte[] open, string edge)
    {
        var seeds = new List<int>();
        if (edge == "west")
        {
            for (var row = 0; row < grid.Height; row++)
            {
                var index = row * grid.Width;
                if (open[index] != 0) seeds.Add(index);
            }
        }
        else if (edge == "east")
        {
            for (var row = 0; row < grid.Height; row++)
            {
                var index = row * grid.Width + (grid.Width - 1);
                if (open[index] != 0) seeds.Add(index);
            }
        }
        else if (edge == "north")
        {
            for (var col = 0; col < grid.Width; col++)
            {
                if (open[col] != 0) seeds.Add(col);
            }
        }
        else
        {
            for (var col = 0; col < grid.Width; col++)
            {
                var index = (grid.Height - 1) * grid.Width + col;
                if (open[index] != 0) seeds.Add(index);
            }
        }

        return seeds;
    }
}
