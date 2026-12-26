using BackpackClash.Map;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Territory;
using Godot;

namespace BackpackClash.UI;

/// <summary>Check rendered card bounds and exercise permanent purchases through the real HUD.</summary>
public partial class ShopCheck : Node
{
    public override void _Ready() => CallDeferred(MethodName.CheckAsync);

    private async void CheckAsync()
    {
        try
        {
            var size = CityBuilderUiLayoutCheck.ResolveViewportSize();
            GetTree().Root.Size = GetTree().Root.ContentScaleSize = size;
            await Exercise("Defense", "magicTower", "lightningTower", 3);
            await Exercise("Military", "workshop", "batteringRam", 4);
            await Exercise("Economy", "market", "treasury", 2);
            await Exercise("Defense", "magicTower", "frostTower", 3, lowGold: true);
            GD.Print($"Shop check passed at {size}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex);
            GetTree().Quit(1);
        }
    }

    private async Task Exercise(string category, string kind, string into, int count, bool lowGold = false)
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
        main.SaveStore = new MemoryRunSaveStore();
        main.Library = new SnapshotLibrary(new MemorySnapshotStore());
        main.NewRunSeed = "mulberry32-1:11";
        AddChild(main);
        var map = main.GetNode<IsoMapController>("Map");
        IEnumerable<Button> Buttons() => main.FindChildren("*", "Button", true, false)
            .OfType<Button>().Where(b => b.IsVisibleInTree());
        async Task Click(Button button)
        {
            var p = button.GetGlobalRect().GetCenter();
            GetViewport().PushInput(new InputEventMouseMotion { Position = p }, true);
            foreach (var down in new[] { true, false })
                GetViewport().PushInput(new InputEventMouseButton
                    { Position = p, ButtonIndex = MouseButton.Left, Pressed = down }, true);
            await Frames();
        }

        await Frames();
        await Click(Buttons().Single(b => b.Text == "New Run"));
        var builder = map.Interaction!;
        if (lowGold)
        {
            builder.BeginPlace("farm");
            Require(builder.TryExecuteAt(4, 4, false), "Farm");
            map.RefreshAfterCommand();
            await Frames();
        }
        await Click(Buttons().Single(b => b.Text == category));
        var cards = Buttons().Where(b => b.Name.ToString().StartsWith("Shop_")).ToArray();
        Require(cards.Length == count, category);
        foreach (var card in cards)
        {
            Require(GetViewport().GetVisibleRect().Encloses(card.GetGlobalRect()), card.Name);
            foreach (var label in card.FindChildren("*", "Label", true, false).OfType<Label>())
                Require(label.Text.Length > 0 && label.GetLineCount() <= label.GetVisibleLineCount()
                    && card.GetGlobalRect().Encloses(label.GetGlobalRect()), $"Clipped {label.Text}");
        }
        if (!lowGold) Capture(category);
        await Click(cards.Single(b => b.Name == $"Shop_{kind}"));
        Require(builder.PlacementKind == kind, "Card did not start placement");
        var tile = FullMapRuntime.MapTiles(builder.Run.City.Territory.Map!).First(t =>
            GameplayCommands.Evaluate(builder.Run, new PlaceBuildingCommand(kind, t.X, t.Y)).Legal);
        Require(builder.TryExecuteAt(tile.X, tile.Y, false), kind);
        var site = builder.Run.City.Buildings[^1];
        builder.SelectBuilding(site.Id);
        map.RefreshAfterCommand();
        await Frames();
        Require(!Buttons().Any(b => b.Name.ToString().StartsWith("Shop_") ||
            b.Name.ToString().StartsWith("Upgrade_")), "Selecting a building should close the shop");
        await Click(Buttons().Single(b => b.Text == "Upgrades"));
        var choices = Buttons().Where(b => b.Name.ToString().StartsWith("Upgrade_")).ToArray();
        Require(choices.Length == 3 && choices.All(b => b.Text.Contains('→')
            && GetViewport().GetVisibleRect().Encloses(b.GetGlobalRect())), $"Comparison for {kind}");
        Capture(lowGold ? "unaffordable" : kind);
        var gold = builder.Run.City.Gold;
        var cost = BuildingUpgrade.UpgradeOptions(builder.Run.Config, kind).Single(o => o.Into == into).Cost;
        await Click(choices.Single(b => b.Name == $"Upgrade_{into}"));
        if (lowGold)
        {
            Require(choices.All(b => b.Disabled && b.Text.Contains("Need 6g more") &&
                b.TooltipText.Contains("Not enough gold")) && builder.Run.City.Gold == gold &&
                builder.Run.City.Buildings[^1].Kind == kind, "Disabled upgrade");
        }
        else Require(builder.Run.City.Gold == gold - cost && builder.Run.City.Buildings[^1].Kind == into
            && !Buttons().Any(b => b.Name.ToString().StartsWith("Upgrade_")), $"Purchase {into}");
        await Click(Buttons().Single(b => b.Text == category));
        Require(builder.SelectedBuildingId == null && Buttons().Any(b => b.Name == $"Shop_{kind}") &&
            !Buttons().Any(b => b.Text == "Upgrades" || b.Name.ToString().StartsWith("Upgrade_")),
            "Browsing must hide upgrades");
        main.QueueFree();
        await Frames();
    }

    private void Capture(string name)
    {
        if (OS.GetEnvironment("BC_SHOP_SCREENSHOTS") is { Length: > 0 } dir)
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
