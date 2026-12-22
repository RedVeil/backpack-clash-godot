using BackpackClash.Simulation.Snapshot;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Godot;

namespace BackpackClash.UI;

/// <summary>Headless interaction smoke for the real main scene, including Control hit testing.</summary>
public partial class RunProgressionCheck : Node
{
    private Main _main = null!;
    private IsoMapController _map = null!;
    private RunState Run => _map.Interaction!.Run;

    public override void _Ready() => CallDeferred(MethodName.CheckAsync);

    private async void CheckAsync()
    {
        try
        {
            var size = CityBuilderUiLayoutCheck.ResolveViewportSize();
            GetTree().Root.Size = GetTree().Root.ContentScaleSize = size;
            _main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
            // This regression specifically needs symmetric battles and a tick-zero keep mirror.
            _main.Opponents = new MirrorOpponentProvider();
            _main.Library = new SnapshotLibrary(new MemorySnapshotStore());
            _main.SaveStore = new Simulation.Saves.MemoryRunSaveStore();
            _main.NewRunSeed = Simulation.Rng.Mulberry32Rng.DefaultRunSeed;
            AddChild(_main);
            _map = _main.GetNode<IsoMapController>("Map");
            await Frames();
            await Press("New Run");
            await Frames();
            var initial = Run;
            var camera = _map.Camera.Position;
            var zoom = _map.Camera.Zoom;
            for (var round = 1; round <= initial.Config.LossesToEnd; round++)
            {
                if (round <= 2)
                {
                    var kind = round == 1 ? "farm" : "barracks";
                    await Press(round == 1 ? "Economy" : "Military");
                    var ui = _main.GetNode<CityBuilderUi>("UI");
                    var errors = CityBuilderUiLayout.Validate(ui, size);
                    Require(errors.Count == 0, string.Join("\n", errors));
                    var fight = ButtonFor("Fight").GetGlobalRect();
                    foreach (var name in new[] { "ShopScroll", "CategoryPanel" })
                        Require(!fight.Intersects(((Control)ui.FindChild(name, true, false)).GetGlobalRect()), name);
                    var card = ui.FindChild($"Shop_{kind}", true, false) as Button
                        ?? throw new InvalidOperationException($"Missing {kind} card in {_map.Interaction!.ExpandedCategory}");
                    await Click(card.GetGlobalRect().GetCenter());
                    var tile = FullMapRuntime.MapTiles(Run.City.Territory.Map!).First(t =>
                        t.State == MapTileStateKind.Owned &&
                        GameplayCommands.Evaluate(Run, new PlaceBuildingCommand(kind, t.X, t.Y)).Legal);
                    var center = new IsometricGrid().GridToWorldCenter(tile.X, tile.Y);
                    await Click(_map.GetCanvasTransform() * new Vector2(center.X, center.Y));
                    Require(Run.City.Buildings[^1].Kind == kind, $"Failed to place {kind}");
                }
                var count = Run.City.Buildings.Count;
                await Press("Fight");
                Require(_map.BattleSession is { IsRunBattle: true } && !_map.Terrain.Visible, "Fight did not start");
                Require(!Buttons().Any(b => b.Text is "City" or "Preview" or "Restart" or "Fight"), "Debug leak");
                var active = Run;
                GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, Pressed = true });
                await Click(new Vector2(400, 300));
                Require(Run == active && _map.IsBattlePlayback, "Battle bypass or city input");
                await Press("Resume");
                _map.Camera.Position += new Vector2(20, 40);
                if (round == 1)
                {
                    for (int i = 0; i < 3; i++) await Press("S+");
                    for (int i = 0; Run.Phase == GameplayPhase.Battle && i < 1500; i++) await Frames(1);
                    await Frames();
                }
                else
                {
                    await Press("Finish Battle");
                    Require(_map.BattleSession!.Combat.Result!.PlayerSpawned > 0, "No units spawned");
                }
                Require(Run.Phase == GameplayPhase.Settled && Run.Losses == round, "Settlement");
                var settled = Run;
                var panels = _main.FindChildren("*", "PanelContainer", true, false).OfType<PanelContainer>()
                    .Where(p => p.IsVisibleInTree()).Select(p => p.GetGlobalRect()).ToArray();
                Require(panels.Length == 3, $"Unexpected panels {panels.Length}");
                foreach (var panel in panels)
                {
                    Require(new Rect2(Vector2.Zero, size).Encloses(panel), $"Panel outside viewport {panel}");
                    Require(panels.Count(other => panel.Intersects(other)) == 1, $"Panel overlap {panel}");
                }
                await Press(Run.Over ? "Inspect final battlefield" : "Inspect battlefield");
                await Press("Show results");
                Require(ReferenceEquals(settled, Run), "Inspection applied a second result");
                await Press(Run.Over ? "Start new run" : "Continue to next round");
                Require(_map.BattleSession is null && _map.BattleDriver is null && _map.Battlefield is null
                    && !_map.GetNode<Node2D>("BattleUnits").Visible && _map.Terrain.Visible, "Stale battle");
                Require(_map.Interaction!.Mode == CityInteractionMode.Idle && _map.Interaction.ExpandedCategory is null
                    && _map.Interaction.SelectedBuildingId is null && Run.Commitment is null, "Stale builder state");
                if (!settled.Over)
                {
                    Require(ReferenceEquals(Run.City.Territory.Map, initial.City.Territory.Map)
                        && Run.City.Buildings.Count == count && Run.City.Gold == settled.City.Gold, "City changed");
                    Require(_map.Camera.Position == camera && _map.Camera.Zoom == zoom, "Camera changed");
                }
            }
            Require(Run.Round == 1 && Run.Seed != initial.Seed && Run.City.Buildings.Count == 1, "New run");
            var fresh = Run;
            await Press("Debug");
            await Press("Mirror match (same city both sides)");
            await Press("Preview battlefield");
            await Press("Start battle");
            await Press("Restart");
            await Press("City");
            Require(ReferenceEquals(Run, fresh) && !_map.IsBattlePlayback, "Debug changed progression");
            await Press("Fight");
            Require(Run.Phase == GameplayPhase.Settled && Run.Losses == 1, "Tick zero result");
            await Press("Continue to next round");
            Require(Run.Round == 2, "Tick zero continuation");
            GD.Print($"[G10] Main scene passed at {size.X}x{size.Y}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex);
            GetTree().Quit(1);
        }
    }

    private IEnumerable<Button> Buttons() =>
        _main.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => b.IsVisibleInTree());

    private Button ButtonFor(string text) => Buttons().FirstOrDefault(b => b.Text == text && !b.Disabled)
        ?? throw new InvalidOperationException($"Missing {text} among {string.Join(", ", Buttons().Select(b => b.Text))}");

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
