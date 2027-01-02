using BackpackClash.Simulation.CityDefense;
using Godot;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Shapes = BackpackClash.Simulation.Kingdoms.Shapes;
using static BackpackClash.CityDefense.Surface;

namespace BackpackClash.CityDefense;

public partial class CityGame
{
    const int MapHeader = 34;
    const int Columns = 2 * Terrain.Width;
    static bool River(int x) => x == Terrain.RiverX - 1 || x == Terrain.RiverX;
    Vector2 CenterOfMap => new Vector2(map.W / 2, (map.H + MapHeader) / 2) + pan;
    Vector2 Tile
    {
        get
        {
            float y = Math.Min((map.H - MapHeader - 9) / Terrain.Height, map.W / (Columns + 1));
            float x = Math.Min((map.W - 20) / Columns, y * 1.72f);
            return new Vector2(x, y) * zoom;
        }
    }
    static readonly Vector2 GridCenter = new(Terrain.RiverX, Terrain.Height / 2f);
    Vector2 Point(double x, double y) => CenterOfMap + Tile * (new Vector2((float)x + .5f, (float)y + .5f) - GridCenter);
    Vector2 Point(Cell c, int side = 0) { var w = Terrain.World(side, c); return Point(w.X, w.Y); }
    Cell CellAt(Vector2 point)
    {
        var c = (point - CenterOfMap) / Tile + GridCenter;
        return new(Mathf.FloorToInt(c.X), Mathf.FloorToInt(c.Y));
    }
    Vector2 Slot(Item item, int side) => Point(item.Cells[^1], side) + Tile * new Vector2(.31f, .16f);
    Vector2 SiteCenter(Item item, int side)
    {
        var cells = item.Cells;
        var c = cells.MinBy(c => Math.Abs(c.X - cells.Average(t => t.X)) + Math.Abs(c.Y - cells.Average(t => t.Y)));
        return Point(c, side);
    }
    void Pad(Surface s, Cell c, int side, Color fill, Color edge, float width = 1, float inset = 1)
    {
        var p = Point(c, side) - Tile / 2 + new Vector2(inset, inset);
        var r = new Rect2(p, Tile - Vector2.One * (2 * inset));
        s.DrawRect(r, fill); s.DrawRect(r, edge, false, width);
    }

