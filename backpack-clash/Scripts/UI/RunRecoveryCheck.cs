using BackpackClash.Map;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Godot;

namespace BackpackClash.UI;

/// <summary>Four independent launches in the same isolated data directory. Compare full saves across processes.</summary>
public partial class RunRecoveryCheck : Node
{
    private Main _main = null!;
    private IsoMapController _map = null!;
    private RunMenu _menu = null!;
    private RunState Run => _map.Interaction!.Run;
    private int Count => _main.Library!.Entries.Count(e => e.Origin == SnapshotOrigin.Player);
    private string Digest() => Sha256Hex.Hash(RunSaveJson.Write(RunSave.Capture(Run)));

    public override void _Ready() => CallDeferred(MethodName.CheckAsync);

    private async void CheckAsync()
    {
        try
        {
            var step = OS.GetCmdlineUserArgs().Single();
            var size = CityBuilderUiLayoutCheck.ResolveViewportSize();
            GetTree().Root.Size = GetTree().Root.ContentScaleSize = size;
            var root = ProjectSettings.GlobalizePath("user://g12-check");
            Directory.CreateDirectory(root);
            var expected = Path.Combine(root, "expected.txt");
            _main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
            _main.SaveStore = new DirectoryRunSaveStore(Path.Combine(root, "saves"));
            _main.Library = new SnapshotLibrary(new DirectorySnapshotStore(Path.Combine(root, "opponents")));
            _main.NewRunSeed = Mulberry32Rng.FormatSeed(11);
            AddChild(_main);
            _map = _main.GetNode<IsoMapController>("Map");
            _menu = _main.GetNode<RunMenu>("RunMenu");
            await Frames();
            CheckMenu(size);
            Require(ButtonFor("Continue Run").Disabled == (step == "build"), "Incorrect Continue eligibility");
            if (step != "build")
            {
                await Press("Continue Run");
                Require(Digest() == File.ReadAllText(expected), "Run changed across processes");
            }
            switch (step)
            {
                case "build":
                    await Press("New Run");
                    var builder = _map.Interaction!;
                    builder.BeginPlace("barracks");
                    builder.RotatePlacement();
                    builder.RotatePlacement();
                    Require(builder.TryExecuteAt(7, 3, false), "Barracks");
                    builder.BeginPlace("farm");
                    Require(builder.TryExecuteAt(4, 4, false), "Farm");
                    _map.RefreshAfterCommand();
                    Require(Count == 0 && Run.City.Buildings.Count == 3, "Initial build");
                    break;
                case "battle":
                    Require(Run.Phase == GameplayPhase.Build && !Run.City.Buildings[1].Locked, "Lost building lock state");
                    await Press("Fight");
                    await Frames(80);
                    Require(Count == 1 && Run.Phase == GameplayPhase.Battle, "Expected live battle");
                    await Escape();
                    CheckMenu(size);
                    var tick = Run.Commitment!.Combat.Tick;
                    await Frames(10);
                    Require(tick > 0 && tick == Run.Commitment.Combat.Tick, "Menu failed to pause");
                    await Press("Resume");
                    await Frames(6);
                    Require(tick < Run.Commitment.Combat.Tick, "Playback failed to resume");
                    break;
                case "results":
                    Require(Count == 1 && _map.BattleSession!.Controller.Paused, "Unpaused or repeated capture");
                    Require(_map.BattleDriver!.Events.ActiveAttacks.Count == 0, "Historical effects");
                    var food = (Button)_main.FindChild("BattleFood", true, false);
                    Require(food.IsVisibleInTree() && food.Text.Contains(FoodView.Summary(
                        _map.BattleSession!.Combat.Food(BattleSide.Player).Summary)), "Recovered food HUD");
                    await Press("Resume");
                    await Press("Finish Battle");
                    Require(Run.Phase == GameplayPhase.Settled && Run.Commitment!.Combat.Result!.PlayerSpawned > 0,
                        "Expected military battle results");
                    await Press("Inspect battlefield");
                    break;
                case "continue":
                    var id = Run.InstanceId;
                    var result = Run.Commitment!.Combat.Result!;
                    var gold = result.PlayerEndGold + result.Loot + Run.Config.Stipend;
                    Require(Run.City.Gold == gold && Run.Wins + Run.Losses == 1, "Wrong reward");
                    await Press("Continue to next round");
                    Require(Run.Round == 2 && Run.City.Gold == gold && Run.Phase == GameplayPhase.Build, "Repeated reward");
                    await CheckLockedMove();
                    await Escape();
                    CheckMenu(size);
                    await Press("Save and return to menu");
                    await Press("New Run");
                    await Press("Cancel");
                    await Press("New Run");
                    await Press("Replace run");
                    Require(Count == 1 && Run.InstanceId != id && Run.Round == 1 && Run.City.Buildings.Count == 1,
                        "Replacement lost opponent or kept old progress");
                    var entry = _main.Library!.Entries.Single();
                    Require(_main.Library.Load(entry, Run.Config, Run.Prepared) != null, "Lost recorded city");
                    break;
                default: throw new InvalidOperationException("Use build, battle, results or continue.");
            }
            File.WriteAllText(expected, Digest());
            GD.Print($"[G12] {step} {size} {Run.Phase} tick={Run.Commitment?.Combat.Tick} records={Count}");
            _main.Notification((int)NotificationWMCloseRequest);
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex);
            GetTree().Quit(1);
        }
    }

    private async Task CheckLockedMove()
    {
        Vector2 Tile(int x, int y)
        {
            var center = new IsometricGrid().GridToWorldCenter(x, y);
            return _map.GetCanvasTransform() * new Vector2(center.X, center.Y);
        }
        var original = Run;
        await Click(Tile(4, 4));
        await Press($"Move ({PlacementRuntime.MoveFee(Run.Config, "farm")}g)");
        await Click(Tile(4, 3));
        Require(_map.Interaction!.ActivePreview?.Code == "output-blocked" &&
            ReferenceEquals(original, Run), "Moving the farm over the Barracks exit should be rejected");
        await Press("Cancel");
        await Click(Tile(7, 3));
        await Press("Move (6g)");
        GetViewport().PushInput(new InputEventMouseMotion { Position = Tile(7, 3) }, true);
        await Frames();
        Require(_main.FindChildren("*", "Label", true, false).OfType<Label>()
            .Any(l => l.IsVisibleInTree() && l.Text == "Fee: 0g"), "Unchanged move fee");
        await Click(Tile(7, 3));
        Require(ReferenceEquals(original, Run) && _map.Interaction.Mode == CityInteractionMode.Idle,
            "Unchanged move changed the city or stayed active");
        await Press("Cancel");
    }

    private void CheckMenu(Vector2I size)
    {
        var buttons = _menu.FindChildren("*", "Button", true, false).OfType<Button>().ToArray();
        Require(_menu.Open && buttons.Length == 3, "Expected three menu buttons");
        foreach (var b in buttons)
        {
            var rect = b.GetGlobalRect();
            Require(new Rect2(Vector2.Zero, size).Encloses(rect) && rect.HasArea(), b.Text);
            Require(buttons.All(other => other == b || !rect.Intersects(other.GetGlobalRect())), "Button overlap");
        }
    }

    private async Task Escape()
    {
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = true });
        await Frames();
    }

    private Button ButtonFor(string text) => (_menu.Open ? (Node)_menu : _main)
        .FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == text)
        ?? throw new InvalidOperationException($"Missing {text}");
    private Task Press(string text) => Click(ButtonFor(text).GetGlobalRect().GetCenter());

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
