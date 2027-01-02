using Godot;
using static BackpackClash.CityDefense.Surface;

namespace BackpackClash.CityDefense;

public static class Miniatures
{
    static readonly Color Wood = new("995936"), Timber = new("603829"), Stone = new("b6bec2"),
        Cream = new("ffdda3"), Straw = new("ffc346"), Pine = new("4dab68"), Violet = new("c68eff");

    // Draw in local coordinates so the same miniature can be used on cards,
    // construction plots and reserve tiles.
    public static void Icon(this Surface s, string key, float x, float y, float size, int side = 0)
    {
        s.DrawSetTransform(new(x, y), 0, Vector2.One * (size / 48));
        var team = Team(side);
        var roof = side == 0 ? new Color("268ecb") : new Color("d64a44");
        void B(float a, float b, float w, float h, Color c) => s.Box(a, b, w, h, c);
        void L(float a, float b, float u, float v, Color c, float w = 2) => s.Line(a, b, u, v, c, w);
        void D(float a, float b, float r, Color c) => s.Dot(a, b, r, c);
        void Flag(float a, float b)
        {
            L(a, b + 15, a, b, Timber, 2.4f);
            s.Poly(team, new(a, b), new(a + 14, b + 3), new(a, b + 8));
            D(a, b, 1.7f, Gold);
        }
        void House(float a, float b, float w, float h, Color c)
        {
            B(a - w / 2 - 1, b - h, w + 2, h + 2, Ink);
            B(a - w / 2, b - h, w, h, Cream);
            B(a + w * .22f, b - h, w * .28f, h, Wood);
            B(a - w * .2f, b - h * .55f, w * .27f, h * .55f, Timber);
            s.Poly(Ink, new(a - w * .65f, b - h + 2), new(a - w * .28f, b - h - 11), new(a + w * .3f, b - h - 11), new(a + w * .65f, b - h + 2));
            s.Poly(c, new(a - w * .59f, b - h), new(a - w * .25f, b - h - 10), new(a + w * .27f, b - h - 10), new(a + w * .59f, b - h));
            L(a - w * .25f, b - h - 9, a + w * .25f, b - h - 9, c.Lightened(.5f), 2);
            L(a - w * .5f, b - h + 1, a + w * .5f, b - h + 1, c.Darkened(.45f), 2);
        }
        void Tower(float a, float b, float w, float h)
        {
            B(a - w / 2 - 1, b - h, w + 2, h + 2, Ink);
            B(a - w / 2, b - h, w, h, Stone);
            B(a + w * .18f, b - h, w * .32f, h, Stone.Darkened(.35f));
            B(a - w / 2 - 2, b - h, w + 4, 5, Milk);
            for (int j = -1; j <= 1; j++) B(a + j * w * .42f - 2, b - h - 4, 4, 5, Milk);
            B(a - 2, b - h + 7, 4, 6, Ink);
            B(a - w / 2, b - 4, w, 4, roof);
        }
        void Wheel(float a, float b, float r)
        {
            D(a, b, r + 1, Ink); D(a, b, r, Wood); D(a, b, r * .44f, Gold);
        }
        void Gem(Color c)
        {
            s.Poly(c, new(0, -20), new(10, -6), new(0, 8), new(-10, -6));
            s.Poly(c.Darkened(.3f), new(0, -20), new(10, -6), new(0, 8));
            L(-6, -6, 0, -15, Milk, 2);
        }
        void Sword(float a)
        {
            L(a * 11, 12, -a * 13, -14, Ink, 6); L(a * 11, 12, -a * 13, -14, Milk, 3);
            L(a * 12, 1, 0, 12, Gold, 4);
        }
        s.Poly(Shadow, new(-23, 12), new(10, 9), new(24, 16), new(9, 21), new(-18, 20));
        switch (key)
        {
            case "fort":
                Tower(0, 14, 24, 28); Tower(15, 17, 13, 22); Tower(-15, 17, 13, 22);
                Flag(0, -28); B(-6, 4, 12, 12, Ink); D(0, 5, 6, Ink);
                B(-5, -10, 10, 10, team); B(-1, -9, 2, 7, Milk); break;
            case "gate":
                B(-17, -6, 34, 8, Timber); B(-17, -6, 34, 4, team);
                for (int j = -2; j <= 2; j++) B(j * 3 - 1, 2, 2, 13, Wood);
                Tower(-14, 17, 10, 26); Tower(14, 17, 10, 26); break;
            case "barracks":
                House(0, 14, 32, 18, roof); Flag(-11, -22);
                B(-13, 0, 7, 10, team); B(6, 0, 7, 10, team); B(-2, 3, 3, 8, Gold); break;
            case "range":
                House(-5, 12, 23, 14, roof); L(9, 0, 3, 17, Timber, 4); L(9, 0, 16, 17, Timber, 4);
                D(9, -1, 12, Ink); D(9, -1, 10, Milk); D(9, -1, 7, Red); D(9, -1, 4, Milk); D(9, -1, 2, Red); break;
            case "stable":
                House(-4, 13, 30, 17, Wood);
                s.Poly(Cream, new(3, 14), new(9, -11), new(14, -4), new(21, 3), new(17, 7), new(11, 5), new(13, 14)); D(13, 0, 2, Ink); B(1, 11, 13, 4, team); break;
            case "camp":
                s.Poly(roof, new(-21, 14), new(-3, -14), new(20, 14));
                s.Poly(Cream, new(-21, 14), new(-3, -14), new(6, 14)); s.Poly(Timber, new(-10, 14), new(-3, -4), new(1, 14)); Flag(-3, -21); break;
            case "siege":
            case "bolt":
                B(-16, 4, 32, 9, Wood); Wheel(-10, 12, 6); Wheel(10, 12, 6);
                if (key == "siege") { L(-6, 8, 13, -15, Timber, 6); D(13, -14, 7, Stone); L(9, 6, 2, -3, Straw, 3); }
                else { L(-5, 7, 19, -13, Gold, 4); L(-4, -14, 16, 6, Timber, 4); L(-4, -14, -9, 9, Milk); L(-9, 9, 16, 6, Milk); }
                break;
            case "watch":
            case "frost":
            case "poison":
                Tower(0, 16, 18, 23);
                if (key == "watch") { s.Poly(roof, new(-16, -9), new(0, -23), new(16, -9)); B(-14, -10, 28, 3, team); }
                else Gem(key == "poison" ? new Color("a1e54b") : new Color("9ef4ff")); break;
            case "cannon":
            case "mortar":
                B(-16, 6, 32, 10, Timber);
                float dx = key == "cannon" ? 16 : 4;
                L(-6, 5, dx, -12, Ink, 15); L(-6, 3, dx, -14, Stone.Darkened(.45f), 9); D(dx, -12, 8, Stone); D(dx, -12, 5, Ink);
                Wheel(-8, 10, 7); B(2, 7, 10, 4, team); break;
            case "market":
                B(-16, -4, 32, 18, Wood); B(-12, -1, 24, 8, Timber); B(-16, 7, 32, 4, Cream);
                for (int j = -2; j <= 2; j++) { var c = j % 2 == 0 ? Red : Milk; B(j * 7 - 3.5f, -13, 7, 10, c); D(j * 7, -3, 3.55f, c); }
                D(-8, 5, 3, Pine); D(0, 5, 3, Red); D(9, 5, 3, Gold); break;
            case "farm":
                B(-20, -6, 40, 22, Timber);
                for (int j = -2; j <= 2; j++) { B(j * 8 - 2, -5, 5, 19, Straw); L(j * 8, 3, j * 8, -11, Gold, 3); L(j * 8, 0, j * 8 - 4, -6, Gold, 3); }
                B(-20, 11, 40, 3, Cream); break;
            case "mine":
                s.Poly(Stone, new(-22, 13), new(-12, -9), new(-2, -17), new(13, -4), new(21, 14));
                B(-9, -2, 18, 17, Ink); B(-14, -5, 28, 4, Wood); B(-12, -2, 4, 17, Wood); B(8, -2, 4, 17, Wood);
                L(-3, 6, -6, 18, Gold); L(3, 6, 6, 18, Gold); break;
            case "mill":
                House(0, 15, 20, 20, Red); L(-14, -18, 14, 10, Milk, 5); L(14, -18, -14, 10, Milk, 5); D(0, -4, 4, Wood); break;
            case "work":
            case "smith":
                B(5, -16, 9, 18, Stone); House(-4, 15, 26, 17, key == "work" ? Straw : Ink);
                if (key == "smith") { B(-9, 3, 10, 11, Red); B(-6, 7, 5, 7, Gold); }
                else { Wheel(10, 7, 10); B(8, 3, 4, 8, Milk); }
                break;
            case "rack":
            case "yard":
            case "fire":
                B(-16, 8, 32, 7, Wood); Sword(1); Sword(-1);
                if (key == "yard") Flag(0, -22);
                if (key == "fire") { D(0, -10, 7, Red); D(0, -11, 4, Gold); }
                break;
            case "drum":
                B(-14, -5, 28, 20, Red); B(-14, -7, 28, 6, Milk); B(-14, 11, 28, 4, Gold);
                L(-16, -17, 0, -7, Cream, 3); L(14, -19, 4, -6, Cream, 3); break;
            case "bell":
                s.Poly(Straw, new(-16, 9), new(-9, 0), new(-7, -12), new(7, -12), new(9, 0), new(16, 9)); D(0, 13, 4, Gold); D(0, -13, 4, Gold); B(-17, 6, 34, 4, Gold); break;
            case "banner":
                L(-11, 18, -11, -19, Timber, 4); B(-10, -16, 25, 19, team); B(-1, -13, 5, 13, Milk); B(-5, -9, 13, 5, Milk); D(-11, -19, 3, Gold); break;
            case "ice": Gem(Blue); break;
            case "flask": D(0, 4, 13, Milk); D(0, 4, 10, Pine); B(-6, -14, 12, 10, Milk); B(-5, -18, 10, 5, Wood); break;
            case "armor":
                s.Poly(Stone, new(-15, -14), new(15, -14), new(13, 5), new(0, 17), new(-13, 5)); B(-3, -13, 6, 23, Milk); B(-12, -6, 24, 5, Milk); break;
            default:
                var hat = key switch { "merchant" => Straw, "officer" => Red, "engineer" => Blue, _ => Violet };
                D(0, 8, 13, hat); D(0, -5, 11, Cream); B(-8, -5, 4, 3, Ink); B(4, -5, 4, 3, Ink);
                B(-11, -18, 22, 10, hat); B(-16, -11, 32, 4, hat); D(0, -14, 3, Gold); break;
        }
        s.DrawSetTransform(Vector2.Zero);
    }
}
