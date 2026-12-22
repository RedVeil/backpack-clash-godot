using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;

namespace BackpackClash.Battlefield;

/// <summary>Authoritative presentation positions from occupied cells (not aim/trace targets).</summary>
public static class BattleUnitPosition
{
    public static (double X, double Y) LogicalCenter(BattleUnit unit)
    {
        if (unit.Cells.Length == 0)
            return (unit.Cell.X + 0.5, unit.Cell.Y + 0.5);
        if (unit.Cells.Length == 1)
        {
            var c = unit.Cells[0];
            return (c.X + 0.5, c.Y + 0.5);
        }

        double sumX = 0, sumY = 0;
        foreach (var cell in unit.Cells)
        {
            sumX += cell.X + 0.5;
            sumY += cell.Y + 0.5;
        }

        var n = unit.Cells.Length;
        return (sumX / n, sumY / n);
    }

    public static bool OccupiesTile(BattleUnit unit, int worldX, int worldY)
    {
        if (!unit.Alive) return false;
        foreach (var cell in unit.Cells)
        {
            if (cell.X == worldX && cell.Y == worldY) return true;
        }

        return false;
    }

    public static HashSet<GridCoord> TilesWithinRadius(IReadOnlyList<GridCoord> origins, double radius)
    {
        var radiusSquared = radius * radius;
        var extent = (int)Math.Ceiling(radius);
        var tiles = new HashSet<GridCoord>();
        foreach (var from in origins)
        {
            for (var y = from.Y - extent; y <= from.Y + extent; y++)
            {
                for (var x = from.X - extent; x <= from.X + extent; x++)
                {
                    var dx = x - from.X;
                    var dy = y - from.Y;
                    if (dx * dx + dy * dy <= radiusSquared + 0.001)
                        tiles.Add(new GridCoord(x, y));
                }
            }
        }

        return tiles;
    }
}