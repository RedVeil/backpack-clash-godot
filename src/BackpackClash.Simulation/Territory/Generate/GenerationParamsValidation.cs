using System.Text.Json;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Territory.Generate;

public static class GenerationParamsValidation
{
    private const int MaxAttemptBound = 10_000;
    public const int MaxTileRangeSpan = 512;

    private static readonly string[] ParcelShapeKinds = ["rectangle", "elongated", "lShaped", "stepped"];

    public static (bool Ok, string Code, string Message) ValidateStartingParams(
        JsonElement raw, TerritoryLimits limits, IReadOnlyList<string> buildableTerrains)
    {
        if (raw.ValueKind != JsonValueKind.Object)
            return Fail("invalid-params", "Starting territory parameters are required.");
        var limitsCheck = TerritoryLimitsValidation.ValidateLimits(limits);
        if (!limitsCheck.Ok)
            return Fail("invalid-params", $"limits: {limitsCheck.Message}");
        var maxWidth = limits.MaxWidth;
        var maxHeight = limits.MaxHeight;

        int? tileCount = null;
        int? rangeMin = null;
        int? rangeMax = null;
        if (raw.TryGetProperty("tileRange", out var rangeEl) && rangeEl.ValueKind == JsonValueKind.Object)
        {
            if (raw.TryGetProperty("tileCount", out _))
                return Fail("invalid-params", "Give tileCount or tileRange, not both.");
            if (!rangeEl.TryGetProperty("min", out var minEl) || !minEl.TryGetInt32(out var rmin)
                || !rangeEl.TryGetProperty("max", out var maxEl) || !maxEl.TryGetInt32(out var rmax)
                || rmin < 1 || rmax < 1 || rmax > TerrainKinds.MaxTerritoryDimension * TerrainKinds.MaxTerritoryDimension
                || rmin > rmax)
                return Fail("invalid-params", "tileRange needs integers min and max of at least 1 with min at most max.");
            if (rmax - rmin + 1 > MaxTileRangeSpan)
                return Fail("invalid-params", $"tileRange spans {rmax - rmin + 1} sizes; at most {MaxTileRangeSpan} are allowed.");
            if (rmin > maxWidth * maxHeight)
                return Fail("unsatisfiable",
                    $"tileRange {rmin}..{rmax} lies above the {maxWidth}x{maxHeight} limits ({maxWidth * maxHeight} tiles).");
            rangeMin = rmin;
            rangeMax = rmax;
        }
        else
        {
            if (!raw.TryGetProperty("tileCount", out var tc) || !tc.TryGetInt32(out var n) || n < 1)
                return Fail("invalid-params", "tileCount must be a positive integer (or give tileRange).");
            if (n > maxWidth * maxHeight)
                return Fail("unsatisfiable",
                    $"tileCount {n} exceeds the {maxWidth}x{maxHeight} limits ({maxWidth * maxHeight} tiles).");
            tileCount = n;
        }

        if (raw.TryGetProperty("maxAttempts", out var ma) && (!ma.TryGetInt32(out var mav) || mav < 1 || mav > MaxAttemptBound))
            return Fail("invalid-params", $"maxAttempts must be an integer from 1 to {MaxAttemptBound}.");

        if (!raw.TryGetProperty("shape", out var shape) || shape.ValueKind != JsonValueKind.Object)
            return Fail("invalid-params", "shape is required.");
        if (!shape.TryGetProperty("minFillRatio", out var mfr) || !mfr.TryGetDouble(out var minFill)
            || !shape.TryGetProperty("maxFillRatio", out var maxfr) || !maxfr.TryGetDouble(out var maxFill)
            || minFill <= 0 || minFill > 1 || maxFill <= 0 || maxFill > 1 || minFill > maxFill)
            return Fail("invalid-params", "shape.minFillRatio and shape.maxFillRatio must be in (0, 1] with min at most max.");
        if (!shape.TryGetProperty("maxAspectRatio", out var mar) || !mar.TryGetDouble(out var maxAspect) || maxAspect < 1)
            return Fail("invalid-params", "shape.maxAspectRatio must be a finite number of at least 1.");
        if (!shape.TryGetProperty("minThickness", out var mt) || !mt.TryGetInt32(out var minThickness)
            || minThickness < 1 || minThickness > TerrainKinds.MaxTerritoryDimension)
            return Fail("invalid-params",
                $"shape.minThickness must be an integer from 1 to {TerrainKinds.MaxTerritoryDimension}.");

        if (!raw.TryGetProperty("buildable", out var buildable) || buildable.ValueKind != JsonValueKind.Object)
            return Fail("invalid-params", "buildable is required.");
        if (!ValidateBuildableTerrains(buildable, buildableTerrains, out var btErr))
            return Fail("invalid-params", btErr!);
        if (!buildable.TryGetProperty("minTiles", out var minTilesEl) || !minTilesEl.TryGetInt32(out var minTiles) || minTiles < 0)
            return Fail("invalid-params", "buildable.minTiles must be an integer of at least 0.");
        if (!buildable.TryGetProperty("minRectWidth", out var mrw) || !mrw.TryGetInt32(out var rw) || rw < 1
            || !buildable.TryGetProperty("minRectHeight", out var mrh) || !mrh.TryGetInt32(out var rh) || rh < 1)
            return Fail("invalid-params", "buildable.minRectWidth and buildable.minRectHeight must be integers of at least 1.");
        if (buildable.TryGetProperty("minFraction", out var mbf) && (!mbf.TryGetDouble(out var mbfv) || mbfv is < 0 or > 1))
            return Fail("invalid-params", "buildable.minFraction must be a number from 0 to 1.");

        if (!raw.TryGetProperty("terrain", out var terrain))
            return Fail("invalid-params", "terrain is required.");
        var terrainIssue = TerrainParamsValidation.TerrainParamsIssue(terrain, "terrain");
        if (terrainIssue is not null) return Fail("invalid-params", terrainIssue);
        var acceptanceIssue = AcceptanceParamsIssue(raw);
        if (acceptanceIssue is not null) return Fail("invalid-params", acceptanceIssue);

        var fitsLimits = (rw <= maxWidth && rh <= maxHeight) || (rh <= maxWidth && rw <= maxHeight);
        if (!fitsLimits)
            return Fail("unsatisfiable", $"A {rw}x{rh} buildable rectangle does not fit within {maxWidth}x{maxHeight}.");
        if (!buildableTerrains.Any(t => Weight(terrain, t) > 0))
            return Fail("unsatisfiable", "No buildable terrain has a positive weight, so buildable space cannot be generated.");

        if (tileCount is not null)
        {
            var issue = StartingSizeIssue(raw, limits, buildableTerrains, tileCount.Value);
            return issue is not null ? Fail("unsatisfiable", issue) : Ok();
        }
        var feasible = FeasibleStartingSizes(raw, limits, buildableTerrains);
        if (feasible.Count == 0)
        {
            var first = StartingSizeIssue(raw, limits, buildableTerrains, rangeMin!.Value);
            return Fail("unsatisfiable",
                $"No tile count in {rangeMin}..{rangeMax} is feasible. Every size fails; the smallest says: {first}");
        }
        return Ok();
    }

