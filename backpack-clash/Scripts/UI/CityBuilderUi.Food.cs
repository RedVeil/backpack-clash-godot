using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.UI;

public partial class CityBuilderUi
{
    private Button _foodToggle = null!;
    private Label _foodInfo = null!;
    private Label _shortage = null!;
    private RunState? _foodRun;
    private FoodView? _cityFood;
    private FoodView? _projected;
    private GameplayCommand? _hoverCommand;
    private GameplayCommand? _lastCommand;
    private FoodView? _battleFood;
    private GridCoord? _battleTile;
    private (FoodView View, string? Focus, bool Overlay)? _shown;

    private static void SummaryButton(Button button, FoodSummary s)
    {
        var warning = s.Partial + s.Unsupplied > 0;
        button.Text = (warning ? "!  " : "") + FoodView.Summary(s) + (button.ButtonPressed ? "   • ON" : "");
        button.TooltipText = FoodView.Breakdown(s);
        button.SelfModulate = warning ? new Color("ffbe80") : button.ButtonPressed ? new Color("92ffdc") : Colors.White;
    }

    private void RefreshFood()
    {
        if (_interaction == null || _map == null || !_chromeColumn.Visible) return;
        var run = _interaction.Run;
        if (!ReferenceEquals(_foodRun, run))
        {
            _foodRun = run;
            _cityFood = FoodView.City(run);
            _hoverCommand = _lastCommand = null;
            _projected = null;
        }
        _foodToggle.Visible = _cityFood != null;
        if (_cityFood == null)
        {
            _foodInfo.Text = _shortage.Text = "";
            _map.Food.Show(null);
            return;
        }
        var command = _hoverCommand ?? _interaction.FoodCandidate;
        if (_lastCommand != command)
        {
            _lastCommand = command;
            _projected = command == null ? null : FoodView.City(run, command);
        }
        var view = _projected ?? _cityFood;
        var focus = view.Candidate;
        if (focus == null && _interaction.Mode == CityInteractionMode.Idle)
        {
            focus = _interaction.SelectedBuildingId;
            if (focus == null && _foodToggle.ButtonPressed &&
                _interaction.HoverX is int x && _interaction.HoverY is int y)
                focus = PlacementRuntime.BuildingAt(run.City.Buildings, x, y)?.Id;
        }
        if (focus != null && !view.Sites.ContainsKey(focus)) focus = null;
        var key = (view, focus, _foodToggle.ButtonPressed);
        if (_shown == key) return;
        _shown = key;
        _map.Food.Show(view, focus, _foodToggle.ButtonPressed, _interaction.Influence);
        var s = _cityFood.Food.Summary;
        SummaryButton(_foodToggle, s);
        _shortage.Text = (s.Partial, s.Unsupplied) switch
        {
            (0, 0) => "",
            (0, _) => $"!  {s.Unsupplied} without food",
            (_, 0) => $"!  {s.Partial} partially supplied",
            _ => $"!  {s.Partial} partial  •  {s.Unsupplied} without food"
        };
        _shortage.TooltipText = "Food shortages slow military production. You can still fight.";
        var details = view.Inspect(focus);
        if (_projected == null && focus != null && _interaction.SelectedBuilding is { } selected)
        {
            if (selected.Scarred) details += "   •   Scarred";
            if (BuildingVisuals.IsMilitaryOutputBlocked(selected, run.City, run.Prepared, run.Config))
                details += "   •   Output blocked";
        }
        if (_projected != null) details += "\n" + view.Projection;
        _foodInfo.Text = details.Trim();
        if (_interaction.SelectedBuildingId == focus && focus != null && _projected == null && view.Food.Consumers.ContainsKey(focus))
            _selectionTitle.TooltipText = ShopBuildingDescriptions.TextFor(view.Sites[focus].Kind, run.Config) + "\n" +
                view.Inspect(focus, true) + "\nFood speed excludes scars and output blocks.\n" +
                _interaction.Influence?.Details;
    }

