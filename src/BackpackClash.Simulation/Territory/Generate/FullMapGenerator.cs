using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;

namespace BackpackClash.Simulation.Territory.Generate;

using Coord = Territory.Coord;

public sealed record FullMapGenerationResult(TerritoryState Territory, int Attempts);

public static class FullMapGenerator
{
    private static readonly Coord[] MapDirections =
    [
        new(-1, 0), new(1, 0), new(0, -1), new(0, 1),
    ];

    /// <summary>Derived stream used when a full procedural run starts (see <c>startingTerritory</c> in TypeScript).</summary>
    public static string StartingTerritoryStream(string runSeed) =>
        Mulberry32Rng.DeriveSeed(runSeed, "territory:start");

    /// <summary>Terrain fixture export: RNG is the run seed string directly.</summary>
    public static FullMapGenerationResult GenerateForRunSeed(
        FullMapTerritoryConfig config,
        StartingTerritoryConfig starting,
        IReadOnlyList<string> buildableTerrains,
        TerritoryLimitsConfig limits,
        string runSeed) =>
        GenerateFullMap(new Mulberry32Rng(runSeed), config, starting, buildableTerrains, limits, runSeed);

    /// <summary>Land/run fixture export and live run start: derived <c>territory:start</c> stream, original run seed on the map.</summary>
    public static FullMapGenerationResult GenerateForRunStart(
        FullMapTerritoryConfig config,
        StartingTerritoryConfig starting,
        IReadOnlyList<string> buildableTerrains,
        TerritoryLimitsConfig limits,
        string runSeed) =>
        GenerateFullMap(
            new Mulberry32Rng(StartingTerritoryStream(runSeed)),
            config,
            starting,
            buildableTerrains,
            limits,
            runSeed);

    public static FullMapGenerationResult GenerateFullMap(
        Mulberry32Rng rng,
        FullMapTerritoryConfig config,
        StartingTerritoryConfig starting,
        IReadOnlyList<string> buildableTerrains,
        TerritoryLimitsConfig limits,
        string? seed = null)
    {
        seed ??= rng.Seed;
        var startLimits = new TerritoryLimitsConfig(config.Width, config.Height, limits.MinAttachmentTiles);
        var sizes = StartingParamsRuntime.FeasibleStartingSizes(starting, startLimits, buildableTerrains);
        if (sizes.Count == 0)
            throw new TerritoryGenerationException(TerritoryGenerationErrorCode.InvalidParams,
                "The map must fit a starting territory and leave purchasable land.");

        for (var attempt = 1; attempt <= config.MaxAttempts; attempt++)
        {
            var stream = rng.Derive($"{config.Version}:{attempt}");
            var shape = StartingShape(stream.Derive("shape"), config, starting, startLimits, sizes);
            if (shape is null) continue;
            var land = PaintRegion(stream.Derive("land"), config.Width, config.Height, config.Land, shape.Reserved,
                starting.Buildable, buildableTerrains);
            if (land is null || !ViableStart(shape.Cells, land, config.Width, starting, buildableTerrains))
                continue;
            var neutral = PaintRegion(stream.Derive("neutral"), config.NeutralWidth, config.Height, config.Neutral);
            if (neutral is null) continue;
            var terrain = new System.Text.StringBuilder();
            for (var y = 0; y < config.Height; y++)
            {
                terrain.Append(EncodingLand(land, y * config.Width, config.Width));
                terrain.Append(EncodingLand(neutral, y * config.NeutralWidth, config.NeutralWidth));
            }
            if (!ViableGeography(terrain.ToString(), config.Width + config.NeutralWidth, config.Height))
                continue;
            var owned = Enumerable.Repeat('0', config.Width * config.Height).ToArray();
            foreach (var cell in shape.Cells)
                owned[cell.Y * config.Width + cell.X] = '1';
            var map = new FullMap(
                config.Version,
                seed,
                config.Width,
                config.Height,
                config.NeutralWidth,
                terrain.ToString(),
                string.Concat(owned),
                0);
            return new FullMapGenerationResult(
                new TerritoryState(shape.Cells.Count, System.Collections.Immutable.ImmutableArray<Parcel>.Empty, map),
                attempt);
        }

        throw new TerritoryGenerationException(TerritoryGenerationErrorCode.AttemptsExhausted,
            $"No viable complete map after {config.MaxAttempts} attempts.");
    }