    public static (bool Ok, string Code, string Message) ValidateParcelParams(JsonElement raw, IReadOnlyList<string> buildableTerrains)
    {
        if (raw.ValueKind != JsonValueKind.Object)
            return Fail("invalid-params", "Parcel parameters are required.");
        var cap = TerrainKinds.MaxTerritoryDimension * TerrainKinds.MaxTerritoryDimension;
        if (!raw.TryGetProperty("minTiles", out var minEl) || !minEl.TryGetInt32(out var minTiles) || minTiles < 1 || minTiles > cap
            || !raw.TryGetProperty("maxTiles", out var maxEl) || !maxEl.TryGetInt32(out var maxTiles) || maxTiles < 1
            || maxTiles > cap || minTiles > maxTiles)
            return Fail("invalid-params", $"minTiles and maxTiles must be integers from 1 to {cap} with min at most max.");
        if (!raw.TryGetProperty("maxWidth", out var mw) || !mw.TryGetInt32(out var maxWidth) || maxWidth < 1
            || maxWidth > TerrainKinds.MaxTerritoryDimension
            || !raw.TryGetProperty("maxHeight", out var mh) || !mh.TryGetInt32(out var maxHeight) || maxHeight < 1
            || maxHeight > TerrainKinds.MaxTerritoryDimension)
            return Fail("invalid-params",
                $"maxWidth and maxHeight must be integers from 1 to {TerrainKinds.MaxTerritoryDimension}.");

        if (!raw.TryGetProperty("shape", out var shape) || shape.ValueKind != JsonValueKind.Object
            || !shape.TryGetProperty("weights", out var weights) || weights.ValueKind != JsonValueKind.Object)
            return Fail("invalid-params", "shape.weights is required.");
        var positive = false;
        foreach (var prop in weights.EnumerateObject())
        {
            if (!ParcelShapeKinds.Contains(prop.Name))
                return Fail("invalid-params", $"shape.weights has unknown kind \"{prop.Name}\".");
            if (prop.Value.ValueKind == JsonValueKind.Undefined) continue;
            if (!prop.Value.TryGetDouble(out var v) || v is < 0 or > TerrainParamsValidation.MaxWeight)
                return Fail("invalid-params", $"shape.weights.{prop.Name} must be a number from 0 to {TerrainParamsValidation.MaxWeight}.");
            if (v > 0) positive = true;
        }
        if (!positive) return Fail("invalid-params", "shape.weights needs at least one positive weight.");

        if (!shape.TryGetProperty("compactMaxAspect", out var cma) || !cma.TryGetDouble(out var compactMax) || compactMax < 1)
            return Fail("invalid-params", "shape.compactMaxAspect must be a finite number of at least 1.");
        if (!shape.TryGetProperty("elongatedMinAspect", out var ema) || !ema.TryGetDouble(out var elongatedMin) || elongatedMin <= 1)
            return Fail("invalid-params", "shape.elongatedMinAspect must be a finite number greater than 1.");
        if (!shape.TryGetProperty("steppedMinFill", out var smf) || !smf.TryGetDouble(out var steppedMin)
            || steppedMin is < 0.5 or >= 1)
            return Fail("invalid-params", "shape.steppedMinFill must be a number from 0.5 up to, not including, 1.");

        if (!raw.TryGetProperty("terrain", out var terrain))
            return Fail("invalid-params", "terrain is required.");
        var terrainIssue = TerrainParamsValidation.TerrainParamsIssue(terrain, "terrain");
        if (terrainIssue is not null) return Fail("invalid-params", terrainIssue);

        var constraintIssue = ParcelConstraintIssue(raw, buildableTerrains);
        if (constraintIssue is not null) return Fail(constraintIssue.Value.Code, constraintIssue.Value.Message);

        var shapeParams = ToParcelShapeParams(raw, buildableTerrains, minTiles, maxTiles, maxWidth, maxHeight, compactMax, elongatedMin, steppedMin);
        foreach (var kind in ParcelShapeKinds)
        {
            if (WeightShape(weights, kind) > 0 && !ParcelShapes.ShapeKindFeasible(kind, shapeParams))
                return Fail("unsatisfiable",
                    $"Shape kind \"{kind}\" has a positive weight but no {kind} parcel has {minTiles}..{maxTiles} tiles within {maxWidth}x{maxHeight}. Lower its weight to 0 or relax the constraints.");
        }
        return Ok();
    }

