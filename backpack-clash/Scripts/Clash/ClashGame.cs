using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Godot;

namespace BackpackClash.Clash;

public partial class ClashGame : Node2D
{
    private GameConfigRoot _config = null!;
    private PreparedProceduralTerritory _prepared = null!;
    private RunAutosave _save = null!;
    private RunLoad _load = null!;
    private ClashMatch _choice = new(42, Rival.Vanguard, Difficulty.Standard, Opening.Quick, new(Race.Humans, Commander.Marshal));
    private ClashMatch _match = null!;
    private IOpponentProvider _opponent = null!;
    private StarterPack? _pack;
    private SnapshotLibrary _library = null!;
    private ISnapshotStore _store = null!;
    private bool _sandbox, _history, _inspect;
    private const string DataRoot = "user://prototype-a/v4";
    public override void _ExitTree() => _pack?.Dispose();

    private void RefreshLibrary()
    {
        _library = new SnapshotLibrary(_store, message => GD.PushWarning(message), _pack);
        _inspected = null;
    }
    private readonly Node2D _ground = new() { ShowBehindParent = true };
    private (BattlePlaybackSession? Playback, Vector2 Origin, float Size) _cachedGround;
    private CityBuilderInteraction _builder = null!;
    private RunCoordinator _rounds = null!;
    private RunState Run => _builder.Run;
    private BattlePlaybackSession? Playback => _replay ?? _rounds.Playback;
    private BattlePlaybackSession? _replay;
    private bool _menu = true, _confirm, _warning, _drag;
    private string _message = "";
    private readonly Stack<RunState> _undo = new();
    private double _planning;
    private int _speed = 2;
    private Vector2 _mouse, _pan, _center;
    private float _size;
    private readonly List<(Rect2 Box, Action Click)> _buttons = [];
    private readonly UnitMotionPresenter _motion = new();

