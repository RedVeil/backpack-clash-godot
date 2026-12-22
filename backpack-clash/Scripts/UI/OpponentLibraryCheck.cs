using BackpackClash.Map;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Godot;

namespace BackpackClash.UI;

/// <summary>Run twice with the same isolated user data directory to exercise process restart.</summary>
public partial class OpponentLibraryCheck : Node
{
    private Main _main = null!;
    private IsoMapController _map = null!;
    private RunState Run => _map.Interaction!.Run;
    private int Count => _main.Library!.Entries.Count(e => e.Origin == SnapshotOrigin.Player);

    public override void _Ready() => CallDeferred(MethodName.CheckAsync);

    private async void CheckAsync()
    {
        try
        {
            _main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Main>();
            _main.SaveStore = new Simulation.Saves.MemoryRunSaveStore();
            _main.NewRunSeed = Simulation.Rng.Mulberry32Rng.DefaultRunSeed;
            AddChild(_main);
            _map = _main.GetNode<IsoMapController>("Map");
            await Frames();
            await Press("New Run");
            await Frames();
            bool reload = OS.GetCmdlineUserArgs().Contains("reload");
            if (!reload)
            {
                Require(Count == 0, "Start with a fresh user data directory");
                var first = Run.InstanceId;
                _map.Interaction!.BeginPlace("farm");
                Require(_map.Interaction.TryExecuteAt(0, 4, false), "Farm placement");
                _map.RefreshAfterCommand();
                for (int i = 1; i <= Run.Config.LossesToEnd; i++)
                {
                    await Fight(OpponentSource.Scripted, i);
                    await Press(Run.Over ? "Start new run" : "Continue to next round");
                }
                Require(Run.InstanceId != first && Run.Round == 1, "New run");
                await Fight(OpponentSource.Recorded, Run.Config.LossesToEnd + 1);
            }
            else
            {
                Require(Count == Run.Config.LossesToEnd + 1, "Lost records on restart");
                var original = Run;
                var count = Count;
                await Press("Debug");
                await Press("Opponent Library");
                var list = (ItemList)_main.FindChild("Snapshots", true, false);
                var browser = _main.FindChild("OpponentBrowser", true, false);
                var filters = browser.FindChildren("*", "OptionButton", true, false).OfType<OptionButton>().ToArray();
                Require(filters.Length == 3, "Missing filters");
                foreach (var filter in filters)
                {
                    filter.Select(1);
                    filter.EmitSignal(OptionButton.SignalName.ItemSelected, 1);
                }
                Require(list.ItemCount == 2 && list.GetItemText(0).Contains("Player"), "Round one player filter");
                list.Select(list.GetItemText(0).Contains("2 buildings") ? 0 : 1);
                await Press("Preview selected");
                Require(_map.Battlefield?.OriginalBattle.Cities[1].Buildings.Count == 2, "Recorded farm preview");
                await Press("Start battle");
                Require(_map.BattleSession is { IsRunBattle: false }, "Expected sandbox");
                if (!_map.BattleSession!.Combat.IsComplete) await Press("Finish Battle");
                await Press("City");
                foreach (var source in Enum.GetValues<OpponentSource>())
                {
                    await Press("Debug");
                    await Press("Opponent Library");
                    await Press($"Force {source}");
                    var enemy = _map.Battlefield!.OriginalBattle.Cities[1];
                    Require(source switch
                    {
                        OpponentSource.Mirror => enemy.Buildings.Count == 1,
                        OpponentSource.Recorded => _main.Library!.Entries.Any(e => e.Origin == SnapshotOrigin.Player
                            && e.Round == 1 && e.ContentId == CitySnapshot.Capture(enemy, e.Rules).ContentId()),
                        _ => enemy.Buildings.Any(b => Run.Config.Buildings[b.Kind].IsMilitary),
                    }, $"Force {source}");
                    await Press("Back to city builder");
                }
                Require(ReferenceEquals(original, Run) && Count == count, "Sandbox changed run or library");
                await Fight(OpponentSource.Recorded, count + 1);
            }
            GD.Print($"[G11] Passed reload={reload} records={Count}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex);
            GetTree().Quit(1);
        }
    }

    private async Task Fight(OpponentSource expected, int count)
    {
        await Press("Fight");
        Require(Run.Commitment?.Opponent.Source == expected && Count == count, $"Expected {expected}, count {count}");
        if (Run.Phase == GameplayPhase.Battle) await Press("Finish Battle");
        Require(Run.Phase == GameplayPhase.Settled && Count == count, "Settlement");
        Require(_main.FindChildren("*", "Label", true, false).OfType<Label>()
            .Any(l => l.IsVisibleInTree() && l.Text.Contains($"{expected} opponent")), "Missing opponent indicator");
        GD.Print($"[G11] R{Run.Round - 1} {expected} records={count}");
    }

    private async Task Press(string text)
    {
        var button = _main.FindChildren("*", "Button", true, false).OfType<Button>()
            .FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled && b.Text == text)
            ?? throw new InvalidOperationException($"Missing {text}");
        var point = button.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = point }, true);
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton
                { Position = point, ButtonIndex = MouseButton.Left, Pressed = down }, true);
        await Frames();
    }

    private async Task Frames()
    {
        for (int i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidOperationException(error);
    }
}