    public static List<int> FeasibleStartingSizes(JsonElement raw, TerritoryLimits limits, IReadOnlyList<string> buildableTerrains) =>
        StartingSizes(raw).Where(n => StartingSizeIssue(raw, limits, buildableTerrains, n) is null).ToList();

    public static List<int> StartingSizes(JsonElement raw)
    {
        if (raw.TryGetProperty("tileRange", out var range) && range.ValueKind == JsonValueKind.Object
            && range.TryGetProperty("min", out var minEl) && minEl.TryGetInt32(out var rmin)
            && range.TryGetProperty("max", out var maxEl) && maxEl.TryGetInt32(out var rmax))
        {
            var list = new List<int>();
            for (var n = rmin; n <= rmax; n++) list.Add(n);
            return list;
        }
        return [raw.GetProperty("tileCount").GetInt32()];
    }

    public static List<(int w, int h)> StartingBoxes(JsonElement raw, TerritoryLimits limits, int count, int limit = int.MaxValue)
    {
        var shape = raw.GetProperty("shape");
        var buildable = raw.GetProperty("buildable");
        var rw = buildable.GetProperty("minRectWidth").GetInt32();
        var rh = buildable.GetProperty("minRectHeight").GetInt32();
        var minThickness = shape.GetProperty("minThickness").GetInt32();
        var minFill = shape.GetProperty("minFillRatio").GetDouble();
        var maxFill = shape.GetProperty("maxFillRatio").GetDouble();
        var maxAspect = shape.GetProperty("maxAspectRatio").GetDouble();
        var boxes = new List<(int, int)>();
        for (var w = minThickness; w <= limits.MaxWidth; w++)
        {
            for (var h = minThickness; h <= limits.MaxHeight; h++)
            {
                var area = w * h;
                if (area < count) continue;
                if (count < minFill * area || count > maxFill * area) continue;
                if (Math.Max(w, h) > maxAspect * Math.Min(w, h)) continue;
                if (!((w >= rw && h >= rh) || (w >= rh && h >= rw))) continue;
                boxes.Add((w, h));
                if (boxes.Count >= limit) return boxes;
            }
        }
        return boxes;
    }

