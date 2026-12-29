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
    private float Half => TileW;
    private void Poly(Color color, params Vector2[] pts) => _surface.DrawColoredPolygon(pts, color);
    private void Stroke(Vector2 a, Vector2 b, Color color, float w = 1) => _surface.DrawLine(a, b, color, w, true);
    private Vector2 North => -(AxisX + AxisY) / 2;
    private Vector2 East => (AxisX - AxisY) / 2;
    private void Tile(Vector2 p, Color color, float size = 1, Color? edge = null)
    {
        Vector2[] pts = [p + North * size, p + East * size, p - North * size, p - East * size];
        _surface.DrawColoredPolygon(pts, color);
        if (edge.HasValue) _surface.DrawPolyline([.. pts, pts[0]], edge.Value, 1, true);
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
            if (!_survey && _brush == null && _build == null) Area(rect.Position.X, rect.Position.Y, width, 20, () => Inspect(building));
            break;
        }
    }

    // The shallow central river crossing and timber bridges share the
    // same crossing rules. A barricade is the only allowed construction.
    private bool Ford(GridCoord c) => City.GroundAt(c) == Ground.Bridge &&
        Math.Abs(c.X - Mid) <= 8 && Math.Abs(c.Y - Mid) <= 8;

    private void Landscape()
    {
        // Shallow sea and raised, diamond-tiled island.
        Box(0, 0, 1280, 720, C("123547"));
        for (int i = 0; i < 145; i++)
        {
            var a = new Vector2((i * 1777) % 950, (i * 281) % 635);
            Stroke(a, a + new Vector2(i % 19 + 3, 0), C("27536788"), 1.4f);
        }
        var top = Pos(new(Strip, Strip)) + North;
        var left = Pos(new(Strip, Height - Strip - 1)) - East;
        var bottom = Pos(new(Width - Strip - 1, Height - Strip - 1)) - North;
        var right = Pos(new(Width - Strip - 1, Strip)) + East;
        var drop = new Vector2(0, Half * 0.78f);
        _surface.DrawPolyline([top, right + drop, bottom + drop, left + drop, top], C("357183"), 7, true);
        Poly(C("795036"), left, bottom, bottom + drop, left + drop);
        Poly(C("503d32"), bottom, right, right + drop, bottom + drop);
        for (int i = 0; i < 2; i++)
        {
            var d = drop * (i == 0 ? 0.26f : 0.10f);
            _surface.DrawPolyline([left + d, bottom + d, right + d], i == 0 ? C("ae8150") : C("cbb673"), Half * 0.2f);
        }

        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                var c = new GridCoord(x, y);
                if (!City.Board.Interior(c)) continue;
                var p = Pos(c);
                if (!VisibleAt(p, 3 * Half)) continue;
                if (Concealed(c))
                {
                    Tile(p, (x * 7 + y * 3) % 17 < 3 ? C("283e50") : C("263b4e"), 1.05f);
                    continue;
                }
                var terrain = City.GroundAt(c);
                int hash = (int)((uint)(x * 53 + y * 79 + x * y * 13 + _game.Settings.Seed) % 23);
                float sunlight = .39f + .18f * Mathf.Sin(.36f * x + y * .19f) + .17f * Mathf.Cos(.51f * y - x * .31f);
                Color color = terrain switch
                {
                    Ground.Lake => C("28788a").Lerp(C("29929b"), hash / 23f),
                    Ground.River => C("339fb1").Lerp(C("388cb2"), hash / 23f),
                    Ground.Bridge => C("bd9158"),
                    Ground.Mountain => C("67776a"),
                    Ground.Fertile => C("e1b74c"),
                    Ground.Forest => C("367558"),
                    Ground.Rock => C("859795"),
                    Ground.Iron => C("b36754"),
                    _ when x < Strip => (y + x) % 2 == 0 ? Visitor.Darkened(0.35f) : Visitor.Darkened(0.47f),
                    _ => C("9abc68").Lerp(C("42885f"), sunlight + hash / 100f)
                };
                Tile(p, color, 1.035f);
                if (Planning && _zoom >= 1.35f && terrain < Ground.River)
                {
                    Stroke(p - East, p - North, C("24493239"));
                    Stroke(p - North, p + East, C("24493239"));
                }
                if (terrain is Ground.River or Ground.Lake)
                {
                    void Bank(int dx, int dy, Vector2 a, Vector2 b)
                    {
                        var next = c.Offset(dx, dy);
                        if (!next.Inside(Width) || Concealed(next) || City.GroundAt(next) is Ground.River or Ground.Lake or Ground.Bridge) return;
                        Stroke(p + a, p + b, C("b3e4cb"), 1.8f * _zoom);
                    }
                    Bank(-1, 0, North, -East);
                    Bank(1, 0, -North, East);
                    Bank(0, -1, North, East);
                    Bank(0, 1, -North, -East);
                }
                if (Ford(c))
                {
                    Tile(p, C("64b7ae"), 1.04f);
                    Stroke(p - East * .54f, p + East * .19f, C("c3eee0"), Half * .16f);
                    _surface.DrawCircle(p + AxisX * .2f, Half * .20f, C("dec898"));
                    _surface.DrawCircle(p - AxisX * .2f, Half * .13f, C("908e78"));
                }
                else if (terrain != Ground.Grass) Resource(p, terrain, hash);
                else if (hash <= 4 && x >= Strip)
                {
                    Stroke(p, p + new Vector2(2, -2) * _zoom, C("cedb8299"));
                    Stroke(p, p + new Vector2(-1, -3) * _zoom, C("457d50aa"));
                    if (hash == 1) _surface.DrawCircle(p + new Vector2(2, -3) * _zoom, 1.15f * _zoom, C("f9dc91"));
                }
            }
    }

    private void Settlement(bool staticPass = false)
    {
        foreach (var b in City.City.OrderBy(b => Pos(b.At).Y))
        {
            var p = BuildingCenter(b);
            if (!VisibleAt(p, Half * 6)) continue;
            if (!Planning && !staticPass && Field.Health(b) > 0)
            {
                if (Field.Health(b) < b.MaxHealth)
                {
                    float w = b.Kind == Site.Keep ? 42 : Math.Clamp(Half * 2, 11, 30);
                    Bar(p.X - w / 2, p.Y - Half * (b.Kind == Site.Keep ? 5 : 2.35f), w, b.Kind == Site.Keep ? 5 : 3, Field.Health(b) / (float)b.MaxHealth, Local);
                }
                continue;
            }
            var cells = b.Cells;
            Color baseColor = b.Kind.Barrier() ? C("666958") : C("ad905c");
            bool selected = Planning && (_selected == b.Id || cells.Contains(Hover) && _build == null && _brush == null);
            if (Planning || staticPass) foreach (var cell in cells) Tile(Pos(cell), selected ? Gold : baseColor, 0.99f, selected ? Pale : Shadow);
            if (selected) ShowRange(b);
            if (!Planning && Field.Health(b) == 0)
            {
                if (staticPass) { foreach (var c in cells) Resource(Pos(c), Ground.Rock, 1); continue; }
                float spark = Mathf.Sin((Field.Tick + (float)_clock) * .67f + b.Id);
                float radius = Half * (b.Kind.Barrier() ? .33f : .68f);
                Poly(C("ee6335"), p - new Vector2(radius, 0), p - new Vector2(radius * .55f, radius * (1.6f + spark * .35f)), p + new Vector2(0, -radius * .6f), p + new Vector2(radius * .51f, -radius * 1.25f), p + new Vector2(radius, 0));
                _surface.DrawCircle(p, radius * .51f, Gold);
                _surface.DrawCircle(p - new Vector2(radius * spark, radius * 2.15f), radius * .84f, C("36333aa6"));
                continue;
            }
            if (b.Kind.Barrier()) Rampart(b, p);
            else BuildingArt(b, p);
            if (Planning && (b.Reduced || b.Service == Service.Outside)) _surface.DrawCircle(p, Half * .25f, Red);
        }
        if (staticPass) return;
        if (Planning)
        {
            _occupiedLabels.Clear();
            if (_away && _intel)
                foreach (var guard in City.Posts) _occupiedLabels.Add(new Rect2(Pos(guard.At) - new Vector2(6, 12), new Vector2(12, 15)));
            foreach (var post in _game.Player.Posts.Where(p => ShowPosts && p.Attack == _away))
                _occupiedLabels.Add(new Rect2(Pos(post.At) - new Vector2(10, 18) * _zoom, new Vector2(20, 25) * _zoom));
            foreach (var b in City.City.Where(b => _labels && _build == null && _brush == null && !b.Kind.Barrier()))
            {
                var p = BuildingCenter(b) + new Vector2(0, b.Kind == Site.Keep ? Half * 1.35f : Half * 0.88f);
                bool issue = !_away && _ledger.Errors.Any(e => e.Building == b);
                string name = (b.Service == Service.Outside ? "OFF • " : b.Service == Service.Disrupted ? "LINK • " : b.Scar ? "! " : "") + b.Kind.Title();
                if (!_away && b.Kind.Spec().Yield > 0) name += $" +{b.Output(City)}";
                if (!_away && b.Kind.Spec().Capacity > 0) name += $" {_ledger.Training(b)}";
                if (!_away && _layer == Layer.Workers && _ledger.Staffed(b) + b.Residents > 0) name = b.Residents > 0 ? $"+{b.Residents} workers" : $"{_ledger.Staffed(b)} {(_ledger.Staffed(b) == 1 ? "job" : "jobs")}";
                if (b.Kind == Site.Keep || b.Reduced || b.Service == Service.Outside || _zoom >= 1.85f || b.Kind.Radius() > 0 || _selected == b.Id || !_away && _layer == Layer.Workers)
                    Nameplate(p, name, issue || b.Reduced || b.Service == Service.Outside || !_away && _layer == Layer.Workers && _ledger.Jobs > _ledger.Workforce && b.Workers > 0 ? Red : Pale, b);
            }
            foreach (var post in _game.Player.Posts.Where(p => ShowPosts && p.Attack == _away))
            {
                bool bad = _ledger.Errors.Any(e => e.Post == post);
                foreach (var c in post.Cells) Tile(Pos(c), bad ? Red : Blue.Darkened(0.25f), 1, bad ? Gold : Blue);
                Army(post.Unit, Pos(post.At), Blue, false);
                if (bad) Tag(Pos(post.At) - new Vector2(0, 21), "!", Red);
            }
            if (_away && _intel)
            {
                foreach (var post in City.Posts) Army(post.Unit, Pos(post.At), Red, false);
                foreach (var report in _game.Report.Regions)
                    Tag(Pos(report.Center), $"~ {report.Size} {report.Category}", Red);
            }
            if (!_away && _layer == Layer.Damage)
                foreach (var site in City.City.Where(b => b.Reduced || b.Service == Service.Outside))
                    Tile(BuildingCenter(site), C("ff48337a"), 2, Red);
            if (!_away && _layer == Layer.Defenders)
                foreach (var post in City.Posts.Where(p => !p.Attack)) _surface.DrawArc(Pos(post.At), Half * .8f, 0, Mathf.Tau, 12, Pale, 1);
            Preview();
        }
        else BattleArt();
    }

    private bool VisibleAt(Vector2 p, float margin) =>
        p.X >= -margin && p.X <= (Planning ? 954 : WindowWidth) + margin && p.Y >= -margin && p.Y <= (Planning ? 644 : WindowHeight) + margin;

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
        if (!OnMap || !Hover.Inside(Width)) return;
        if (_survey)
        {
            foreach (var c in City.Disc(Hover, Kingdom.SurveyRadius)) Tile(Pos(c), C("efc05252"));
            Tile(Pos(Hover), City.SurveyError(Hover) == null ? Gold : Red);
            return;
        }
        IEnumerable<GridCoord> cells = [Hover];
        bool legal = true;
        if (_build is { } kind)
        {
            if (kind.Barrier() && !_move.HasValue)
            {
                var plan = WallOrder(kind);
                foreach (var c in plan.Cells) Tile(Pos(c), _erase ? Red : Gold, 1, Pale);
                if (plan.Error != null) Tile(Pos(Hover), Red);
                return;
            }
            var q = City.Preview(kind, Hover, _rotation, _move);
            if (q.Error == null && kind.Radius() > 0) Influence(City.PreviewInfluence(q));
            cells = q.Candidate.Cells;
            legal = q.Error == null;
            if (legal) ShowRange(q.Candidate);
        }
        if (_brush is { } unit)
        {
            if (_anchor != null || _size > 1)
            {
                var region = BrushTiles(Hover).ToHashSet();
                var filled = _erase ? _game.Player.Posts.Where(p => p.Attack == _away && p.Cells.Any(region.Contains)) :
                    Fill(unit, region).Posts.Skip(_game.Player.Posts.Length);
                foreach (var c in region.Where(c => c.Inside(Width))) Tile(Pos(c), C("101d2a44"), 1, Muted);
                foreach (var c in filled.SelectMany(p => p.Cells))
                    Tile(Pos(c), _erase ? C("f43235ad") : C("fff7a78a"), 1, _erase ? Red : Gold);
                return;
            }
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
            case Ground.Mountain:
                var summit = V((variant % 5 - 2) * .085f, -1.05f - (variant % 7) * .12f);
                Poly(C("394e55"), V(-.82f, .25f), summit, V(.83f, .38f), V(.1f, .57f));
                Poly(C("879392"), V(-.82f, .25f), summit, V(-.2f, .11f), V(.1f, .57f));
                Poly(C("b8c5b7"), V(-.82f, .25f), summit, V(-.35f, -.2f));
                Poly(C("f3f4db"), summit, summit.Lerp(V(.83f, .38f), .34f), summit + new Vector2(0, w * .32f), summit.Lerp(V(-.82f, .25f), .39f));
                break;
            case Ground.River:
            case Ground.Lake:
                if (variant % 3 != 0) Stroke(V(-.32f, .11f), V(.25f, .04f), C("99e6da99"), 1.5f * _zoom);
                if (variant % 4 == 1) Stroke(V(.01f, -.15f), V(.38f, -.19f), Pale, _zoom);
                break;
            case Ground.Bridge:
                for (int i = -1; i <= 1; i++)
                    Stroke(p + AxisX * i / 3 - AxisY * .48f, p + AxisX * i / 3 + AxisY * .48f, C("86583c"), _zoom);
                Stroke(p + North, p + East, C("654630"), 2 * _zoom);
                Stroke(p + North, p + East, C("e9b55f"), _zoom);
                break;
            case Ground.Forest:
                var height = 1.02f + variant % 4 * 0.17f;
                _surface.DrawCircle(V(.06f, .1f), w * .43f, C("103e3e83"));
                Stroke(V(0, 0.2f), V(0, -0.5f), C("5d452e"), 2 * _zoom);
                Poly(C("174d43"), V(-0.49f, 0), V(0, -height), V(0.49f, 0));
                Poly(C("39845b"), V(-0.49f, 0), V(0, -height), V(0, 0));
                Poly(variant % 2 == 0 ? C("75b360") : C("58a477"), V(-0.38f, -0.44f), V(0, -height - 0.1f), V(0.34f, -0.44f));
                break;
            case Ground.Fertile:
                for (int i = -1; i <= 1; i++)
                    Stroke(V(i * 0.26f - 0.32f, i * 0.13f + 0.16f), V(i * 0.26f + 0.32f, i * 0.13f - 0.16f), C("875525"), w * 0.15f);
                if (variant % 2 == 0) Stroke(V(.18f, -.2f), V(.23f, -.56f), C("ffe893"), .13f * w);
                break;
            default:
                var iron = ground == Ground.Iron;
                Poly(iron ? C("743d3b") : C("546573"), V(-.65f, .06f), V(-.24f, -.5f), V(.23f, -.57f), V(.64f, .05f), V(.04f, .3f));
                Poly(iron ? C("f29058") : C("d2d7cd"), V(-.65f, .06f), V(-.24f, -.5f), V(.23f, -.57f), V(.08f, -.14f));
                break;
        }
    }

    private void Rampart(Building b, Vector2 p)
    {
        bool timber = b.Kind is Site.Palisade or Site.Barricade;
        float h = Half * (b.Kind == Site.Barricade ? .32f : timber ? .73f : 1);
        Color side = timber ? C("744128") : C("505764"), top = timber ? C("fac070") : C("e3e1cf");
        foreach (var target in new[] { b.At.Offset(1, 0), b.At.Offset(0, 1), b.At.Offset(-1, 0), b.At.Offset(0, -1) })
        {
            if (City.At(target) is not { } link || !link.Kind.Barrier() || !Planning && Field.Health(link) == 0) continue;
            var end = p.Lerp(Pos(target), .58f);
            Stroke(p - new Vector2(0, h / 2), end - new Vector2(0, h / 2), side, h);
            Stroke(p - new Vector2(0, h), end - new Vector2(0, h), top, Half * .32f);
        }
        Stroke(p, p - new Vector2(0, h), side, Half * .8f);
        for (int i = -1; i <= 1; i++)
        {
            var a = p + new Vector2(i * Half * .28f, 0);
            Stroke(a, a - new Vector2(0, h), i == 1 ? side : top.Darkened(.22f), Half * .22f);
            Stroke(a - new Vector2(0, h * .84f), a - new Vector2(0, h * 1.17f), top, Half * .22f);
        }
        if (b.Kind == Site.Gate)
        {
            Stroke(p, p - new Vector2(0, h * .8f), Ink, Half * .58f);
            Stroke(p - new Vector2(0, h * .1f), p - new Vector2(0, h * .7f), Local, Half * .24f);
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
            Site.House => C("9d4852"),
            Site.Market => C("da7851"),
            Site.Guild => C("755999"),
            Site.Village or Site.Keep or Site.Fortress => Local.Darkened(0.28f),
            _ => C("c75233")
        };
        bool castle = b.Kind.Tower() || b.Kind is Site.Keep or Site.Fortress or Site.Outpost;
        float h = b.Kind.Tower() ? 1.42f : castle ? .88f : .56f;
        Tile(p + new Vector2(0, size * .14f), Shadow, 1.11f * size / Half);
        Poly(castle ? stone : light, V(-.83f, 0), V(0, .41f), V(0, .41f - h), V(-.83f, -h));
        Poly(castle ? slate : dark, V(.83f, 0), V(0, .41f), V(0, .41f - h), V(.83f, -h));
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
                Stroke(V(.39f, -.27f), V(.39f, -.56f), Ink, size * .1f);
                foreach (float x in new[] { -.73f, .73f })
                {
                    Stroke(V(x, 0), V(x, -1.03f), stone, size * .36f);
                    Poly(roof, V(x - .27f, -1), V(x, -1.47f), V(x + .27f, -1));
                    Stroke(V(x, -.45f), V(x, -.71f), Ink, size * .08f);
                }
            }
            if (b.Kind == Site.Outpost || b.Kind == Site.Fortress)
            {
                Stroke(V(0, -.8f), V(0, -1.7f), dark, size * .25f);
                Poly(Local, V(-.64f, -1.32f), V(0, -2), V(.64f, -1.32f));
            }
            if (b.Kind == Site.Ballista)
            {
                Stroke(V(-.52f, -1.92f), V(.55f, -1.11f), dark, size * .24f);
                Stroke(V(-.07f, -1.95f), V(-.61f, -1.28f), Gold, size * .14f);
            }
        }
        else
        {
            Poly(roof, V(-1, -h), V(-.28f, -h - .68f), V(.51f, -h - .31f), V(0, -h + .48f));
            Poly(roof.Darkened(.35f), V(0, -h + .48f), V(.51f, -h - .31f), V(1, -h));
            Stroke(V(-.28f, -h - .68f), V(.51f, -h - .31f), Gold, 1.3f);
            if (b.Kind is Site.Smith or Site.Workshop or Site.Mine)
                Stroke(V(.32f, -h - .26f), V(.32f, -h - .92f), slate, size * .24f);
            if (b.Kind is Site.Market or Site.House)
                for (int i = 0; i < 4; i++) Stroke(V(.12f + .17f * i, -.28f - .08f * i), V(.12f + .17f * i, .03f - .08f * i), i % 2 == 0 ? Gold : Pale, size * .13f);
            if (b.Kind is Site.Guild or Site.Village)
            {
                Stroke(V(.18f, -.5f), V(.18f, -1.41f), stone, size * .35f);
                Poly(roof, V(-.22f, -1.38f), V(.18f, -2.09f), V(.56f, -1.38f));
                _surface.DrawCircle(V(.18f, -1.18f), size * .1f, Gold);
            }
            if (b.Kind == Site.Smith)
            {
                _surface.DrawCircle(V(-.44f, -.06f), size * .16f, C("f48137"));
                Stroke(V(.28f, -.91f), V(.28f, -1.32f), C("444756"), size * .18f);
            }
            if (b.Kind == Site.Bowyer)
            {
                _surface.DrawArc(V(.31f, -.16f), size * .34f, -1.55f, 1.55f, 8, Gold, size * .11f, true);
                Stroke(V(.31f, -.5f), V(.31f, .18f), Pale, _zoom);
            }
            if (b.Kind == Site.Range)
            {
                _surface.DrawCircle(V(.43f, -.2f), size * .27f, Pale);
                _surface.DrawCircle(V(.43f, -.2f), size * .16f, Red);
                _surface.DrawCircle(V(.43f, -.2f), size * .08f, Ink);
            }
            if (b.Kind == Site.Farm)
            {
                Stroke(V(-.7f, -.52f), V(.1f, -1.4f), Pale, size * .12f);
                Stroke(V(-.7f, -1.4f), V(.1f, -.52f), Pale, size * .12f);
                _surface.DrawCircle(V(-.3f, -.96f), size * .12f, dark);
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
                _surface.DrawCircle(V(.43f, .04f), size * .28f, Ink);
                _surface.DrawCircle(V(.43f, .04f), size * .17f, Gold);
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
        float s = scale ?? MathF.Max(.50f, Half * .067f);
        Vector2 V(float x, float y) => p + new Vector2(x, y) * s;
        if (type == Product.Ram)
        {
            Poly(C("623d2b"), V(-8, 0), V(8, 9), V(16, 3), V(0, -6));
            Stroke(V(-7, -6), V(12, 4), team, 6 * s);
            Stroke(V(-8, -8), V(12, 2), Gold, 2 * s);
            for (int i = 0; i < 3; i++) _surface.DrawCircle(V(-6 + i * 6, 2 + i * 3), 3 * s, Ink);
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
        _surface.DrawCircle(V(0, -10), 4 * s, Ink);
        _surface.DrawCircle(V(0, -11), 3 * s, type == Product.Militia ? Gold : Pale);
        if (type == Product.Archer) _surface.DrawArc(V(3, -7), 5 * s, -1.6f, 1.6f, 8, Gold, 1.6f * s, true);
        else Stroke(V(4, -4), V(7, -15), Pale, 1.45f * s);
        if (type == Product.Guard)
        {
            _surface.DrawCircle(V(-4, -4), 5 * s, Ink);
            _surface.DrawCircle(V(-4, -4), 4 * s, team);
            _surface.DrawCircle(V(-4, -4), 1.6f * s, Gold);
        }
    }

    private void BattleArt()
    {
        foreach (var u in Field.Units.Where(u => u.Health > 0).OrderBy(u => Pos(u.At).Y))
        {
            var team = u.Invader ? Visitor : Local;
            float t = Mathf.Clamp((float)(Field.Tick + _clock - u.Moved) / u.TravelTicks, 0, 1);
            var p = Pos(u.From).Lerp(Pos(u.At), t);
            if (!VisibleAt(p, 3 * Half)) continue;
            if (t is > 0 and < 1) p.Y -= MathF.Sin(t * MathF.PI) * 2;
            Army(u.Order.Unit, p, team, Field.Tick - u.Wounded < 3);
            if (_zoom > 1.6f || Half >= 7 && u.Health < u.Stats.Health)
                Bar(p.X - 6, p.Y - 1.15f * Half - 3, 12, 2, u.Health / (float)u.Stats.Health, team);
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
                var tip = a.Lerp(b, t) - new Vector2(0, MathF.Sin(MathF.PI * t) * 9 * _zoom);
                Stroke(tip, tip.Lerp(a, .23f), Gold, 2);
                _surface.DrawCircle(tip, 3, Pale);
            }
            else Stroke(a, b, Gold, 2);
            if (_zoom >= 1.5f) Text($"−{hit.Damage}", b.X - 12, b.Y - 25 - t * 18, 13, color);
        }
    }
}
