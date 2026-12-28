using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege
{
    private static Color C(string value) => Color.FromHtml(value);
    private static readonly Color Ink = C("101d2a"), Panel = C("182d3e"), Raised = C("253f51"),
        Line = C("38566a"), Pale = C("eff1dd"), Muted = C("a0bac5"), Gold = C("ffcf71"),
        Blue = C("5be2e2"), Red = C("ff8276"), Green = C("98e09d"), Shadow = C("0a1a2380");
    private Color Local => _away ? Red : Blue;
    private Color Visitor => _away ? Blue : Red;
    private float Half => 32 * ScaleFactor;
    private void Poly(Color color, params Vector2[] pts) => DrawColoredPolygon(pts, color);
    private void Stroke(Vector2 a, Vector2 b, Color color, float w = 1) => DrawLine(a, b, color, w, true);
    private void Tile(Vector2 p, Color color, float size = 1, Color? edge = null)
    {
        float w = Half * size;
        Vector2[] pts = [p + new Vector2(0, -w / 2), p + new Vector2(w, 0), p + new Vector2(0, w / 2), p + new Vector2(-w, 0)];
        DrawColoredPolygon(pts, color);
        if (edge.HasValue) DrawPolyline([.. pts, pts[0]], edge.Value, 1, true);
    }

    private readonly List<Rect2> _occupiedLabels = [];
    private void Nameplate(Vector2 center, string text, Color color, Building building)
    {
        float width = Font.GetStringSize(text, fontSize: 12).X + 16;
        foreach (float offset in new[] { 0f, 20f, -Half * 3.1f, 40f })
        {
            var p = center + new Vector2(0, offset);
            var rect = new Rect2(p.X - width / 2, p.Y - 10, width, 20);
            if (p.X - width / 2 < 0 || p.X + width / 2 > 954 || p.Y < 78 || p.Y > 630 ||
                _occupiedLabels.Any(r => r.Intersects(rect))) continue;
            if (offset != 0) Stroke(center, p, Shadow, 2);
            Tag(p, text, color);
            _occupiedLabels.Add(rect);
            if (_brush == null && _build == null) Area(rect.Position.X, rect.Position.Y, width, 20, () => Inspect(building));
            break;
        }
    }

    private void Map()
    {
        // Shallow sea and raised, diamond-tiled island.
        Box(0, 0, 1280, 720, C("123547"));
        for (int i = 0; i < 145; i++)
        {
            var a = new Vector2((i * 1777) % 950, (i * 281) % 635);
            Stroke(a, a + new Vector2(i % 19 + 3, 0), C("27536788"), 1.4f);
        }
        var top = Pos(new(0, 0)) - new Vector2(0, Half / 2);
        var left = Pos(new(0, Height - 1)) - new Vector2(Half, 0);
        var bottom = Pos(new(Width - 1, Height - 1)) + new Vector2(0, Half / 2);
        var right = Pos(new(Width - 1, 0)) + new Vector2(Half, 0);
        var drop = new Vector2(0, Half * 0.78f);
        DrawPolyline([top, right + drop, bottom + drop, left + drop, top], C("357183"), 7, true);
        Poly(C("795036"), left, bottom, bottom + drop, left + drop);
        Poly(C("503d32"), bottom, right, right + drop, bottom + drop);
        for (int i = 0; i < 2; i++)
        {
            var d = drop * (i == 0 ? 0.26f : 0.10f);
            DrawPolyline([left + d, bottom + d, right + d], i == 0 ? C("ae8150") : C("cbb673"), Half * 0.2f);
        }

        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                var c = new GridCoord(x, y);
                var p = Pos(c);
                if (!VisibleAt(p, 3 * Half)) continue;
                var terrain = City.GroundAt(c);
                int hash = (x * 53 + y * 79 + x * y * 13 + _game.Settings.Seed) % 23;
                Color color = terrain switch
                {
                    Ground.Fertile => C("e1b74c"),
                    Ground.Forest => C("367558"),
                    Ground.Rock => C("859795"),
                    Ground.Iron => C("b36754"),
                    _ when x < Strip => (y + x) % 2 == 0 ? Visitor.Darkened(0.35f) : Visitor.Darkened(0.47f),
                    _ => C("85ad69").Lerp(C("578f61"), hash / 32f)
                };
                Tile(p, color, 1.035f);
                if (Planning)
                {
                    Stroke(p + new Vector2(-Half, 0), p + new Vector2(0, Half / 2), C("24493239"));
                    Stroke(p + new Vector2(0, Half / 2), p + new Vector2(Half, 0), C("24493239"));
                }
                if (terrain != Ground.Grass) Resource(p, terrain, hash);
                else if (hash < 3 && x >= Strip)
                {
                    Stroke(p, p + new Vector2(2, -2) * _zoom, C("cedb8299"));
                    Stroke(p, p + new Vector2(-1, -3) * _zoom, C("457d50aa"));
                }
            }
        var a1 = Pos(new(Strip, 0)) - new Vector2(0, Half / 2);
        var a2 = Pos(new(Strip, Height - 1)) - new Vector2(Half, 0);
        Stroke(a1, a2, Pale, 2);
        for (int j = 2; j < Height; j += 5)
        {
            var center = Pos(new(Strip - 1, j));
            Stroke(center + new Vector2(-6, -3) * _zoom, center + new Vector2(6, 3) * _zoom, Pale, 2);
            Stroke(center + new Vector2(0, 4) * _zoom, center + new Vector2(6, 3) * _zoom, Pale, 2);
            Stroke(center + new Vector2(6, -2) * _zoom, center + new Vector2(6, 3) * _zoom, Pale, 2);
        }

        foreach (var b in City.City.OrderBy(b => b.At.X + b.At.Y))
        {
            var cells = b.Cells;
            Color baseColor = b.Kind.Barrier() ? C("666958") : C("ad905c");
            bool selected = Planning && (_selected == b.Id || cells.Contains(Hover) && _build == null && _brush == null);
            foreach (var cell in cells) Tile(Pos(cell), selected ? Gold : baseColor, 0.99f, selected ? Pale : Shadow);
            if (selected) ShowRange(b);
            var p = BuildingCenter(b);
            if (!Planning && Field.Health(b) == 0)
            {
                foreach (var c in cells) Resource(Pos(c), Ground.Rock, 1);
                DrawCircle(p, Half * 0.36f, C("f88143"));
                DrawCircle(p - new Vector2(2, 5) * _zoom, Half * 0.4f, C("393633bb"));
                continue;
            }
            BuildingArt(b, p);
            if (!Planning && Field.Events.Any(e => e.Site.Id == b.Id))
                Bar(p.X - 21, p.Y - Half * 2.35f, 42, 5, Field.Health(b) / (float)b.MaxHealth, Local);
        }
        if (Planning)
        {
            _occupiedLabels.Clear();
            foreach (var post in _game.Player.Posts.Where(p => p.Attack == _away))
                _occupiedLabels.Add(new Rect2(Pos(post.At) - new Vector2(10, 18) * _zoom, new Vector2(20, 25) * _zoom));
            foreach (var b in City.City.Where(b => !b.Kind.Barrier()))
            {
                var p = BuildingCenter(b) + new Vector2(0, b.Kind == Site.Keep ? Half * 1.35f : Half * 0.88f);
                bool issue = !_away && _ledger.Errors.Any(e => e.Building == b);
                string name = (b.Scar ? "! " : "") + b.Kind.Title();
                if (b.Kind.Spec().Yield > 0) name += $" +{b.Output(City)}";
                if (b.Kind.Spec().Capacity > 0) name += $" {b.First + b.Second}";
                if (b.Kind == Site.Keep || b.Scar || _zoom >= 1.25f || b.Kind.Spec().Yield > 0 || _selected == b.Id)
                    Nameplate(p, name, issue || b.Scar ? Red : Pale, b);
            }
            foreach (var post in _game.Player.Posts.Where(p => p.Attack == _away))
            {
                bool bad = _ledger.Errors.Any(e => e.Post == post);
                foreach (var c in post.Cells) Tile(Pos(c), bad ? Red : Blue.Darkened(0.25f), 1, bad ? Gold : Blue);
                Army(post.Unit, Pos(post.At), Blue, false);
                if (bad) Tag(Pos(post.At) - new Vector2(0, 21), "!", Red);
            }
            if (!_away)
            {
                // Scout approximate landing sectors, not the CPU's exact formation.
                foreach (var wave in _game.Cpu.Posts.Where(p => p.Attack).GroupBy(p => p.At.Y / 7))
                {
                    var p = Pos(new(0, wave.Key * 7 + 3));
                    var tail = p - new Vector2(37, 18) * _zoom;
                    Stroke(tail, p, Red, 3);
                    Stroke(p, p - new Vector2(3, 10), Red, 3);
                    Stroke(p, p - new Vector2(10, -2), Red, 3);
                    if (OnMap && p.DistanceTo(_pointer) < 35) Tag(tail - new Vector2(0, 16), "Incoming • " + wave.Count(), Red);
                }
            }
            Preview();
        }
        else BattleArt();

        if (_zoom < 1.2f && Planning)
        {
            var start = Pos(new(0, 10));
            Tag(start - new Vector2(60, 53), _away ? "OUR LANDING" : "ENEMY LANDING", Visitor);
        }
    }

    private static bool VisibleAt(Vector2 p, float margin) =>
        p.X >= -margin && p.X <= 954 + margin && p.Y >= 66 - margin && p.Y <= 644 + margin;

    private Vector2 BuildingCenter(Building b)
    {
        var cells = b.Cells;
        return Center + _offset + Project(cells.Average(t => (float)t.X), cells.Average(t => (float)t.Y));
    }

    private void ShowRange(Building b)
    {
        int reach = b.Kind.Reach();
        if (reach == 0) return;
        var cells = b.Cells;
        foreach (var c in Rectangle(default, Width, Height))
            if (cells.Min(t => Math.Abs(t.X - c.X) + Math.Abs(t.Y - c.Y)) == reach)
                Tile(Pos(c), C("ffedaa88"));
    }

    private void Preview()
    {
        if (!OnMap || !Hover.Inside()) return;
        IEnumerable<GridCoord> cells = [Hover];
        bool legal = true;
        if (_build is { } kind)
        {
            var q = City.Preview(kind, Hover, _rotation, _move);
            cells = q.Candidate.Cells;
            legal = q.Error == null;
            if (legal) ShowRange(q.Candidate);
        }
        if (_brush is { } unit)
        {
            var post = new Post(unit, Hover, _away);
            cells = post.Cells;
            legal = _game.Player.CanPaint(post) == null;
        }
        foreach (var c in cells)
            Tile(Pos(c), legal ? C("fff7a78a") : C("f43235ad"), 1, legal ? Gold : Red);
    }

    private void Resource(Vector2 p, Ground ground, int variant)
    {
        var w = Half;
        Vector2 V(float x, float y) => p + new Vector2(x, y) * w;
        switch (ground)
        {
            case Ground.Forest:
                var height = 0.9f + variant % 4 * 0.13f;
                Stroke(V(0, 0.2f), V(0, -0.5f), C("5d452e"), 2 * _zoom);
                Poly(C("174d43"), V(-0.49f, 0), V(0, -height), V(0.49f, 0));
                Poly(C("39845b"), V(-0.49f, 0), V(0, -height), V(0, 0));
                Poly(C("61a15e"), V(-0.32f, -0.45f), V(0, -height - 0.1f), V(0.3f, -0.45f));
                break;
            case Ground.Fertile:
                for (int i = -1; i <= 1; i++)
                    Stroke(V(i * 0.26f - 0.32f, i * 0.13f + 0.16f), V(i * 0.26f + 0.32f, i * 0.13f - 0.16f), C("875525"), w * 0.15f);
                break;
            default:
                var iron = ground == Ground.Iron;
                Poly(iron ? C("743d3b") : C("546573"), V(-.65f, .06f), V(-.24f, -.5f), V(.23f, -.57f), V(.64f, .05f), V(.04f, .3f));
                Poly(iron ? C("f29058") : C("d2d7cd"), V(-.65f, .06f), V(-.24f, -.5f), V(.23f, -.57f), V(.08f, -.14f));
                break;
        }
    }

    private void BuildingArt(Building b, Vector2 p)
    {
        float size = Half * (b.Kind.Barrier() ? .94f : b.Kind == Site.Keep ? 2.85f : b.Kind.Spec().Width == 2 ? 1.45f : 1.85f);
        Vector2 V(float x, float y) => p + new Vector2(x, y) * size;
        var dark = C("695449");
        var light = C("dfc796");
        var stone = C("c8c4ac");
        var slate = C("536276");
        var roof = b.Kind switch
        {
            Site.Smith or Site.Mine => slate,
            Site.Farm or Site.Stables => C("df9a43"),
            Site.Woodcutter or Site.Bowyer => C("3f8265"),
            Site.Keep => Local.Darkened(0.28f),
            _ => C("c75233")
        };
        bool castle = b.Kind is Site.Tower or Site.Keep || b.Kind.Barrier();
        float h = b.Kind == Site.Tower ? 1.42f : castle ? .88f : .56f;
        Tile(p + new Vector2(0, size * .14f), Shadow, 1.11f * size / Half);
        Poly(castle ? stone : light, V(-.83f, 0), V(0, .41f), V(0, .41f - h), V(-.83f, -h));
        Poly(castle ? slate : dark, V(.83f, 0), V(0, .41f), V(0, .41f - h), V(.83f, -h));
        if (b.Kind != Site.Wall)
            Poly(Ink, V(-.58f, .12f), V(-.28f, .27f), V(-.28f, -.12f), V(-.58f, -.27f));
        if (castle)
        {
            Tile(V(0, -h), C("8f9399"), size * .85f / Half);
            foreach (int dir in new[] { -1, 1 })
                for (int i = 0; i < 3; i++)
                {
                    float x = i * .36f;
                    var pt = V(dir * x, .37f - x * .5f - h);
                    Stroke(pt, pt - new Vector2(0, size * .22f), dir < 0 ? Pale : stone, size * .18f);
                }
            if (b.Kind == Site.Keep)
            {
                Poly(roof, V(-.67f, -h), V(0, -h - .86f), V(0, -h + .24f));
                Poly(roof.Darkened(.4f), V(.67f, -h), V(0, -h - .86f), V(0, -h + .24f));
            }
            if (b.Kind == Site.Keep)
            {
                foreach (float x in new[] { -.73f, .73f })
                {
                    Stroke(V(x, 0), V(x, -1.03f), stone, size * .36f);
                    Poly(roof, V(x - .27f, -1), V(x, -1.47f), V(x + .27f, -1));
                    Stroke(V(x, -.45f), V(x, -.71f), Ink, size * .08f);
                }
            }
            if (b.Kind == Site.Gate) Stroke(V(-.7f, -.67f), V(.58f, -.23f), Local, 2 * _zoom);
        }
        else
        {
            Poly(roof, V(-1, -h), V(-.28f, -h - .68f), V(.51f, -h - .31f), V(0, -h + .48f));
            Poly(roof.Darkened(.35f), V(0, -h + .48f), V(.51f, -h - .31f), V(1, -h));
            Stroke(V(-.28f, -h - .68f), V(.51f, -h - .31f), Gold, 1.3f);
            if (b.Kind is Site.Smith or Site.Workshop or Site.Mine)
                Stroke(V(.32f, -h - .26f), V(.32f, -h - .92f), slate, size * .24f);
            if (b.Kind == Site.Range)
            {
                DrawCircle(V(.43f, -.2f), size * .27f, Pale);
                DrawCircle(V(.43f, -.2f), size * .16f, Red);
                DrawCircle(V(.43f, -.2f), size * .08f, Ink);
            }
            if (b.Kind == Site.Farm)
            {
                Stroke(V(-.7f, -.52f), V(.1f, -1.4f), Pale, size * .12f);
                Stroke(V(-.7f, -1.4f), V(.1f, -.52f), Pale, size * .12f);
                DrawCircle(V(-.3f, -.96f), size * .12f, dark);
            }
            if (b.Kind == Site.Woodcutter) Resource(V(.62f, .04f), Ground.Forest, 2);
            if (b.Kind == Site.Mine) Resource(V(.56f, .03f), Ground.Iron, 0);
            if (b.Kind == Site.Quarry) Resource(V(.55f, .08f), Ground.Rock, 0);
            if (b.Kind == Site.Stables)
            {
                for (int i = 0; i < 3; i++) Stroke(V(.18f + i * .21f, -.18f - i * .11f), V(.18f + i * .21f, .31f - i * .11f), light, size * .09f);
            }
            if (b.Kind == Site.Workshop)
            {
                DrawCircle(V(.43f, .04f), size * .28f, Ink);
                DrawCircle(V(.43f, .04f), size * .17f, Gold);
            }
        }
        if (b.Kind is Site.Keep or Site.Tower or Site.Barracks)
        {
            float y = b.Kind == Site.Barracks ? -1.12f : -1.56f;
            Stroke(V(0, y), V(0, y - .82f), Ink, 1.6f * _zoom);
            Poly(Local, V(0, y - .82f), V(.61f, y - .61f), V(0, y - .4f));
        }
    }

    private void Army(Product type, Vector2 p, Color team, bool hit, float? scale = null)
    {
        float s = scale ?? MathF.Max(1, _zoom * .86f);
        Vector2 V(float x, float y) => p + new Vector2(x, y) * s;
        if (type == Product.Ram)
        {
            Poly(C("623d2b"), V(-8, 0), V(8, 9), V(16, 3), V(0, -6));
            Stroke(V(-7, -6), V(12, 4), team, 6 * s);
            Stroke(V(-8, -8), V(12, 2), Gold, 2 * s);
            for (int i = 0; i < 3; i++) DrawCircle(V(-6 + i * 6, 2 + i * 3), 3 * s, Ink);
            return;
        }
        Tile(p, Shadow, .57f);
        if (type == Product.Knight)
        {
            Stroke(V(0, -2), V(11, 3), C("7c4232"), 8 * s);
            Stroke(V(10, 4), V(14, -4), Pale, 5 * s);
        }
        Stroke(V(0, 1), V(0, -8), Ink, 9 * s);
        Stroke(V(0, 0), V(0, -8), hit ? Pale : team, 6 * s);
        DrawCircle(V(0, -10), 4 * s, Ink);
        DrawCircle(V(0, -11), 3 * s, type == Product.Militia ? Gold : Pale);
        if (type == Product.Archer) DrawArc(V(3, -7), 5 * s, -1.6f, 1.6f, 8, Gold, 1.6f * s, true);
        else Stroke(V(4, -4), V(7, -15), Pale, 1.45f * s);
        if (type == Product.Guard)
        {
            DrawCircle(V(-4, -4), 5 * s, Ink);
            DrawCircle(V(-4, -4), 4 * s, team);
            DrawCircle(V(-4, -4), 1.6f * s, Gold);
        }
    }

    private void BattleArt()
    {
        foreach (var u in Field.Units.Where(u => u.Health > 0).OrderBy(u => u.At.X + u.At.Y))
        {
            var team = u.Invader ? Visitor : Local;
            float t = Mathf.Clamp((float)(Field.Tick + _clock - u.Moved) / u.Stats.MoveTicks, 0, 1);
            var p = Pos(u.From).Lerp(Pos(u.At), t);
            if (t is > 0 and < 1) p.Y -= MathF.Sin(t * MathF.PI) * 2;
            Army(u.Order.Unit, p, team, Field.Tick - u.Wounded < 3);
            Bar(p.X - 9, p.Y - 16 * _zoom - 3, 18, 3, u.Health / (float)u.Stats.Health, team);
        }
        if (Field.Result != Finish.Fighting) return;
        foreach (var hit in Field.Hits)
        {
            var a = Pos(hit.From) - new Vector2(0, 9 * _zoom);
            var b = Pos(hit.To) - new Vector2(0, 5 * _zoom);
            var color = hit.Invader ? Visitor : Local;
            float t = Math.Clamp((float)(Field.Tick + _clock - hit.Tick) / 6, 0, 1);
            if (hit.Ranged)
            {
                var tip = a.Lerp(b, t);
                Stroke(tip, tip.Lerp(a, .23f), Gold, 2);
                DrawCircle(tip, 3, Pale);
            }
            else Stroke(a, b, Gold, 2);
            if (_zoom >= 1.5f) Text($"−{hit.Damage}", b.X - 12, b.Y - 25 - t * 18, 13, color);
        }
    }
}
