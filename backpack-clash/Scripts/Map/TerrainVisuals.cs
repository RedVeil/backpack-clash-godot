using BackpackClash.Simulation.Territory;
using Godot;

namespace BackpackClash.Map;

internal enum TerritoryRegion { Unowned, Player, Enemy, Neutral }

internal static class TerrainVisuals
{
    private static readonly Color GrassBlade = new("90bc66");
    private static readonly Color PineShadow = new("153f35");
    private static readonly Color PineTip = new("62ae71");
    private static readonly Color Ripple = new("74d5ea");
    private static readonly Color Furrow = new("f1bc72");
    private static readonly Color StoneShadow = new("404d57");
    private static readonly Color StoneFace = new("bfc9c9");
    private static readonly Color Crystal = new("f9dcff");
    private static readonly Color CrystalShadow = new("ca91fc");

    private static readonly Color Ink = new("192f39");
    private static readonly Color Player = new("62ecff");
    private static readonly Color Enemy = new("ff8069");
    private static readonly Color Neutral = new("fff3cd");

    public static void DrawTile(CanvasItem canvas, IsometricGrid grid, int x, int y, string kind)
    {
        var c = grid.GridToWorldCenter(x, y);
        canvas.DrawColoredPolygon(Corners(grid, x, y), MapPalette.Terrain(kind));
        // Leave most open ground quiet, especially on the zoomed-out battlefield.
        if (kind != "grass" || GD.Hash(new Vector2I(x, y)) % 7 == 0)
            DrawSymbol(canvas, new Vector2(c.X, c.Y), kind);
    }

    private static Vector2[] Corners(IsometricGrid grid, int x, int y) =>
        grid.DiamondCorners(x, y).Select(p => new Vector2(p.X, p.Y)).ToArray();

    private static void DrawSymbol(CanvasItem canvas, Vector2 p, string kind)
    {
        Vector2 At(float x, float y) => p + new Vector2(x, y);
        void Stroke(int x, int y, int endX, int endY, Color color) =>
            canvas.DrawLine(At(x, y), At(endX, endY), color, 2, true);

        switch (kind)
        {
            case "grass":
                Stroke(-5, -2, -2, 2, GrassBlade);
                Stroke(1, 2, 4, -4, GrassBlade);
                break;
            case "forest":
                Stroke(0, 3, 0, 8, Ink);
                canvas.DrawColoredPolygon([At(-9, 5), At(0, -7), At(9, 5)], PineShadow);
                canvas.DrawColoredPolygon([At(-7, 0), At(0, -10), At(7, 0)], PineTip);
                break;
            case "water":
                Stroke(-11, -2, 2, -2, Ripple);
                Stroke(-2, 3, 9, 3, Ripple);
                break;
            case "fertile":
                for (int i = -1; i <= 1; i++)
                    Stroke(-6 + i * 5, 3 + i * 3, 6 + i * 5, -3 + i * 3, Furrow);
                break;
            case "rock":
                canvas.DrawColoredPolygon([At(-11, 5), At(-6, -5), At(4, -7), At(11, 5)], StoneShadow);
                canvas.DrawColoredPolygon([At(-11, 5), At(-6, -5), At(4, -7), At(-1, 0)], StoneFace);
                break;
            case "mineral":
                canvas.DrawColoredPolygon([At(0, -10), At(8, -1), At(0, 9), At(-8, -1)], Crystal);
                canvas.DrawColoredPolygon([At(-8, -1), At(8, -1), At(0, 9)], CrystalShadow);
                break;
        }
    }

    // Top-right, bottom-right, bottom-left, top-left in DiamondCorners order.
    private static readonly (int X, int Y)[] Neighbors = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    public static void DrawBorders(CanvasItem canvas, IsometricGrid grid, TerritoryRegion[,] regions)
    {
        var joints = new List<(Vector2 Point, TerritoryRegion Region)>();
        int width = regions.GetLength(0), height = regions.GetLength(1);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var region = regions[x, y];
            if (region == TerritoryRegion.Unowned) continue;
            Vector2[]? corners = null;
            for (var i = 0; i < 4; i++)
            {
                int nx = x + Neighbors[i].X, ny = y + Neighbors[i].Y;
                var outside = nx < 0 || nx >= width || ny < 0 || ny >= height;
                var other = outside ? TerritoryRegion.Unowned : regions[nx, ny];
                if (region == other) continue;
                // A team outline takes precedence where owned tiles meet neutral ground.
                if (region == TerritoryRegion.Neutral && (outside || other != TerritoryRegion.Unowned)) continue;
                corners ??= Corners(grid, x, y);
                DrawEdge(canvas, corners[i], corners[(i + 1) % 4], region);
                if (region != TerritoryRegion.Neutral) joints.Add((corners[i], region));
            }
        }

        // Edges wind clockwise, so each turn has one starting vertex.
        foreach (var (point, region) in joints)
            canvas.DrawCircle(point, 2, region == TerritoryRegion.Player ? Player : Enemy);
    }

    private static void DrawEdge(CanvasItem canvas, Vector2 a, Vector2 b, TerritoryRegion region)
    {
        if (region == TerritoryRegion.Neutral)
        {
            canvas.DrawDashedLine(a, b, Ink, 5, 7);
            canvas.DrawDashedLine(a, b, Neutral, 2, 7);
            return;
        }
        canvas.DrawLine(a, b, Ink, 7, true);
        canvas.DrawLine(a, b, region == TerritoryRegion.Player ? Player : Enemy, 4, true);
    }

    public static void AddLegend(VBoxContainer container)
    {
        void Row(string label, Action<Control> draw)
        {
            var row = new HBoxContainer();
            var icon = new Control { CustomMinimumSize = new Vector2(36, 22) };
            icon.Draw += () => draw(icon);
            row.AddChild(icon);
            row.AddChild(new Label { Text = label.Capitalize() });
            container.AddChild(row);
        }

        foreach (var kind in TerrainKinds.All)
            Row(kind, icon =>
            {
                icon.DrawRect(new Rect2(Vector2.Zero, icon.Size), MapPalette.Terrain(kind));
                DrawSymbol(icon, icon.Size / 2, kind);
            });
        Row("Your land", icon => DrawEdge(icon, new(0, 11), new(36, 11), TerritoryRegion.Player));
        Row("Neutral boundary", icon => DrawEdge(icon, new(0, 11), new(36, 11), TerritoryRegion.Neutral));
    }
}