    private static string? StartingSizeIssue(JsonElement raw, TerritoryLimits limits, IReadOnlyList<string> buildableTerrains, int n)
    {
        var shape = raw.GetProperty("shape");
        var buildable = raw.GetProperty("buildable");
        var rw = buildable.GetProperty("minRectWidth").GetInt32();
        var rh = buildable.GetProperty("minRectHeight").GetInt32();
        var hasRange = raw.TryGetProperty("tileRange", out _);
        var label = hasRange ? $"A starting territory of {n} tiles" : $"tileCount {n}";
        if (n > limits.MaxWidth * limits.MaxHeight)
            return $"{label} exceeds the {limits.MaxWidth}x{limits.MaxHeight} limits ({limits.MaxWidth * limits.MaxHeight} tiles).";
        var minTiles = buildable.GetProperty("minTiles").GetInt32();
        if (minTiles > n)
            return $"buildable.minTiles {minTiles} exceeds {(hasRange ? $"the {n}-tile territory" : $"tileCount {n}")}.";
        if (rw * rh > n)
            return $"A {rw}x{rh} buildable rectangle needs more than {(hasRange ? $"the {n}-tile territory" : $"tileCount {n}")} tiles.";
        if (StartingBoxes(raw, limits, n, 1).Count == 0)
        {
            var minFill = shape.GetProperty("minFillRatio").GetDouble();
            var maxFill = shape.GetProperty("maxFillRatio").GetDouble();
            var maxAspect = shape.GetProperty("maxAspectRatio").GetDouble();
            var minThickness = shape.GetProperty("minThickness").GetInt32();
            return $"No bounding box within {limits.MaxWidth}x{limits.MaxHeight} fits {n} tiles with fill ratio {minFill}..{maxFill}, aspect ratio at most {maxAspect}, thickness at least {minThickness} and room for a {rw}x{rh} buildable rectangle.";
        }
        if (StartingIsConstrained(raw))
        {
            var terrain = raw.GetProperty("terrain");
            var need = StartingBuildableNeed(raw, buildableTerrains);
            var solved = CompositionSolver.SolveCounts(
                CompositionSolver.BuildCountConstraints(n, terrain, need),
                CompositionSolver.ExpectedCounts(terrain, n));
            if (!solved.Ok && solved.Proven)
                return $"{(hasRange ? $"{n} tiles" : $"tileCount {n}")}: {solved.Reason}.";
        }
        return null;
    }

    private static bool StartingIsConstrained(JsonElement raw) =>
        raw.GetProperty("terrain").TryGetProperty("composition", out _)
        || (raw.TryGetProperty("buildable", out var b) && b.TryGetProperty("minFraction", out _));

    private static BuildableNeed StartingBuildableNeed(JsonElement raw, IReadOnlyList<string> terrains)
    {
        var b = raw.GetProperty("buildable");
        var minTiles = b.GetProperty("minTiles").GetInt32();
        var rw = b.GetProperty("minRectWidth").GetInt32();
        var rh = b.GetProperty("minRectHeight").GetInt32();
        double? minFraction = null;
        if (b.TryGetProperty("minFraction", out var mf) && mf.TryGetDouble(out var mfv)) minFraction = mfv;
        return new BuildableNeed
        {
            Terrains = terrains,
            MinTiles = Math.Max(minTiles, rw * rh),
            MinFraction = minFraction,
        };
    }

