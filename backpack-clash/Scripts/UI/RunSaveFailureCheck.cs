using BackpackClash.Map;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Godot;

namespace BackpackClash.UI;

/// <summary>Window-close save failure prompts during live build and battle.</summary>
public partial class RunSaveFailureCheck : Node
{
    private Main _main = null!;
    private IsoMapController _map = null!;
    private RunMenu _menu = null!;
    private ToggleFailingRunSaveStore _saves = null!;
    private RunState Run => _map.Interaction!.Run;
    private string ActivePath => Path.Combine(ProjectSettings.GlobalizePath("user://g12-fail/saves"), "active-run.json");

    public override void _Ready() => CallDeferred(MethodName.CheckAsync);

    private async void CheckAsync()
    {
        try
        {
            var step = OS.GetCmdlineUserArgs().Single();
            var size = CityBuilderUiLayoutCheck.ResolveViewportSize();
            GetTree().Root.Size = GetTree().Root.ContentScaleSize = size;
            var root = ProjectSettings.GlobalizePath("user://g12-fail");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(Path.Combine(root, "saves"));
            _main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
            _saves = new ToggleFailingRunSaveStore(new DirectoryRunSaveStore(Path.Combine(root, "saves")));
            _main.SaveStore = _saves;
            _main.Library = new SnapshotLibrary(new MemorySnapshotStore());
            _main.Opponents = new MirrorOpponentProvider();
            _main.NewRunSeed = Mulberry32Rng.FormatSeed(11);
            AddChild(_main);
            _map = _main.GetNode<IsoMapController>("Map");
            _menu = _main.GetNode<RunMenu>("RunMenu");
            await Frames();
            switch (step)
            {
                case "close-build":
                    await CloseDuringBuild();
                    break;
                case "close-build-retry":
                    await CloseDuringBuildRetrySucceeds();
                    break;
                case "close-battle":
                    await CloseDuringBattle();
                    break;
                default: throw new InvalidOperationException("Use close-build, close-build-retry or close-battle.");
            }
            GD.Print($"[G12] save-failure {step} {size}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex);
            GetTree().Quit(1);
        }
    }

    // A previous G11 check can leave a keep-only opponent and end the fight at tick zero.
    private CityBuilder.CityBuilderInteraction PlaceBarracks()
    {
        var builder = _map.Interaction ?? throw new InvalidOperationException("Expected city builder");
        builder.BeginPlace("barracks");
        builder.RotatePlacement();
        builder.RotatePlacement();
        Require(builder.TryExecuteAt(7, 3, false), "Barracks");
        _map.RefreshAfterCommand();
        return builder;
    }

    private async Task CloseDuringBuild()
    {
        await Press("New Run");
        await Frames(6);
        var builder = PlaceBarracks();
        await Frames();
        var durable = File.ReadAllText(ActivePath);
        _saves.FailActiveWrite = true;
        builder.BeginPlace("farm");
        Require(builder.TryExecuteAt(4, 4, false), "Farm");
        _map.RefreshAfterCommand();
        await Frames();
        Require(File.ReadAllText(ActivePath) == durable, "Failed placement must not publish");
        _main.Notification((int)NotificationWMCloseRequest);
        await Frames();
        Require(_menu.Mode == RunMenuMode.SaveFailed && !_main.IsGameplayEnabled, "Expected save-failure dialog");
        await Press("Cancel");
        await Frames();
        Require(_menu.Mode == RunMenuMode.Hidden && _main.IsGameplayEnabled, "Cancel should restore build");
        Require(Run.City.Buildings.Count == 3, "Unsaved farm remains in memory");
        Require(File.ReadAllText(ActivePath) == durable, "Cancel must keep durable checkpoint");
        _main.Notification((int)NotificationWMCloseRequest);
        await Frames();
        await Press("Retry Save");
        await Frames();
        Require(_menu.Mode == RunMenuMode.SaveFailed, "Retry must attempt a real save");
        _main.Notification((int)NotificationWMCloseRequest);
        await Frames();
        await Press("Proceed Without Saving");
        await Frames();
    }

    private async Task CloseDuringBuildRetrySucceeds()
    {
        await Press("New Run");
        await Frames(6);
        var builder = PlaceBarracks();
        await Frames();
        _saves.FailActiveWrite = true;
        builder.BeginPlace("farm");
        Require(builder.TryExecuteAt(4, 4, false), "Farm");
        _map.RefreshAfterCommand();
        var durable = File.ReadAllText(ActivePath);
        _main.Notification((int)NotificationWMCloseRequest);
        await Frames();
        _saves.FailActiveWrite = false;
        await Press("Retry Save");
        await Frames(6);
        Require(File.ReadAllText(ActivePath) != durable, "Successful retry must publish before quit");
    }

    private async Task CloseDuringBattle()
    {
        await Press("New Run");
        await Frames(6);
        // An unsupplied mirror ends at tick zero under G14.
        var builder = PlaceBarracks();
        builder.BeginPlace("farm");
        Require(builder.TryExecuteAt(4, 4, false), "Supply the mirror");
        _map.RefreshAfterCommand();
        await Press("Fight");
        await Frames(40);
        Require(Run.Phase == GameplayPhase.Battle, "Battle");
        var tick = Run.Commitment!.Combat.Tick;
        Require(tick > 0, "Expected playback progress");
        var wasPaused = false;
        var durable = File.ReadAllText(ActivePath);
        _saves.FailActiveWrite = true;
        for (var i = 0; i < 20; i++) Run.Commitment!.Combat.AdvanceTick();
        _map.RefreshAfterCommand();
        await Frames(2);
        _main.Notification((int)NotificationWMCloseRequest);
        await Frames();
        Require(_menu.Mode == RunMenuMode.SaveFailed && !_main.IsGameplayEnabled, "Battle save-failure dialog");
        var pausedForDialog = _main.GetNode<IsoMapController>("Map").BattleSession!.Controller.Paused;
        Require(pausedForDialog, "Battle must pause behind the dialog");
        await Press("Cancel");
        await Frames();
        Require(_menu.Mode == RunMenuMode.Hidden && _main.IsGameplayEnabled, "Battle cancel restores play");
        Require(_main.GetNode<IsoMapController>("Map").BattleSession!.Controller.Paused == wasPaused,
            "Original battle pause state");
        Require(File.ReadAllText(ActivePath) == durable, "Cancel keeps last durable battle checkpoint");
        _main.Notification((int)NotificationWMCloseRequest);
        await Frames();
        await Press("Proceed Without Saving");
        await Frames();
        Require(File.ReadAllText(ActivePath) == durable, "Proceed keeps last durable checkpoint");
    }

    private Task Press(string text) => Click(ButtonFor(text).GetGlobalRect().GetCenter());

    private Button ButtonFor(string text)
    {
        foreach (var root in new Node[] { _menu, _main })
        {
            var button = root.FindChildren("*", "Button", true, false).OfType<Button>()
                .FirstOrDefault(b => b.IsVisibleInTree() && b.Text == text);
            if (button != null) return button;
        }
        throw new InvalidOperationException($"Missing {text}");
    }

    private async Task Click(Vector2 position)
    {
        var viewport = GetViewport();
        viewport.PushInput(new InputEventMouseMotion { Position = position }, true);
        foreach (var pressed in new[] { true, false })
            viewport.PushInput(new InputEventMouseButton
                { Position = position, ButtonIndex = MouseButton.Left, Pressed = pressed }, true);
        await Frames();
    }

    private async Task Frames(int count = 4)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}