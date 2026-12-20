using BackpackClash.Simulation.Rng;

namespace BackpackClash.Simulation.Territory.Generate;

using Coord = Territory.Coord;

public static class CarveBox
{
    public static List<Coord>? Carve(
        Mulberry32Rng rng, int width, int height, int remove, int minThickness)
    {
        var owned = new byte[width * height];
        Array.Fill(owned, (byte)1);
        var rowLen = new int[height];
        Array.Fill(rowLen, width);
        var colLen = new int[width];
        Array.Fill(colLen, height);
        var listed = new byte[width * height];
        var candidates = new List<int>();

        bool Has(int x, int y) =>
            x >= 0 && y >= 0 && x < width && y < height && owned[y * width + x] == 1;

        bool IsCorner(int x, int y) =>
            (!Has(x - 1, y) || !Has(x + 1, y)) && (!Has(x, y - 1) || !Has(x, y + 1));

        void List(int x, int y)
        {
            var at = y * width + x;
            if (Has(x, y) && listed[at] == 0 && IsCorner(x, y))
            {
                listed[at] = 1;
                candidates.Add(at);
            }
        }

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            List(x, y);

        var left = remove;
        while (left > 0)
        {
            if (candidates.Count == 0) return null;
            var pick = TerrainGenerationRandom.RandomInt(rng, candidates.Count);
            var at = candidates[pick];
            candidates[pick] = candidates[^1];
            candidates.RemoveAt(candidates.Count - 1);
            var x = at % width;
            var y = (at - x) / width;
            if (rowLen[y] - 1 < minThickness || colLen[x] - 1 < minThickness) continue;
            var dx = Has(x - 1, y) ? -1 : Has(x + 1, y) ? 1 : 0;
            var dy = Has(x, y - 1) ? -1 : Has(x, y + 1) ? 1 : 0;
            if (dx != 0 && dy != 0 && !Has(x + dx, y + dy)) continue;
            owned[at] = 0;
            rowLen[y]--;
            colLen[x]--;
            left--;
            List(x - 1, y);
            List(x + 1, y);
            List(x, y - 1);
            List(x, y + 1);
        }

        var outList = new List<Coord>();
        for (var yy = 0; yy < height; yy++)
        for (var xx = 0; xx < width; xx++)
            if (owned[yy * width + xx] == 1)
                outList.Add(new Coord(xx, yy));
        return outList;
    }
}