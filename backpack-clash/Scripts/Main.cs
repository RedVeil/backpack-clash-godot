using BackpackClash.Simulation.Snapshot;
using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Sim;
using BackpackClash.UI;
using Godot;

namespace BackpackClash;

public partial class Main : Node2D
{
    private IsoMapController _map = null!;
    private CityBuilderUi _ui = null!;
    private CityBuilderInteraction? _interaction;
    private MapSession? _session;
    internal IOpponentProvider? Opponents { get; set; }
    internal SnapshotLibrary? Library { get; set; }
    private string _lastMatch = "No run battle yet.";
    private RunCoordinator _rounds = null!;
    private ViewportInsets BattleInsets => _rounds.Playback is null
        ? BattlefieldPreviewUiMargins.BattleFrameInsets : new ViewportInsets(32, 64, 32, 80);
    private Vector2 _savedCameraPosition;
    private Vector2 _savedCameraZoom = Vector2.One;
    private bool _inBattlefieldPreview;
    private bool _inBattlePlayback;
    private RunLaunchFingerprint _preBattleRunFingerprint;
    private bool _mirrorMatchForBattle;

    public override void _Ready()
    {
        var repoRoot = FindRepoRoot();

        _map = new IsoMapController { Name = "Map" };
        AddChild(_map);

        _ui = new CityBuilderUi { Name = "UI" };
        AddChild(_ui);

        _ui.RegenerateRequested += OnRegenerate;
        _ui.InfluenceDemoRequested += OnInfluenceDemo;
        _ui.FightRequested += OnFight;
        _ui.LibraryRequested += OpenLibrary;
        _ui.ContinueRequested += OnContinue;
        _ui.ResetCameraRequested += OnResetCamera;
        _ui.BattlefieldPreviewRequested += OnBattlefieldPreviewRequested;
        _ui.ExitBattlefieldPreviewRequested += OnExitBattlefieldPreview;
        _ui.StartBattleRequested += OnStartBattleRequested;
        _ui.ExitBattlePlaybackToPreview += OnExitBattleToPreview;
        _ui.ExitBattlePlaybackToCity += OnExitBattleToCity;
        _ui.RestartBattleRequested += OnRestartBattle;
        _ui.BattlePlaybackControlChanged += OnBattleControlChanged;
        _map.BattlefieldPreviewChanged += OnBattlefieldPreviewChanged;
        _map.BattlePlaybackChanged += OnBattlePlaybackChanged;

        GetViewport().SizeChanged += OnViewportResized;

        InitializeMenus(repoRoot);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_menu.Open || !_inBattlePlayback || _map.BattleSession is not { } session) return;
        if (MapInputGuards.IsMapUiTextInputFocused(GetViewport())) return;

        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (session.Combat.IsComplete && key.Keycode != Key.Escape) return;
        var ctrl = session.Controller;
        switch (key.Keycode)
        {
            case Key.Space:
                ctrl.Paused = !ctrl.Paused;
                _map.BattleDriver?.SyncPauseSnap();
                _map.RefreshBattlePlayback();
                _ui.RefreshBattlePlayback(session);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Right:
                if (ctrl.Paused) ctrl.StepOnceWhilePaused();
                _map.BattleDriver?.SyncPauseSnap();
                _map.RefreshBattlePlayback();
                _ui.RefreshBattlePlayback(session);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Equal or Key.KpAdd:
                ctrl.IncreaseSpeed();
                _ui.RefreshBattlePlayback(session);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Minus or Key.KpSubtract:
                ctrl.DecreaseSpeed();
                _ui.RefreshBattlePlayback(session);
                GetViewport().SetInputAsHandled();
                break;
            case Key.Escape:
                OnExitBattleToPreview();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void OnViewportResized()
    {
        if (_inBattlePlayback)
        {
            _map.FrameBattlefieldPreview(
                GetViewportRect().Size,
                BattleInsets);
            return;
        }

        if (_inBattlefieldPreview)
        {
            _map.FrameBattlefieldPreview(
                GetViewportRect().Size,
                BattlefieldPreviewUiMargins.FrameInsets);
            return;
        }

        if (_session is not null)
            _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnRegenerate(string seed)
    {
        if (_inBattlePlayback || _inBattlefieldPreview || !FlushRun()) return;
        BindRun(MapSession.Generate(FindRepoRoot(), seed).Run, debug: true);
        _ui.SetBattlefieldStatus("Debug map • Progress is temporary. Escape returns to the menu.");
    }

    private void OnInfluenceDemo()
    {
        if (_interaction == null || _inBattlePlayback || _inBattlefieldPreview || !FlushRun()) return;
        BindRun(InfluenceDemo.Create(_interaction.Run.Config), debug: true);
        _interaction.SelectBuilding("farm-3");
        _map.NotifyInteractionChanged();
        _ui.SetBattlefieldStatus("Temporary demo • Move the farm or add an adjacent wall. Escape to discard.");
    }

    private void BindRun(RunState run, bool debug = false)
    {
        _debugMap = debug;
        _ui.ClearOnRegenerate();
        _session = new MapSession(run);
        _interaction = new CityBuilderInteraction(run);
        _rounds = new RunCoordinator(_interaction,
            debug ? new SnapshotLibrary(new MemorySnapshotStore()) : Library!, debug ? null : _saves);
        _map.BindInteraction(_interaction);
        if (!_ui.IsBound)
            _ui.Bind(_map, _interaction);
        else
            _ui.RebindInteraction(_interaction);
        var viewport = GetViewportRect().Size;
        _map.LoadSession(_session, viewport);
        _ui.SetSession(_session);
        _ui.SetPreparing(false);
        _rounds.Recover();
        if (_rounds.Playback != null) ShowRunBattle();
    }

    private void OnResetCamera()
    {
        if (_inBattlePlayback || _inBattlefieldPreview)
        {
            var insets = _inBattlePlayback
                ? BattleInsets
                : BattlefieldPreviewUiMargins.FrameInsets;
            _map.FrameBattlefieldPreview(GetViewportRect().Size, insets);
            return;
        }

        if (_session is null) return;
        _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnFight()
    {
        if (_inBattlePlayback || _inBattlefieldPreview) return;
        if (_debugMap)
        {
            _ui.SetBattlefieldStatus("Use Debug → Preview battlefield for a sandbox fight.");
            return;
        }
        _ui.SetPreparing(true);
        try
        {
            var validation = _rounds.Fight(Opponents);
            if (!validation.Legal)
            {
                _ui.SetBattlefieldStatus(validation.Message ?? "Could not prepare battle.");
                var cell = validation.Output ?? validation.Footprint?.FirstOrDefault();
                _map.Overlay.SetSelection(cell?.X, cell?.Y);
                return;
            }
        }
        catch (Exception error)
        {
            _ui.SetBattlefieldStatus($"Could not prepare battle — {error.Message}");
            GD.PushError(error.ToString());
            return;
        }
        finally
        {
            _ui.SetPreparing(false);
        }

        ShowRunBattle();
    }

    private void ShowRunBattle()
    {
        _savedCameraPosition = _map.Camera.Position;
        _savedCameraZoom = _map.Camera.Zoom;
        _inBattlePlayback = true;
        var opponent = _rounds.Run.Commitment!.Opponent;
        _lastMatch = $"Last match • {opponent.Source}  {opponent.Diagnostic}";
        var playback = _rounds.Playback!;
        _map.EnterBattlePlayback(playback, GetViewportRect().Size, BattleInsets);
        _ui.EnterBattlePlaybackMode(playback);
    }

    private void OnContinue()
    {
        if (_map.BattleSession is not { IsRunBattle: true } playback) return;
        var newRun = _rounds.Run.Over;
        if (!_rounds.Continue(playback)) return;
        _inBattlePlayback = false;
        _map.ExitBattlePlayback();
        _ui.ExitBattlePlaybackMode(false);
        _session = new MapSession(_rounds.Run);
        _map.LoadSession(_session, GetViewportRect().Size);
        if (!newRun)
        {
            _map.Camera.Position = _savedCameraPosition;
            _map.Camera.Zoom = _savedCameraZoom;
        }
        else _ui.ClearOnRegenerate();
        _ui.SetSession(_session);
    }

    private void OpenLibrary()
    {
        if (_inBattlePlayback || _inBattlefieldPreview) return;
        if (_debugMap && !_rounds.Run.Config.Influences.IsEmpty)
        {
            _ui.SetBattlefieldStatus("The demo uses temporary opponents. Use Preview battlefield.");
            return;
        }
        var browser = new OpponentBrowser { Name = "OpponentBrowser" };
        _ui.AddChild(browser);
        browser.Open(Library!, _rounds.Run, _lastMatch, (battle, mirror) =>
        {
            if (_inBattlePlayback || _inBattlefieldPreview) return;
            _mirrorMatchForBattle = mirror;
            _savedCameraPosition = _map.Camera.Position;
            _savedCameraZoom = _map.Camera.Zoom;
            ShowPreview(BattlefieldPreviewSession.FromPreparedBattle(battle));
        });
    }

    private void OnBattlefieldPreviewRequested(bool mirrorMatch)
    {
        if (_interaction is null || _inBattlePlayback || _inBattlefieldPreview) return;
        var playerRun = SyncSessionRunFromInteraction();
        _mirrorMatchForBattle = mirrorMatch;
        _savedCameraPosition = _map.Camera.Position;
        _savedCameraZoom = _map.Camera.Zoom;

        if (!BattlefieldPreviewSession.TryCreate(playerRun, mirrorMatch, out var preview, out var error))
        {
            _ui.SetBattlefieldStatus(error ?? "Battle preparation failed.");
            return;
        }

        ShowPreview(preview!);
    }

    private void ShowPreview(BattlefieldPreviewSession preview)
    {
        _inBattlefieldPreview = true;
        _map.EnterBattlefieldPreview(
            preview,
            GetViewportRect().Size,
            BattlefieldPreviewUiMargins.FrameInsets);
        _ui.EnterBattlefieldPreviewMode(preview);

        GD.Print($"G07a battlefield preview ready {preview.Width}x{preview.Height} mirror={_mirrorMatchForBattle}");
    }

    private void OnStartBattleRequested()
    {
        if (_inBattlePlayback || !_inBattlefieldPreview || _interaction is null || _map.Battlefield is not { } preview) return;
        preview.ResetPreviewDestruction();
        _preBattleRunFingerprint = RunLaunchFingerprint.FromRun(SyncSessionRunFromInteraction());
        var playback = BattlePlaybackSession.Start(preview, _preBattleRunFingerprint, _mirrorMatchForBattle);
        _inBattlePlayback = true;
        _map.EnterBattlePlayback(
            playback,
            GetViewportRect().Size,
            BattleInsets);
        _ui.EnterBattlePlaybackMode(playback);
        GD.Print("G09a battle playback started");
    }

    private void OnRestartBattle()
    {
        if (_map.BattleSession is not { IsRunBattle: false } current) return;
        var restarted = current.Restart();
        _map.RestartBattlePlayback(restarted);
        _ui.EnterBattlePlaybackMode(restarted);
    }

    private void OnExitBattleToPreview()
    {
        LeaveBattlePlayback(restorePreview: true, restoreCity: false);
    }

    private void OnExitBattleToCity()
    {
        LeaveBattlePlayback(restorePreview: false, restoreCity: true);
    }

    private void OnBattleControlChanged()
    {
        if (_map.BattleSession is { } session)
            _ui.RefreshBattlePlayback(session);
        _map.RefreshBattlePlayback();
    }

    private void OnBattlePlaybackChanged()
    {
        if (_map.BattleSession is not { } session) return;
        _rounds.OnFrame(session);
        _ui.RefreshBattlePlayback(session);
    }

    private void OnExitBattlefieldPreview() => LeaveBattlefieldPreview(restoreCamera: true);

    private void LeaveBattlefieldPreview(bool restoreCamera)
    {
        if (_inBattlePlayback)
            LeaveBattlePlayback(restorePreview: false, restoreCity: false);
        if (!_inBattlefieldPreview) return;
        _inBattlefieldPreview = false;
        _map.ExitBattlefieldPreview();
        _ui.ExitBattlefieldPreviewMode();
        if (restoreCamera)
        {
            _map.Camera.Position = _savedCameraPosition;
            _map.Camera.Zoom = _savedCameraZoom;
        }
        else if (_session is not null)
        {
            _map.RefreshFrame(_session, GetViewportRect().Size);
        }
    }

    private void LeaveBattlePlayback(bool restorePreview, bool restoreCity)
    {
        if (!_inBattlePlayback || _rounds.Playback is not null) return;
        _inBattlePlayback = false;
        _map.ExitBattlePlayback();
        _ui.ExitBattlePlaybackMode(restorePreview);
        var after = RunLaunchFingerprint.FromRun(SyncSessionRunFromInteraction());
        if (!after.Equals(_preBattleRunFingerprint))
            GD.PrintErr("[battle-playback] Run state changed unexpectedly after battle.");

        if (restoreCity)
        {
            _inBattlefieldPreview = false;
            _map.ExitBattlefieldPreview();
            _ui.ExitBattlefieldPreviewMode();
            _map.Camera.Position = _savedCameraPosition;
            _map.Camera.Zoom = _savedCameraZoom;
        }
        else if (restorePreview)
        {
            _map.RefreshBattlefieldPreview();
        }
    }

    private void OnBattlefieldPreviewChanged() => _ui.NotifyBattlefieldPreviewRefreshed();

    private RunState SyncSessionRunFromInteraction()
    {
        var run = _interaction!.Run;
        if (_session is not null)
            _session = _session.WithRun(run);
        return run;
    }

    private static string FindRepoRoot()
    {
        var dir = ProjectSettings.GlobalizePath("res://");
        for (var i = 0; i < 6; i++)
        {
            var fixtures = Path.Combine(dir, "fixtures", "godot", "manifest.json");
            var parentFixtures = Path.Combine(dir, "..", "fixtures", "godot", "manifest.json");
            if (File.Exists(fixtures))
                return dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (File.Exists(parentFixtures))
                return Path.GetFullPath(Path.Combine(dir, ".."));
            var parent = Directory.GetParent(dir);
            if (parent is null) break;
            dir = parent.FullName;
        }

        throw new InvalidOperationException("Could not locate fixtures/godot/manifest.json relative to the Godot project.");
    }
}