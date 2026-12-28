using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege
{
    private static Font Font => ThemeDB.FallbackFont;
    private void Box(float x, float y, float w, float h, Color color) => DrawRect(new Rect2(x, y, w, h), color);
    private void Text(string s, float x, float y, int size, Color color, float width = -1, HorizontalAlignment align = HorizontalAlignment.Left)
        => DrawString(Font, new Vector2(Mathf.Round(x), Mathf.Round(y + size)), s, align, width, size, color);
    private void Tag(Vector2 center, string text, Color color)
    {
        float w = Font.GetStringSize(text, fontSize: 12).X + 12;
        Box(center.X - w / 2, center.Y - 9, w, 18, C("102332ec"));
        Text(text, center.X - w / 2 + 6, center.Y - 8, 12, color);
    }
    private void Bar(float x, float y, float w, float h, float ratio, Color color)
    {
        Box(x - 1, y - 1, w + 2, h + 2, Ink);
        Box(x, y, w, h, Raised);
        Box(x, y, w * Math.Clamp(ratio, 0, 1), h, color);
    }

    private bool Area(float x, float y, float w, float h, Action action, string hint = "")
    {
        var rect = new Rect2(x, y, w, h);
        _buttons.Add((rect, action, hint));
        return rect.HasPoint(_pointer);
    }

    private void Btn(string label, float x, float y, float w, float h, Action action, Color? color = null,
        bool selected = false, string hint = "", int size = 14, bool disabled = false)
    {
        var tint = color ?? Pale;
        bool hover = !disabled && Area(x, y, w, h, action, hint);
        var fill = disabled ? Panel : selected ? tint : hover ? Line : Raised;
        Box(x, y, w, h, fill);
        Box(x, y, w, 1, hover ? Pale : fill.Lightened(.11f));
        Box(x, y + h - 2, w, 2, fill.Darkened(.24f));
        Text(label, x, y + (h - size) / 2 - 2, size, disabled ? Muted : selected ? Ink : tint, w, HorizontalAlignment.Center);
    }

    public override void _Draw()
    {
        _buttons.Clear();
        Map();
        Box(0, 0, 1280, 66, Ink);
        Box(0, 64, 1280, 2, Line);
        Box(954, 66, 326, 654, Panel);
        Box(954, 64, 2, 656, Line);
        Box(0, 644, 954, 76, Ink);
        Box(0, 643, 954, 1, Line);
        Header();
        if (Planning) Planner();
        else BattleDesk();
        Footer();
        if (_overlay != Overlay.None)
        {
            _buttons.Clear();
            Box(0, 0, 1280, 720, C("08151fbc"));
            Dialog();
        }
    }

    private void Header()
    {
        Poly(Gold, new(18, 14), new(46, 14), new(46, 40), new(32, 51), new(18, 40));
        Poly(Ink, new(22, 20), new(29, 25), new(32, 19), new(35, 25), new(42, 20), new(39, 35), new(25, 35));
        Text("CASTLE SIEGE", 57, 7, 21, Pale);
        Text($"PROTOTYPE B   /   {_game.Settings.Seed}   •   {_game.Settings.Opponent}", 58, 35, 12, Gold);
        Text($"Round {_game.Round} / {Rounds}", 262, 8, 17, Pale);
        Text(Planning ? "PLANNING" : Fighting ? "LIVE SIEGES" : "SETTLED", 263, 33, 13, Green);
        Btn($"Home    {_game.HomeLife}", 397, 12, 148, 40, () => MapTo(false), Blue, !_away, "Your kingdom • paint defenders anywhere inside", 16);
        Btn($"Invasion    {_game.AwayLife}", 551, 12, 164, 40, () => MapTo(true), Red, _away, "Enemy kingdom • paint attackers on the striped edge", 16);
        Text("TAB   switch front", 738, 12, 13, Muted);
        Text(_game.Settings.Level + (_game.Settings.Midgame ? "  •  Midgame" : "  •  Opening"), 738, 32, 13, Pale);
        Btn("Guide", 971, 14, 78, 36, () => _overlay = Overlay.Help);
        Btn("New match", 1055, 14, 116, 36, NewMatch);
        Btn("Save", 1177, 14, 88, 36, () => { Save(); Note("Saved • resume on next launch"); }, Green);
    }

    private void Footer()
    {
        Btn("−", 16, 657, 34, 32, () => Zoom(.8f, Center));
        Btn("+", 54, 657, 34, 32, () => Zoom(1.25f, Center));
        Btn("Fit  F", 92, 657, 60, 32, () => { Fit(); _follow = false; });
        Text("Wheel • pan MMB / WASD", 16, 693, 12, Muted);
        bool inMap = OnMap && Hover.Inside();
        string hint = _buttons.LastOrDefault(b => b.Area.HasPoint(_pointer)).Hint ?? "";
        string title = _away ? "Invade from the striped edge  ↘" : "Defend your kingdom   •   Invasion from upper left  ↘";
        string info = Planning ? "Select a building to inspect it. Choose a troop to paint positions." :
            "Space pauses both sieges. Select an incident to locate it.";
        Color accent = Pale;
        if (Planning && _brush is { } unit)
        {
            title = $"{unit}   /   {(_away ? "Attack" : "Defend")}   •   {_ledger.Left(unit)} left   •   {unit.Stats().Width}×{unit.Stats().Height}";
            info = "Drag to paint • right-drag to erase • Tab switches front • Esc cancels";
            if (inMap && _game.Player.CanPaint(new(unit, Hover, _away)) is { } error) info = error;
        }
        else if (Planning && _build is { } s)
        {
            var q = City.Preview(s, Hover, _rotation, _move);
            var b = q.Candidate;
            title = $"{(_move != null ? "Move" : "Build")} {s.Title()}  •  {q.Cost} points + {q.Stone} stone   •   R rotates   /   Esc cancels";
            if (s.Spec().Yield > 0) title += $"   •   {b.Count(City)}/4 {s.Spec().Node}   +{b.Output(City)}  ({(b.Scar ? 100 - ScarPercent : 100)}%)";
            info = inMap ? q.Error ?? "Click to place here" : "Hover a tile to preview. Click to place.";
            if (inMap && q.Error != null) accent = Red;
        }
        else if (inMap)
        {
            var at = Hover;
            if (City.At(at) is { } b)
            {
                title = $"{b.Kind.Title()}  #{b.Id}   •   {b.Cells.Length} tiles   •   {(Planning ? b.MaxHealth : Field.Health(b))} HP";
                if (b.Scar) title += "   •   Raid damage";
                info = b.Kind.Spec().Yield > 0 ? $"{b.Count(City)} {b.Kind.Spec().Node} tiles  →  {b.Output(City)} {b.Kind.Spec().Source} / round" :
                    string.Join("    ", b.Recipes.Select(p => $"{b.Order(p)} {p}"));
            }
            else title = $"{(at.X < Strip ? "Landing strip" : City.GroundAt(at))}   •   {at.X}, {at.Y}    /   Invaders march ↘ toward the Keep";
        }
        if (!Planning)
        {
            title = $"{(_away ? "Our attack" : "Home defense")}   /   {Field.Result}    •    {Field.Raiders} invaders    •    {Field.Defenders} defenders";
            if (inMap && City.At(Hover) is { } target) title = $"{target.Kind.Title()} #{target.Id}   /   {Field.Health(target)} HP";
            info = Fighting ? "Space pauses both fronts • Tab switches view • click an incident to locate it" :
                "Both fronts settled • open Battle results to continue.";
        }
        if (Planning && _brush == null && _build == null && inMap)
        {
            var post = _game.Player.Posts.FirstOrDefault(p => p.Attack == _away && p.Cells.Contains(Hover));
            if (post is not null)
            {
                title = $"{post.Unit}   •   {(post.Attack ? "Invasion" : "Home")}    /    {post.Unit.Stats().Health} HP";
                info = "Select the troop row to paint or erase posts.";
            }
        }
        if (hint.Length > 0) info = hint;
        if (_noticeTime > 0) { title = _notice; accent = Gold; }
        if (_error.Length > 0) { title = _error; accent = Red; }
        Text(title, 193, 655, 16, accent, 748);
        Text(info, 193, 684, 14, Muted, 750);
    }

    private void Planner()
    {
        Btn("Deploy", 969, 79, 94, 34, () => PageTo(Page.Deploy), Blue, _page == Page.Deploy);
        Btn("Build", 1068, 79, 94, 34, () => { MapTo(false); PageTo(Page.Build); }, Gold, _page == Page.Build);
        Btn("Orders", 1167, 79, 98, 34, () => { MapTo(false); PageTo(Page.Orders); }, Blue, _page == Page.Orders);
        switch (_page)
        {
            case Page.Deploy: Muster(); break;
            case Page.Build: Shop(); break;
            case Page.Focus: Details(); break;
            default: Orders(); break;
        }
        Box(968, 400, 298, 1, Line);
        Text("THIS ROUND", 972, 409, 13, Gold);
        Text("Made", 1097, 409, 13, Muted);
        Text("Used", 1159, 409, 13, Muted);
        Text("Net", 1225, 409, 13, Muted);
        int y = 432;
        foreach (var p in Goods)
        {
            int net = _ledger.Net(p);
            if (Area(969, y, 296, 22, () => Supply(p), $"Show every source and use of {p}") || net < 0)
                Box(969, y, 296, 22, net < 0 ? C("613039") : Raised);
            Text(p.ToString(), 974, y, 14, Pale);
            Text(_ledger.Made(p).ToString(), 1092, y, 14, Pale, 44, HorizontalAlignment.Center);
            Text(_ledger.Used(p).ToString(), 1154, y, 14, Pale, 44, HorizontalAlignment.Center);
            Text(net.ToString("+0;-0;0"), 1206, y, 14, net < 0 ? Red : net > 0 ? Green : Muted, 58, HorizontalAlignment.Center);
            y += 22;
        }
        Box(968, 590, 298, 1, Line);
        if (_ledger.Errors.FirstOrDefault() is { } error)
        {
            Btn($"{_ledger.Errors.Count} !   {error.Message}", 969, 598, 296, 32, () => Issue(error), Red, false, "Locate this problem", 13);
        }
        else Text(_ledger.Idle > 0 ? $"{_ledger.Idle} unposted • will expire" : "All orders ready", 974, 604, 15, _ledger.Idle > 0 ? Gold : Green);
        Text($"{_game.Player.Allowance} build pts   •   {_game.Player.Walls} basic walls   •   no carry", 971, 636, 13, Muted);
        Btn("Undo", 969, 663, 75, 42, Undo, Pale, false, "Undo last edit or brush stroke • Ctrl+Z", 14, !_game.CanUndo);
        Btn(_ledger.Legal ? "Commit both  →" : "Fix orders first", 1051, 663, 214, 42, () => _overlay = Overlay.Confirm, Gold, true, "Review both fronts before freezing the plan", 16, !_ledger.Legal);
    }

    private void Muster()
    {
        Text("TROOPS", 972, 125, 13, Gold);
        Text("Home   Away   Left    +1", 1086, 125, 13, Muted);
        int y = 151;
        foreach (var p in Troops)
        {
            var left = _ledger.Left(p);
            bool active = _brush == p;
            string recipe = $"{p.Craft().Maker.Title()}   •   {Needs(p)} → 1 {p}   •   {p.Stats().Width}×{p.Stats().Height}";
            bool hover = Area(969, y, 296, 30, () => { _brush = _brush == p ? null : p; _noticeTime = 0; }, recipe);
            Box(969, y, 296, 30, active ? Blue.Darkened(.58f) : hover ? Line : Raised);
            Army(p, new Vector2(985, y + 19), Blue, false, 1);
            Text(p.ToString(), 1008, y + 4, 14, Pale);
            Text(_ledger.Assigned(p, false).ToString(), 1086, y + 4, 14, Pale, 38, HorizontalAlignment.Center);
            Text(_ledger.Assigned(p, true).ToString(), 1138, y + 4, 14, Pale, 38, HorizontalAlignment.Center);
            Text(left.ToString(), 1189, y + 4, 14, left < 0 ? Red : left > 0 ? Gold : Muted, 35, HorizontalAlignment.Center);
            Btn("+", 1233, y, 32, 30, () =>
            {
                var next = Scenarios.RecruitOne(_game.Player, p, out var reason);
                if (reason != null) { Note(reason); return; }
                Change(_ => next);
                _brush = p;
                Note($"Ordered 1 {p} with inputs • paint a position");
            }, Gold, false, $"Order 1 {p} + missing components   /   {recipe}", 17);
            y += 34;
        }
        Btn(_brush == null ? "Clear type" : $"Clear {_brush}", 969, 326, 144, 30, () => Change(k => k.Clear(_brush, null)), Pale, false, "Both fronts • undo available", 13, _brush == null);
        Btn(_away ? "Clear attack" : "Clear home", 1119, 326, 146, 30, () => Change(k => k.Clear(null, _away)), Pale, false, "Remove all posts on this front", 13);
        int marked = _ledger.Errors.Count(e => e.Post != null);
        if (marked > 0)
            Btn($"Withdraw {marked} marked posts", 969, 362, 296, 29, () => Change(_ => _ledger.WithdrawMarked()), Red, false,
                "Remove only red posts on both fronts • or erase your own choices");
        else Text(_brush == null ? "Pick a row to paint. + orders a recruit." : "Left drag paints  /  Right drag erases", 972, 366, 14, Muted);
    }

    private void Shop()
    {
        Text("SITE", 973, 121, 13, Gold);
        Text("Build pts   •   R rotates", 1110, 121, 13, Muted);
        int i = 0;
        foreach (var kind in Enum.GetValues<Site>().Where(s => s != Site.Keep))
        {
            var spec = kind.Spec();
            string hint = spec.Yield > 0 ? $"Cover {spec.Node} • +{spec.Yield} {spec.Source} per matching tile" :
                spec.Capacity > 0 ? $"Capacity {spec.Capacity} • {string.Join(" / ", new Building(0, kind, default).Recipes)}" :
                kind == Site.Tower ? "Fires up to 7 tiles • costs 5 stone • four towers maximum" :
                "First three wall or gate sections need no stone. Additional sections cost 1 stone.";
            Btn($"{kind.Title()}   {spec.Cost}", 969 + 150 * (i % 2), 146 + 32 * (i / 2), 146, 29, () =>
            {
                ToolsOff(); _build = kind; _noticeTime = 0;
            }, Gold, _build == kind, $"{spec.Width}×{spec.Height}   •   {hint}", 13);
            i++;
        }
        Text("Tower +5 stone   •   Extra walls +1", 971, 372, 13, Muted);
    }

    private static string Needs(Product p, int n = 1) => string.Join(" + ", p.Craft().Needs.Select(x => $"{x.Amount * n} {x.Input}"));

    private void Details()
    {
        var b = City.City[_selected - 1];
        var spec = b.Kind.Spec();
        Text($"{b.Kind.Title()}   #{b.Id}", 971, 122, 18, Gold);
        if (!_away && b.Kind != Site.Keep)
            Btn("Move", 1197, 122, 68, 28, () =>
            {
                PageTo(Page.Build); _move = b.Id; _build = b.Kind; _rotation = b.Rotation;
            }, Pale, false, "Free relocation • scars and orders follow the building");
        Text(b.Scar ? $"Raided • −{ScarPercent}% this round (floor)" : $"{b.Cells.Length} tiles   •   {b.MaxHealth} HP", 971, 153, 14, b.Scar ? Red : Muted);
        if (spec.Yield > 0)
        {
            Text($"{b.Count(City)} {spec.Node} × {spec.Yield}  →  {b.Output(City)} {spec.Source}", 971, 198, 17, Pale);
            if (!_away) Btn("Trace supply", 971, 239, 181, 34, () => Supply(spec.Source));
        }
        else if (spec.Capacity > 0)
        {
            int total = b.First + b.Second;
            Text($"{(b.Recipes.Count() > 1 ? "Shared capacity" : "Capacity")}    {total} / {b.Limit}", 971, 181, 15, total > b.Limit ? Red : Green);
            int y = 211;
            foreach (var p in b.Recipes)
            {
                if (!_away) Slider(b, p, y);
                else Text($"{b.Order(p)} {p}", 971, y, 16, Pale);
                Text($"{Needs(p)}  →  1 {p}", 972, y + 34, 13, Muted, 292);
                y += 69;
            }
        }
        else Text(b.Kind switch
        {
            Site.Gate => "Friendly passage • breachable",
            Site.Wall => "Blocks invaders until breached",
            Site.Tower => "Covers 7 tiles • fires over walls",
            _ => "Keep • fires up to 5 tiles"
        }, 971, 192, 15, Pale);
        Btn("Back", 971, 357, 92, 32, () => PageTo(Page.Deploy));
        if (!_away && b.Kind.Spec().Capacity > 0) Btn("All orders", 1070, 357, 125, 32, () => PageTo(Page.Orders));
    }

    private void Slider(Building b, Product p, int y)
    {
        int n = b.Order(p), max = b.Kind.Spec().Capacity;
        Text($"{p}  {n}", 972, y + 4, 14, b.First + b.Second > b.Limit ? Red : Pale);
        void Set(int v, bool drag = false)
        {
            int next = Math.Clamp(v, 0, max);
            if (_game.Player.City[b.Id - 1].Order(p) != next) Change(k => k.Set(b.Id, p, next), drag);
        }
        Btn("−", 1078, y, 27, 29, () => Set(n - 1));
        Btn("+", 1238, y, 27, 29, () => Set(n + 1));
        Bar(1116, y + 12, 111, 5, n / (float)max, Blue);
        DrawCircle(new(1116 + 111f * n / max, y + 14), 6, Gold);
        Area(1106, y, 130, 30, () =>
        {
            _slide = x => Set(Mathf.RoundToInt((x - 1116) / 111 * max), true);
            _slide(_pointer.X);
        }, $"{Needs(p)} → 1 {p}    •    Order uses {Needs(p, n)}");
    }

    private void Orders()
    {
        bool all = _page == Page.Orders;
        var rows = _ledger.Entries.Where(x => all ? x.Recipe == x.Product : x.Product == _resource).ToList();
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, rows.Count - 4));
        Text(all ? "PRODUCTION" : $"{_resource.ToString().ToUpperInvariant()}   /   FLOW", 972, 124, 14, Gold);
        Text($"{_scroll + 1}–{Math.Min(rows.Count, _scroll + 4)} of {rows.Count}", 1118, 125, 12, Muted);
        Btn("↑", 1200, 120, 30, 27, () => _scroll--);
        Btn("↓", 1235, 120, 30, 27, () => _scroll++);
        int y = 151;
        foreach (var row in rows.Skip(_scroll).Take(4))
        {
            var b = row.Building;
            var cap = b.Kind.Spec().Capacity > 0 ? $"  •  {b.First + b.Second}/{b.Limit}" : "";
            bool over = b.First + b.Second > b.Limit;
            string label = $"{b.Kind.Title()} #{b.Id}{cap}   {row.Change:+0;-0;0} {row.Product}   ↗";
            if (Area(969, y, 296, 24, () => Inspect(b, true), "Focus on map and inspect building")) Box(969, y, 296, 24, Line);
            Text(label, 972, y, 13, over ? Red : row.Change < 0 ? Gold : Blue);
            if (row.Recipe is { } p) Slider(b, p, y + 23);
            else Text(b.PaidStone > 0 ? "One-time construction cost" : "Terrain output • select to locate", 972, y + 26, 13, Muted);
            y += 60;
        }
    }
}