    private void PreviewOnHover(Button button, GameplayCommand command)
    {
        var help = button.TooltipText;
        button.MouseEntered += () =>
        {
            if (button.Disabled || !_chromeColumn.Visible) return;
            _hoverCommand = command;
            RefreshFood();
            button.TooltipText = _projected?.ChangedFrom.Count > 0
                ? help + "\nProjected food speeds\n" + _projected.Changes() : help;
        };
        button.MouseExited += () =>
        {
            if (_hoverCommand != command) return;
            _hoverCommand = null;
            RefreshFood();
        };
    }

    private void AddPriorities(PlacedBuilding selected)
    {
        if (_interaction!.Run.Config.Food?.Demands.GetValueOrDefault(selected.Kind) is not > 0) return;
        var group = new ButtonGroup();
        _selectionActions.AddChild(InfoChip("Priority"));
        foreach (var priority in new[] { FoodPriority.Low, FoodPriority.Normal, FoodPriority.High })
        {
            var button = new Button
            {
                Name = $"Priority{priority}", Text = priority.ToString(), ToggleMode = true,
                ButtonGroup = group, ButtonPressed = selected.Priority == priority,
                Disabled = _interaction.Run.Phase != GameplayPhase.Build,
                TooltipText = "High receives food first, then Normal, then Low. Equal priorities share fairly. Free to change."
            };
            button.AddThemeColorOverride("font_pressed_color", new Color("82ffce"));
            button.AddToGroup("map_ui");
            if (selected.Priority != priority) PreviewOnHover(button, new SetFoodPriorityCommand(selected.Id, priority));
            button.Pressed += () =>
            {
                if (priority != selected.Priority && _interaction.TrySetPriority(priority))
                    _map!.RefreshAfterCommand();
            };
            _selectionActions.AddChild(button);
        }
    }

    public void ClearFoodHover()
    {
        _hoverCommand = null;
        _battleTile = null;
        _map?.ClearPointerState();
        RefreshFood();
    }

    private void BattleHover(bool onMap, int x, int y)
    {
        _battleTile = onMap ? new GridCoord(x, y) : null;
        if (_map?.BattleSession != null) ShowBattleFood();
    }

    private void RefreshBattleFood(BattlePlaybackSession session)
    {
        if (_battleUi == null || session.PreparedBattle.Config.Food == null) return;
        var live = session.Combat.Food(BattleSide.Player);
        if (ReferenceEquals(_battleFood?.Food, live))
        {
            if (_battleTile.HasValue) ShowBattleFood(refreshOverlay: false);
            return;
        }
        _battleFood = FoodView.Battle(session.PreparedBattle, live, 0);
        ShowBattleFood();
    }

    private void ShowBattleFood(bool refreshOverlay = true)
    {
        if (_battleFood == null || _battleUi == null) return;
        var session = _map!.BattleSession;
        var focus = _battleTile is { } tile
            ? _battleFood.Sites.Values.FirstOrDefault(b => b.Cells.Contains(tile))?.Id : null;
        var toggle = _battleUi.FoodToggle;
        if (refreshOverlay)
        {
            SummaryButton(toggle, _battleFood.Food.Summary);
            _map.Food.Show(_battleFood, focus, toggle.ButtonPressed);
        }
        MilitaryProductionView? production = null;
        if (focus != null && session != null)
        {
            var frame = session.Combat.Current;
            var b = frame.Buildings.FirstOrDefault(x => x.Side == BattleSide.Player && x.Id == focus);
            if (b is { Alive: true, Output: { } output })
            {
                var blocked = frame.Units.Any(u =>
                    u.Alive && u.Cells.Contains(output.Cell));
                production = new(b.Cycle, b.SpawnCharge, b.SpawnQueue, blocked);
            }
        }
        _battleUi.FoodInfo.Text = _battleFood.Inspect(focus, production: production);
        _battleUi.FoodInfo.Visible = focus != null;
    }
}
