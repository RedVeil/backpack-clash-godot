using System.Text.Json;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Territory.Generate;

public sealed record LSolution(int W, int H, int A, int B);

public static class ParcelShapes
{
    public static List<(int w, int h)> RectanglePairsFor(string kind, int n, ParcelShapeParams p)
    {
        var outList = new List<(int, int)>();
        for (var w = 1; w <= Math.Min(p.MaxWidth, n); w++)
        {
            if (n % w != 0) continue;
            var h = n / w;
            if (h > p.MaxHeight) continue;
            var longSide = Math.Max(w, h);
            var shortSide = Math.Min(w, h);
            var ok = kind == "rectangle"
                ? longSide <= p.CompactMaxAspect * shortSide
                : longSide >= p.ElongatedMinAspect * shortSide;
            var rect = ParcelConstraints.ParcelRectFor(p.Params, n);
            var holds = rect is null || (w >= rect.Width && h >= rect.Height) || (w >= rect.Height && h >= rect.Width);
            if (ok && holds) outList.Add((w, h));
        }
        return outList;
    }

    public static List<LSolution> LSolutionsFor(int n, ParcelShapeParams p, int limit = int.MaxValue)
    {
        var outList = new List<LSolution>();
        for (var w = 2; w <= p.MaxWidth; w++)
        {
            for (var h = Math.Max(2, (int)Math.Ceiling((n + 1.0) / w)); h <= Math.Min(p.MaxHeight, n - w + 1); h++)
            {
                var notch = w * h - n;
                for (var a = 1; a < w; a++)
                {
                    if (notch % a != 0 || notch / a > h - 1) continue;
                    outList.Add(new LSolution(w, h, a, notch / a));
                    if (outList.Count >= limit) return outList;
                }
            }
        }
        return outList;
    }

    public static List<(int w, int h)> SteppedBoxesFor(int n, ParcelShapeParams p)
    {
        var outList = new List<(int, int)>();
        if (n < 3) return outList;
        var fill = p.SteppedMinFill;
        for (var w = 2; w <= p.MaxWidth; w++)
        {
            for (var h = 2; h <= p.MaxHeight; h++)
            {
                if (n < fill * w * h) break;
                outList.Add((w, h));
            }
        }
        return outList;
    }

    public static bool KindHasSolution(string kind, int n, ParcelShapeParams p)
    {
        if (!ParcelConstraints.ParcelCountOk(p.Params, n, p.BuildableTerrains)) return false;
        return kind switch
        {
            "rectangle" or "elongated" => RectanglePairsFor(kind, n, p).Count > 0,
            "lShaped" => LSolutionsFor(n, p, 1).Count > 0,
            "stepped" => SteppedBoxesFor(n, p).Count > 0,
            _ => false,
        };
    }

    public static bool ShapeKindFeasible(string kind, ParcelShapeParams p)
    {
        for (var n = p.MinTiles; n <= p.MaxTiles; n++)
            if (KindHasSolution(kind, n, p)) return true;
        return false;
    }
}

public sealed class ParcelShapeParams
{
    public required JsonElement Params { get; init; }
    public required IReadOnlyList<string> BuildableTerrains { get; init; }
    public int MaxWidth { get; init; }
    public int MaxHeight { get; init; }
    public int MinTiles { get; init; }
    public int MaxTiles { get; init; }
    public double CompactMaxAspect { get; init; }
    public double ElongatedMinAspect { get; init; }
    public double SteppedMinFill { get; init; }
}