    private static (string Code, string Message)? ParcelConstraintIssue(JsonElement raw, IReadOnlyList<string> buildableTerrains)
    {
        if (raw.TryGetProperty("maxAttempts", out var ma) && (!ma.TryGetInt32(out var mav) || mav < 1 || mav > MaxAttemptBound))
            return ("invalid-params", $"maxAttempts must be an integer from 1 to {MaxAttemptBound}.");
        if (raw.TryGetProperty("buildable", out var b) && b.ValueKind == JsonValueKind.Object)
        {
            if (!ValidateBuildableTerrains(b, buildableTerrains, out var err))
                return ("invalid-params", err!);
            if (b.TryGetProperty("minTiles", out var mt) && (!mt.TryGetInt32(out var mtv) || mtv < 0))
                return ("invalid-params", "buildable.minTiles must be an integer of at least 0.");
            if (b.TryGetProperty("minFraction", out var mf) && (!mf.TryGetDouble(out var mfv) || mfv is < 0 or > 1))
                return ("invalid-params", "buildable.minFraction must be a number from 0 to 1.");
            if (b.TryGetProperty("rects", out var rects) && rects.ValueKind == JsonValueKind.Array)
            {
                var i = 0;
                foreach (var r in rects.EnumerateArray())
                {
                    if (r.ValueKind != JsonValueKind.Object
                        || !r.TryGetProperty("minParcelTiles", out var mpt) || !mpt.TryGetInt32(out var mptv) || mptv < 1
                        || !r.TryGetProperty("width", out var w) || !w.TryGetInt32(out var wv) || wv < 1
                        || !r.TryGetProperty("height", out var h) || !h.TryGetInt32(out var hv) || hv < 1)
                        return ("invalid-params", $"buildable.rects[{i}] needs integer minParcelTiles, width and height of at least 1.");
                    i++;
                }
            }
        }
        if (raw.TryGetProperty("terrain", out var terrain))
        {
            var comp = CompositionSolver.CompositionIssue(
                terrain.TryGetProperty("composition", out var c) ? c : default, "terrain.composition");
            if (comp is not null) return ("invalid-params", comp);
        }
        if (!ParcelConstraints.ParcelIsConstrained(raw)) return null;
        if (raw.TryGetProperty("buildable", out var buildable) && buildable.ValueKind == JsonValueKind.Object
            && !buildableTerrains.Any(t => Weight(raw.GetProperty("terrain"), t) > 0))
            return ("unsatisfiable", "No buildable terrain has a positive weight, so buildable space cannot be generated.");
        var min = raw.GetProperty("minTiles").GetInt32();
        var max = raw.GetProperty("maxTiles").GetInt32();
        string? first = null;
        for (var n = min; n <= max; n++)
        {
            var issue = ParcelConstraints.ParcelCountIssue(raw, n, buildableTerrains);
            if (issue is null) return null;
            first ??= issue;
        }
        return ("unsatisfiable",
            $"No tile count in {min}..{max} satisfies the terrain and construction constraints. Smallest count: {first}.");
    }

    private static string? AcceptanceParamsIssue(JsonElement raw)
    {
        if (!raw.TryGetProperty("acceptance", out var a)) return null;
        if (a.ValueKind != JsonValueKind.Object) return "acceptance must be an object.";
        if (a.TryGetProperty("minBuildableFraction", out var mbf) && (!mbf.TryGetDouble(out var mbfv) || mbfv is < 0 or > 1))
            return "acceptance.minBuildableFraction must be a number from 0 to 1.";
        foreach (var key in new[] { "minLargestBuildableRectArea", "minFrontierTiles" })
        {
            if (a.TryGetProperty(key, out var v) && (!v.TryGetInt32(out var iv) || iv < 0))
                return $"acceptance.{key} must be an integer of at least 0.";
        }
        if (a.TryGetProperty("maxTerrainFraction", out var mtf) && mtf.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in mtf.EnumerateObject())
            {
                if (!TerrainKinds.IsKind(prop.Name))
                    return $"acceptance.maxTerrainFraction has unknown terrain \"{prop.Name}\".";
                if (prop.Value.ValueKind != JsonValueKind.Undefined
                    && (!prop.Value.TryGetDouble(out var pv) || pv is < 0 or > 1))
                    return $"acceptance.maxTerrainFraction.{prop.Name} must be a number from 0 to 1.";
            }
        }
        return null;
    }

    private static bool ValidateBuildableTerrains(JsonElement buildable, IReadOnlyList<string> derived,
        out string? error)
    {
        error = null;
        if (derived.Count == 0)
        {
            error = "buildable.terrains must list at least one known terrain kind, each at most once.";
            return false;
        }
        return true;
    }

    private static double Weight(JsonElement terrain, string kind) =>
        terrain.TryGetProperty("weights", out var w) && w.TryGetProperty(kind, out var v) && v.TryGetDouble(out var d) ? d : 0;

    private static double WeightShape(JsonElement weights, string kind) =>
        weights.TryGetProperty(kind, out var v) && v.TryGetDouble(out var d) ? d : 0;

    private static ParcelShapeParams ToParcelShapeParams(JsonElement raw, IReadOnlyList<string> buildableTerrains, int minTiles, int maxTiles, int maxWidth,
        int maxHeight, double compactMax, double elongatedMin, double steppedMin) =>
        new()
        {
            Params = raw,
            BuildableTerrains = buildableTerrains,
            MinTiles = minTiles,
            MaxTiles = maxTiles,
            MaxWidth = maxWidth,
            MaxHeight = maxHeight,
            CompactMaxAspect = compactMax,
            ElongatedMinAspect = elongatedMin,
            SteppedMinFill = steppedMin,
        };

    private static (bool Ok, string Code, string Message) Ok() => (true, "", "");
    private static (bool Ok, string Code, string Message) Fail(string code, string message) => (false, code, message);
}