    void DrawMap(Surface s)
    {
        var t = Tile;
        float w = t.X, h = t.Y;
        var topLeft = Point(Terrain.HomeX, 0) - t / 2;
        float x0 = topLeft.X, y0 = topLeft.Y;
        var ground = new Color("487861");
        s.Box(0, 0, s.W, s.H, new("203f42"));
        s.Box(x0 - 4, y0 - 4, w * Columns + 8, h * Terrain.Height + 8, new("2a544c"), 8);
        var plan = future ?? home;
        var player = preview?.Next ?? City;
        var focus = Inspect(out int team);
        var upgrade = Equipment ? held : Planning ? cards.FirstOrDefault(c => Over(c.Card)).Offer?.Item ?? InReserve() : null;
        if (Holding)
        {
            team = 0;
            focus = Equipment ? player.At(Cursor) : held != null ? player.Find(held.Id) : null;
        }
        var paths = Enumerable.Range(0, 3).Select(i => plan.Paths[i].Concat(rival.Paths[i].Reverse().Select(c => Terrain.World(1, c))).ToArray()).ToArray();
        var roads = paths.SelectMany(p => p).ToHashSet();
        for (int y = 0; y < Terrain.Height; y++)
            for (int column = 0; column < Columns; column++)
            {
                int x = Terrain.HomeX + column;
                var c = new Cell(x, y);
                int hash = (column * 73 + y * 307 + column * y * 19 + column * column * 37 + y * y * 43) % 101;
                var p = Point(c);
                var col = ground.Lightened(hash % 5 * .009f);
                if (River(x)) col = new Color("347d88").Lightened(hash % 4 * .018f);
                s.Box(p.X - w / 2, p.Y - h / 2, w + .6f, h + .6f, col);
                if (Routing && x < Terrain.RiverX) s.DrawRect(new(p - t / 2, t), new Color("d0ffba38"), false, 1);
                if (roads.Contains(c)) continue;
                if (River(x))
                {
                    float a = p.X + w * ((hash % 6) - 3) * .10f;
                    s.Line(a, p.Y, a + w * .24f, p.Y, new Color("67afb7"), 1.5f);
                    s.Line(a + 5, p.Y + 4, a + w * .16f + 5, p.Y + 4, new Color("5e9ba8"), 1);
                    s.Box(p.X + (x < Terrain.RiverX ? -w / 2 : w / 2 - 3), p.Y - h / 2, 3, h, new("55999b"));
                    if (hash % 5 == 0) { s.Dot(a, p.Y + 5, h * .14f, new("367264")); s.Dot(a - 2, p.Y + 3, h * .11f, new("85bb73")); }
                }
                else if ((y is 0 or 12 && hash % 3 == 0) || hash % 17 == 0)
                {
                    if (Routing && x < Terrain.RiverX) continue;
                    for (int j = 0; j < 2; j++)
                    {
                        float a = p.X + w * (j == 0 ? -.14f : .16f);
                        float b = p.Y + h * (j == 0 ? .25f : .39f);
                        float r = h * (j == 0 ? .26f : .18f);
                        s.Dot(a + 1, b - 2, r * .83f, new("305848"));
                        s.Box(a - 2, b - r, 4, r, new("704a34"));
                        s.Poly(new("224d43"), new(a - r, b - r * .47f), new(a, b - r * 2.7f), new(a + r, b - r * .47f));
                        s.Poly(new("35705a"), new(a - r * .94f, b - r), new(a, b - r * 3), new(a + r * .94f, b - r));
                        s.Poly(new("75a867"), new(a - r * .68f, b - r * 1.65f), new(a, b - r * 3), new(a + r * .68f, b - r * 1.65f));
                    }
                }
                else if (hash % 5 == 0 || (y is 0 or 12 && hash % 3 != 1))
                {
                    float r = h * (.11f + hash % 4 * .034f);
                    for (int j = 0; j < 2; j++)
                    {
                        float a = p.X + r * j * 1.3f, b = p.Y + r * j * .7f;
                        s.Dot(a + 1, b + 3, r * 1.1f, new("2c584b"));
                        s.Dot(a, b, r, new("316849"));
                        s.Dot(a - 1, b - r * .37f, r * .78f, new("6b9b59")); r *= .72f;
                    }
                }
                else
                {
                    float a = p.X + w * ((hash % 5) - 2) / 8;
                    s.Line(a, p.Y, a - 2, p.Y - 3, new Color("81aa72"), 1.4f);
                    s.Line(a + 1, p.Y, a + 3, p.Y - 4, new Color("81aa72"), 1.4f);
                    if (hash % 7 == 0) s.Dot(a + 4, p.Y, 1.6f, Gold);
                }
            }
        for (int i = 0; i < 3; i++)
        {
            var line = paths[i].Select(c => Point(c)).ToArray();
            foreach (var (color, width) in new[] { ("31584a", .99f), ("907053", .90f), ("cfad79", .82f), ("dbbb88", .65f) })
            {
                s.DrawPolyline(line, new Color(color), h * width, true);
                foreach (var c in line) s.Dot(c.X, c.Y, h * width * .5f, new(color));
            }
            for (int j = 1; j < line.Length - 1; j++)
            {
                var a = line[j];
                if (River(paths[i][j].X))
                {
                    for (int k = 0; k < 5; k++)
                        s.Box(a.X - w / 2 + k * w / 5, a.Y - h * .49f, w / 5 - 1, h * .98f, new("ba8956"));
                    foreach (int d in new[] { -1, 1 })
                    {
                        s.Box(a.X - w / 2, a.Y + d * h * .46f - 2, w, 4, new("714631"));
                        s.Dot(a.X - w * .4f, a.Y + d * h * .46f, 3, Milk);
                    }
                }
                else
                {
                    s.Dot(a.X + 4, a.Y + h * .21f, h * .05f, new("be9c70"));
                    s.Line(a.X - 6, a.Y - h * .22f, a.X - 1, a.Y - h * .22f, new Color("edd199"), 2);
                    if (Planning && j % 3 == 0)
                    {
                        var dir = (line[j + 1] - line[j - 1]).Normalized() * (paths[i][j].X < Terrain.RiverX ? 1 : -1);
                        s.Arrow(a - dir * 7, a + dir * 7, new("775a43aa"), 2);
                    }
                }
            }
            if (battle?.Territorial == true) DrawAdvance(s, i);
        }
        for (int side = 0; side < 2; side++)
        {
            var city = side == 0 ? player : run.Rival.City;
            var layout = side == 0 ? plan : rival;
            var accent = Team(side);
            var vacant = side == 0 ? new Color("89bfa8") : new Color("ca9d86");
            foreach (var c in city.Land)
            {
                var p = Point(c, side) - t / 2;
                if (!city.Land.Contains(new(c.X, c.Y + 1)))
                {
                    s.Box(p.X, p.Y + h - 4, w, h * .23f, new("263f36"));
                    s.Box(p.X + 1, p.Y + h - 5, w - 2, h * .2f, new("816246"));
                }
            }
            foreach (var c in city.Land)
            {
                var p = Point(c, side) - t / 2;
                s.Box(p.X, p.Y - 4, w + .5f, h + .5f, vacant.Darkened(.45f));
                s.Box(p.X + 1, p.Y - 3, w - 2, h - 2, vacant);
                s.Box(p.X + 1, p.Y - 3, w - 2, 2, vacant.Lightened(.38f));
                if (Planning && side == 0)
                {
                    s.Line(p.X + w / 2 - 3, p.Y + h / 2 - 4, p.X + w / 2 + 3, p.Y + h / 2 - 4, new("537e69"), 1.5f);
                    s.Line(p.X + w / 2, p.Y + h / 2 - 7, p.X + w / 2, p.Y + h / 2 - 1, new("537e69"), 1.5f);
                }
            }
            foreach (var site in layout.Sites.Values)
            {
                var item = site.Item;
                var cells = site.Cells;
                bool related = side == team && focus != null && (item.Id == focus.Id || site.Sources.Contains(focus.Id) ||
                    layout.Sites.GetValueOrDefault(focus.Id)?.Sources.Contains(item.Id) == true);
                bool lost = future != null && side == 0 && focus != null &&
                    home.Sites.GetValueOrDefault(item.Id)?.Sources.Contains(focus.Id) == true && !related;
                bool highlight = lost || related || side == 0 && upgrade?.Def.Fits(item.Def) == true;
                var edge = highlight ? Gold : accent;
                if (lost) edge = Red;
                var fill = side == 0 ? new Color("32778a") : new Color("9b5854");
                foreach (var c in cells)
                {
                    var p = Point(c, side) - t / 2 - new Vector2(0, 4);
                    s.Box(p.X, p.Y, w + .4f, h + .4f, highlight ? fill.Lightened(.22f) : fill);
                    foreach (var d in Shapes.Steps)
                    {
                        if (cells.Contains(new(c.X + d.X, c.Y + d.Y))) continue;
                        var start = p + new Vector2(1, 1);
                        var end = p + t - Vector2.One;
                        if (d.X != 0) start.X = end.X = d.X * (side == 0 ? 1 : -1) == 1 ? end.X : start.X;
                        else start.Y = end.Y = d.Y == 1 ? end.Y : start.Y;
                        s.DrawLine(start, end, edge, highlight ? 3 : 1.6f);
                    }
                }
                var a = SiteCenter(item, side);
                float size = Math.Min(w * 1.08f, h * (cells.Length == 1 ? 1.14f : 1.36f));
                if (item.Key == "barracks") size = Math.Min(w * 1.6f, h * 1.77f);
                if (cells.Length == 2 || cells.Length == 4 && item.Key == "barracks")
                    a = (Point(cells[0], side) + Point(cells[^1], side)) / 2;
                s.Icon(item.Key, a.X, a.Y - h * .15f, size, side);
                if (item.Key == "yard")
                {
                    var d = Shapes.Steps[item.Turn];
                    var dir = new Vector2(d.X * (1 - 2 * side), d.Y);
                    s.Arrow(a, a + dir * 18, Gold);
                }
                if (item.Def.Slot)
                {
                    var socket = Slot(item, side);
                    s.Dot(socket.X, socket.Y, 7, Ink);
                    if (site.Gear != null) s.Icon(site.Gear.Key, socket.X, socket.Y, 15, side);
                    else s.Center(socket.X, socket.Y - 1, "+", 12, accent, true);
                }
                if (!site.Active) s.Center(a.X + 11, a.Y, "!", 18, Gold, true);
                if (battle != null && site.Active && site.Period > 0)
                    s.Bar(a.X, a.Y + h * .28f, w * .6f, 4, battle.Progress(side, site), item.Def.Kind == Kind.Economy ? Gold : Mint);
            }
        }
        if (focus != null && (team == 0 ? plan : rival).Sites.GetValueOrDefault(focus.Id) is { } inspected)
        {
            if (inspected.Def.Kind == Kind.Tower)
            {
                foreach (var c in inspected.Cells)
                {
                    s.DrawSetTransform(Point(c, team), 0, t);
                    s.DrawArc(Vector2.Zero, inspected.Reach / 100f, 0, Mathf.Tau, 96, Gold, 2 / h, true);
                    s.DrawSetTransform(Vector2.Zero);
                }
                foreach (var c in roads)
                {
                    var local = Terrain.World(team, c);
                    if (inspected.Covers(local.X, local.Y)) Pad(s, c, 0, new("ffcd455f"), Gold, 2);
                }
            }
            if (inspected.Def.Kind == Kind.Army && inspected.Active)
                foreach (int lane in inspected.Nearest(battle == null ? null : battle.Open))
                {
                    var path = (team == 0 ? plan : rival).Paths[lane];
                    var target = path.MinBy(c => inspected.Cells.Min(p => Terrain.Distance(p, c)));
                    s.DrawPolyline(path.Select(c => Point(c, team)).ToArray(), Gold, 4, true);
                    s.Arrow(SiteCenter(focus, team), Point(target, team), Gold);
                    s.Arrow(Point(path[1], team), Point(path[2], team), Gold);
                }
        }
        if (Routing && future != null)
        {
            var towers = plan.Sites.Values.Where(a => a.Def.Kind == Kind.Tower).ToArray();
            for (int lane = 0; lane < 3; lane++)
            {
                if (!home.Paths[lane].SequenceEqual(plan.Paths[lane]))
                    s.DrawPolyline(plan.Paths[lane].Select(c => Point(c)).ToArray(), Gold, 3, true);
                foreach (var cell in plan.Paths[lane])
                {
                    int count = towers.Count(tower => tower.Covers(cell.X, cell.Y));
                    if (count > 0) Pad(s, cell, 0, count > 1 ? new("ffcd4575") : new("64febb46"), count > 1 ? Gold : Mint);
                }
            }
            foreach (var army in plan.Sites.Values.Where(a => a.Def.Kind == Kind.Army && a.Active))
                foreach (int lane in army.Nearest())
                    s.Arrow(SiteCenter(army.Item, 0), Point(plan.Paths[lane][1]), Blue, 2);
        }
        DrawForces(s);
        if (battle?.Territorial != false)
            for (int lane = 0; lane < 3; lane++) DrawBoundary(s, lane);
        if (Holding && Over(map) && !Equipment)
        {
            bool valid = preview?.Next != null;
            foreach (var c in Shapes.At(Footprint, turn, Origin))
                Pad(s, c, 0, valid ? new("64febb46") : new("ff535691"), valid ? Mint : Red, 2);
        }
        DrawStrip(s, plan);
    }

