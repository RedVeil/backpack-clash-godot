using BackpackClash.Map;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege : Node2D
{
    private enum Page { Deploy, Build, Orders, Focus, Resource }
    private enum Overlay { None, New, Help, Confirm, Report, Recovery }
    private Campaign _game = null!;
    private DirectoryRunSaveStore _store = null!;
    private Ledger _ledger = null!;
    private Settings _settings = new();
    private Page _page;
    private Overlay _overlay;
    private bool _away, _pan, _paint, _erase, _changed, _paused, _follow, _reportAway;
    private int _speed = 1, _rotation, _selected, _scroll, _reportScroll;
    private Site? _build;
    private int? _move;
    private Product? _brush;
    private Product _resource;
    private Vector2 _pointer, _offset;
    private float _zoom = 1;
    private double _clock, _noticeTime;
    private string _notice = "", _error = "";
    private readonly List<(Rect2 Area, Action Action, string Hint)> _buttons = [];
    private Action<float>? _slide;
    private readonly IsometricGrid _iso = new();
    private Kingdom City => _away ? _game.Cpu : _game.Player;
    private Front Field => _away ? _game.Away : _game.Home;
    private bool Planning => _game.Phase == Phase.Planning;
    private bool Fighting => _game.Phase == Phase.Battle;
    private GridCoord Hover
    {
        get
        {
            var v = (_pointer - Center - _offset) / ScaleFactor;
            var (x, y) = _iso.WorldToGridFloat(v.X, v.Y);
            return new(Mathf.RoundToInt(x + 26.5f), Mathf.RoundToInt(y + 10));
        }
    }

    private static readonly Vector2 Center = new(477, 352);
    private float ScaleFactor => 0.385f * _zoom;
    private Vector2 Project(float x, float y)
    {
        var world = _iso.LogicalCenterToWorld(x - 26, y - 9.5);
        return new Vector2(world.X, world.Y) * ScaleFactor;
    }
    private Vector2 Pos(GridCoord c) => Center + _offset + Project(c.X, c.Y);
    private bool OnMap => _pointer.X < 954 && _pointer.Y is >= 66 and < 644;
    private void Fit() { _offset = default; _zoom = 1; }
    private void Focus(GridCoord at)
    {
        _zoom = 2.25f;
        _offset = -Project(at.X, at.Y);
        _follow = false;
    }

    public override void _Ready()
    {
        GetWindow().Title = "Castle Siege   •   Prototype B";
        _store = new(ProjectSettings.GlobalizePath("user://prototype-b/castle-siege-v1"));
        _game = new(_settings);
        try
        {
            if (_store.Read(SaveFile.Active) is { } saved)
            {
                _game = Campaign.Load(saved);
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
        if (_overlay == Overlay.Recovery) return;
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
        _ledger = new(_game.Player);
        QueueRedraw();
    }

    private void Change(Func<Kingdom, Kingdom> action, bool stroke = false)
    {
        if (!_game.Edit(action, stroke && _changed)) return;
        if (stroke) _changed = true;
        Refresh();
        Save();
    }

    private void Note(string message)
    {
        _notice = message;
        _noticeTime = 3;
        QueueRedraw();
    }

    private void ToolsOff()
    {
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
    }

    private void MapTo(bool away)
    {
        if (_away != away)
        {
            if (_page != Page.Deploy) PageTo(Page.Deploy);
            _away = away;
            Fit();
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
        Fit();
        _paused = _follow = _away = _reportAway = false;
        _overlay = Overlay.None;
        _clock = _noticeTime = 0;
        PageTo(Page.Deploy);
        Refresh();
    }

    private void Start()
    {
        bool archive = _overlay == Overlay.Recovery;
        _game = new(_settings);
        ResetView();
        _speed = 1;
        Save(archive);
    }

    private void Fight()
    {
        if (!_game.Commit()) { Note("Resolve all red orders first."); return; }
        ResetView();
        _follow = true;
        if (!Fighting) _overlay = Overlay.Report;
        Save();
    }

    private void Next()
    {
        if (!_game.Next()) { NewMatch(); return; }
        ResetView();
        Save();
        Note(_ledger.Legal ? "New grant • orders retained" : "Raid damage • select a red order to repair it");
    }

    private void NewMatch() { _settings = _game.Settings; _overlay = Overlay.New; }

    public override void _Process(double delta)
    {
        if (_noticeTime > 0 && (_noticeTime -= delta) <= 0) QueueRedraw();
        if (_overlay != Overlay.None) return;
        var motion = new Vector2((Input.IsKeyPressed(Key.A) ? 1 : 0) - (Input.IsKeyPressed(Key.D) ? 1 : 0),
            (Input.IsKeyPressed(Key.W) ? 1 : 0) - (Input.IsKeyPressed(Key.S) ? 1 : 0));
        if (motion != Vector2.Zero) Pan(motion * (float)delta * 480);
        if (!Fighting) return;

        if (!_paused)
        {
            _clock += Math.Min(delta, 0.3) * _speed * TickRate;
            while (_clock >= 1 && Fighting)
            {
                _game.Step();
                _clock--;
                if (_game.Tick % 50 == 0) Save();
            }
            if (!Fighting)
            {
                _overlay = Overlay.Report;
                _reportScroll = 0;
                Save();
            }
        }
        if (_follow)
        {
            var units = Field.Units.Where(u => u.Invader && u.Health > 0).ToArray();
            if (units.Length > 0)
            {
                float t = Mathf.Min(1, (float)delta * 5);
                _zoom = Mathf.Lerp(_zoom, 2.1f, t);
                _offset = _offset.Lerp(-Project(units.Average(u => (float)u.At.X), units.Average(u => (float)u.At.Y)), t);
            }
        }
        QueueRedraw();
    }

    private void Pan(Vector2 by)
    {
        _follow = false;
        var limit = new Vector2(455, 235) * _zoom;
        _offset = (_offset + by).Clamp(-limit, limit);
        QueueRedraw();
    }

    private void Zoom(float factor, Vector2 pivot)
    {
        float old = _zoom;
        _zoom = Math.Clamp(_zoom * factor, 0.9f, 4f);
        Pan((pivot - Center - _offset) * (1 - _zoom / old));
    }

    public override void _Input(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_overlay == Overlay.None) PageTo(Page.Deploy);
                else if (_overlay != Overlay.Recovery) _overlay = Overlay.None;
            }
            else if (_overlay == Overlay.None)
            {
                switch (key.Keycode)
                {
                    case Key.Tab: MapTo(!_away); break;
                    case Key.R: _rotation = (_rotation + 1) % 4; break;
                    case Key.Space when Fighting: _paused = !_paused; break;
                    case Key.F: Fit(); _follow = false; break;
                    case Key.Z when key.CtrlPressed: Undo(); break;
                }
            }
            QueueRedraw();
            return;
        }
        if (input is not InputEventMouse mouse) return;
        var last = _pointer;
        _pointer = mouse.Position;
        QueueRedraw();
        if (mouse is InputEventMouseMotion)
        {
            if (_pan) Pan(_pointer - last);
            else if (_slide != null) _slide(_pointer.X);
            else if ((_paint || _erase) && OnMap)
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
            _pan = _paint = _erase = _changed = false;
            _slide = null;
            return;
        }
        if (click.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
        {
            int dir = click.ButtonIndex == MouseButton.WheelUp ? -1 : 1;
            if (_overlay == Overlay.Report) _reportScroll = Math.Max(0, _reportScroll + dir);
            else if (_overlay == Overlay.None)
            {
                if (OnMap) Zoom(dir < 0 ? 1.18f : 1 / 1.18f, _pointer);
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
        if (click.ButtonIndex == MouseButton.Right && !_brush.HasValue) { PageTo(Page.Deploy); return; }
        _erase = click.ButtonIndex == MouseButton.Right;
        if (_brush.HasValue || _build.HasValue)
        {
            _paint = _brush.HasValue || _build?.Barrier() == true && !_move.HasValue;
            Paint(false);
        }
        else if (Hover.Inside() && City.At(Hover) is { } building) Inspect(building);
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

    private void Paint(bool drag)
    {
        var at = Hover;
        if (!at.Inside()) return;
        if (_erase)
        {
            var posts = _game.Player.Posts.Where(p => p.Attack == _away);
            var post = posts.FirstOrDefault(p => p.Cells.Contains(at))
                ?? posts.FirstOrDefault(p => (Pos(p.At) - new Vector2(0, 8) * _zoom).DistanceTo(_pointer) <= 6 * _zoom);
            if (post != null) Change(k => k.Erase(post.At, _away), true);
        }
        else if (_brush is { } unit)
        {
            var post = new Post(unit, at, _away);
            if (_game.Player.CanPaint(post) is { } reason)
            {
                if (!drag) Note(reason);
                return;
            }
            Change(k => k.Paint(post), true);
        }
        else if (_build is { } kind && !_away)
        {
            var q = City.Preview(kind, at, _rotation, _move);
            if (q.Error != null) { if (!drag) Note(q.Error); return; }
            Change(k => k.Build(kind, at, _rotation, _move), _paint);
            if (!kind.Barrier() || _move != null) Inspect(q.Candidate);
        }
    }
}
