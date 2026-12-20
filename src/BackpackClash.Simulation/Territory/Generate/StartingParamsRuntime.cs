using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Territory.Generate;

public static class StartingParamsRuntime
{
    public static List<int> StartingSizes(StartingTerritoryConfig starting)
    {
        if (starting.TileRange is { } range)
        {
            var list = new List<int>();
            for (var n = range.Min; n <= range.Max; n++) list.Add(n);
            return list;
        }
        if (starting.TileCount is not null) return [starting.TileCount.Value];
        throw new InvalidOperationException("Starting territory needs tileCount or tileRange.");
    }

    public static List<int> FeasibleStartingSizes(
        StartingTerritoryConfig starting,
        TerritoryLimitsConfig limits,
        IReadOnlyList<string> buildableTerrains) =>
        StartingSizes(starting).Where(n => StartingSizeIssue(starting, limits, buildableTerrains, n) is null).ToList();

    public static List<(int W, int H)> StartingBoxes(
        StartingTerritoryConfig starting,
        TerritoryLimitsConfig limits,
        int count,
        int limit = int.MaxValue)
    {
        var shape = starting.Shape;
        var buildable = starting.Buildable;
        var rw = buildable.MinRectWidth;
        var rh = buildable.MinRectHeight;
        var boxes = new List<(int, int)>();
        var minThickness = (int)shape.MinThickness;
        for (var w = minThickness; w <= limits.MaxWidth; w++)
        {
            for (var h = minThickness; h <= limits.MaxHeight; h++)
            {
                var area = w * h;
                if (area < count) continue;
                if (count < shape.MinFillRatio * area || count > shape.MaxFillRatio * area) continue;
                if (Math.Max(w, h) > shape.MaxAspectRatio * Math.Min(w, h)) continue;
                if (!((w >= rw && h >= rh) || (w >= rh && h >= rw))) continue;
                boxes.Add((w, h));
                if (boxes.Count >= limit) return boxes;
            }
        }
        return boxes;
    }

    public static BuildableNeed StartingBuildableNeed(StartingTerritoryConfig starting, IReadOnlyList<string> terrains) =>
        new()
        {
            Terrains = terrains,
            MinTiles = Math.Max((int)starting.Buildable.MinTiles, starting.Buildable.MinRectWidth * starting.Buildable.MinRectHeight),
            MinFraction = starting.Buildable.MinFraction,
        };

    public static bool StartingIsConstrained(StartingTerritoryConfig starting) =>
        starting.Terrain.Composition is not null || starting.Buildable.MinFraction is not null;

    public static string? StartingSizeIssue(
        StartingTerritoryConfig starting,
        TerritoryLimitsConfig limits,
        IReadOnlyList<string> buildableTerrains,
        int n)
    {
        var buildable = starting.Buildable;
        var shape = starting.Shape;
        var rw = buildable.MinRectWidth;
        var rh = buildable.MinRectHeight;
        var hasRange = starting.TileRange is not null;
        var label = hasRange ? $"A starting territory of {n} tiles" : $"tileCount {n}";
        if (n > limits.MaxWidth * limits.MaxHeight)
            return $"{label} exceeds the {limits.MaxWidth}x{limits.MaxHeight} limits ({limits.MaxWidth * limits.MaxHeight} tiles).";
        if (buildable.MinTiles > n)
            return $"buildable.minTiles {buildable.MinTiles} exceeds {(hasRange ? $"the {n}-tile territory" : $"tileCount {n}")}.";
        if (rw * rh > n)
            return $"A {rw}x{rh} buildable rectangle needs more than {(hasRange ? $"the {n}-tile territory" : $"tileCount {n}")} tiles.";
        if (StartingBoxes(starting, limits, n, 1).Count == 0)
            return $"No bounding box within {limits.MaxWidth}x{limits.MaxHeight} fits {n} tiles with fill ratio {shape.MinFillRatio}..{shape.MaxFillRatio}, aspect ratio at most {shape.MaxAspectRatio}, thickness at least {shape.MinThickness} and room for a {rw}x{rh} buildable rectangle.";
        if (StartingIsConstrained(starting))
        {
            var need = StartingBuildableNeed(starting, buildableTerrains);
            var solved = CompositionSolverRegions.SolveCounts(
                CompositionSolverRegions.BuildCountConstraints(n, starting.Terrain, need),
                CompositionSolverRegions.ExpectedCounts(starting.Terrain, n));
            if (!solved.Ok && solved.Proven)
                return $"{(hasRange ? $"{n} tiles" : $"tileCount {n}")}: {solved.Reason}.";
        }
        return null;
    }
}