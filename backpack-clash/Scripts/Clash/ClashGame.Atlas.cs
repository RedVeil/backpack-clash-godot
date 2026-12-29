using BackpackClash.Map;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.PrototypeA;
using Godot;

namespace BackpackClash.Clash;

public partial class ClashGame
{
    private readonly IsometricGrid _grid = new();
    private Vector2 Origin => _pan + (_menu ? new Vector2(284, 308) :
        Playback == null ? new Vector2(600, 352) : new Vector2(640, 361));

    private Vector2 At(double x, double y) => Origin + new Vector2(
        (float)(x - _center.X - y + _center.Y), (float)(x - _center.X + y - _center.Y) / 2) * _size;
    private Vector2 At(GridCoord cell) => At(cell.X, cell.Y);
    private GridCoord Cursor()
    {
        var p = (_mouse - Origin) * (32 / _size);
        var (x, y) = _grid.WorldToGridFloat(p.X, p.Y);
        return new(Mathf.RoundToInt(x + _center.X), Mathf.RoundToInt(y + _center.Y));
    }

    private void Poly(Color c, params Vector2[] points) => DrawColoredPolygon(points, c);
    private Vector2[] Diamond(Vector2 p, float s) =>
        [p + new Vector2(0, -s / 2), p + new Vector2(s, 0), p + new Vector2(0, s / 2), p - new Vector2(s, 0)];

    private void Mark(Vector2 p, Color c, float width = 1.5f)
    {
        var corners = Diamond(p, _size);
        DrawColoredPolygon(corners, c with { A = 0.26f });
        DrawPolyline([.. corners, corners[0]], c, width, true);
    }

    private void Tile(GridCoord cell, string terrain, bool owned, bool battle, bool frontier = false, Node2D? target = null)
    {
        target ??= this;
        var p = At(cell);
        float s = _size;
        if (p.X < -s || p.X > 1280 + s || p.Y < -s || p.Y > 720 + s) return;
        int n = (cell.X * 31 + cell.Y * 73 + cell.X * cell.Y * 13) % 17;
        Color grass = terrain switch
        {
            "water" => new("42889d"), "rock" => new("78858a"), "forest" => new("437561"),
            "fertile" => new("bdab59"), "mineral" => new("937969"), _ => new("7fa266")
        };
        var color = grass.Lightened(n / 200f);
        if (!owned) color = color.Lerp(Ink, battle ? 0.36f : frontier ? 0.47f : 0.74f);
        else if (battle) color = color.Lerp(Ink, 0.18f);
        target.DrawColoredPolygon(Diamond(p, s + 0.32f), color);
        if (!battle)
        {
            var a = Diamond(p, s);
            DrawPolyline([.. a, a[0]], owned ? new("405d4c") : new("243d44"), 1, true);
        }
        Vector2 V(float x, float y) => p + new Vector2(x, y) * s;
        switch (terrain)
        {
            case "forest":
                Pine(target, V(-0.2f, 0.04f), s * 0.75f, color);
                Pine(target, V(0.23f, 0.17f), s * 0.56f, color);
                break;
            case "water":
                target.DrawLine(V(-0.45f, 0.08f), V(0.04f, 0.08f), color.Lightened(0.22f), 1.5f);
                target.DrawLine(V(0.12f, -0.07f), V(0.39f, -0.07f), color.Lightened(0.15f), 1);
                break;
            case "rock": case "mineral":
                target.DrawColoredPolygon([V(-0.5f, 0.1f), V(-0.16f, -0.41f), V(0.4f, -0.18f), V(0.53f, 0.12f), V(0, 0.24f)], color.Darkened(0.3f));
                target.DrawColoredPolygon([V(-0.5f, 0.1f), V(-0.16f, -0.41f), V(0.4f, -0.18f), V(0, -0.01f)], color.Lightened(0.2f));
                break;
            case "fertile":
                for (int i = -1; i < 2; i++)
                    target.DrawLine(V(-0.32f + i * 0.21f, 0.16f + i * 0.105f), V(0.32f + i * 0.21f, -0.16f + i * 0.105f),
                        color.Lightened(0.19f), 1.6f);
                break;
            default:
                if (n % 3 == 0)
                    target.DrawLine(V(-0.1f, 0.09f), V(0.07f, 0), color.Darkened(0.16f), 1.4f);
                break;
        }
    }

    private void Pine(Node2D target, Vector2 p, float s, Color baseColor)
    {
        Vector2 V(float x, float y) => p + new Vector2(x, y) * s;
        target.DrawLine(p, V(0, -0.5f), baseColor.Darkened(0.5f), s * 0.13f);
        target.DrawColoredPolygon([V(-0.43f, -0.22f), V(0, -1.26f), V(0.43f, -0.22f), V(0, -0.1f)], baseColor.Darkened(0.35f));
        target.DrawColoredPolygon([V(-0.38f, -0.5f), V(0, -1.26f), V(0, -0.35f)], baseColor.Lightened(0.14f));
    }

