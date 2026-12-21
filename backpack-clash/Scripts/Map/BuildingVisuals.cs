using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using Godot;
using SysVector2 = System.Numerics.Vector2;

namespace BackpackClash.Map;

public static class BuildingVisuals
{
    public static Color IconColor(string kind, GameConfigRoot config)
    {
        if (!config.Buildings.TryGetValue(kind, out var def)) return MapPalette.BuildingFill(kind);
        if (def.IsMilitary) return new Color(0.78f, 0.32f, 0.28f);
        if (def.IsTower || kind == "wall") return new Color(0.5f, 0.55f, 0.62f);
        if (def.IsEco) return new Color(0.35f, 0.68f, 0.38f);
        return new Color(0.55f, 0.48f, 0.4f);
    }

    public static void DrawFootprintFill(
        IsometricGrid grid,
        CanvasItem target,
        IReadOnlyList<FootprintCell> cells,
        Color fill,
        Color outline,
        float outlineWidth)
    {
        foreach (var cell in cells)
        {
            var poly = grid.DiamondCorners(cell.X, cell.Y).Select(c => new Vector2(c.X, c.Y)).ToArray();
            target.DrawColoredPolygon(poly, fill);
            var line = grid.ClosedDiamondOutline(cell.X, cell.Y).Select(c => new Vector2(c.X, c.Y)).ToArray();
            target.DrawPolyline(line, outline, outlineWidth);
        }
    }

    public static void DrawCategorySilhouette(
        IsometricGrid grid,
        CanvasItem target,
        PlacedBuilding building,
        GameConfigRoot config,
        Color fill,
        Color outline,
        float outlineWidth)
    {
        if (!config.Buildings.TryGetValue(building.Kind, out var def))
        {
            DrawFootprintFill(grid, target, building.Cells, fill, outline, outlineWidth);
            return;
        }

        DrawFootprintFill(grid, target, building.Cells, fill with { A = fill.A * 0.55f }, outline, outlineWidth);
        var bounds = BuildingPlacement.FootprintBounds(building.Cells);
        var center = ToGodot(grid.GridToWorldCenter(bounds.X + bounds.W / 2, bounds.Y + bounds.H / 2));
        if (def.IsMilitary)
            DrawBarracksGlyph(target, center, fill);
        else if (def.IsTower || building.Kind == "wall")
            DrawTowerGlyph(target, center, fill);
        else if (def.IsEco)
            DrawEcoGlyph(target, center, fill);
        else
            DrawGenericGlyph(target, center, fill);
    }

    public static void DrawMilitaryOutput(
        IsometricGrid grid,
        CanvasItem target,
        FootprintCell outputCell,
        int facing,
        bool blocked)
    {
        var center = ToGodot(grid.GridToWorldCenter(outputCell.X, outputCell.Y));
        var fill = blocked ? MapPalette.PreviewInvalid : MapPalette.OutputMarker;
        var poly = grid.DiamondCorners(outputCell.X, outputCell.Y).Select(c => new Vector2(c.X, c.Y)).ToArray();
        target.DrawColoredPolygon(poly, fill with { A = 0.5f });
        DrawFacingArrow(target, center, facing, blocked ? MapPalette.PreviewOutlineInvalid : Colors.White);
    }

    private static Vector2 ToGodot(SysVector2 v) => new(v.X, v.Y);

    public static void DrawFacingArrow(CanvasItem target, Vector2 center, int facing, Color color)
    {
        var (dx, dy) = FootprintGeometry.FacingDelta(facing);
        var dir = new Vector2(dx, dy * 0.5f).Normalized();
        if (dir.LengthSquared() < 0.01f) dir = Vector2.Down;
        var tip = center + dir * 14f;
        var side = new Vector2(-dir.Y, dir.X) * 5f;
        target.DrawLine(center, tip, color, 2.5f);
        target.DrawColoredPolygon([tip, tip - dir * 7f + side, tip - dir * 7f - side], color);
    }

    private static void DrawEcoGlyph(CanvasItem target, Vector2 center, Color color)
    {
        target.DrawCircle(center + new Vector2(-6, -2), 5f, color);
        target.DrawCircle(center + new Vector2(6, -2), 5f, color);
        target.DrawRect(new Rect2(center.X - 10, center.Y + 2, 20, 8), color);
    }

    private static void DrawBarracksGlyph(CanvasItem target, Vector2 center, Color color)
    {
        target.DrawRect(new Rect2(center.X - 10, center.Y - 8, 20, 14), color);
        target.DrawLine(center + new Vector2(-10, -8), center + new Vector2(0, -16), color, 2f);
        target.DrawLine(center + new Vector2(0, -16), center + new Vector2(10, -8), color, 2f);
    }

    private static void DrawTowerGlyph(CanvasItem target, Vector2 center, Color color)
    {
        target.DrawRect(new Rect2(center.X - 6, center.Y - 10, 12, 18), color);
        target.DrawCircle(center + new Vector2(0, -12), 4f, color);
    }

    private static void DrawGenericGlyph(CanvasItem target, Vector2 center, Color color) =>
        target.DrawRect(new Rect2(center.X - 8, center.Y - 8, 16, 16), color);
}