    Vector2 RoadPoint(int lane, int distance)
    {
        var (x, y) = battle!.Point(lane, distance);
        return Point(x, y);
    }

    Vector2 Bridge(int lane) => Point(Terrain.RiverX - .5f, Terrain.Row(lane));

    // Tint only the part beyond the bridge. Include each bend and both partial segments.
    void DrawAdvance(Surface s, int lane)
    {
        var b = battle!;
        int end = b.Fronts[lane].Distance;
        int start = b.Fronts[lane].BridgeDistance;
        if (start == end) return;
        var color = Team(end > start ? 0 : 1);
        int step = Math.Sign(end - start) * 100;
        List<Vector2> points = [Bridge(lane)];
        for (int d = start + step / 2; step > 0 ? d < end : d > end; d += step)
            points.Add(RoadPoint(lane, d));
        points.Add(RoadPoint(lane, end));
        var strip = points.ToArray();
        s.DrawPolyline(strip, new Color(color, .5f), Tile.Y * .95f, true);
        s.DrawPolyline(strip, new Color(Ink, .22f), Tile.Y * .78f, true);
    }

    Vector2 Boundary(int lane) => battle == null ? Bridge(lane) : RoadPoint(lane, battle.Fronts[lane].Distance);

    void DrawBoundary(Surface s, int lane)
    {
        var p = Boundary(lane);
        var normal = Vector2.Down;
        var color = Milk;
        if (battle != null)
        {
            var f = battle.Fronts[lane];
            normal = (RoadPoint(lane, f.Distance + 6) - RoadPoint(lane, f.Distance - 6)).Normalized().Orthogonal();
            if (f.Control(0) != .5m) color = Team(f.Control(0) > .5m ? 0 : 1);
        }
        var across = normal.Orthogonal();
        float radius = Tile.Y * .48f;
        float size = Planning ? 4 : 7;
        foreach (int dir in new[] { -1, 1 })
        {
            var n = normal * dir;
            var edge = p + radius * n;
            var tip = edge - n * 4;
            var basePoint = edge + size * n;
            s.Poly(Ink, tip - n * 3, basePoint + across * (size + 3) + n * 2, basePoint - across * (size + 3) + n * 2);
            s.Poly(color, tip, basePoint + across * size, basePoint - across * size);
        }
    }