    public override void _Ready()
    {
        var root = Path.GetFullPath(ProjectSettings.GlobalizePath("res://../"));
        _config = ArmyCatalogue.LoadSnapshotRules(root);
        try { _pack = new StarterPack(Path.Combine(root, "docs", "prototype-a4", StarterPack.Filename)); }
        catch (Exception ex) { GD.PushWarning($"Cannot open offline starters. {ex.Message}"); }
        _store = Tour ? new MemorySnapshotStore() : new DirectorySnapshotStore(ProjectSettings.GlobalizePath(DataRoot + "/players"));
        RefreshLibrary();
        _prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)_config.Territory!).Details,
            _config.Buildings);
        _save = new(Tour ? new MemoryRunSaveStore() : new DirectoryRunSaveStore(ProjectSettings.GlobalizePath(DataRoot)), _config, _prepared);
        _load = _save.Load();
        if (_load.Run is { } run)
        {
            _choice = ClashMatch.FromRun(run);
            _sandbox = !_choice.Competitive;
            _enemyRace = _choice.Enemy?.Race;
            _enemyLeader = _choice.Enemy?.Commander;
        }
        _message = _load.Message ?? "";
        AddChild(_ground);
        _ground.Draw += DrawGround;
        _mouse = GetLocalMousePosition();
        Engine.MaxFps = 60;
        if (Tour) Playtest();
    }

    private void Start(bool resume)
    {
        if (!resume && _load.RequiresConfirmation && !_confirm)
        {
            _confirm = true;
            _message = "Start again to replace the current Prototype A4 save.";
            return;
        }
        var run = resume ? _load.Run! : _choice.Start(_config, _prepared);
        if (!resume && !_save.Save(run, replace: true))
        {
            _message = _save.Error!;
            return;
        }
        _match = ClashMatch.FromRun(run);
        _sandbox = !_match.Competitive;
        _opponent = _sandbox ? _match.Opponent() : new LocalOpponentProvider(_library);
        _history = false;
        _builder = new(run);
        _rounds = new(_builder, _library, _save);
        _rounds.Recover();
        _menu = _confirm = _warning = false;
        _replay = null;
        _message = "";
        NewRound();
        if (Playback != null) Watch();
    }

    private void Menu()
    {
        if (!_rounds.Flush()) { _message = _save.Error!; return; }
        _choice = _match;
        _enemyRace = _choice.Enemy?.Race;
        _enemyLeader = _choice.Enemy?.Commander;
        _history = false;
        _load = _save.Load();
        _menu = true;
        _message = _load.Message ?? "";
        _confirm = false;
        _pan = Vector2.Zero;
    }

    private void NewRound()
    {
        _planning = 0;
        _undo.Clear();
        Cancel();
        RefreshCity();
        _gear = false;
        _page = 0;
        _selected = Run.City.Buildings.FirstOrDefault(b => _config.Buildings[b.Kind].IsMilitary)?.Id;
        Frame();
    }

    private void Frame()
    {
        _pan = Vector2.Zero;
        if (Playback != null)
        {
            _center = new((Playback.Width - 1) / 2f, (Playback.Height - 1) / 2f);
            _size = 1190f / (Playback.Width + Playback.Height);
            return;
        }
        var map = Run.City.Territory.Map!;
        var cells = Simulation.Territory.FullMapRuntime.MapTiles(map)
            .Where(t => t.State == Simulation.Territory.MapTileStateKind.Owned).ToArray();
        _center = new((cells.Max(t => t.X) + cells.Min(t => t.X)) / 2f,
            (cells.Min(t => t.Y) + cells.Max(t => t.Y)) / 2f);
        int width = cells.Max(t => t.X - t.Y) - cells.Min(t => t.X - t.Y);
        _size = Math.Min(37, 670f / (width + 3));
    }

    private void Fight()
    {
        var issue = _warnings.FirstOrDefault(w => w.Risk is DeploymentRisk.Blocked or DeploymentRisk.Sealed);
        if (issue != null)
        {
            Cancel();
            _selected = issue.BuildingId;
            _message = issue.Message;
            return;
        }
        if (!_warning && Run.City.Kit!.Gifts.Length > 0)
        {
            _gear = _warning = true;
            _tool = null;
            _message = "A free item is waiting. Choose one or fight again to skip it.";
            return;
        }
        if (!_warning && (_layout.Food.Summary.Unsatisfied > 1e-6 || _layout.Food.Summary.Demand == 0))
        {
            _warning = true;
            _message = _layout.Food.Summary.Demand == 0 ? "No troops. Fight again to commit."
                : "Short of food. Fight again to accept slower production.";
            return;
        }
        var quote = _rounds.Fight(_opponent);
        if (!quote.Legal) { _message = quote.Message!; return; }
        Cancel();
        if (Playback != null) Watch();
    }

    private void Watch()
    {
        var playback = Playback!;
        _motion.Clear();
        _effects.Clear();
        playback.Controller.SetSpeedIndex(_speed);
        playback.Controller.TickAdvanced = OnTick;
        Frame();
    }

    private void Continue()
    {
        if (Run.Over)
        {
            if (!_rounds.Flush()) return;
            _choice = _match;
            _load = new(Run);
            Start(false);
        }
        else if (_rounds.Continue(Playback!)) NewRound();
        else _message = _save.Error ?? "Could not advance.";
    }

    private bool Pending => !_menu && Run.Phase == GameplayPhase.Committed;
    private void RetryRecording()
    {
        _rounds.Recover();
        if (Playback != null) Watch();
    }

    private bool Results => !_menu && Run.Phase == GameplayPhase.Settled && _replay == null;

    public override void _Process(double delta)
    {
        if (_menu || Results || Pending) return;
        if (Playback is not { } p)
        {
            _planning += delta;
            return;
        }
        var ctrl = p.Controller;
        if (!ctrl.Paused)
        {
            ctrl.AccumulateRealTime(delta);
            _motion.AdvanceInterpolation(delta * ctrl.PlaybackSpeed, p.Combat.TickDuration);
            QueueRedraw();
        }
        if (_replay == null)
        {
            _rounds.OnFrame(p);
            if (Results) QueueRedraw();
            _save.Update(Run, delta, ctrl.Paused);
        }
        else if (p.Combat.IsComplete) _replay = null;
    }

    private void Pause()
    {
        var ctrl = Playback!.Controller;
        ctrl.Paused = !ctrl.Paused;
        _motion.SetSnapLogical(ctrl.Paused);
        if (_replay == null) _rounds.Flush();
    }

    private void Speed(int step)
    {
        Playback!.Controller.SetSpeedIndex(_speed + step);
        _speed = Playback.Controller.SpeedIndex;
    }

    private void Zoom(float factor)
    {
        var anchor = _mouse - Origin;
        float old = _size;
        _size = Mathf.Clamp(_size * factor, 9f, 64f);
        _pan += anchor * (1 - _size / old);
        ClampPan();
    }

    private void ClampPan() => _pan = _pan.Clamp(new Vector2(-_size * 30, -_size * 16), new(_size * 30, _size * 16));

    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouse pointer) _mouse = pointer.Position;
        QueueRedraw();
        if (e is InputEventMouseMotion m)
        {
            if (_drag && !_menu && !Results && !_history) { _pan += m.Relative; ClampPan(); }
            return;
        }
        if (e is InputEventMouseButton click)
        {
            if (click.ButtonIndex == MouseButton.Middle) _drag = click.Pressed;
            if (!click.Pressed)
            {
                if (click.ButtonIndex == MouseButton.Left && _press is { } start)
                {
                    _press = null;
                    if (!_menu && Playback == null && _held != null && start.DistanceTo(_mouse) > 10)
                        Drop();
                }
                return;
            }
            if (click.ButtonIndex == MouseButton.Left)
            {
                foreach (var b in _buttons.AsEnumerable().Reverse())
                    if (b.Box.HasPoint(_mouse))
                    {
                        // A transition can replace every action before the next draw.
                        _buttons.Clear();
                        b.Click();
                        return;
                    }
                if (!_menu && !Pending && !_history && Playback == null && Board.HasPoint(_mouse)) BoardClick();
                return;
            }
            if (_menu || Results || Pending || _history) return;
            if (click.ButtonIndex == MouseButton.Right && Playback == null) Cancel();
            if (click.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
            {
                if (Playback == null && _mouse.X > 974) _scroll = Math.Clamp(_scroll +
                    (click.ButtonIndex == MouseButton.WheelDown ? 2 : -2), 0, _maxScroll);
                else Zoom(click.ButtonIndex == MouseButton.WheelDown ? 0.875f : 1.143f);
            }
            return;
        }
        if (e is not InputEventKey { Pressed: true, Echo: false } key) return;
        _buttons.Clear();
        if (Pending) { if (key.Keycode == Key.Enter) RetryRecording(); return; }
        if (_history || _inspect)
        {
            if (key.Keycode == Key.Escape) _history = _inspect = false;
            return;
        }
        if (_menu) { if (key.Keycode == Key.Enter) Start(false); return; }
        if (key.Keycode == Key.Escape)
        {
            if (_replay != null) _replay = null;
            else if (Playback == null && (_tool != null || _selected != null || _warning || _held != null)) Cancel();
            else Menu();
            return;
        }
        if (Results) { if (key.Keycode == Key.Enter) Continue(); return; }
        if (key.Keycode == Key.F) Frame();
        if (Playback is { } battle)
        {
            switch (key.Keycode)
            {
                case Key.Space: Pause(); break;
                case Key.Right: battle.Controller.StepOnceWhilePaused(); break;
                case Key.Equal or Key.KpAdd: Speed(1); break;
                case Key.Minus or Key.KpSubtract: Speed(-1); break;
            }
        }
        else switch (key.Keycode)
        {
            case Key.L: _labels = !_labels; break;
            case Key.G: TabMode(!_gear); break;
            case Key.R: Rotate(); break;
            case Key.Tab: _scroll = _scroll == _maxScroll ? 0 : Math.Min(_maxScroll, _scroll + 8); break;
            case Key.M: MoveSelected(); break;
            case Key.Z when key.CtrlPressed: Undo(); break;
            case Key.Enter: Fight(); break;
        }
    }

    public override void _Draw()
    {
        _buttons.Clear();
        // Retain the field drawing across ticks. Only the occupants move.
        _ground.Visible = !_menu && Playback != null;
        if (!_ground.Visible) DrawRect(new Rect2(0, 0, 1280, 720), Ink);
        else if (_cachedGround != (Playback, Origin, _size))
        {
            _cachedGround = (Playback, Origin, _size);
            _ground.QueueRedraw();
        }
        if (_inspect) DrawLibrary();
        else if (_menu) DrawMenu();
        else if (Pending)
        {
            Center("Battle saved. Could not record your city.", 150, 286, 980, 25, Gold);
            Center(_library.LastError ?? "Check local storage and retry.", 150, 328, 980, 16, Red);
            Button("Retry",510,382,260,50,RetryRecording,primary:true);
        }
        else if (Playback != null)
        {
            DrawBattle();
            if (Results) DrawResults();
        }
        else DrawPlanning();
        if (_history) DrawHistory();
        if (!_menu && _save.Error != null) Notice(_save.Error, Red);
    }
}
