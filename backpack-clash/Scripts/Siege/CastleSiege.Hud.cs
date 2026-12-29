using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege
{
    private static Font Font => ThemeDB.FallbackFont;
    private void Box(float x, float y, float w, float h, Color color) => _surface.DrawRect(new Rect2(x, y, w, h), color);
    private void Text(string s, float x, float y, int size, Color color, float width = -1, HorizontalAlignment align = HorizontalAlignment.Left)
        => _surface.DrawString(Font, new Vector2(Mathf.Round(x), Mathf.Round(y + size)), s, align, width, size, color);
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
        for (int i = 0; i < _windows.Length; i++)
        {
            var window = _windows[i];
            window.Visible = !Planning && (!_max.HasValue || _max == (i == 0));
            if (!window.Visible) continue;
            window.Position = Origin(i == 0);
            window.Size = new(WindowWidth, WindowHeight);
            window.QueueRedraw();
        }
        if (Planning)
        {
            Map();
            Box(0, 0, 1280, 66, Ink);
            Box(0, 64, 1280, 2, Line);
            Box(954, 66, 326, 654, Panel);
            Box(954, 64, 2, 656, Line);
            Box(0, 644, 954, 76, Ink);
            Box(0, 643, 954, 1, Line);
            Header();
            if (Founding && !_away) Found();
            else Planner();
            MapControls();
            Footer();
        }
        else BattleDesk();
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
        Text($"B4{(Persistent ? "b" : "a")}  /   {_game.Settings.Seed}{(_game.Settings.SwapMaps ? " ⇄" : "")}   •   {(_game.Guest ? "Recorded" : _game.Settings.Opponent)}", 58, 35, 12, Gold);
        Text($"Round {_game.Round} / {Rounds}", 262, 8, 17, Pale);
        Text(Planning ? Persistent ? "PERSISTENT" : "ROUND BUDGET" : Fighting ? "LIVE SIEGES" : "SETTLED", 263, 33, 13, Green);
        Btn($"Home    {_game.HomeLife}", 397, 12, 148, 40, () => MapTo(false), Blue, !_away, "Your kingdom • paint defenders inside control", 16);
        Btn($"Invasion    {_game.AwayLife}", 551, 12, 164, 40, () => MapTo(true), Red, _away, "Enemy kingdom • paint attackers on any open edge", 16);
        Text($"Scout {_game.Player.Intel}/5    •    {City.Board.Side}×{City.Board.Side}    •    TAB", 738, 12, 13, Muted);
        Text(_game.Settings.Level + "  •  " + (_game.Settings.Scenario == Scenario.GrandSiege ? "Grand siege" : _game.Settings.Scenario.ToString()), 738, 32, 13, Pale);
        Btn("Guide", 971, 14, 78, 36, () => _overlay = Overlay.Help);
        Btn("New match", 1055, 14, 116, 36, NewMatch);
        Btn("Save", 1177, 14, 88, 36, () => { Save(); Note("Saved • resume on next launch"); }, Green);
    }

    private void Footer()
    {
        Btn("−", 16, 657, 34, 32, () => Zoom(.8f, Center));
        Btn("+", 54, 657, 34, 32, () => Zoom(1.25f, Center));
        Btn("Fit  F", 92, 657, 60, 32, () => { Fit(); });
        Text("Wheel • pan MMB / WASD", 16, 693, 12, Muted);
        bool inMap = OnMap && Hover.Inside(Width);
        string hint = _buttons.LastOrDefault(b => b.Area.HasPoint(_pointer)).Hint ?? "";
        string title = _away ? "Invade on any cyan strip  •  red lanes closed" : "Defend controlled land   •   Invasion edges hidden until commitment";
        string info = Planning ? "Select a building to inspect it. Choose a troop to paint positions." :
            "Space pauses both sieges. Select an incident to locate it.";
        Color accent = Pale;
        if (_survey)
        {
            title = $"Survey radius {Kingdom.SurveyRadius}   •   {SurveyCost}   •   permanent discovery";
            info = City.SurveyError(Hover) ?? "Click to review before sending scouts.";
        }
        else if (Planning && _brush is { } unit)
        {
            title = $"{unit}   /   {(_away ? "Attack" : "Defend")}   •   {_ledger.Left(unit)} left   •   {unit.Stats().Width}×{unit.Stats().Height}";
            info = (_box ? "Drag a rectangle" : "Drag to paint") + " • right-drag to erase • Tab switches front • Esc cancels";
            if (!_erase && !_box && inMap && _game.Player.CanPaint(new(unit, Hover, _away)) is { } error) info = error;
        }
        else if (Planning && _build is { } s)
        {
            var q = City.Preview(s, Hover, _rotation, _move);
            var b = q.Candidate;
            string price = _move != null ? City.PaidMove(s) ? SurveyCost : "free" : s == Site.Keep ? "free" :
                Persistent ? s.Price().Describe() : $"{q.Cost} points + {q.Stone} stone";
            title = $"{(_move != null ? "Move" : "Build")} {s.Title()}  •  {price}   •   R rotates";
            if (s.Spec().Yield > 0 && b.Cells.All(City.Known)) title += $"   •   {b.Count(City)}/4 {s.Spec().Node}   +{b.Output(City)}  ({(b.Reduced ? 100 - ScarPercent : 100)}%)";
            info = inMap ? q.Error ?? "Click to place here" : "Hover a tile to preview. Click to place.";
            if (s == Site.Guild && _move == null && q.Error == null) info = "Scouting is permanent • buying intel clears undo history";
            if (s.Barrier() || s.Tower()) info = q.Error != null && inMap ? q.Error : "Drag to build   •   Right-drag to remove fortifications   •   Ctrl+Z undoes a stroke";
            if (inMap && q.Error != null) accent = Red;
            if (inMap && s.Barrier() && !_move.HasValue)
            {
                var run = WallOrder(s);
                title = Persistent ? $"{s.Title()}  •  {run.Edits} changes  •  {(run.Result.Construction - City.Construction).Describe()}  •  opening stock" :
                    $"{s.Title()}  •  {run.Edits} changes  •  {run.Stone} stone  •  {run.Result.Walls} free left";
                info = run.Error ?? "Drag to place or replace  •  right-drag to erase  •  gates let defenders through";
                if (run.Cells.Any(c => City.Discovered(c) is Ground.Fertile or Ground.Iron or Ground.Rock))
                    info = run.Error ?? "Covers a deposit • moving or removing the barrier frees it";
                accent = run.Error == null ? Gold : Red;
            }
            if (inMap && s.Radius() > 0 && q.Error == null)
            {
                var preview = City.PreviewInfluence(q);
                info = $"Green  +{preview.Zone.ChangedFrom(City.Zone, true).Count(City.Known)} known    /    Red  −{preview.Zone.ChangedFrom(City.Zone, false).Count()} tiles    •    {preview.City.Count(x => x.Service == Service.Outside)} offline";
            }
            if (inMap && q.Error == null && !s.Barrier())
            {
                if (Kingdom.Reveals(s)) info += "  •  Discovery locks spending & undo";
                if (City.CoversDeposit(b)) info = "Covers a deposit  •  " + info;
            }
        }
        else if (inMap)
        {
            var at = Hover;
            if (Concealed(at)) { title = "Unexplored"; info = "Extend control or explore with the Scout guild."; }
            else if (City.At(at) is { } b)
            {
                title = $"{b.Kind.Title()}  #{b.Id}   •   {b.Cells.Length} tiles   •   {(Planning ? b.MaxHealth : Field.Health(b))} HP";
                if (b.Scar) title += "   •   Raid damage";
                info = _away ? "Scouted site • production orders hidden" : b.Kind.Spec().Yield > 0 ? $"{b.Count(City)} {b.Kind.Spec().Node} tiles  →  {b.Output(City)} {b.Kind.Spec().Source} / round" :
                    string.Join("    ", b.Recipes.Select(p => $"{b.Order(p)} {p}"));
            }
            else title = City.Board.Interior(at) ? $"{(Ford(at) ? "Ford" : City.GroundAt(at))}    •    {at.X - Strip + 1}, {at.Y - Strip + 1}     /     {(_away ? "Opponent territory" : City.Zone.At(at).ToString())}" : $"{Deployment.Side(at, City.Board)} coast";
            if (_away && _intel && City.Posts.FirstOrDefault(p => p.Cells.Contains(at)) is { } scout)
                title = $"Defending {scout.Unit}  •  {scout.Unit.Stats().Health} HP";
        }
        if (Planning && ShowPosts && _brush == null && _build == null && inMap)
        {
            var post = _game.Player.Posts.FirstOrDefault(p => p.Attack == _away && p.Cells.Contains(Hover));
            if (post is not null)
            {
                title = $"{post.Unit}   •   {(post.Attack ? "Invasion" : "Home")}    /    {post.Unit.Stats().Health} HP";
                info = "Select the troop row to paint or erase posts.";
            }
        }
        if (hint.Length > 0) info = hint;
        if (_noticeTime > 0 && (_build == null || !inMap)) { title = _notice; accent = Gold; }
        if (_error.Length > 0) { title = _error; accent = Red; }
        Text(title, 193, 655, 16, accent, 748);
        Text(info, 193, 684, 14, Muted, 750);
    }

    private void Found()
    {
        Text("FOUND YOUR KINGDOM", 979, 95, 19, Gold);
        Text("Place your free Keep", 979, 139, 23, Pale);
        Text("Choose a gold tile for the 4×4 Keep.", 979, 183, 15, Pale);
        Text("Founding reveals land and locks undo.", 979, 207, 15, Muted);
        Text("Lakes and peaks protect your flanks.", 979, 230, 15, Muted);
        Text("Enemy forces can land on any edge.", 979, 253, 15, Muted);
        Box(980, 300, 271, 1, Line);
        Text(Persistent ? "OPENING    /    54 GOLD    38 WOOD" : "FIRST SEASON    /    60 POINTS", 979, 320, 15, Gold);
        int y = 370;
        foreach (var (name, hint, color) in new (string, string, Color)[]
        {
            ("01    Farm on fertile land", "Harvest up to 24 food", Gold),
            ("02    Woodcutter in forest", "Supply timber for your army", Green),
            ("03    Barracks on grass", "Train up to 20 militia", Blue),
            ("04    Split your troops", "Guard the Keep and send an invasion", Pale)
        })
        {
            Text(name, 982, y, 16, color);
            Text(hint, 1024, y + 24, 13, Muted);
            y += 63;
        }
        Btn("Explore ready kingdoms", 979, 647, 270, 42, NewMatch, Gold);
    }

    private void Guidance()
    {
        if (_game.Round != 1 || _game.Settings.Scenario != Scenario.Founding || _away || _build != null) return;
        var k = _game.Player;
        string tip = k.City.All(b => b.Kind != Site.Farm) ? "Build a farm on gold fields" :
            k.City.All(b => b.Kind != Site.Woodcutter) ? "Build a woodcutter on forest" :
            k.City.All(b => b.Kind.Spec().Capacity == 0) ? "Build a barracks on grass" :
            Troops.Sum(_ledger.Made) == 0 ? "Train militia with the slider" :
            k.Posts.IsEmpty ? "Deploy → pick an invasion split" : "";
        if (tip != "") Tag(new(815, 103), tip, Gold);
    }

    private void Planner()
    {
        Guidance();
        Btn("Deploy", 969, 79, 94, 34, () => PageTo(Page.Deploy), Blue, _page == Page.Deploy);
        Btn("Build", 1068, 79, 94, 34, () => { MapTo(false); PageTo(Page.Build); }, Gold, _page == Page.Build);
        Btn("Orders", 1167, 79, 98, 34, () => { MapTo(false); PageTo(Page.Orders); }, Blue, _page == Page.Orders);
        switch (_page)
        {
            case Page.Deploy: Muster(); break;
            case Page.Army: Roster(); break;
            case Page.Build: Shop(); break;
            case Page.Focus: Details(); break;
            case Page.Labor: Workers(); break;
            default: Orders(); break;
        }
        Box(968, 400, 298, 1, Line);
        Text(Persistent ? "STOCK" : "THIS ROUND", 972, 409, 13, Gold);
        if (Persistent) Text("Start", 1042, 409, 13, Muted);
        Text("Made", 1097, 409, 13, Muted);
        Text("Used", 1159, 409, 13, Muted);
        Text(Persistent ? "End" : "Net", 1225, 409, 13, Muted);
        int y = Persistent ? 424 : 428;
        foreach (var p in Persistent ? Treasury.Resources : Goods)
        {
            int net = _ledger.Net(p);
            if (Area(969, y, 296, 19, () => Supply(p), Persistent ? $"{p}   •   {_game.Player.Held(p)} stored   +{_ledger.Made(p)} produced   −{_ledger.Used(p)} planned   =   {net} remaining" : $"Show every source and use of {p}") || net < 0)
                Box(969, y, 296, 19, net < 0 ? C("613039") : Raised);
            Text(p.ToString(), 974, y, 14, Pale);
            if (Persistent) Text(_game.Player.Held(p).ToString(), 1038, y, 13, Muted, 41, HorizontalAlignment.Center);
            Text(_ledger.Made(p).ToString(), 1092, y, 14, Pale, 44, HorizontalAlignment.Center);
            Text(_ledger.Used(p).ToString(), 1154, y, 14, Pale, 44, HorizontalAlignment.Center);
            Text(net.ToString(Persistent ? "0" : "+0;-0;0"), 1206, y, 14, net < 0 ? Red : net > 0 ? Green : Muted, 58, HorizontalAlignment.Center);
            y += Persistent ? 16 : 19;
        }
        Box(968, 590, 298, 1, Line);
        if (_ledger.Errors.FirstOrDefault() is { } error)
        {
            Btn(error.Message, 969, 598, 218, 32, () => Issue(error), Red, false, "Locate • " + error.Message, 12);
            Btn($"Trim {_ledger.Errors.Count}", 1192, 598, 73, 32, () => _overlay = Overlay.Trim, Gold, false, "Preview cuts to jobs, orders and posts", 12);
        }
        else if (Persistent) Btn($"Army {_ledger.Army}/{_ledger.Workforce}    •    Auto {(_game.Player.Stock!.Auto ? "on" : "off")}    •    +{Troops.Sum(_ledger.Recruits)} recruits   ›", 969,598,296,32, () => ArmyPage(_unit), _ledger.Missing.Count > 0 ? Gold : Green, false, "Review training, upkeep and replacements", 14);
        else Text(_ledger.Idle > 0 ? $"{_ledger.Idle} unposted • will expire" : "All orders ready", 974, 604, 15, _ledger.Idle > 0 ? Gold : Green);
        Text(Persistent ? $"Build with {_game.Player.Purse.Describe(true)}   •   +{_ledger.Income} gold / round" : $"{_game.Player.Allowance} build pts   •   {_game.Player.Walls} free walls   •   no carry", 971, 636, 13, Gold);
        Btn("Undo", 969, 663, 75, 42, Undo, Pale, false, "Undo last edit or brush stroke • Ctrl+Z", 14, !_game.CanUndo);
        Btn(_ledger.Legal ? "Commit both  →" : "Fix orders first", 1051, 663, 214, 42, () => _overlay = Overlay.Confirm, Gold, true, "Review both fronts before freezing the plan", 16, !_ledger.Legal);
    }

    private void Muster()
    {
        Text("TROOPS", 972, 122, 13, Gold);
        Text("Home   Away   Left    +1", 1086, 122, 13, Muted);
        int y = 144;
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
                if (Input.IsKeyPressed(Key.Shift)) next = Scenarios.Recruit(next, p, 4);
                int added = new Ledger(next).Made(p) - _ledger.Made(p);
                Change(_ => next);
                _brush = p;
                Note($"Ordered {added} {p} with inputs • paint a position");
            }, Gold, false, $"Order 1 • Shift for 5   /   {recipe}", 17);
            y += 30;
        }
        int x = 969;
        foreach (var size in new[] { 1, 3, 5 })
        {
            Btn($"{size}×{size}", x, 300, 48, 27, () => { _size = size; _box = false; }, Blue, !_box && size == _size, "Brush size • right-drag erases", 13);
            x += 51;
        }
        Btn("Box", 1123, 300, 54, 27, () => { _box = true; _size = 1; }, Blue, _box, "Drag a rectangular formation • right-drag to erase", 13);
        Btn("Clear type", 1181, 300, 84, 27, () => Change(k => k.Clear(_brush, null)), Pale, false, "Clear this type on both fronts", 12, _brush == null);
        Text("Attack", 972, 335, 13, Gold);
        x = 1025;
        foreach (int percent in new[] { 35, 60, 80, 100 })
        {
            Btn(percent + "%", x, 332, 57, 27, () =>
            {
                if (_game.Player.City.IsEmpty) return;
                _showPosts = true;
                Change(k => Scenarios.Deploy(k, percent, _edge, _multi));
            }, Gold, false, "Replace both layouts • rams lead the attack, remaining troops guard the Keep", 13);
            x += 61;
        }
        int marked = _ledger.Errors.Count(e => e.Post != null);
        if (marked > 0) Btn($"Withdraw {marked} marked", 969, 364, 155, 28, () => Change(_ => _ledger.WithdrawMarked()), Red, false, "Clear invalid posts only", 13);
        else Text($"{_ledger.Idle} available to paint", 972, 369, 13, Muted);
        Btn(_away ? "Clear attack" : "Clear home", 1132, 364, 133, 28, () => Change(k => k.Clear(null, _away)), Pale, false, "Remove all posts on this front", 13);
    }

    private void Shop()
    {
        Btn("Industry + troops", 969, 120, 146, 29, () => { ToolsOff(); _shop = 0; }, Gold, _shop == 0, Persistent ? "Pay from opening stock" : "Build points + stone");
        Btn("Town + walls", 1119, 120, 146, 29, () => { ToolsOff(); _shop = 1; }, Gold, _shop == 1, Persistent ? "Pay from opening stock" : "Build points + stone");
        int i = 0;
        Site[] offered = _shop == 0 ? [Site.Farm,Site.Woodcutter,Site.Mine,Site.Quarry,Site.Smith,Site.Bowyer,
            Site.Barracks,Site.Range,Site.Stables,Site.Workshop,Site.House,Site.Outpost] :
            [Site.House, Site.Market, Site.Village, Site.Outpost, Site.Guild, Site.Fortress, Site.Palisade, Site.Wall, Site.Gate, Site.Barricade, Site.Tower, Site.Ballista];
        foreach (var kind in offered)
        {
            var spec = kind.Spec();
            string hint = spec.Yield > 0 ? $"Cover {spec.Node} • +{spec.Yield} {spec.Source} per matching tile" :
                spec.Capacity > 0 ? $"Capacity {spec.Capacity} • {string.Join(" / ", new Building(0, kind, default).Recipes)}" :
                kind.Radius() > 0 ? $"Extends control by {kind.Radius()} tiles" + (kind == Site.Village ? " • 12 residents" : kind == Site.Fortress ? " • shoots at range 8" : "") :
                kind == Site.House ? "Up to 8 workers for 4 food" : kind == Site.Market ? "Employ 1 • up to 2 tax" : kind == Site.Guild ? "Reveal territory and Keep • buying intel clears undo history" :
                kind.Tower() ? $"{(kind == Site.Tower ? "Archer" : "Anti-heavy")} • range 7 • up to {TowerLimit} towers" :
                kind == Site.Barricade ? "Light barrier • can block a bridge" :
                kind == Site.Wall ? "Always costs 1 stone • preserves free palisades" : "Free segments first • then 1 stone each";
            int stone = kind.Barrier() && City.Walls == 0 ? 1 : spec.Stone;
            string cost = stone > 0 ? $"{spec.Cost}+{stone}" : spec.Cost.ToString();
            if (Persistent)
            {
                cost = kind.Price().Describe(true);
                hint = City.Shortage(kind.Price()) ?? kind.Price().Describe() + "  •  " + (kind.Barrier() ? "Drag to build" : hint);
            }
            Btn($"{(Persistent && kind == Site.Workshop ? "Siege" : kind.Title())}   {cost}", 969 + 150 * (i % 2), 155 + 35 * (i / 2), 146, 32, () =>
            {
                ToolsOff(); _build = kind; _noticeTime = 0;
            }, Persistent && City.Shortage(kind.Price()) != null ? Red : kind.Barrier() || kind.Tower() ? Blue : Gold, _build == kind, $"{spec.Width}×{spec.Height}   •   {spec.Health} HP   •   {hint}", Persistent ? 12 : 13);
            i++;
        }
        Text(Persistent ? "G gold   W wood   S stone   I iron    /    R rotate" : "Build points + stone   •   R rotates", 970, 368, 12, Muted);
    }

    private static string Needs(Product p, int n = 1) => string.Join(" + ", p.Craft().Needs.Select(x =>
        p == Product.Militia && x.Input == Product.Wood && n == 1 ? "½ Wood ↑" : $"{p.Cost(x.Input, x.Amount, n)} {x.Input}"));

    private void Details()
    {
        if (_selected > City.City.Length || _selected < 1) { PageTo(Page.Deploy); return; }
        var b = City.City[_selected - 1];
        var spec = b.Kind.Spec();
        Text($"{b.Kind.Title()}   #{b.Id}", 971, 122, 18, Gold);
        if (!_away && b.Kind != Site.Keep)
            Btn("Move", 1197, 122, 68, 28, () =>
            {
                PageTo(Page.Build); _move = b.Id; _build = b.Kind; _rotation = b.Rotation;
            }, Pale, false, City.PaidMove(b.Kind) ? $"Relocation costs {SurveyCost} • discoveries lock undo" : "Free relocation • scars and orders follow the building");
        Text(_away ? $"{b.Cells.Length} tiles   •   {b.MaxHealth} HP" : b.Service == Service.Outside ? "Offline • reconnect territory" : b.Reduced ? $"{(b.Scar ? "Raided" : "Broken link")} • −{ScarPercent}% this round" : $"{b.Cells.Length} tiles   •   {b.MaxHealth} HP   •   {_ledger.Staffed(b)} jobs", 971, 153, 14, b.Reduced || b.Service == Service.Outside ? Red : Muted);
        if (_away)
        {
            Text("Revealed by your Scout guild", 972, 195, 16, Pale);
            Text($"Base HP  {spec.Health}   •   Range  {b.Kind.Reach()}", 972, 229, 14, Muted);
            Text("Enemy production orders are hidden.", 972, 262, 14, Muted);
        }
        else if (b.Staffing > 0)
        {
            Staff(b, 185);
            string effect = spec.Yield > 0 ? $"{b.Count(City)}/4 {spec.Node}   →   {b.Output(City)} {spec.Source}" :
                b.Kind == Site.Market ? "1 job → up to 2 tax per market" : $"{(b.Residents + 1) / 2} food → {b.Residents} workers";
            Text(effect, 972, 228, 16, Pale);
            if (b.Kind == Site.Village) Text("District • extends control 13 tiles", 972, 260, 14, Gold);
            if (spec.Yield > 0) Btn("Trace supply", 971, 275, 153, 32, () => Supply(spec.Source));
            else Btn("Workforce", 971, 286, 153, 32, Labor);
        }
        else if (b.Kind == Site.Guild)
        {
            int lv = City.Intel;
            Text($"Level {lv}  •  {Reports[lv]}", 974, 194, 15, Blue);
            if (lv is > 0 and < 5)
                Btn(Persistent ? $"Upgrade   •   {Treasury.IntelPrice(lv+1).Describe()}" : $"Reveal {Reports[lv + 1]}   /   {GuildCost[lv + 1]} pt", 970, 235, 294, 35, () => Change(k => k.Upgrade()), Gold, false, "Buy intel now • clears undo history", 14, !City.CanUpgrade);
            Btn("Inspect enemy", 971, 285, 182, 33, () => MapTo(true));
        }
        else if (Persistent && b.Recipes.Any(p => p >= Product.Militia))
        {
            Text($"Training   {_ledger.Training(b)} / {b.Limit}    •    kingdom targets", 972,182,15,Green);
            int y = 211;
            foreach (var p in b.Recipes)
            {
                Btn($"{p}   {City.Held(p)} kept   +{_ledger.Recruits(p)} new    ›", 971,y,293,30, () => ArmyPage(p), Blue);
                Slider(b,p,y+31); y += 69;
            }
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
            Site.Outpost => "Relays control up to 10 tiles",
            Site.Fortress => "Expands 11 tiles • fires at range 8",
            Site.Palisade => "Timber barrier • drag to extend",
            Site.Barricade => "Blocks crossings until broken",
            Site.Ballista => "Prioritizes heavy troops and rams",
            Site.Gate => "Friendly passage • breachable",
            Site.Wall => "Blocks invaders until breached",
            Site.Tower => "Covers 7 tiles • fires over walls",
            _ => "Keep • fires up to 5 tiles"
        }, 971, 192, 15, Pale);
        Btn("Deploy", 971, 357, 77, 32, () => PageTo(Page.Deploy));
        if (!_away && b.Kind != Site.Keep)
        {
            if (!_remove) Btn("Orders", 1053, 357, 78, 32, () => PageTo(Page.Orders));
            if (b.PaidForIntel || b.Surveyed && b.PaidStone == 0)
            {
                Text("Locked this round", 1141, 364, 13, Muted);
                return;
            }
            if (_remove)
            {
                int offline = City.Dismantle(b.At).City.Count(x => x.Service == Service.Outside);
                Text($"{offline} offline after", 1053, 364, 12, Red);
            }
            Btn(_remove ? "Confirm" : "Remove", _remove ? 1161 : 1137, 357, _remove ? 104 : 128, 32, () =>
            {
                if (!_remove) { _remove = true; return; }
                Change(k => k.Dismantle(b.At)); PageTo(Page.Build);
            }, Red, _remove, b.Surveyed ? $"Removal keeps the {Treasury.SurveyPoints}-point survey fee." : "Preview lost territory in red • refund current spending only");
        }
    }

    private void Staff(Building b, int y)
    {
        Text($"{(b.Kind is Site.House or Site.Village ? "Residents" : "Jobs")} {b.Staff}", 972, y + 5, 14, Pale);
        void Set(int n, bool drag = false) => Change(k => k.Assign(b.Id, Math.Clamp(n, 0, b.Staffing)), drag);
        Btn("−", 1078, y, 27, 29, () => Set(b.Staff - 1));
        Btn("+", 1238, y, 27, 29, () => Set(b.Staff + 1));
        Bar(1116, y + 12, 111, 5, b.Staff / (float)b.Staffing, Green);
        DrawCircle(new(1116 + 111f * b.Staff / b.Staffing, y + 14), 6, Gold);
        Area(1106, y, 130, 30, () => { _slide = x => Set(Mathf.RoundToInt((x - 1116) / 111 * b.Staffing), true); _slide(_pointer.X); }, "Adjust staffing • the ledger updates as you drag");
    }

    private void Workers()
    {
        Text($"Keep +{BaseWorkers}   •   Homes +{_ledger.Population}   •   {_ledger.HousingFood} food", 972, 123, 13, Gold);
        Btn("↑", 1200, 120, 30, 27, () => _scroll--);
        Btn("↓", 1235, 120, 30, 27, () => _scroll++);
        var rows = City.City.Where(b => b.Staffing > 0 || _ledger.Staffed(b) > 0).OrderByDescending(b => b.Reduced).ToArray();
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, rows.Length - 4));
        int y = 151;
        foreach (var b in rows.Skip(_scroll).Take(4))
        {
            Btn($"{b.Kind.Title()} #{b.Id}    +{b.Residents} workers   −{_ledger.Staffed(b)} jobs   ↗", 969, y, 296, 24, () => Inspect(b, true), b.Reduced ? Red : Pale, false, "Locate or edit production", 13);
            if (b.Staffing > 0) Staff(b, y + 25);
            else Text("Jobs scale with orders • click to edit", 972, y + 27, 13, Muted);
            y += 60;
        }
    }

    private void Slider(Building b, Product p, int y)
    {
        if (Persistent && p >= Product.Militia) { TargetSlider(p,y); return; }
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
        if (all)
        {
            Btn("Pin", 969, 120, 67, 27, () => { _game.Pin(); Save(); Note("Staff and production orders pinned to these sites"); },
                Gold, false, "Remember staffing and production by building and location across rounds", 13);
            Btn("Recall", 1041, 120, 69, 27, () =>
            {
                if (_game.Recall()) { Refresh(); Save(); Note("Orders restored on matching sites • Ctrl+Z to undo"); }
                else Note("No matching orders changed.");
            }, Blue, false, "Restore pinned orders at the same sites • troop posts stay unchanged", 13, !_game.CanRecall);
        }
        else Text($"{_resource.ToString().ToUpperInvariant()}   /   FLOW", 972, 124, 14, Gold);
        Text(rows.Count == 0 ? "No flows" : $"{_scroll + 1}–{Math.Min(rows.Count, _scroll + 4)} of {rows.Count}", 1118, 125, 12, Muted);
        Btn("↑", 1200, 120, 30, 27, () => _scroll--);
        Btn("↓", 1235, 120, 30, 27, () => _scroll++);
        int y = 151;
        foreach (var row in rows.Skip(_scroll).Take(4))
        {
            var b = row.Building;
            var cap = b.Kind.Spec().Capacity > 0 ? $"  •  {_ledger.Training(b)}/{b.Limit}" : "";
            bool over = b.First + b.Second > b.Limit;
            string label = $"{(b.Reduced ? "! " : "")}{b.Kind.Title()} #{b.Id}{cap}   {row.Change:+0;-0;0} {row.Product}   ↗";
            if (Area(969, y, 296, 24, () => Inspect(b, true), "Focus on map and inspect building")) Box(969, y, 296, 24, Line);
            Text(label, 972, y, 13, over || b.Reduced ? Red : row.Change < 0 ? Gold : Blue);
            if (row.Recipe is { } p) Slider(b, p, y + 23);
            else if (row.Purpose != null) Text(row.Purpose, 972, y + 26, 13, Muted);
            else if (b.Staffing > 0) Staff(b, y + 24);
            else Text(b.PaidStone > 0 ? "One-time construction cost" : "Keep supply • select to locate", 972, y + 26, 13, Muted);
            y += 60;
        }
    }
}
