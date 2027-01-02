using Godot;

namespace BackpackClash.CityDefense;

// Custom illustrated controls share one set of drawing primitives. The game
// owns input, so the transparent tooltip surface never captures a drag.
public partial class Surface : Control
{
    public Action<Surface>? Paint;
    public override void _Draw() => Paint?.Invoke(this);
    public float W => Size.X;
    public float H => Size.Y;
    public static readonly Color Ink = new("101c2a"), CardFill = new("192b3b"), Edge = new("32495a"),
        Milk = new("fff5d9"), Dim = new("abc2cc"), Gold = new("ffd16c"), Mint = new("76edbd"),
        Blue = new("56d9ff"), Red = new("ff8879"), Shadow = new("07142087");
    public static Color Team(int side) => side == 0 ? Blue : Red;
    static FontVariation? bold;
    public static Font Face(bool strong = false) => strong ?
        bold ??= new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = .65f } : ThemeDB.FallbackFont;
    public static StyleBoxFlat Style(Color fill, int radius = 6, Color? stroke = null)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = stroke ?? fill, AntiAliasing = true };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(stroke == null ? 0 : 1);
        return box;
    }
    public void Box(float x, float y, float w, float h, Color c, int radius = 0, Color? line = null)
    {
        if (w <= 0 || h <= 0) return;
        Rect2 r = new(x, y, w, h);
        if (radius == 0)
        {
            DrawRect(r, c);
            if (line != null) DrawRect(r, line.Value, false, 1);
        }
        else DrawStyleBox(Style(c, radius, line), r);
    }
    public void Line(float x, float y, float xx, float yy, Color c, float width = 1) =>
        DrawLine(new(x, y), new(xx, yy), c, width, true);
    public void Dot(float x, float y, float radius, Color c) => DrawCircle(new(x, y), radius, c, true, -1, true);
    public void Poly(Color color, params Vector2[] points) => DrawColoredPolygon(points, color);
    public void Text(float x, float y, string value, int size, Color color, bool strong = false, float max = 0, bool centered = false)
    {
        var font = Face(strong);
        float width = font.GetStringSize(value, fontSize: size).X;
        while (max > 0 && width > max && size > 9) width = font.GetStringSize(value, fontSize: --size).X;
        DrawString(font, new(Mathf.Round(x - (centered ? width / 2 : 0)), Mathf.Round(y + size * .35f)), value,
            HorizontalAlignment.Left, max > 0 ? max : -1, size, color);
    }
    public void Center(float x, float y, string text, int size, Color color, bool strong = false, float max = 0) =>
        Text(x, y, text, size, color, strong, max, true);
    public void Bar(float x, float y, float w, float h, double ratio, Color color)
    {
        Box(x - w / 2 - 1, y - 1, w + 2, h + 2, Ink);
        Box(x - w / 2, y, w, h, Edge);
        Box(x - w / 2, y, w * (float)Math.Clamp(ratio, 0, 1), h, color);
    }
    public void Arrow(Vector2 a, Vector2 b, Color color, float width = 3)
    {
        var d = (b - a).Normalized();
        var p = new Vector2(-d.Y, d.X);
        DrawLine(a, b - d * 5, color, width, true);
        Poly(color, b, b - d * 10 + p * 5, b - d * 10 - p * 5);
    }
}
