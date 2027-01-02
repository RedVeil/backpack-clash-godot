using BackpackClash.Simulation.Kingdoms;
using Godot;
using Race = BackpackClash.Simulation.PrototypeA.Race;

namespace BackpackClash.Kingdoms;

public partial class KingdomGame
{
    static readonly Color Ink = new("0e1b25"), Deep = new("122633"), Panel = new("1b3341"), Line = new("345261"),
        Cream = new("fff1cd"), TextColor = new("f2efe1"), Dim = new("a5c1c9"), Gold = new("ffcf71"), Mint = new("6be2bf"),
        Coral = new("ff8970"), Sky = new("8acbff"), Lilac = new("c7a6ff");
    static readonly Color[] Colors = [Coral, Sky, Gold, Mint, Lilac];
    static Color ColorOf(Definition d) => Colors[(int)d.Kind];
    static Color Flag(Race r) => r switch { Race.Orks => Coral, Race.Dwarves => Sky, _ => Mint };
    void Box(float x, float y, float w, float h, Color c, Color? edge = null, float weight = 1)
    {
        DrawRect(new(x, y, w, h), c);
        if (edge.HasValue) DrawRect(new(x, y, w, h), edge.Value, false, weight);
    }
    void Label(string str, float x, float y, int size = 15, Color? color = null, float width = -1, bool center = false)
    {
        var font = ThemeDB.FallbackFont;
        while (size > 11 && width > 0 && font.GetStringSize(str, fontSize: size).X > width) size--;
        DrawString(font, new(x, y), str, center ? HorizontalAlignment.Center : HorizontalAlignment.Left, width, size, color ?? TextColor);
    }
    void Mid(string str, float x, float y, float width, int size = 15, Color? color = null) => Label(str, x, y, size, color, width, true);
    bool Btn(string title, float x, float y, float w, float h, Action action, bool on = false, bool main = false, int size = 15)
    {
        var rect = new Rect2(x, y, w, h);
        buttons.Add((rect, action));
        bool hover = rect.HasPoint(mouse);
        var c = main ? Gold : on ? new Color("245354") : Panel;
        Box(x, y, w, h, hover ? c.Lightened(.11f) : c, hover || main ? Gold : on ? Mint : Line);
        Mid(title, x + 4, y + h * .5f + size * .34f, w - 8, size, main ? Ink : on ? Mint : TextColor);
        return hover;
    }
    void Poly(Color c, params Vector2[] vertices) => DrawColoredPolygon(vertices, c);
    void Gem(float x, float y, float s, Color c)
    {
        Poly(c, new(x, y - s), new(x + s, y), new(x, y + s), new(x - s, y));
        Poly(c.Darkened(.4f), new(x - s, y), new(x + s, y), new(x, y + s));
        Poly(Cream, new(x, y - s * .72f), new(x, y - s * .2f), new(x - s * .56f, y));
    }
    // Miniatures share a 32-unit drawing grid in item cards, the city and the field.
    void Icon(Definition d, float x, float y, float size, Color? tint = null)
    {
        var c = tint ?? ColorOf(d);
        DrawSetTransform(new(x, y), 0, Vector2.One * (size / 32));
        Box(-13, 10, 26, 4, Ink);
        int n = d.Id.Sum(z => (int)z);
        if (d.Kind == Category.Overlay) Gem(0, 0, 13, c);
        else if (d.Kind == Category.Support)
        {
            Box(-10, -13, 3, 26, Gold);
            Box(-13, 10, 12, 3, Gold);
            Poly(c, new(-7, -12), new(14, -12), new(10, -4), new(14, 3), new(-7, 3));
            Gem(1, -5, 4, Ink);
        }
        else if (d.Role is "wall" or "gate")
        {
            for (int j = -12; j < 13; j += 6)
            { Box(j, -7, 5, 18, c); Poly(Cream, new(j, -7), new(j + 2, -12), new(j + 5, -7)); }
            Box(-13, 2, 29, 3, Ink);
        }
        else
        {
            Box(-10, -4, 20, 15, Cream);
            Box(4, -4, 6, 15, c.Darkened(.28f));
            Box(-6, 3, 5, 8, Ink);
            if (d.Kind == Category.Defense)
            {
                Box(-13, -10, 26, 7, c);
                for (int j = -13; j < 12; j += 10) Box(j, -14, 6, 5, Cream);
                Box(-12, -5, 24, 2, Ink);
            }
            else
            {
                if (d.Kind == Category.Army) { Box(4, -16, 1, 13, Cream); Box(5, -16, 9, 5, c); }
                else Box(-9, -12, 4, 12, c.Darkened(.4f));
                Poly(c, new(-15, -3), new(-3, -14), new(5, -14), new(15, -3));
                Poly(c.Darkened(.35f), new(-3, -14), new(5, -14), new(15, -3), new(6, -3));
            }
            Box(1, 0, 3, 4, Ink);
            if (n % 2 == 0) Box(7, 4, 6, 7, c.Darkened(.2f));
            if (n % 3 == 0) Box(-13, 6, 5, 5, c);
        }
        DrawSetTransform(Vector2.Zero);
    }
    void Mini(string shape, float x, float y, float size, Color color, int rot = 0)
    {
        if (shape == "") { Gem(x + size / 2, y + size / 2, size * .35f, color); return; }
        var tiles = Shapes.Tiles(shape, rot);
        int w = tiles.Max(c => c.X) + 1, h = tiles.Max(c => c.Y) + 1;
        float unit = Math.Min(size / Math.Max(w, h), size * .55f);
        foreach (var c in tiles) Box(x + (size - w * unit) / 2 + c.X * unit, y + (size - h * unit) / 2 + c.Y * unit, unit - 1, unit - 1, color);
    }
    void Castle(float x, float y, float scale, Color color, bool ruined = false)
    {
        DrawSetTransform(new(x, y), 0, Vector2.One * scale);
        Box(-36, 17, 72, 8, Ink);
        for (int i = -1; i < 2; i++)
        {
            int dx = i * 23, h = ruined ? 3 + i * 5 : i == 0 ? 45 : 24;
            Box(dx - 11, -h, 22, h + 20, Cream, Ink, 2);
            Box(dx + 5, -h, 5, h + 19, color.Darkened(.3f));
            if (!ruined)
            {
                Poly(color, new(dx - 15, -h), new(dx, -h - 20), new(dx + 15, -h));
                Poly(color.Darkened(.32f), new(dx, -h - 20), new(dx + 15, -h), new(dx + 4, -h));
                Box(dx - 4, -h + 6, 5, 9, Ink);
            }
        }
        if (!ruined)
        {
            Box(-8, 1, 16, 19, Ink); DrawCircle(new(0, 1), 8, Ink);
            Box(0, -84, 2, 22, Cream);
            Poly(color, new(2, -84), new(27, -77), new(2, -71));
        }
        DrawSetTransform(Vector2.Zero);
    }
    void Setup()
    {
        for (int i = 0; i < 42; i++) Box(0, 5 * i, 1280, 5, new Color("1f465d").Lerp(new("edac76"), i / 42f));
        DrawCircle(new(1024, 113), 57, new("ffd993"));
        for (int n = 0; n < 3; n++) for (int j = -1; j < 12; j++)
            {
                float x = j * 147 + n * 41, top = 52 + 38 * n + Mathf.Sin(j * 16 + n * 2) * 34;
                Poly(n == 0 ? new("665d70") : n == 1 ? new("364659") : Ink, new(x - 158, 212), new(x, top), new(x + 186, 212));
            }
        Castle(192, 174, 1.65f, Flag(race)); Castle(1098, 171, 1.35f, Flag(race));
        Box(300, 23, 680, 127, Ink with { A = .91f }, Gold);
        Mid("B A C K P A C K    C L A S H      /      A 5", 300, 52, 680, 14, Gold);
        Mid("Inventory Kingdoms", 300, 104, 680, 48, Cream);
        Mid("Build a city   ·   Take two bastions   ·   Win five before three losses", 300, 132, 680, 17, Mint);
        string[] traits = ["Extra shop and expansion choice", "Sacrifice sites to empower others", "Fuse duplicates and keep a keyword"];
        for (int i = 0; i < 3; i++)
        {
            var r = (Race)i; int x = 50 + i * 397;
            Btn("", x, 191, 383, 130, () => race = r, race == r);
            Label(r.ToString(), x + 17, 221, 22, Flag(r));
            Label(traits[i], x + 17, 245, 16, Cream, 350);
            for (int j = 0; j < 4; j++)
            {
                var d = Catalogue.All[Catalogue.Kits[i][j]];
                Icon(d, x + 46 + j * 95, 272, 32);
                Mid(d.Name, x + 1 + j * 95, 306, 91, 13, Dim);
            }
        }
        Label("CHOOSE A COMMANDER", 50, 357, 16, Gold);
        for (int i = 0; i < 6; i++)
        {
            var c = (Chief)i; int x = 50 + i % 3 * 397, y = 373 + i / 3 * 95;
            Btn("", x, y, 383, 83, () => chief = c, chief == c);
            Gem(x + 27, y + 24, 10, chief == c ? Gold : Dim);
            Label("The " + c, x + 48, y + 31, 20, Cream);
            var effects = Catalogue.Tradeoffs[i].Split(" | ");
            Label(effects[0], x + 18, y + 54, 15, Mint);
            Label(effects[1], x + 18, y + 73, 14, Coral);
        }
        Label("RUN SEED", 50, 592, 14, Dim);
        foreach (uint n in new uint[] { 17, 42, 91 })
            Btn(n.ToString(), n == 17 ? 146 : n == 42 ? 209 : 272, 565, 55, 39, () => seed = n, seed == n);
        Btn("Shuffle", 337, 565, 96, 39, () => seed = GD.Randi());
        Btn(enteringSeed ? seed + " _" : "Seed  " + seed, 448, 565, 205, 39, () => { enteringSeed = true; seed = 0; }, enteringSeed);
        if (saved != null) Label($"Saved    {saved.City.Race}  /  {saved.City.Leader}     {saved.City.Wins} W   {saved.City.Losses} L", 710, 592, 16, Mint);
        Btn("Inspect library", 50, 625, 184, 52, () => { screen = Screen.Library; libraryIndex = 0; inspectField = false; });
        Btn("Workshop sandbox", 247, 625, 204, 52, () => Start(true));
        Btn(saved == null ? "No saved run" : "Resume run", 705, 625, 232, 52, Resume, saved != null);
        Btn(confirmStart ? "Confirm replacement" : "Start run  →", 954, 625, 273, 52, () => Start(), main: true, size: 19);
        Mid(status, 30, 705, 1220, 15, Coral);
    }
    void Header()
    {
        Box(0, 0, 1280, 65, Deep);
        Label($"{P.Race}  /  {P.Leader}", 18, 25, 17, Flag(P.Race), 225);
        Label($"{(sandbox ? "Lab" : "Round " + P.Round)}     {P.Wins}/5 wins    {P.Losses}/3 losses", 18, 49, 14, Dim, 227);
        Label($"{P.Gold}g   +{stats.Gold}", 254, 28, 21, Gold, 130);
        Label($"Food  {stats.Demand} / {stats.Food}   {stats.Supply:P0}", 254, 50, 14, stats.Supply < 1 ? Coral : Mint, 170);
        Btn("Inventory", 442, 12, 124, 40, () => { screen = Screen.City; picked = 0; zoom = 1; pan = default; }, screen == Screen.City);
        Btn("Deployment", 574, 12, 132, 40, () => { screen = Screen.Field; picked = 0; expansion = -1; }, screen == Screen.Field);
        Btn("Undo", 730, 12, 78, 40, Undo);
        Btn("Save & exit", 817, 12, 121, 40, Menu);
        Btn("Auto plan", 948, 12, 111, 40, () => UpdatePlan(new Planner(Strategy.Balanced).Spend(P), "Auto plan applied · Undo to revert"));
        Btn(warning ? "Confirm fight" : "Fight  →", 1075, 10, 187, 44, Fight, main: true, size: 18);
        Mid(note == "" ? (screen == Screen.City ? "Click or drag a site   ·   R rotate   ·   Right click cancel   ·   Ctrl+Z undo   ·   Wheel zoom   ·   Middle drag pan" : "Place defenses on the banks, traps and walls on the road   ·   Capture two bastions to win") : note, 12, 706, 1256, 15, note == "" ? Dim : Gold);
    }
}
