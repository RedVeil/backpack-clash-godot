using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Snapshot;
using Godot;

namespace BackpackClash.UI;

public partial class FoodCheck : Node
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
            T Find<T>(string name) where T : Control => (T)main.FindChild(name, true, false);
            async Task Press(string text)
            {
                main.FindChildren("*", "Button", true, false).OfType<Button>()
                    .First(b => b.IsVisibleInTree() && b.Text == text).EmitSignal(BaseButton.SignalName.Pressed);
                await Frames();
            }
            async Task Point(Button button, bool click)
            {
                var pos = button.GetGlobalRect().GetCenter();
                GetViewport().PushInput(new InputEventMouseMotion { Position = pos, GlobalPosition = pos }, true);
                await Frames();
                Require(MapInputGuards.IsPointerOverMapUi(GetViewport()), "Food input escaped the UI");
                if (!click) return;
                foreach (var down in new[] { true, false })
                    GetViewport().PushInput(new InputEventMouseButton
                    {
                        Position = pos, GlobalPosition = pos, ButtonIndex = MouseButton.Left, Pressed = down
                    }, true);
                await Frames();
            }
            void CheckRow(Control row)
            {
                var children = row.GetChildren().OfType<Control>().Where(c => c.IsVisibleInTree()).ToArray();
                foreach (var c in children)
                {
                    var r = c.GetGlobalRect();
                    Require(r.Position.X >= 0 && r.Position.Y >= 0 && r.End.X <= size.X && r.End.Y <= size.Y,
                        $"{c.Name} outside viewport {r}");
                    Require(!children.Any(b => b != c && b.GetGlobalRect().Intersects(r)), $"{c.Name} overlaps");
                }
            }

            await Frames();
            await Press("New Run");
            var builder = map.Interaction!;
            var toggle = Find<Button>("FoodToggle");
            var info = Find<Label>("FoodInfo");
            map.Camera.Position = new Vector2(32, 180);
            map.Camera.Zoom = Vector2.One * 1.65f;
            await Press("Military");
            var card = Find<Button>("Shop_barracks");
            var description = (Label)card.FindChild("DescriptionSlot", true, false);
            Require(card.TooltipText.Contains("Requires 4 Food") &&
                description.GetLineCount() <= description.GetVisibleLineCount() &&
                card.GetGlobalRect().Encloses(description.GetGlobalRect()), "Shop description clipped");
            CheckRow(card.GetParent<Control>());
            foreach (var label in card.GetParent().FindChildren("*", "Label", true, false).OfType<Label>())
                Require(label.GetLineCount() <= label.GetVisibleLineCount(), $"Clipped shop text {label.Text}");
            Capture("shop");
            await Press("Military");
            builder.BeginPlace("barracks");
            builder.RotatePlacement();
            builder.RotatePlacement();
            builder.SetHover(7, 3);
            map.NotifyInteractionChanged();
            Require(info.Text.Contains("Projected city") && info.Text.Contains("No supplier"), "Placement preview");
            await Point(toggle, true);
            Require(toggle.ButtonPressed && builder.Mode == CityInteractionMode.PlaceBuilding &&
                builder.Run.City.Buildings.Count == 1, "Toggle committed placement");
            Require(builder.TryExecuteAt(7, 3, false), "Barracks");
            builder.BeginPlace("farm");
            Require(builder.TryExecuteAt(4, 4, false), "Farm");
            builder.SelectBuilding("farm-3");
            map.RefreshAfterCommand();
            await Frames();
            await Point(main.FindChildren("*", "Button", true, false).OfType<Button>()
                .Single(b => b.IsVisibleInTree() && b.Text == "Upgrades"), true);
            var upgrade = main.FindChildren("*", "Button", true, false).OfType<Button>()
                .First(b => b.IsVisibleInTree() && b.Text.StartsWith("Plantation"));
            await Point(upgrade, false);
            Require(info.Text.Contains("Capacity 6 → 9") && builder.Run.City.Gold == 34, "Upgrade hover");
            await Point(toggle, false);
            Require(!info.Text.Contains("Projected"), "Stale upgrade");
            builder.BeginMove("farm-3");
            builder.RotatePlacement();
            builder.SetHover(4, 4);
            map.NotifyInteractionChanged();
            Require(info.Text.Contains("Projected city") && info.Text.Contains("Unused 2"), "Rotated replacement");
            builder.SetHover(7, 3);
            map.NotifyInteractionChanged();
            Require(builder.ActiveRejection != null && !info.Text.Contains("Projected"), "Invalid estimate");
            builder.CancelModes();
            builder.BeginPlace("archery");
            builder.SetHover(0, 3);
            map.RefreshAfterCommand();
            Require(info.Text.Contains("Projected city"), "Redistribution");
            await Frames();
            Capture("placement");
            Require(builder.TryExecuteAt(0, 3, false), "Archery");
            builder.SelectBuilding("farm-3");
            map.RefreshAfterCommand();
            await Frames();
            Require(info.Text.Contains("Unused") && Find<Label>("FoodWarning").Text != "", "Shortage");
            Capture("farm");
            builder.SelectBuilding("barracks-2");
            map.NotifyInteractionChanged();
            await Frames();
            var high = Find<Button>("PriorityHigh");
            CheckRow(high.GetParent<Control>());
            CheckRow(Find<Control>("SelectionActionRow"));
            CheckRow(toggle.GetParent<Control>());
            CheckRow(Find<Control>("LegendRow"));
            var before = store.Read(SaveFile.Active);
            var gold = builder.Run.City.Gold;
            await Point(high, false);
            Require(info.Text.Contains("Projected city") && info.Text.Contains("High") &&
                store.Read(SaveFile.Active) == before, "Priority hover");
            Capture("priority");
            await Point(high, true);
            Require(builder.SelectedBuilding?.Priority == FoodPriority.High && builder.Run.City.Gold == gold &&
                store.Read(SaveFile.Active) != before && !info.Text.Contains("Projected"), "Priority execution");
            var loaded = new RunAutosave(store, builder.Run.Config, builder.Run.Prepared).Load().Run!;
            Require(loaded.City.Buildings[1].Priority == FoodPriority.High, "Autosaved priority");
            await Press("Fight");
            await Press("Pause");
            var battle = map.BattleSession!;
            var food = Find<Button>("BattleFood");
            await Point(food, true);
            CheckRow(food.GetParent<Control>());
            var tile = battle.PreparedBattle.Buildings[0][1].Cells[0];
            map.EmitSignal(IsoMapController.SignalName.BattlefieldTileHovered, true, tile.X, tile.Y);
            await Frames();
            Require(food.ButtonPressed && Find<Label>("BattleSupply").Text.Contains("Food speed") &&
                !Find<Button>("PriorityHigh").IsVisibleInTree(), "Combat inspection");
            Capture("battle");

            // Keep the pointer fixed as the first guard occupies and clears the output.
            var allocation = battle.Combat.Food(BattleSide.Player);
            var supply = Find<Label>("BattleSupply");
            Require(supply.Text.Contains("Producing") && !supply.Text.Contains("Output blocked"), "Open output");
            while (!battle.Combat.Current.Spawns.Any(s => s.Side == BattleSide.Player && s.BuildingId == "barracks-2"))
                Require(battle.Controller.StepOnceWhilePaused(), "Expected a barracks spawn");
            map.RefreshBattlePlayback();
            Require(supply.Text.Contains("Output blocked"), "Occupied output inspection");
            var output = battle.PreparedBattle.Buildings[0][1].Output!.Value.Cell;
            while (battle.Combat.Current.Units.Any(u => u.Alive && u.Cells.Contains(output)))
                Require(battle.Controller.StepOnceWhilePaused(), "Expected guard to move");
            map.RefreshBattlePlayback();
            Require(ReferenceEquals(allocation, battle.Combat.Food(BattleSide.Player)) &&
                supply.Text.Contains("Producing") && !supply.Text.Contains("Output blocked"), "Cleared output inspection");
            await Press("Step");
            await Press("Finish Battle");
            await Press("Inspect battlefield");
            Require(food.Text.Contains(FoodView.Summary(battle.Combat.Food(BattleSide.Player).Summary)),
                "Final supply");
            GD.Print($"[G14a] Food check passed at {size}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex);
            GetTree().Quit(1);
        }
    }

    private void Capture(string name)
    {
        if (OS.GetEnvironment("BC_FOOD_SCREENSHOTS") is { Length: > 0 } dir)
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
