using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Siege;
using Godot;
using BackpackClash.Simulation.Snapshot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege : Node2D
{
    private enum Page { Deploy, Build, Orders, Focus, Resource, Labor, Army }
    private enum Overlay { None, New, Help, Confirm, Report, Recovery, Archive, Trim, Disband, Survey, Matching }
    private enum Layer { Borders, Expansion, Deposits, Workers, Damage, Coverage, Defenders, Clear }
    private Layer _layer;
    private Edge _edge;
    private bool _showPosts = true;
    private bool ShowPosts => _showPosts || _brush.HasValue || !_away && _layer == Layer.Defenders;
    private bool Persistent => _game.Player.Stock != null;
    private bool _survey, _reveal;
    private GridCoord _surveyAt;
    private Product _unit = Product.Militia;
    private bool Concealed(GridCoord c) => Planning && !_away && !_reveal && !City.Known(c);
    private void ArmyPage(Product p) { MapTo(false); PageTo(Page.Army); _unit = p; }
    private string SurveyCost => Persistent ? Treasury.Survey.Describe() : $"{Treasury.SurveyPoints} points";
    private bool _multi, _stacked, _remove, _labels = true, _intel = true;
    private int _shop;
    private SiegeArchive _archive = null!;
    private Campaign? _resume;
    private Task<Campaign>? _matching;
    private int _matchBatch;
    private Recording[] _recordings = [];
    private int _offsetArchive;
    private Campaign _game = null!;
    private DirectoryRunSaveStore _store = null!;
    private Ledger _ledger = null!;
    private Settings _settings = new();
    private Page _page;
    private Overlay _overlay;
    private bool _away, _pan, _paint, _erase, _changed, _paused, _reportAway;
    private int _speed = 1, _rotation, _selected, _scroll, _reportScroll;
    private Site? _build;
    private int? _move;
    private Product? _brush;
    private Product _resource;
    private Vector2 _pointer;
    private sealed class Camera
    {
        public Vector2 Offset;
        public float Zoom = 1;
    }
    private Camera[] _cameras = [new(), new(), new(), new()];
    private Camera View => _max.HasValue ? _expanded : _cameras[Planning ? (_away ? 3 : 0) : _away ? 1 : 2];
    private float _zoom { get => View.Zoom; set => View.Zoom = value; }
    private Vector2 _offset { get => View.Offset; set => View.Offset = value; }
    private int _size = 1;
    private bool _box;
    private GridCoord? _anchor;
    private bool? _max;
    private Camera _expanded = new();
    private readonly Control[] _windows = new Control[2];
    private CanvasItem _surface = null!;
    private bool Founding => Planning && _game.Player.City.IsEmpty;
    private double _clock, _noticeTime;
    private string _notice = "", _error = "";
    private readonly List<(Rect2 Area, Action Action, string Hint)> _buttons = [];
    private Action<float>? _slide;
    private Kingdom City => Planning ? _away ? _game.Report.Visible : _game.Player : Field.Land;
    private int Width => City.Width;
    private int Height => Width;
    private Front Field => _away ? _game.Away : _game.Home;
    private bool Planning => _game.Phase == Phase.Planning;
    private bool Fighting => _game.Phase == Phase.Battle;
    private GridCoord Hover
    {
        get
        {
            var v = _pointer - Center - _offset;
            return new(Mathf.RoundToInt(v.Cross(AxisY) / AxisX.Cross(AxisY) + Mid),
                Mathf.RoundToInt(AxisX.Cross(v) / AxisX.Cross(AxisY) + Mid));
        }
    }

    private float Mid => (Width - 1) * .5f;
    private bool Twin => !_max.HasValue && !_stacked;
    private Vector2 Center => Planning ? new(477, 355) : new(WindowWidth / 2f, WindowHeight / 2f + 5);
    private int WindowWidth => Twin ? 640 : 1030;
    private int WindowHeight => Twin ? 506 : _max.HasValue ? 656 : 328;
    private Vector2 Origin(bool away) => new(Twin && !away ? 640 : 0, !Twin && !_max.HasValue && !away ? 392 : 64);
    private float Span => Planning && !_away ? City.Board.Side : Width;
    private float TileW => (Planning ? 869 : Twin ? 615 : _max.HasValue ? 960 : 775) * .5f * _zoom / Span;
    private float TileH => (Planning ? 510 : Twin ? 430 : _max.HasValue ? 579 : 299) * .5f * _zoom / Span;
    private Vector2 AxisX => new(TileW, TileH);
    private Vector2 AxisY => new(-TileW, TileH);
    private Vector2 Project(float x, float y) => AxisX * (x - Mid) + AxisY * (y - Mid);
    private Vector2 Pos(GridCoord c) => Center + _offset + Project(c.X, c.Y);
    private bool OnMap => Planning ? _pointer.X < 954 && _pointer.Y is >= 66 and < 644 :
        _pointer.Y >= 64 && (Twin ? _pointer.Y < 570 : _pointer.X < 1030);
    private Vector2 MapPointer => Planning ? _pointer : _pointer - Origin(_away);
    private void SelectCamera() { if (!Planning) _away = _max ?? (Twin ? _pointer.X < 640 : _pointer.Y < 392); }
    private void Fit() { _offset = default; _zoom = 1; }
    private void Focus(GridCoord at)
    {
        _zoom = Math.Max(2.45f, City.Board.Side / 22f);
        _offset = -Project(at.X, at.Y);
    }

    public override void _Ready()
    {
        GetWindow().Title = "Castle Siege   •   Frontiers   /   B4";
        _surface = this;
        for (int i = 0; i < _windows.Length; i++)
        {
            bool away = i == 0;
            var panel = new Control { ClipContents = true, ShowBehindParent = true, MouseFilter = Control.MouseFilterEnum.Ignore };
            _windows[i] = panel;
            AddChild(panel);
            panel.Draw += () =>
            {
                if (Planning) return;
                bool previous = _away;
                _away = away;
                _surface = panel;
                Map();
                _surface = this;
                _away = previous;
            };
        }
        CreateTerrainLayers();
        var root = ProjectSettings.GlobalizePath("user://prototype-b/frontiers-v4");
        _archive = SiegeArchive.Open(root);
        _store = new(root);
        _game = new(_settings, _archive);
        try
        {
            if (_store.Read(SaveFile.Active) is { } saved)
            {
                _game = Campaign.Load(saved, _archive);
                _settings = _game.Settings;
                _paused = Fighting;
                if (!Planning && !Fighting) _overlay = Overlay.Report;
                else Note(Fighting ? "Battle resumed • Space to continue" : "Plan restored • all orders saved");
            }
        }
        catch (Exception e)
        {
            GD.PushWarning(e.Message);
            _overlay = Overlay.Recovery;
        }
        Refresh();
    }

    private void Save(bool backup = false)
    {
        if (_overlay == Overlay.Recovery || _resume != null) return;
        try
        {
            _store.Replace(SaveFile.Active, _game.Capture(), backup);
            _error = "";
        }
        catch (Exception e)
        {
            GD.PushWarning(e.Message);
            _error = "Save failed • check disk access";
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && _game != null) Save();
    }

    private void Refresh()
    {
        if (Founding && !_away || _build == Site.Keep) PageTo(Page.Build);
        _ledger = new(_game.Player);
        if (Founding && !_away && _zoom == 1 && _offset == Vector2.Zero) Focus(City.Board.Settlements[0].Offset(1,1));
        QueueRedraw();
    }

    private void Change(Func<Kingdom, Kingdom> action, bool stroke = false)
    {
        if (!_game.Edit(action, stroke && _changed)) return;
        if (stroke) _changed = true;
        Refresh();
        if (!stroke) Save();
    }

    private void Note(string message)
    {
        _notice = message;
        _noticeTime = 3;
        QueueRedraw();
    }

    private void ToolsOff()
    {
        _remove = _survey = false;
        _anchor = null;
        _slide = null;
        _paint = _erase = _changed = false;
        _brush = null;
        _build = null;
        _move = null;
        _selected = _rotation = _scroll = 0;
    }

    private void PageTo(Page page)
    {
        ToolsOff();
        _page = page;
        // Returning from scouting via Build, Orders or a resource must always
        // restore the placement tool while the kingdom has no Keep.
        if (Founding && !_away) { _page = Page.Build; _build = Site.Keep; }
    }

    private void Expand(bool away)
    {
        _away = away;
        if (_max.HasValue) { _max = null; return; }
        _max = away;
        _expanded = new();
        var lead = Field.Units.Where(u => u.Invader && u.Health > 0).MinBy(u => u.At.Distance(Field.Land.City[0].At));
        Focus(lead?.At ?? Field.Land.City[0].At);
    }

    private void MapTo(bool away)
    {
        if (!Planning) { _max = away; _away = away; return; }
        if (_away != away)
        {
            _away = away;
            _noticeTime = 0;
            if (_page != Page.Deploy || Founding) PageTo(Page.Deploy);
        }
    }

    private void Inspect(Building b, bool focus = false)
    {
        PageTo(Page.Focus);
        _selected = b.Id;
        if (focus) Focus(b.At);
    }

    private void Issue(Problem problem)
    {
        if (problem.Labor) Labor();
        if (problem.Post is { } p)
        {
            MapTo(p.Attack);
            PageTo(Page.Deploy);
            _brush = p.Unit;
            Focus(p.At);
        }
        if (problem.Building is { } b) { MapTo(false); Inspect(b, true); }
        if (problem.Resource is { } r) Supply(r);
    }

    private void Supply(Product resource)
    {
        MapTo(false);
        PageTo(Page.Resource);
        _resource = resource;
    }

    private void ResetView()
    {
        _matchBatch = 0;
        _cameras = [new(), new(), new(), new()];
        _layer = Layer.Borders; _shop = 0; _intel = _showPosts = true;
        _max = null;
        _paused = _away = _reportAway = false;
        _overlay = Overlay.None;
        _clock = _noticeTime = 0;
        PageTo(Page.Deploy);
        Refresh();
    }

    private void Start()
    {
        _resume = null;
        bool archive = _overlay == Overlay.Recovery;
        _game = new(_settings, _archive);
        ResetView();
        _reveal = false;
        _speed = 1;
        Save(archive);
    }

    private void Fight()
    {
        if (!_game.Commit()) { _overlay = Overlay.None; Note(_game.Warning ?? "Resolve red orders first."); return; }
        ResetView();
        if (!Fighting) _overlay = Overlay.Report;
        Save();
    }

    private void Next()
    {
        if (_resume != null) { ExitReplay(); return; }
        if (_game.Outcome != Outcome.Undecided) { NewMatch(); return; }
        if (_matching != null) return;
        _overlay = Overlay.Matching;
        _matching = Task.Run(() => _game.PrepareNext(_matchBatch));
        QueueRedraw();
    }

    private void FinishMatching(Task<Campaign> task)
    {
        _matching = null;
        if (!task.IsCompletedSuccessfully)
        {
            _overlay = Overlay.Report;
            if (task.Exception?.GetBaseException() is NoOpponentException)
            {
                _matchBatch++;
                _error = "No AI survived. Select Next round to try a fresh group.";
            }
            else
            {
                GD.PushError(task.Exception?.GetBaseException().Message ?? "Match interrupted.");
                _error = "Match failed. Try Next round again.";
            }
            QueueRedraw();
            return;
        }
        _game = task.Result;
        ResetView();
        Save();
        if (Persistent) ArmyPage(Product.Militia);
        string info = _game.Redirected > 0 ? $"{_game.Redirected} attack posts moved" :
            Persistent ? "Review replacements" : _ledger.Legal ? "Orders retained" : "Repair red orders";
        Note($"{_game.OpponentName}   •   {info}");
    }

    private void Labor() { MapTo(false); PageTo(Page.Labor); _layer = Layer.Workers; }
    private void ShowArchive()
    {
        try { _recordings = _archive.List().OrderBy(r => r.Seed).ThenBy(r => r.Round).ToArray(); }
        catch (Exception e) { Note(e.Message); return; }
        _offsetArchive = 0; _overlay = Overlay.Archive;
    }
    private void Replay(Recording record)
    {
        try
        {
            var replay = _archive.Replay(record);
            _resume = _game; _game = replay;
            ResetView();
            if (!Fighting) _overlay = Overlay.Report;
        }
        catch (Exception e) { _overlay = Overlay.None; Note(e.Message); }
    }
    private void ExitReplay()
    {
        _game = _resume!; _resume = null; ResetView();
        if (_game.Phase == Phase.Results) _overlay = Overlay.Report;
        _paused = Fighting;
    }
    private void NewMatch() { _settings = _game.Settings; _overlay = Overlay.New; }

    private readonly bool _profile = OS.GetEnvironment("SIEGE_PROFILE") == "1";
    private readonly System.Diagnostics.Stopwatch _renderClock = new();
    private int _frames;
    public override void _Process(double delta)
    {
        if (_matching != null)
        {
            if (_matching.IsCompleted) FinishMatching(_matching);
            return;
        }
        if (_profile && Fighting && !_paused)
        {
            if (!_renderClock.IsRunning) _renderClock.Start();
            else _frames++;
            double elapsed = _renderClock.Elapsed.TotalSeconds;
            if (elapsed >= 2)
            {
                GD.Print($"B4 {City.Board.Side} {(Twin ? "pair" : _max.HasValue ? "single" : "stack")} x{_speed} tick={_game.Tick} fps={_frames / elapsed:F1}");
                _renderClock.Restart();
                _frames = 0;
            }
        }
        else if (_renderClock.IsRunning)
        {
            _renderClock.Reset();
            _frames = 0;
        }
        if (_noticeTime > 0 && (_noticeTime -= delta) <= 0) QueueRedraw();
        if (_overlay != Overlay.None) return;
        var motion = new Vector2((Input.IsKeyPressed(Key.A) ? 1 : 0) - (Input.IsKeyPressed(Key.D) ? 1 : 0),
            (Input.IsKeyPressed(Key.W) ? 1 : 0) - (Input.IsKeyPressed(Key.S) ? 1 : 0));
        if (motion != Vector2.Zero) Pan(motion * (float)delta * 480);
        if (!Fighting || _paused) return;
        _clock += Math.Min(delta, 0.3) * _speed * TickRate;
        while (_clock >= 1 && Fighting)
        {
            _game.Step();
            _clock--;
            if (_game.Tick % 100 == 0) Save();
        }
        if (!Fighting)
        {
            _overlay = Overlay.Report;
            _reportScroll = 0;
            Save();
        }
        QueueRedraw();
    }

    private void Pan(Vector2 by)
    {
        var limit = new Vector2(455, 235) * _zoom;
        _offset = (_offset + by).Clamp(-limit, limit);
        QueueRedraw();
    }

    private void Zoom(float factor, Vector2 pivot)
    {
        float old = _zoom;
        _zoom = Math.Clamp(_zoom * factor, 0.85f, 6f);
        Pan((pivot - Center - _offset) * (1 - _zoom / old));
    }

    public override void _Input(InputEvent input)
    {
        if (_matching != null) return;
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_overlay == Overlay.None)
                {
                    if (!Planning) _max = null;
                    else if (Founding) MapTo(false);
                    else PageTo(Page.Deploy);
                }
                else if (_overlay != Overlay.Recovery) _overlay = Overlay.None;
            }
            else if (_overlay == Overlay.None)
            {
                switch (key.Keycode)
                {
                    case Key.F9 when OS.IsDebugBuild() && Planning && !_away: _reveal = !_reveal; break;
                    case Key.Tab when Planning: MapTo(!_away); break;
                    case Key.Tab: Expand(_away); break;
                    case Key.R: _rotation = (_rotation + 1) % 4; break;
                    case Key.Space when Fighting: _paused = !_paused; break;
                    case Key.F: Fit(); break;
                    case Key.L when Planning: _labels = !_labels; break;
                    case Key.L when !_max.HasValue: _stacked = !_stacked; break;
                    case Key.Z when key.CtrlPressed: Undo(); break;
                }
            }
            QueueRedraw();
            return;
        }
        if (input is not InputEventMouse mouse) return;
        var last = _pointer;
        _pointer = mouse.Position;
        if (!_pan && OnMap) SelectCamera();
        QueueRedraw();
        if (mouse is InputEventMouseMotion)
        {
            if (_pan) Pan(_pointer - last);
            else if (_slide != null) _slide(_pointer.X);
            else if (_anchor == null && (_paint || _erase) && OnMap)
            {
                var end = _pointer;
                int steps = 1 + (int)(last.DistanceTo(end) / (6 * _zoom));
                for (int i = 1; i <= steps; i++)
                {
                    _pointer = last.Lerp(end, i / (float)steps);
                    if (OnMap) Paint(true);
                }
                _pointer = end;
            }
            return;
        }
        if (mouse is not InputEventMouseButton click) return;
        if (!click.Pressed)
        {
            if (_anchor != null && OnMap && Planning && _build is { } wall && wall.Barrier() && _overlay == Overlay.None)
            {
                var order = WallOrder(wall);
                if (order.Edits == 0) Note(order.Error ?? "No changes.");
                else Change(_ => order.Result);
            }
            if (_anchor != null && OnMap && _brush.HasValue && Planning && _overlay == Overlay.None)
                Stamp(_brush.Value, Hover, false);
            _anchor = null;
            if (_changed) Save();
            _pan = _paint = _erase = _changed = false;
            _slide = null;
            return;
        }
        if (click.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
        {
            int dir = click.ButtonIndex == MouseButton.WheelUp ? -1 : 1;
            if (_overlay == Overlay.Archive) _offsetArchive = Math.Max(0, _offsetArchive + dir);
            else if (_overlay == Overlay.Report) _reportScroll = Math.Max(0, _reportScroll + dir);
            else if (_overlay == Overlay.None)
            {
                if (OnMap) Zoom(dir < 0 ? 1.18f : 1 / 1.18f, MapPointer);
                else _scroll = Math.Max(0, _scroll + dir);
            }
            return;
        }
        if (click.ButtonIndex == MouseButton.Left)
        {
            foreach (var b in _buttons.AsEnumerable().Reverse())
                if (b.Area.HasPoint(_pointer)) { b.Action(); return; }
        }
        if (_overlay != Overlay.None || !OnMap) return;
        if (click.ButtonIndex == MouseButton.Middle) { _pan = true; return; }
        if (!Planning) return;
        if (Founding && !_away && click.ButtonIndex != MouseButton.Left) return;
        if (click.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
        if (click.ButtonIndex == MouseButton.Right && !_brush.HasValue &&
            (_move.HasValue || !(_build is { } tool && (tool.Barrier() || tool.Tower())))) { PageTo(Page.Deploy); return; }
        _erase = click.ButtonIndex == MouseButton.Right;
        if (_survey)
        {
            if (City.SurveyError(Hover) is { } problem) Note(problem);
            else { _surveyAt = Hover; _overlay = Overlay.Survey; }
            return;
        }
        if (_brush.HasValue || _build.HasValue)
        {
            _paint = _brush.HasValue || _build is { } site && (site.Barrier() || site.Tower()) && !_move.HasValue;
            if (((_box && _brush.HasValue) || (_build is { } w && w.Barrier() && !_move.HasValue)) && Hover.Inside(Width)) _anchor = Hover;
            else Paint(false);
        }
        else if (Hover.Inside(Width) && City.At(Hover) is { } building) Inspect(building);
        else PageTo(Page.Deploy);
    }

    private void Undo()
    {
        if (!_game.CanUndo) return;
        _game.Undo();
        if (_page == Page.Focus || _move.HasValue) PageTo(Page.Deploy);
        Refresh();
        Save();
    }

    private IEnumerable<GridCoord> BrushTiles(GridCoord at)
    {
        if (_anchor is not { } a)
            return Rectangle(at.Offset(-_size / 2, -_size / 2), _size, _size);
        int x = Math.Clamp(at.X, 0, Width - 1), y = Math.Clamp(at.Y, 0, Height - 1);
        return Rectangle(new(Math.Min(x, a.X), Math.Min(y, a.Y)), Math.Abs(x - a.X) + 1, Math.Abs(y - a.Y) + 1);
    }

    private Kingdom Fill(Product unit, HashSet<GridCoord> cells)
    {
        var stats = unit.Stats();
        return _game.Player.Formation(unit, _away, cells.Where(c => _anchor == null ||
            cells.Contains(c.Offset(stats.Width - 1, stats.Height - 1))));
    }

    private void Stamp(Product unit, GridCoord at, bool drag)
    {
        var cells = BrushTiles(at).ToHashSet();
        if (_erase)
        {
            Change(k => k with { Posts = k.Posts.RemoveAll(p => p.Attack == _away && p.Cells.Any(cells.Contains)) }, true);
            return;
        }
        var next = Fill(unit, cells);
        if (!drag && next == _game.Player) Note(_game.Player.CanPaint(new(unit, at, _away)) ?? "No room in this formation.");
        Change(_ => next, true);
    }

    private void Paint(bool drag)
    {
        var at = Hover;
        if (!at.Inside(Width)) return;
        if (_brush is { } unit) Stamp(unit, at, drag);
        else if (_erase && !_away) Change(k => k.At(at)?.Kind.Tower() == true ? k.Dismantle(at) : k, true);
        else if (_build is { } kind && !_away)
        {
            var q = City.Preview(kind, at, _rotation, _move);
            if (q.Error != null) { if (!drag) Note(q.Error); return; }
            Change(k => k.Build(kind, at, _rotation, _move), _paint);
            if (_move != null) Inspect(q.Candidate);
            else if (kind == Site.Keep) { PageTo(Page.Build); Focus(at.Offset(1, 1)); _zoom = Math.Max(1.85f, City.Board.Side / 32f); _offset = -Project(at.X + 1, at.Y + 1); }
            else if (kind.Spec().Yield > 0) PageTo(Page.Build);
            else if (!kind.Barrier() && !kind.Tower()) Inspect(q.Candidate);
        }
    }
}