    void DrawForces(Surface s)
    {
        float h = Tile.Y;
        for (int lane = 0; lane < 3; lane++)
        {
            for (int side = 0; side < 2; side++)
                for (int index = 0; index <= 1; index++)
                {
                    var layout = side == 0 ? future ?? home : rival;
                    var cell = layout.Paths[lane][index];
                    var a = Point(cell, side);
                    var fort = battle?.Forts[side][lane];
                    int max = index == 0 ? Battle.BastionHp : Battle.GateHp;
                    int hp = fort == null ? max : index == 0 ? fort.Hp : fort.Gate;
                    if (hp > 0)
                    {
                        var above = new Cell(cell.X, cell.Y - 1);
                        bool crowded = cell.Y == 0 || layout.Paths.Any(path => path.Contains(above)) ||
                            layout.Sites.Values.Any(site => site.Cells.Contains(above));
                        float size = index == 0 ? (crowded ? 1.06f : 1.45f) : 1.02f;
                        s.Icon(index == 0 ? "fort" : "gate", a.X, a.Y - (crowded ? 0 : 3),
                            Math.Min(h * size, Tile.X * 1.03f), side);
                        s.Bar(a.X, a.Y + h * .36f, Tile.X * .78f, 4, hp / (double)max, Team(side));
                    }
                    else s.Center(a.X, a.Y, "×", 24, Ink, true);
                }
            if (battle == null) continue;
            foreach (var u in battle.Troops[lane])
            {
                var (x, y) = battle.Position(u);
                var a = Point(x, y);
                int dir = u.Side == 0 ? 1 : -1;
                float r = h * (u.Def.Key switch { "siege" => .21f, "stable" => .19f, "guard" or "camp" => .12f, _ => .15f });
                var next = battle.Point(lane, (u.Side == 0 ? u.Distance : battle.Length(lane) - u.Distance) + 1);
                var normal = new Vector2((float)(y - next.Y), (float)(next.X - x)).Normalized();
                a += normal * ((u.File - 1) * h * .29f);
                s.DrawSetTransform(a, 0, new(dir * r / 6, r / 6));
                s.Dot(1, 2, 7, Shadow);
                if (u.Def.Key == "siege")
                {
                    s.Box(-7, -5, 14, 9, Ink); s.Box(-6, -4, 12, 6, Team(u.Side));
                    s.Dot(-4, 4, 3, Ink); s.Dot(4, 4, 3, Ink); s.Line(0, 0, 9, -7, Ink, 4); s.Dot(9, -7, 3, Gold);
                }
                else
                {
                    s.Box(-5, -1, 10, 7, Ink);
                    s.Box(-4, -2, 8, 6, Team(u.Side));
                    s.Dot(0, -3, 5, Ink);
                    s.Box(-3, -6, 7, 3, u.Def.Key == "range" ? Team(u.Side) : Milk);
                    s.Box(1, -3, 3, 2, Gold);
                    if (u.Def.Key == "range") s.DrawArc(new(3, 0), 5, -1.3f, 1.3f, 8, Ink, 2);
                    if (u.Def.Key == "stable")
                    {
                        s.Line(-6, -3, 10, -8, Ink, 2);
                        s.Box(-7, 1, 16, 5, new("764335")); s.Box(5, -3, 5, 7, new("764335"));
                    }
                    if (u.Def.Key == "barracks")
                    {
                        s.Line(5, 2, 8, -7, Ink, 3); s.Line(5, 2, 8, -7, Milk, 1.6f);
                        s.Box(-4, -8, 5, 2, Team(u.Side));
                    }
                }
                s.DrawSetTransform(Vector2.Zero);
                if (u.Hp < u.Max) s.Bar(a.X, a.Y - r - 3, r * 2, 1.7f, u.Hp / (double)u.Max, Gold);
                if (u.Slow > battle.Tick || u.Poison > battle.Tick || u.Burn > battle.Tick)
                    s.Dot(a.X, a.Y, 2, u.Slow > battle.Tick ? Milk : u.Burn > battle.Tick ? Gold : Mint);
            }
        }
        if (battle == null) return;
        foreach (var shot in battle.Shots)
        {
            var a = Point(shot.X, shot.Y);
            var b = Point(shot.ToX, shot.ToY);
            float t = (battle.Tick - shot.Tick + 1) / 4f;
            var pos = a.Lerp(b, t);
            var color = shot.Key switch { "frost" => Blue, "poison" => Mint, "mortar" or "cannon" => Gold, _ => Milk };
            s.DrawLine(pos, a.Lerp(b, t - .18f), color, 2, true);
            s.Dot(pos.X, pos.Y, shot.Key == "mortar" ? 5 : 2.4f, color);
        }
    }
}
