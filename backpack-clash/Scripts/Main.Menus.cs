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
    private SavePromptRestore? _savePromptRestore;

    internal bool IsGameplayEnabled => _map.ProcessMode != ProcessModeEnum.Disabled;

    private readonly record struct SavePromptRestore(
        RunMenuMode MenuMode, bool DebugMap, RunLoad MenuLoad, bool HadBattle, bool BattlePaused);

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
        if (!enabled)
        {
            if (_ui.IsBound) _ui.ClearFoodHover();
            GetViewport().GuiReleaseFocus();
        }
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
            if (_menu.Mode == RunMenuMode.SaveFailed)
            {
                if (_savePromptRestore is { } pending) RestoreAfterSavePrompt(pending);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_menu.Mode == RunMenuMode.Pause) Resume();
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
        if (_menu.Mode == RunMenuMode.Hidden && _rounds.Playback is { } playback)
        {
            var paused = playback.Controller.Paused;
            if (paused && !_paused) FlushRun();
            _paused = paused;
            _saves.Update(_rounds.Run, delta, paused);
        }
        _menu.Warn(_saves.Error);
    }

    private bool FlushRun()
    {
        if (_debugMap || _menu.Mode == RunMenuMode.Start) return true;
        return _rounds.Flush();
    }

    private void WithFlushOrPrompt(Action onProceed)
    {
        if (FlushRun())
        {
            onProceed();
            return;
        }
        var restore = CaptureSavePromptRestore();
        _savePromptRestore = restore;
        PauseForSavePrompt(restore);
        void Retry() => WithFailedSaveChoice(onProceed, restore, retry: true);
        void Proceed() => WithFailedSaveChoice(onProceed, restore, retry: false);
        void Cancel() => RestoreAfterSavePrompt(restore);
        _menu.ConfirmFailedSave(Retry, Proceed, Cancel);
    }

    private void WithFailedSaveChoice(Action onProceed, SavePromptRestore restore, bool retry)
    {
        if (retry)
        {
            if (FlushRun())
            {
                _savePromptRestore = null;
                onProceed();
                return;
            }
            PauseForSavePrompt(restore);
            _menu.ConfirmFailedSave(
                () => WithFailedSaveChoice(onProceed, restore, retry: true),
                () => WithFailedSaveChoice(onProceed, restore, retry: false),
                () => RestoreAfterSavePrompt(restore));
            return;
        }
        _savePromptRestore = null;
        onProceed();
    }

    private SavePromptRestore CaptureSavePromptRestore()
    {
        var restore = new SavePromptRestore(_menu.Mode, _debugMap, _menuLoad, false, false);
        if (_rounds.Playback is { } battle)
            restore = restore with { HadBattle = true, BattlePaused = battle.Controller.Paused };
        return restore;
    }

    private void PauseForSavePrompt(SavePromptRestore restore)
    {
        EnableGame(false);
        if (restore is { HadBattle: true, BattlePaused: false } && _rounds.Playback is { } battle)
        {
            battle.Controller.Paused = true;
            _map.BattleDriver?.SyncPauseSnap();
        }
    }

    private void RestoreAfterSavePrompt(SavePromptRestore restore)
    {
        _savePromptRestore = null;
        switch (restore.MenuMode)
        {
            case RunMenuMode.Start:
                EnableGame(false);
                _menu.Start(restore.MenuLoad);
                break;
            case RunMenuMode.Pause:
                EnableGame(false);
                _menu.Pause(restore.DebugMap);
                break;
            default:
                _menu.Close();
                EnableGame(true);
                if (restore.HadBattle && _rounds.Playback is { } battle)
                {
                    battle.Controller.Paused = restore.BattlePaused;
                    _map.RefreshBattlePlayback();
                }
                break;
        }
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
