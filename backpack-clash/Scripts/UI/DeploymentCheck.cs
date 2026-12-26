using BackpackClash.Map;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Godot;

namespace BackpackClash.UI;

/// <summary>Exercise the pre-fight warning controls in Main, without touching the player's save.</summary>
public partial class DeploymentCheck : Node
{
    public override void _Ready() => CallDeferred(MethodName.CheckAsync);

    private async void CheckAsync()
    {
        try
        {
            var size = CityBuilderUiLayoutCheck.ResolveViewportSize();
            GetTree().Root.Size = GetTree().Root.ContentScaleSize = size;
            var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
            main.SaveStore = new MemoryRunSaveStore();
            main.Library = new SnapshotLibrary(new MemorySnapshotStore());
            main.NewRunSeed = "mulberry32-1:29";
            AddChild(main);
            await Frames();
            await Click(main.FindChildren("*", "Button", true, false).OfType<Button>()
                .Single(b => b.IsVisibleInTree() && b.Text == "New Run"));
            var map = main.GetNode<IsoMapController>("Map");
            var builder = map.Interaction!;
            var warning = (Button)main.FindChild("DeploymentWarning", true, false);
            var fight = (Button)main.FindChild("Fight", true, false);
            Require(!warning.Visible, "Empty city has a deployment warning");
            builder.BeginPlace("farm");
            Require(builder.TryExecuteAt(8, 12, false), "Farm placement");
            builder.BeginPlace("workshop");
            builder.RotatePlacement();
            Require(builder.TryExecuteAt(5, 13, false), "Workshop placement");
            map.RefreshAfterCommand();
            await Frames();
            Require(warning.IsVisibleInTree() && warning.Text.Contains("Detour")
                && warning.TooltipText.Contains("backtrack"), "Missing Workshop detour");
            var city = builder.Run;
            await Click(warning);
            Require(ReferenceEquals(city, builder.Run) && builder.SelectedBuildingId == "workshop-3"
                && main.Library.Entries.Count == 0, "Inspecting the warning changed the run or selected the wrong site");
            Capture("detour");
            builder.BeginPlace("wall");
            Require(builder.TryExecuteAt(4, 15, false), "Blocking wall");
            map.RefreshAfterCommand();
            await Frames();
            Require(warning.Text.Contains("Exit blocked") && !warning.GetGlobalRect().Intersects(fight.GetGlobalRect())
                && new Rect2(Vector2.Zero, size).Encloses(fight.GetGlobalRect()), "Blocked warning or layout");
            await Click(fight);
            Require(builder.Run.Phase == GameplayPhase.Build && main.Library.Entries.Count == 0, "Blocked commit");
            Capture("blocked");
            builder.BeginMove("wall-4");
            Require(builder.TryExecuteAt(3, 15, false), "Unblock exit");
            foreach (int y in new[] { 14, 16 })
            {
                builder.BeginPlace("wall");
                Require(builder.TryExecuteAt(4, y, false), "Seal lane");
            }
            map.RefreshAfterCommand();
            await Frames();
            Require(warning.Text.Contains("No route"), "Sealed route");
            await Click(warning);
            Capture("sealed");
            await Click(fight);
            Require(builder.Run.Phase == GameplayPhase.Battle, "Tactical warning prevented a legal fight");
            GD.Print($"Deployment check passed at {size}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex);
            GetTree().Quit(1);
        }
    }

    private async Task Click(Button button)
    {
        var pos = button.GetGlobalRect().GetCenter();
        var viewport = GetViewport();
        viewport.PushInput(new InputEventMouseMotion { Position = pos }, true);
        foreach (bool down in new[] { true, false })
            viewport.PushInput(new InputEventMouseButton
                { Position = pos, ButtonIndex = MouseButton.Left, Pressed = down }, true);
        await Frames();
    }

    private void Capture(string name)
    {
        if (OS.GetEnvironment("BC_DEPLOYMENT_SCREENSHOTS") is { Length: > 0 } dir)
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir, name + ".png"));
    }

    private async Task Frames()
    {
        for (int i = 0; i < 5; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