    private Color Accent(string kind) => SupportMap.Family(_config, kind) switch
    {
        "hunter" or "scrap" or "mushroom" or "mine" or "farm" or "market" => new("cee680"), "smithy" => new("ffac73"),
        "infirmary" => new("ffaba3"), "signal" => new("bfb4ff"), "lookout" => Blue,
        "quarry" => new("bdbcc8"), "toll" or "temple" => Gold, "academy" => new("d1b3ff"), "keep" => Paper,
        "tower" or "magicTower" or "wall" or "watch" or "fence" or "stoneWall" or "guardTower" or "cannonTower" => Blue,
        "forge" or "guild" or "house" => Gold, "drum" or "pit" or "shaman" => new("ffac73"),
        "hall" or "rifle" or "engine" => new("b8c2fa"), "hut" or "pens" or "throwers" or "yard" => new("ffc18b"), _ => Mint
    };

    // Architectural miniatures share a local coordinate system across the board, shop and battle.
    private void Icon(string kind, Vector2 p, float scale, Color team)
    {
        string family = SupportMap.Family(_config, kind);
        var roof = team.Lerp(new Color("133650"), 0.33f);
        Color stone = new("e3cb9d"), amber = new("ec9051"), wood = new("995837");
        Vector2 V(float x, float y) => p + new Vector2(x, y) * scale;
        void Line(float x, float y, float x2, float y2, Color c, float width = 2) =>
            DrawLine(V(x, y), V(x2, y2), c, Math.Max(0.8f, width * scale), true);
        void Block(float x, float y, float w, float h, Color c, Color top)
        {
            float t = y - h, d = w * 0.5f;
            Poly(c, V(x-w, t), V(x,t+d), V(x,y+d), V(x-w,y));
            Poly(c.Darkened(0.31f), V(x,t+d), V(x+w,t), V(x+w,y), V(x,y+d));
            Poly(top, Diamond(V(x, t), w * scale));
        }
        void Turret(float x, float y, float w, float h, Color cap)
        {
            Block(x,y,w,h,stone,stone.Lightened(0.18f));
            var top = V(x, y-h-w*1.35f);
            Poly(cap, V(x-w*1.15f,y-h), top, V(x,y-h+w*0.58f));
            Poly(cap.Darkened(0.33f), top, V(x+w*1.15f,y-h), V(x,y-h+w*0.58f));
            Line(x-w*0.45f,y-h*0.58f,x-w*0.45f,y-h*0.26f,Ink,w*0.22f);
        }
        void Flag(float x, float y)
        {
            Line(x,y,x,y-19,Ink);
            Poly(team, V(x,y-19), V(x+15,y-16), V(x+9,y-12), V(x+13,y-8), V(x,y-10));
        }
        Poly(new Color(0,0,0,0.28f), Diamond(p + new Vector2(0, 5*scale), 33*scale));
        switch (family)
        {
            case "keep":
                Block(0, 2, 35, 18, stone, stone.Lightened(0.12f));
                Turret(0,-12,20,29,roof);
                Turret(-28,0,11,24,roof);
                Turret(28,0,11,24,roof);
                Block(0,16,11,21,stone,roof);
                Line(-5, 10, -5,19, Ink, 6);
                Flag(0,-66);
                break;
            case "house":
                Turret(-9,0,15,12,amber);
                Turret(9,6,14,10,roof);
                Line(13,2,13,9,wood,5);
                break;
            case "mine":
                Block(0,4,26,16,Muted,Paper);
                Block(-8,7,13,12,wood,Gold);
                Line(-13,10,-13,1,Ink,10);
                Line(-14,8,-4,17,wood,2);
                Line(-9,5,1,14,wood,2);
                Poly(Gold, Diamond(V(9,-15),9*scale));
                break;
            case "mushroom":
                Block(0,2,26,6,wood,Edge);
                for (int i = -1; i <= 1; i++)
                {
                    float y = i == 0 ? -33 : -15;
                    Line(i*15,1,i*15,y,stone,7);
                    DrawCircle(V(i*15,y),11*scale,i == 0 ? Red : amber);
                    DrawCircle(V(i*15-3,y-3),3*scale,Paper);
                }
                break;
            case "hall": case "rifle": case "guardTower": case "engine": case "cannonTower": case "guild":
                bool tower = family is "guardTower" or "cannonTower";
                int h = tower ? 41 : 23;
                Block(0,4,26,h,Muted,Ink);
                Block(0,3-h,27,6,stone,roof);
                Block(-7,-h,11,11,Muted,Gold);
                Line(-11,7,-11,-6,Ink,8);
                if (family is "engine" or "cannonTower" or "rifle")
                {
                    Line(5,-h-7,29,-h-18,Ink,9);
                    Line(5,-h-9,28,-h-20,Muted,4);
                    Line(20,-h-18,23,-h-12,Gold,3);
                }
                else Flag(11,-h);
                break;
            case "drum": case "pit": case "shaman": case "throwers": case "pens":
            case "hunter": case "hut": case "yard": case "scrap": case "watch":
                var hide = family == "hunter" ? new Color("60856b") : new Color("ba613e");
                Block(0,4,26,family == "watch" ? 34 : 11,wood,hide);
                int top = family == "watch" ? -30 : -7;
                Poly(hide, V(-28,top), V(-5,top-32), V(2,top+14));
                Poly(hide.Darkened(.35f), V(2,top+14), V(-5,top-32), V(28,top));
                Poly(Ink, V(-9,top+10), V(-5,top-7), V(1,top+15));
                Line(-15,top-31,8,top-15,stone,3);
                Line(6,top-33,-15,top-12,stone,3);
                if (family == "pens" || family == "hunter") Line(18,3,28,-16,Paper,5);
                if (family == "drum" || family == "pit") Block(16,6,13,17,wood,Gold);
                if (family == "shaman" || family == "watch") Flag(0,top-29);
                if (family == "scrap" || family == "yard") DrawCircle(V(16,-5),10*scale,Gold);
                if (family == "throwers") Line(15,9,23,-34,Paper,3);
                break;
            case "infirmary":
                Block(0, 3, 26, 22, stone, Paper);
                Line(-10,-19,10,-19,Red,5);
                Line(0,-26,0,-12,Red,5);
                break;
            case "signal":
                Block(0, 3, 21, 14, wood, stone);
                Line(-12,-7,-12,-30,Paper,3);
                Flag(-12,-28);
                Flag(9,-15);
                break;
            case "lookout":
                Block(0, 2, 10, 30, wood, stone);
                Block(0, -26, 19, 8, stone, roof);
                Line(-12,-33,17,-43,Ink,6);
                DrawCircle(V(17,-43),5*scale,Blue);
                break;
            case "toll":
                Block(0, 1, 25, 16, wood, Gold);
                Block(-12, 3, 8, 24, stone, amber);
                DrawCircle(V(8,-20),9*scale,Gold);
                DrawCircle(V(8,-20),6*scale,amber);
                break;
            case "quarry":
                Block(-10, -5, 15, 23, Muted, Paper);
                Block(11, 0, 12, 16, Edge, Muted);
                Block(-5, 8, 11, 13, Muted, stone);
                break;
            case "fence":
                for (int i=-2; i<=2; i++) Line(i*7,4,i*7,-14,wood,5);
                Line(-16,-2,16,-7,stone,3);
                break;
            case "stoneWall": case "wall":
                Block(0,2,18,18,stone,stone.Lightened(0.2f));
                Block(-10,0,5,21,stone,Paper);
                Block(10,0,5,21,stone,Paper);
                break;
            case "tower": case "magicTower":
                Turret(0,2,18,38,family == "tower" ? roof : new("9351ab"));
                Flag(0,-58);
                break;
            case "farm":
                Poly(wood, Diamond(p,31*scale));
                for (int i=-2; i<=2; i++)
                    Line(-13+i*5, 6+i*2.5f, 13+i*5, -7+i*2.5f, Gold, 4);
                Turret(-10,-5,13,13,amber);
                break;
            case "temple":
                Turret(0,0,17,29,amber);
                for (int i=0; i<4; i++)
                {
                    var d = Vector2.Right.Rotated(0.55f + i * Mathf.Pi / 2);
                    var hub = V(0,-25);
                    DrawLine(hub, hub+d*28*scale, wood, 3*scale, true);
                    DrawLine(hub+d*10*scale, hub+d*27*scale, Paper, 6*scale, true);
                }
                DrawCircle(V(0,-25), 4*scale, Ink);
                break;
            case "academy":
                Block(0,2,28,5,wood,new("cea677"));
                Flag(-12,-10);
                Flag(12,-5);
                Line(-12,10,8,-20,Paper,4);
                Line(12,10,-8,-20,Paper,4);
                break;
            case "forge":
                Block(-10,1,12,38,Muted,amber);
                goto case "smithy";
            case "smithy":
                Block(0,3,23,20,wood,stone);
                Block(8,-7,9,36,stone,Ink);
                Line(-10,7,-10,-4,Ink,12);
                Line(-10,6,-10,0,amber,7);
                DrawCircle(V(6,-50), 5*scale, new Color("bac4bc"));
                break;
            default:
                Turret(-8,-3,21,19,family == "market" ? amber : roof);
                Block(10,8,14,13,wood,stone);
                if (family == "archery")
                {
                    DrawCircle(V(10,-6), 13*scale, Paper);
                    DrawCircle(V(10,-6), 9*scale, Red);
                    DrawCircle(V(10,-6), 4*scale, Paper);
                }
                else if (family == "workshop" || family == "market")
                {
                    DrawCircle(V(9,8),9*scale,Ink);
                    DrawCircle(V(9,8),6*scale,Gold);
                    Line(2,3,17,13,wood,3);
                }
                else if (family == "stables")
                {
                    Line(8,3,12,-14,stone,11);
                    Line(12,-14,22,-10,stone,8);
                    DrawCircle(V(15,-15),2*scale,Ink);
                }
                else Flag(9,-15);
                break;
        }
        if (_config.Buildings[kind].UpgradeOf != null)
            Poly(Gold, Diamond(V(0,15), 8*scale));
    }
}
