using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Godot;

namespace BackpackClash.UI;

/// <summary>Exercise the real debug dock, preview layer and battlefield inspector in an isolated run.</summary>
public partial class InfluenceCheck : Node
{
    public override void _Ready() => CallDeferred(MethodName.CheckAsync);

    private async void CheckAsync()
    {
        try
        {
            var size = CityBuilderUiLayoutCheck.ResolveViewportSize();
            GetTree().Root.Size = GetTree().Root.ContentScaleSize = size;
            var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
            var store = new MemoryRunSaveStore();
            main.SaveStore = store;
            main.Library = new SnapshotLibrary(new MemorySnapshotStore());
            main.NewRunSeed = "mulberry32-1:11";
            AddChild(main);
            var map = main.GetNode<IsoMapController>("Map");
            var layer = map.GetNode<IsoMapPreviewLayer>("Preview");
            Button ButtonFor(string text) => main.FindChildren("*", "Button", true, false).OfType<Button>()
                .First(b => b.IsVisibleInTree() && b.Text == text);
            async Task Press(string text)
            {
                ButtonFor(text).EmitSignal(BaseButton.SignalName.Pressed);
                await Frames();
            }

            await Frames();
            await Press("New Run");
            var save = store.Read(SaveFile.Active);
            Require(save != null && map.Interaction!.Run.Config.Influences.IsEmpty, "Normal run");
            await Press("Debug");
            await Press("Synergy demo (temporary)");
            var builder = map.Interaction!;
            Require(layer.DrawnInfluence?.Role("barracks-2") == InfluenceRole.Both, "Selected farm");
            Require(layer.DrawnInfluence!.Summary.Contains("6 → 8"), "Selection breakdown");
            await Press("Debug");
            var toggle = ButtonFor("Show influence ranges");
            toggle.ButtonPressed = false;
            await Frames();
            Require(layer.DrawnInfluence == null, "Range toggle");
            toggle.ButtonPressed = true;
            await Press("Debug");

            builder.BeginPlace("barracks");
            builder.SetHover(1, 3);
            map.NotifyInteractionChanged();
            await Frames();
            var area = layer.DrawnInfluence!.Inspection.Area;
            Require(area.Length > 0 && builder.ActivePreview?.Output != null, "Range and output");
            map._UnhandledInput(new InputEventKey { Keycode = Key.R, Pressed = true });
            await Frames();
            Require(!area.SequenceEqual(layer.DrawnInfluence!.Inspection.Area), "Rotation");
            builder.BeginMove("farm-3");
            builder.SetHover(1, 3);
            map.NotifyInteractionChanged();
            await Frames();
            Require(layer.DrawnInfluence!.Inspection.Outgoing.IsEmpty, "Old location still active");
            builder.SetHover(4, 4);
            map.NotifyInteractionChanged();
            await Frames();
            Require(layer.DrawnInfluence!.Inspection.Outgoing.Single().Final == 2, "Move contacts");
            Require(builder.TryExecuteAt(4, 4, false), "Move execution");
            map.RefreshAfterCommand();

            await Press("Debug");
            ButtonFor("Mirror match (same city both sides)").ButtonPressed = true;
            await Press("Preview battlefield");
            var preview = map.Battlefield!;
            var farm = preview.OriginalBattle.Buildings[0][2].Cells[0];
            var source = preview.OriginalBattle.Buildings[0][1].Cells[0];
            map.EmitSignal(IsoMapController.SignalName.BattlefieldTileHovered, true, farm.X, farm.Y);
            var info = (Label)main.FindChild("TileInfo", true, false);
            Require(info.Text.Contains("6 → 8") && info.Text.Contains("Trade"), "Battlefield inspector");
            Require(preview.TryRemoveBuildingAt(source.X, source.Y, out _), "Sandbox removal");
            map.RefreshBattlefieldPreview();
            Require(info.Text.Contains("6 → 6") && !info.Text.Contains("Trade"), "Stale influence");
            await Press("Reset preview destruction");
            Require(info.Text.Contains("6 → 8"), "Reset");
            await Press("Start battle");
            Require(map.BattleSession!.Combat.Influence(Simulation.Sides.BattleSide.Player) != null, "Sandbox combat");
            Require(store.Read(SaveFile.Active) == save && main.Library.Entries.Count == 0, "Demo leaked");
            GD.Print($"[G13] Influence check passed at {size}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex);
            GetTree().Quit(1);
        }
    }

    private async Task Frames()
    {
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
