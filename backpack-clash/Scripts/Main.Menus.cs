using BackpackClash.Map;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.UI;
using Godot;

namespace BackpackClash;

public partial class Main
{
    internal IRunSaveStore? SaveStore { get; set; }
    internal string? NewRunSeed { get; set; }
    private RunAutosave _saves = null!;
    private RunMenu _menu = null!;
    private bool _debugMap;
    private bool _wasPaused;
    private bool _paused;
    private RunLoad _menuLoad = new(null);

    private void InitializeMenus(string repoRoot)
    {
        var template = MapSession.Generate(repoRoot, Mulberry32Rng.DefaultRunSeed);
        Library ??= StarterOpponents.CreateLibrary(template.Run,
            new DirectorySnapshotStore(ProjectSettings.GlobalizePath("user://opponents")), message => GD.PushWarning(message));
        _saves = new RunAutosave(SaveStore ?? new DirectoryRunSaveStore(ProjectSettings.GlobalizePath("user://saves")),
            template.Config, template.Prepared);
        _menu = new RunMenu { Name = "RunMenu" };
        AddChild(_menu);
        _menuLoad = _saves.Load();
        _menu.NewRun += () =>
        {
            try
            {
                var seed = NewRunSeed ?? Mulberry32Rng.FormatSeed((uint)Random.Shared.NextInt64(1L << 32));
                var fresh = RunBootstrap.CreateProceduralRun(template.Config, template.Prepared, seed);
                if (_saves.Save(fresh, replace: true)) Play(fresh);
            }
            catch (Exception ex) { GD.PushError(ex.ToString()); _menu.Warn("Could not generate a city. Try again."); }
        };
        _menu.Continue += () => Play(_menuLoad.Run!);
        _menu.Resume += Resume;
        _menu.RetryLoad += () =>
        {
            _menuLoad = _saves.Load();
            _menu.Start(_menuLoad);
        };
        _menu.Return += () => WithFlushOrPrompt(ReturnToStartMenu);
        _menu.Quit += () => WithFlushOrPrompt(() => GetTree().Quit());
        GetTree().AutoAcceptQuit = false;
        EnableGame(false);
        _menu.Start(_menuLoad);
    }

    private void EnableGame(bool enabled)
    {
        _map.ProcessMode = _ui.ProcessMode = enabled ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        if (!enabled) GetViewport().GuiReleaseFocus();
    }

    private void Play(RunState run)
    {
        _menu.Close();
        EnableGame(true);
        BindRun(run);
        _paused = _rounds.Playback?.Controller.Paused == true;
    }

    public override void _Input(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }
            || _inBattlefieldPreview || _ui.HasNode("OpponentBrowser")) return;
        if (_menu.Open)
        {
            if (!_menu.AtStart) Resume();
        }
        else
        {
            if (MapInputGuards.IsMapUiTextInputFocused(GetViewport())) return;
            if (_rounds.Playback is { } battle)
            {
                _wasPaused = battle.Controller.Paused;
                battle.Controller.Paused = true;
                _map.BattleDriver?.SyncPauseSnap();
            }
            FlushRun();
            EnableGame(false);
            _menu.Pause(_debugMap);
        }
        GetViewport().SetInputAsHandled();
    }

    private void Resume()
    {
        _menu.Close();
        EnableGame(true);
        if (_rounds.Playback is { } battle)
        {
            battle.Controller.Paused = _wasPaused;
            _map.RefreshBattlePlayback();
        }
    }

    public override void _Process(double delta)
    {
        if (!_menu.Open && _rounds.Playback is { } playback)
        {
            var paused = playback.Controller.Paused;
            if (paused && !_paused) FlushRun();
            _paused = paused;
            _saves.Update(_rounds.Run, delta, paused);
        }
        _menu.Warn(_saves.Error);
    }

    private bool FlushRun() => _menu.Open && _menu.AtStart || _debugMap || _rounds.Flush();

    private void WithFlushOrPrompt(Action onProceed)
    {
        if (FlushRun())
        {
            onProceed();
            return;
        }
        var atStart = _menu.AtStart;
        var debug = _debugMap;
        var snapshot = _menuLoad;
        _menu.ConfirmFailedSave(
            retry: () => { if (FlushRun()) onProceed(); },
            proceedWithoutSaving: onProceed,
            cancel: () =>
            {
                if (atStart) _menu.Start(snapshot);
                else _menu.Pause(debug);
            });
    }

    private void ReturnToStartMenu()
    {
        if (_inBattlePlayback)
        {
            _inBattlePlayback = false;
            _map.ExitBattlePlayback();
            _ui.ExitBattlePlaybackMode(false);
        }
        _debugMap = false;
        _menuLoad = _saves.Load();
        _menu.Start(_menuLoad);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && _menu != null)
            WithFlushOrPrompt(() => GetTree().Quit());
    }
}
