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

    private void InitializeMenus(string repoRoot)
    {
        var template = MapSession.Generate(repoRoot, Mulberry32Rng.DefaultRunSeed);
        Library ??= StarterOpponents.CreateLibrary(template.Run,
            new DirectorySnapshotStore(ProjectSettings.GlobalizePath("user://opponents")), message => GD.PushWarning(message));
        _saves = new RunAutosave(SaveStore ?? new DirectoryRunSaveStore(ProjectSettings.GlobalizePath("user://saves")),
            template.Config, template.Prepared);
        _menu = new RunMenu { Name = "RunMenu" };
        AddChild(_menu);
        RunLoad load = _saves.Load();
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
        _menu.Continue += () => Play(load.Run!);
        _menu.Resume += Resume;
        _menu.Return += () =>
        {
            if (!FlushRun()) return;
            if (_inBattlePlayback)
            {
                _inBattlePlayback = false;
                _map.ExitBattlePlayback();
                _ui.ExitBattlePlaybackMode(false);
            }
            _debugMap = false;
            load = _saves.Load();
            _menu.Start(load);
        };
        _menu.Quit += Quit;
        GetTree().AutoAcceptQuit = false;
        EnableGame(false);
        _menu.Start(load);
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

    private void Quit()
    {
        if (FlushRun()) GetTree().Quit();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && _menu != null) Quit();
    }
}