    private static string EncodingLand(byte[] land, int offset, int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++)
            chars[i] = (char)('0' + land[offset + i]);
        return new string(chars);
    }

    private static bool GroupAllows(GroupSizeRange? range, int count) =>
        count == 0 || (range is not null && Math.Ceiling(count / (double)range.Max) * range.Min <= count);

    private static List<int> Neighbors(int width, int height, int index)
    {
        var x = index % width;
        var y = index / width;
        var list = new List<int>();
        foreach (var step in MapDirections)
        {
            var nx = x + step.X;
            var ny = y + step.Y;
            if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
            list.Add(ny * width + nx);
        }
        return list;
    }

    private static byte[]? PaintRegion(
        Mulberry32Rng rng,
        int width,
        int height,
        MapClusterTerrainRegion region,
        IReadOnlyList<int> reserved = null!,
        StartingBuildableConfig? buildable = null,
        IReadOnlyList<string>? buildableTerrains = null)
    {
        reserved ??= [];
        BuildableNeed? need = null;
        if (buildable is not null && buildableTerrains is not null)
        {
            need = new BuildableNeed
            {
                Terrains = buildableTerrains,
                MinTiles = Math.Max((int)buildable.MinTiles, buildable.MinRectWidth * buildable.MinRectHeight),
                MinFraction = buildable.MinFraction,
            };
        }
        var bounds = CompositionSolverRegions.BuildCountConstraints(width * height, region, need);
        bounds.Lo[0] = Math.Max(bounds.Lo[0], reserved.Count);
        var target = CompositionSolverRegions.SampleTargetCounts(rng, region, bounds.Total);
        var solved = CompositionSolverRegions.SolveCounts(bounds, target.Select(t => (double)t).ToArray(),
            (i, n) => i == 0 || GroupAllows(
                region.Groups.TryGetValue(TerrainKinds.All[i], out var r) ? r : null, n));
        if (!solved.Ok || solved.Counts is null) return null;
        var result = new byte[bounds.Total];
        var cells = Enumerable.Range(0, bounds.Total).ToList();
        var adjacency = cells.Select(index => Neighbors(width, height, index)).ToArray();
        var reserve = new HashSet<int>(reserved);
        var groups = new List<(int Kind, int Size)>();
        for (var kind = 0; kind < TerrainKinds.All.Count; kind++)
        {
            var count = solved.Counts[kind];
            if (kind == 0 || count == 0) continue;
            if (!region.Groups.TryGetValue(TerrainKinds.All[kind], out var range))
                return null;
            var left = count;
            while (left > 0)
            {
                var sizes = Enumerable.Range(range.Min, Math.Min(left, range.Max) - range.Min + 1)
                    .Where(size => GroupAllows(range, left - size))
                    .ToList();
                var size = sizes[TerrainGenerationRandom.RandomInt(rng, sizes.Count)];
                groups.Add((kind, size));
                left -= size;
            }
        }
        TerrainGenerationRandom.Shuffle(rng, groups);
        var sortedGroups = groups
            .Select((g, index) => (g, index))
            .OrderByDescending(t => t.g.Size)
            .ThenBy(t => t.index)
            .Select(t => t.g)
            .ToList();
        foreach (var (kind, size) in sortedGroups)
        {
            bool Allowed(int i) => result[i] == 0 && !reserve.Contains(i)
                                 && adjacency[i].All(j => result[j] != kind);
            TerrainGenerationRandom.Shuffle(rng, cells);
            var grown = false;
            foreach (var start in cells)
            {
                if (!Allowed(start)) continue;
                var frontier = new List<int>();
                var claimed = new List<int>();
                void Claim(int i)
                {
                    result[i] = 255;
                    claimed.Add(i);
                    foreach (var j in adjacency[i])
                        if (Allowed(j))
                            frontier.Add(j);
                }
                Claim(start);
                ClusterGrower.GrowCluster(rng, size, frontier, Allowed, Claim);
                grown = claimed.Count == size;
                foreach (var i in claimed)
                    result[i] = (byte)(grown ? kind : 0);
                if (grown) break;
            }
            if (!grown) return null;
        }
        return result;
    }

    private sealed record StartingShapeResult(List<Coord> Cells, List<int> Reserved);

    private static StartingShapeResult? StartingShape(
        Mulberry32Rng rng,
        FullMapTerritoryConfig config,
        StartingTerritoryConfig starting,
        TerritoryLimitsConfig limits,
        IReadOnlyList<int> sizes)
    {
        var count = sizes[TerrainGenerationRandom.RandomInt(rng, sizes.Count)];
        var boxes = StartingParamsRuntime.StartingBoxes(starting, limits, count);
        var (w, h) = boxes[TerrainGenerationRandom.RandomInt(rng, boxes.Count)];
        var carved = CarveBox.Carve(rng, w, h, w * h - count, (int)starting.Shape.MinThickness);
        if (carved is null) return null;
        var cells = TerritoryGeometry.NormalizeShape(carved)
            .Select(c => new Coord(c.X, c.Y + (config.Height - h) / 2))
            .ToList();
        var grid = TerritoryRasterGrid.Rasterize(cells);
        if (grid is null) return null;
        var minRectWidth = starting.Buildable.MinRectWidth;
        var minRectHeight = starting.Buildable.MinRectHeight;
        var spots = TerritoryRasterGrid.RectanglePositions(grid, minRectWidth, minRectHeight)
            .Select(cell => (cell, W: minRectWidth, H: minRectHeight))
            .ToList();
        if (minRectWidth != minRectHeight)
        {
            spots.AddRange(TerritoryRasterGrid.RectanglePositions(grid, minRectHeight, minRectWidth)
                .Select(cell => (cell, W: minRectHeight, H: minRectWidth)));
        }
        if (spots.Count == 0) return null;
        static int Score((Coord cell, int W, int H) spot, TerritoryRaster grid)
        {
            var (cell, w, h) = spot;
            return (2 * (cell.X - grid.X) + w - grid.W) * (2 * (cell.X - grid.X) + w - grid.W)
                   + (2 * (cell.Y - grid.Y) + h - grid.H) * (2 * (cell.Y - grid.Y) + h - grid.H);
        }
        var spot = spots.OrderBy(s => Score(s, grid)).First();
        var reserved = new List<int>();
        for (var i = 0; i < spot.W * spot.H; i++)
            reserved.Add((spot.cell.Y + i / spot.W) * config.Width + spot.cell.X + i % spot.W);
        return new StartingShapeResult(cells, reserved);
    }

    private static bool ViableStart(
        IReadOnlyList<Coord> cells,
        byte[] land,
        int width,
        StartingTerritoryConfig starting,
        IReadOnlyList<string> buildableTerrains)
    {
        var tiles = cells.Select(cell =>
        {
            var kind = TerrainKinds.All[land[cell.Y * width + cell.X]];
            return new ParcelTerrainTile(cell.X, cell.Y, kind);
        }).ToList();
        var need = StartingParamsRuntime.StartingBuildableNeed(starting, buildableTerrains);
        var counts = CompositionSolverRegions.BuildCountConstraints(tiles.Count, starting.Terrain, need);
        if (CompositionSolverRegions.CompositionViolations(tiles, counts).Count > 0)
            return false;
        var acceptance = starting.Acceptance;
        if (acceptance?.MaxTerrainFraction is not null)
        {
            foreach (var (kind, limit) in acceptance.MaxTerrainFraction)
            {
                if (tiles.Count(t => t.Terrain == kind) / (double)tiles.Count > limit)
                    return false;
            }
        }
        if (acceptance?.MinFrontierTiles is not null)
        {
            var grid = TerritoryRasterGrid.Rasterize(cells)!;
            var frontier = cells.Where(cell => MapDirections.Any(step =>
            {
                var lx = cell.X - grid.X + step.X;
                var ly = cell.Y - grid.Y + step.Y;
                if (lx < 0 || ly < 0 || lx >= grid.W || ly >= grid.H) return true;
                return grid.Cells[ly * grid.W + lx] == 0;
            })).ToList();
            if (frontier.Count < acceptance.MinFrontierTiles.Value) return false;
        }
        var minBuildable = Math.Max((int)starting.Buildable.MinTiles,
            acceptance?.MinBuildableFraction is { } frac
                ? CompositionSolver.MinCount(frac, tiles.Count)
                : 0);
        var spec = new ConstructionSpec
        {
            Terrains = buildableTerrains,
            MinTiles = minBuildable,
            MinFraction = starting.Buildable.MinFraction,
            Rects = [(starting.Buildable.MinRectWidth, starting.Buildable.MinRectHeight)],
        };
        if (ConstructionVerify.ConstructionProblems(tiles, spec).Count > 0) return false;
        if (acceptance?.MinLargestBuildableRectArea is { } minArea
            && LargestBuildableArea(tiles, buildableTerrains) < minArea)
            return false;
        return true;
    }

    private static int LargestBuildableArea(IReadOnlyList<ParcelTerrainTile> tiles, IReadOnlyList<string> buildableTerrains)
    {
        var kinds = new HashSet<string>(buildableTerrains);
        var grid = TerritoryRasterGrid.RasterizeTiles(tiles, t => kinds.Contains(t.Terrain));
        var rect = grid is null ? null : TerritoryRasterGrid.LargestRectangle(grid);
        return rect is { } r ? r.W * r.H : 0;
    }

    private static bool ViableGeography(string terrain, int width, int height)
    {
        var open = new List<Coord>();
        var seam = 0;
        for (var i = 0; i < terrain.Length; i++)
        {
            if (terrain[i] is '2' or '3') continue;
            var x = i % width;
            open.Add(new Coord(x, i / width));
            if (x == width - 1) seam++;
        }
        return seam > height / 2 && TerritoryGeometry.IsOrthogonallyConnected(open);
    }
}