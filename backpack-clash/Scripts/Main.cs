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
        _ui.ResetCameraRequested += OnResetCamera;
        _ui.BattlefieldPreviewRequested += OnBattlefieldPreviewRequested;
        _ui.ExitBattlefieldPreviewRequested += OnExitBattlefieldPreview;
        _ui.StartBattleRequested += OnStartBattleRequested;
        _ui.ExitBattlePlaybackToPreview += OnExitBattleToPreview;
        _ui.ExitBattlePlaybackToCity += OnExitBattleToCity;
        _ui.RestartBattleRequested += OnRestartBattle;
        _ui.BattlePlaybackControlChanged += OnBattleControlChanged;
        _map.TileHovered += OnTileHovered;
        _map.BattlefieldPreviewChanged += OnBattlefieldPreviewChanged;
        _map.BattlePlaybackChanged += OnBattlePlaybackChanged;

        GetViewport().SizeChanged += OnViewportResized;

        Regenerate(repoRoot, MapSession.NormalizeSeedInput(""));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_inBattlePlayback || _map.BattleSession is not { } session) return;
        if (MapInputGuards.IsMapUiTextInputFocused(GetViewport())) return;

        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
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
                BattlefieldPreviewUiMargins.BattleFrameInsets);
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

    private void OnRegenerate(string seed) => Regenerate(FindRepoRoot(), seed);

    private void Regenerate(string repoRoot, string seed)
    {
        if (_inBattlePlayback)
            LeaveBattlePlayback(restorePreview: false, restoreCity: false);
        if (_inBattlefieldPreview)
            LeaveBattlefieldPreview(restoreCamera: false);

        _ui.ClearOnRegenerate();
        _session = MapSession.Generate(repoRoot, seed);
        _interaction = new CityBuilderInteraction(_session.Run);
        _map.BindInteraction(_interaction);
        if (!_ui.IsBound)
            _ui.Bind(_map, _interaction);
        else
            _ui.RebindInteraction(_interaction);
        var viewport = GetViewportRect().Size;
        _map.LoadSession(_session, viewport);
        _ui.SetSession(_session);
        GD.Print(
            $"G06a city builder loaded seed={seed} gold={(int)_session.Gold} frontier={_session.FrontierCount}");
    }

    private void OnResetCamera()
    {
        if (_inBattlePlayback || _inBattlefieldPreview)
        {
            var insets = _inBattlePlayback
                ? BattlefieldPreviewUiMargins.BattleFrameInsets
                : BattlefieldPreviewUiMargins.FrameInsets;
            _map.FrameBattlefieldPreview(GetViewportRect().Size, insets);
            return;
        }

        if (_session is null) return;
        _map.RefreshFrame(_session, GetViewportRect().Size);
    }

    private void OnBattlefieldPreviewRequested(bool mirrorMatch)
    {
        if (_interaction is null) return;
        var playerRun = SyncSessionRunFromInteraction();
        _mirrorMatchForBattle = mirrorMatch;
        _savedCameraPosition = _map.Camera.Position;
        _savedCameraZoom = _map.Camera.Zoom;

        if (!BattlefieldPreviewSession.TryCreate(playerRun, mirrorMatch, out var preview, out var error))
        {
            _ui.SetBattlefieldStatus(error ?? "Battle preparation failed.");
            return;
        }

        _inBattlefieldPreview = true;
        _map.EnterBattlefieldPreview(
            preview!,
            GetViewportRect().Size,
            BattlefieldPreviewUiMargins.FrameInsets);
        _ui.EnterBattlefieldPreviewMode(preview!);

        GD.Print($"G07a battlefield preview ready {preview!.Width}x{preview.Height} mirror={mirrorMatch}");
    }

    private void OnStartBattleRequested()
    {
        if (_interaction is null || _map.Battlefield is not { } preview) return;
        preview.ResetPreviewDestruction();
        _preBattleRunFingerprint = RunLaunchFingerprint.FromRun(SyncSessionRunFromInteraction());
        var playback = BattlePlaybackSession.Start(preview, _preBattleRunFingerprint, _mirrorMatchForBattle);
        _inBattlePlayback = true;
        _map.EnterBattlePlayback(
            playback,
            GetViewportRect().Size,
            BattlefieldPreviewUiMargins.BattleFrameInsets);
        _ui.EnterBattlePlaybackMode(playback);
        GD.Print("G09a battle playback started");
    }

    private void OnRestartBattle()
    {
        if (_map.BattleSession is not { } current) return;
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
        if (_map.BattleSession is { } session)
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
        if (!_inBattlePlayback) return;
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

    private void OnTileHovered(bool onMap, int x, int y) { }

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