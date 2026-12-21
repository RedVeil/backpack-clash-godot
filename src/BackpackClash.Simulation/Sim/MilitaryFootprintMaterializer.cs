using BackpackClash.Simulation.Geometry;

namespace BackpackClash.Simulation.Sim;

/// <summary>
/// Materializes rotation-zero military outputs for catalogue footprints that relied on runtime midpoint facing.
/// </summary>
public static class MilitaryFootprintMaterializer
{
    public static Footprint EnsureRotationZeroOutput(Footprint footprint, bool isMilitary)
    {
        if (!isMilitary || footprint.Output is not null) return footprint;
        var cell = BuildingFacing.OutputCell(footprint.Cells, 0);
        if (cell is null) return footprint;
        var anchor = new OutputAnchor(cell.Value.X, cell.Value.Y, 0);
        if (FootprintGeometry.OutputIssue(footprint.Cells, anchor) is not null) return footprint;
        return Footprint.FromCells(footprint.Cells, footprint.W, footprint.H, anchor);
    }
}