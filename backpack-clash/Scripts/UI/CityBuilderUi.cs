using System.Collections.Generic;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Godot;

namespace BackpackClash.UI;

public partial class CityBuilderUi : CanvasLayer
{
    private IsoMapController? _map;
    private CityBuilderInteraction? _interaction;
    private MapSession? _session;

    private Button _fight = null!;
    private Button _deployment = null!;
    private RunState? _deploymentRun;
    private IReadOnlyList<DeploymentWarning> _warnings = [];
    private int _warningIndex;
    private Label _goldLabel = null!;
    private Label _roundLabel = null!;
    private Label _freeLandLabel = null!;
    private Label _statusLine = null!;
    private ScrollContainer _shopScroll = null!;
    private HBoxContainer _shopRow = null!;
    private HBoxContainer _categoryRow = null!;
    private HBoxContainer _upgrades = null!;
    private HBoxContainer _selectionRow = null!;
    private Label? _moveFee;
    private Label _selectionTitle = null!;
    private HBoxContainer _selectionActions = null!;
    private PanelContainer _cursorTooltip = null!;
    private Label _cursorTooltipLabel = null!;
    private PanelContainer _debugPanel = null!;
    private PanelContainer _legendPanel = null!;
    private Control _chromeColumn = null!;
    private Control _debugDock = null!;
    private BattlefieldPreviewPanel? _battlefieldPanel;
    private BattlePlaybackUi? _battleUi;
    private Button? _battlefieldPanelToggle;
    private CheckBox? _mirrorMatchCheck;
    private LineEdit _seedInput = null!;
    private readonly Dictionary<ShopToolbarCategory, Button> _categoryButtons = new();
    private IsoMapController? _subscribedMap;
    private bool _uiBound;

    public event Action? LibraryRequested;
    public event Action? InfluenceDemoRequested;
    private CheckBox _ranges = null!;
    [Signal] public delegate void FightRequestedEventHandler();
    [Signal] public delegate void ContinueRequestedEventHandler();
    [Signal] public delegate void RegenerateRequestedEventHandler(string seed);
    [Signal] public delegate void ResetCameraRequestedEventHandler();
    [Signal] public delegate void BattlefieldPreviewRequestedEventHandler(bool mirrorMatch);
    [Signal] public delegate void ExitBattlefieldPreviewRequestedEventHandler();
    [Signal] public delegate void StartBattleRequestedEventHandler();
    [Signal] public delegate void ExitBattlePlaybackToPreviewEventHandler();
    [Signal] public delegate void ExitBattlePlaybackToCityEventHandler();
    [Signal] public delegate void RestartBattleRequestedEventHandler();
    [Signal] public delegate void BattlePlaybackControlChangedEventHandler();

    public bool IsBound => _uiBound;

    public void RebindInteraction(CityBuilderInteraction interaction) => _interaction = interaction;

    public void Bind(IsoMapController map, CityBuilderInteraction interaction)
    {
        if (_subscribedMap is not null)
        {
            _subscribedMap.BattlefieldTileHovered -= BattleHover;
            _subscribedMap.InteractionChanged -= OnInteractionChanged;
            _subscribedMap.PreviewChanged -= OnPreviewChanged;
        }

        _map = map;
        _interaction = interaction;
        map.BattlefieldTileHovered += BattleHover;
        map.InteractionChanged += OnInteractionChanged;
        map.PreviewChanged += OnPreviewChanged;
        _subscribedMap = map;
        _uiBound = true;
    }

    public override void _Ready()
    {
        var root = new Control
        {
            Name = "UiRoot",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        CityBuilderUiLayout.ApplyFullRect(root);
        AddChild(root);

        _chromeColumn = new VBoxContainer
        {
            Name = "ChromeColumn",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        CityBuilderUiLayout.ApplyFullRect(_chromeColumn);
        root.AddChild(_chromeColumn);
        var column = _chromeColumn;

        column.AddChild(BuildTopBar());
        column.AddChild(new Control
        {
            Name = "MapSpacer",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        column.AddChild(BuildBottomToolbar());

        root.AddChild(BuildDebugDock());
        root.AddChild(BuildBattlefieldPreviewChrome());
        root.AddChild(BuildCursorTooltip());
    }

    public void EnterBattlefieldPreviewMode(Battlefield.BattlefieldPreviewSession session)
    {
        _shown = null;
        _map!.Food.Show(null);
        _hoverCommand = null;
        _chromeColumn.Visible = false;
        _debugDock.Visible = false;
        _cursorTooltip.Visible = false;
        if (_battlefieldPanel is null && _map is not null)
        {
            _battlefieldPanel = new BattlefieldPreviewPanel { Name = "BattlefieldPreviewPanel", Visible = true };
            _battlefieldPanel.Bind(_map);
            _battlefieldPanel.ExitPreviewRequested += () => EmitSignal(SignalName.ExitBattlefieldPreviewRequested);
            _battlefieldPanel.ResetPreviewRequested += OnResetBattlefieldPreviewDestruction;
            _battlefieldPanel.StartBattleRequested += () => EmitSignal(SignalName.StartBattleRequested);
            AddChild(_battlefieldPanel);
        }

        _battlefieldPanel?.SetSession(session);
        if (_battlefieldPanel is not null)
            _battlefieldPanel.Visible = true;
        if (_battlefieldPanelToggle is not null)
            _battlefieldPanelToggle.Visible = true;
        _statusLine.Text = "Battlefield preview — run state unchanged";
    }

    public void ExitBattlefieldPreviewMode()
    {
        _chromeColumn.Visible = true;
        RefreshFood();
        _debugDock.Visible = true;
        _battlefieldPanel?.ClearSession();
        _battlefieldPanel?.SetBattlePlayback(null);
        if (_battlefieldPanel is not null)
            _battlefieldPanel.Visible = false;
        if (_battlefieldPanelToggle is not null)
            _battlefieldPanelToggle.Visible = false;
        if (_battleUi is not null)
            _battleUi.Visible = false;
        _statusLine.Text = "";
        UpdateCursorTooltip(GetViewport().GetMousePosition());
    }

    public void EnterBattlePlaybackMode(Battlefield.BattlePlaybackSession session)
    {
        _shown = null;
        _map!.Food.Show(null);
        _battleFood = null;
        _battleTile = null;
        if (session.IsRunBattle)
        {
            _chromeColumn.Visible = _debugDock.Visible = _cursorTooltip.Visible = false;
            _debugPanel.Visible = _legendPanel.Visible = false;
        }
        else
        {
            EnterBattlefieldPreviewMode(_map!.Battlefield!);
            _battlefieldPanel?.SetBattlePlayback(session);
        }
        if (_battleUi is null)
        {
            _battleUi = new BattlePlaybackUi { Name = "BattlePlaybackUi", Visible = false };
            _battleUi.PauseToggled += OnBattlePauseToggled;
            _battleUi.StepRequested += OnBattleStepRequested;
            _battleUi.SpeedChanged += _ => EmitSignal(SignalName.BattlePlaybackControlChanged);
            _battleUi.RestartRequested += () => EmitSignal(SignalName.RestartBattleRequested);
            _battleUi.ExitToPreviewRequested += () => EmitSignal(SignalName.ExitBattlePlaybackToPreview);
            _battleUi.ExitToCityRequested += () => EmitSignal(SignalName.ExitBattlePlaybackToCity);
            _battleUi.ContinueRequested += () => EmitSignal(SignalName.ContinueRequested);
            _battleUi.FinishRequested += () =>
            {
                _map?.BattleDriver?.FinishBattle();
                _map?.RefreshBattlePlayback();
            };
            AddChild(_battleUi);
            _battleUi.FoodToggle.Toggled += _ => ShowBattleFood();
        }

        _battleUi.FoodToggle.Visible = session.PreparedBattle.Config.Food != null;
        _battleUi.FoodToggle.SetPressedNoSignal(false);
        _battleUi.FoodInfo.Visible = false;
        _battleUi.Visible = true;
        RefreshBattleFood(session);
        _battleUi.Bind(session);
        _battleUi.Refresh(session);
        _statusLine.Text = "Battle playback";
    }

    public void RefreshBattlePlayback(Battlefield.BattlePlaybackSession session)
    {
        RefreshBattleFood(session);
        _battleUi?.Refresh(session);
        if (!session.IsRunBattle) _battlefieldPanel?.RefreshBattleUi();
    }

    public void ExitBattlePlaybackMode(bool returnToPreview)
    {
        _battleFood = null;
        _shown = null;
        _map!.Food.Show(null);
        _battleUi?.Clear();
        if (_battleUi is not null)
            _battleUi.Visible = false;
        _battlefieldPanel?.SetBattlePlayback(null);
        if (returnToPreview)
            _statusLine.Text = "Battlefield preview — run state unchanged";
        else
            ExitBattlefieldPreviewMode();
    }

    private void OnBattlePauseToggled()
    {
        if (_map?.BattleSession is { } session)
        {
            session.Controller.Paused = !session.Controller.Paused;
            _map.BattleDriver?.SyncPauseSnap();
        }
        EmitSignal(SignalName.BattlePlaybackControlChanged);
    }

    private void OnBattleStepRequested()
    {
        if (_map?.BattleSession is { } session && session.Controller.StepOnceWhilePaused())
        {
            _map.BattleDriver?.SyncPauseSnap();
            _map.RefreshBattlePlayback();
        }
        EmitSignal(SignalName.BattlePlaybackControlChanged);
    }

    public void NotifyBattlefieldPreviewRefreshed()
    {
        if (_map?.Battlefield is { } session)
            _battlefieldPanel?.SetSession(session);
    }

    public void SetBattlefieldStatus(string message) => _statusLine.Text = message;

    private void OnResetBattlefieldPreviewDestruction()
    {
        _map?.Battlefield?.ResetPreviewDestruction();
        _map?.RefreshBattlefieldPreview();
        NotifyBattlefieldPreviewRefreshed();
    }

    private Control BuildBattlefieldPreviewChrome()
    {
        _battlefieldPanelToggle = new Button
        {
            Name = "BattlefieldPanelToggle",
            Text = "BF debug",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        CityBuilderUiLayout.ApplyTopRightInset(_battlefieldPanelToggle, CityBuilderUiLayout.HudHeightPx + 4, new Vector2(88, 28));
        _battlefieldPanelToggle.AddToGroup("map_ui");
        _battlefieldPanelToggle.Pressed += () =>
        {
            if (_battlefieldPanel is not null)
                _battlefieldPanel.Visible = !_battlefieldPanel.Visible;
        };
        return _battlefieldPanelToggle;
    }

    public override void _Process(double delta)
    {
        if (_interaction is null || _cursorTooltip is null) return;
        UpdateCursorTooltip(GetViewport().GetMousePosition());
    }

    public void SetSession(MapSession session)
    {
        _shown = null;
        _foodToggle.SetPressedNoSignal(false);
        _hoverCommand = null;
        _session = session;
        _ranges.SetPressedNoSignal(_interaction?.ShowInfluence ?? true);
        RebuildShopRow();
        RefreshSelectionRow();
        RefreshHud();
        RefreshCategoryButtons();
        _statusLine.Text = "";
        UpdateCursorTooltip(GetViewport().GetMousePosition());
    }

    public void SetPreparing(bool preparing)
    {
        _fight.Disabled = preparing;
        _fight.Text = preparing ? "Preparing…" : "Fight";
    }

    public void ClearOnRegenerate()
    {
        _debugPanel.Visible = _legendPanel.Visible = false;
        _seedInput.Text = "";
        if (_mirrorMatchCheck is not null) _mirrorMatchCheck.ButtonPressed = false;
        _statusLine.Text = "";
        _selectionTitle.Text = "";
    }

    private void OnInteractionChanged()
    {
        if (_session is not null && _interaction is not null)
            _session = _session.WithRun(_interaction.Run);
        RebuildShopRow();
        RefreshSelectionRow();
        RefreshHud();
        RefreshCategoryButtons();
        _statusLine.Text = DescribeModeStatus();
    }

    private void OnPreviewChanged()
    {
        RefreshMoveFee();
        RefreshFood();
        UpdateCursorTooltip(GetViewport().GetMousePosition());
    }

    private void RefreshHud()
    {
        if (_session is null) return;
        RefreshFood();
        _goldLabel.Text = $"Gold: {(int)_session.Gold}";
        var run = _session.Run;
        RefreshDeployment(run);
        _roundLabel.Text = $"Round {run.Round}    Wins {run.Wins}/{run.Config.WinsToEnd}    Losses {run.Losses}/{run.Config.LossesToEnd}";
        _freeLandLabel.Text = $"Free land unlocks: {_session.FreeLandUnlocks}";
    }

    private void RefreshDeployment(RunState run)
    {
        if (ReferenceEquals(_deploymentRun, run)) return;
        _deploymentRun = run;
        _warnings = DeploymentPreview.Inspect(run);
        _warningIndex = 0;
        _deployment.Visible = _warnings.Count > 0;
        if (!_deployment.Visible) return;
        var summary = _warnings[0].Risk switch
        {
            DeploymentRisk.Blocked => "Exit blocked",
            DeploymentRisk.Sealed => "No route",
            DeploymentRisk.Detour => "Detour",
            _ => "Shared exit",
        };
        _deployment.Text = $"! {summary}" + (_warnings.Count > 1 ? $" +{_warnings.Count - 1}" : "");
        _deployment.SelfModulate = _warnings[0].Risk == DeploymentRisk.Blocked
            ? new Color("ff9980") : new Color("ffcf80");
        _deployment.TooltipText = string.Join("\n", _warnings.Select(w => WarningText(run, w))) +
            "\nClick to select each affected building.";
    }

    private static string WarningText(RunState run, DeploymentWarning warning)
    {
        var site = run.City.Buildings.First(b => b.Id == warning.BuildingId);
        var position = warning.Exit is { } c ? $" ({c.X}, {c.Y})" : "";
        return $"{run.Config.Buildings[site.Kind].Label}{position} — {warning.Message}";
    }

    private void InspectDeployment()
    {
        if (_interaction == null || _warnings.Count == 0) return;
        var warning = _warnings[_warningIndex];
        _warningIndex = (_warningIndex + 1) % _warnings.Count;
        _interaction.CancelModes();
        _interaction.SelectBuilding(warning.BuildingId);
        _map!.NotifyInteractionChanged();
        _map.Overlay.SetSelection(warning.Exit?.X, warning.Exit?.Y);
        _statusLine.Text = WarningText(_interaction.Run, warning);
    }

    private void RefreshMoveFee()
    {
        if (_moveFee is null) return;
        _moveFee.Text = _interaction?.ActivePreview switch
        {
            { Legal: false } => "Unavailable",
            { GoldDelta: double delta } => $"Fee: {Math.Abs(delta):0}g",
            _ => "Choose a tile",
        };
    }

    private void RefreshSelectionRow()
    {
        _upgrades.Visible = false;
        foreach (var child in _upgrades.GetChildren())
        {
            _upgrades.RemoveChild(child);
            child.QueueFree();
        }
        _moveFee = null;
        _shown = null;
        _hoverCommand = null;
        foreach (var child in _selectionActions.GetChildren())
        {
            _selectionActions.RemoveChild(child);
            child.QueueFree();
        }

        if (_session is null || _interaction is null)
        {
            _selectionRow.Visible = false;
            return;
        }

        var selected = _interaction.SelectedBuilding;
        var moving = _interaction.MoveSourceBuilding;
        if (_interaction.Mode == CityInteractionMode.PlaceBuilding
            || _interaction.Mode == CityInteractionMode.BuyLand
            || _interaction.Mode == CityInteractionMode.ClearTerrain)
        {
            _selectionRow.Visible = false;
            return;
        }

        if (moving is not null)
        {
            _selectionRow.Visible = true;
            var def = _session.Config.Buildings[moving.Kind];
            _selectionTitle.Text = $"Moving {def.Label}";
            _selectionTitle.TooltipText = "";
            _moveFee = InfoChip("");
            RefreshMoveFee();
            _selectionActions.AddChild(_moveFee);
            _selectionActions.AddChild(ActionButton("Cancel", CancelAll));
            return;
        }

        if (selected is null)
        {
            _selectionRow.Visible = false;
            return;
        }

        _selectionRow.Visible = true;
        var buildingDef = _session.Config.Buildings[selected.Kind];
        _selectionTitle.Text = buildingDef.Label;
        _selectionTitle.TooltipText = (ShopBuildingDescriptions.TextFor(selected.Kind, _session.Config)
            + "\n" + _interaction.Influence?.Details).TrimEnd();
        var moveFee = PlacementRuntime.MoveFee(_interaction.Run, selected);
        var moveBtn = ActionButton($"Move ({moveFee}g)", () =>
        {
            _interaction!.BeginMove(selected.Id);
            _map?.NotifyInteractionChanged();
        });
        moveBtn.Disabled = BuildingCatalog.IsHeadquartersKind(selected.Kind);
        if (!moveBtn.Disabled && selected.Locked)
            moveBtn.TooltipText = moveFee == 0
                ? "Clear the blocked exit with a free move."
                : $"Moving or rotating costs {_session.Config.ShopMoveFeeFraction:P0} of " +
                  $"{PlacementRuntime.MoveFeeBasis(_session.Config, selected.Kind)}g, rounded up.\n" +
                  "Keeping the same layout is free.";
        _selectionActions.AddChild(moveBtn);
        AddPriorities(selected);

        if (ShopCatalog.IsUnfinished(_session.Config, selected.Kind))
            _selectionActions.AddChild(InfoChip("Support unavailable"));
        else
            BuildUpgradeChoices(_interaction.Run, selected);

        _selectionActions.AddChild(ActionButton("Cancel", CancelAll));
    }

    private void BuildUpgradeChoices(RunState run, PlacedBuilding selected)
    {
        foreach (var option in BuildingUpgrade.UpgradeOptions(run.Config, selected.Kind))
        {
            if (ShopCatalog.IsUnfinished(run.Config, option.Into)) continue;
            if (_upgrades.GetChildCount() == 0)
            {
                var toggle = new Button { Text = "Upgrades", ToggleMode = true };
                toggle.Toggled += open => _upgrades.Visible = open;
                _selectionActions.AddChild(toggle);
                var guide = new Label
                {
                    Text = "Permanent upgrade\nBase stats\nCurrent → new",
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                guide.AddThemeFontSizeOverride("font_size", 14);
                guide.AddThemeColorOverride("font_color", new Color("ffce83"));
                guide.AddThemeConstantOverride("outline_size", 5);
                _upgrades.AddChild(guide);
            }

            var command = new UpgradeBuildingCommand(selected.Id, option.Into);
            var preview = GameplayCommands.Evaluate(run, command);
            var changes = ShopBuildingDescriptions.Compare(run.Config, selected.Kind, option.Into);
            var button = new Button
            {
                Name = $"Upgrade_{option.Into}",
                Text = $"{option.Label}  ·  {option.Cost}g" + (preview.Legal ? "" :
                    preview.Code == "insufficient-gold" ? $"  ·  Need {option.Cost - run.City.Gold}g more" : "  ·  Unavailable")
                    + "\n" + changes,
                Disabled = !preview.Legal,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = ((preview.Message ?? "") + "\n" + ShopBuildingDescriptions.TextFor(option.Into, run.Config)).Trim(),
            };
            StyleShopButton(button);
            button.AddThemeFontSizeOverride("font_size", 14);
            button.AddThemeColorOverride("font_disabled_color", new Color("bfc6ce"));
            PreviewOnHover(button, command);
            button.Pressed += () =>
            {
                if (_interaction!.TryUpgradeSelected(option.Into))
                    _map?.RefreshAfterCommand();
            };
            _upgrades.AddChild(button);
        }
    }

    private void CancelAll()
    {
        _interaction?.CancelModes(keepSelection: false);
        _map?.NotifyInteractionChanged();
    }

    private void RefreshCategoryButtons()
    {
        if (_interaction is null) return;
        foreach (var (cat, btn) in _categoryButtons)
        {
            btn.ButtonPressed = _interaction.IsCategoryExpanded(cat);
        }
    }

    private string DescribeModeStatus()
    {
        if (_interaction is null) return "";
        return _interaction.Mode switch
        {
            CityInteractionMode.PlaceBuilding => "Placement — R: rotate",
            CityInteractionMode.MoveBuilding => "Move — R: rotate",
            CityInteractionMode.BuyLand => "Purchase land",
            CityInteractionMode.ClearTerrain => "Clear terrain",
            _ => "",
        };
    }

    private Control BuildTopBar()
    {
        var bar = new PanelContainer
        {
            Name = "HudBar",
            MouseFilter = Control.MouseFilterEnum.Stop,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, CityBuilderUiLayout.HudHeightPx),
        };
        bar.AddThemeConstantOverride("margin_left", 12);
        bar.AddThemeConstantOverride("margin_right", 12);
        bar.AddThemeConstantOverride("margin_top",  6);
        bar.AddThemeConstantOverride("margin_bottom", 6);
        bar.AddToGroup("map_ui");
        var h = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        bar.AddChild(h);
        _goldLabel = new Label { Text = "Gold: —" };
        _roundLabel = new Label { Text = "Round: —" };
        _freeLandLabel = new Label { Text = "Free land: —" };
        h.AddChild(_goldLabel);
        h.AddChild(VSep());
        h.AddChild(_roundLabel);
        h.AddChild(VSep());
        h.AddChild(_freeLandLabel);
        _foodToggle = new Button { Name = "FoodToggle", ToggleMode = true };
        _foodToggle.AddToGroup("map_ui");
        _foodToggle.Toggled += _ => RefreshFood();
        h.AddChild(_foodToggle);
        h.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        _statusLine = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Right, AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 10,
        };
        h.AddChild(_statusLine);
        return bar;
    }

    private Control BuildBottomToolbar()
    {
        var dock = new VBoxContainer
        {
            Name = "BottomDock",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
        };

        var legendRow = new HBoxContainer
        {
            Name = "LegendRow",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, CityBuilderUiLayout.LegendRowHeightPx),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        var legendStack = new VBoxContainer { Name = "LegendStack", MouseFilter = Control.MouseFilterEnum.Ignore };
        var legendToggle = new Button
        {
            Name = "LegendToggle",
            Text = "Legend",
            CustomMinimumSize = new Vector2(80, 28),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        legendToggle.AddToGroup("map_ui");
        legendStack.AddChild(legendToggle);
        _legendPanel = new PanelContainer
        {
            Name = "LegendPanel",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(220, 160),
        };
        _legendPanel.AddToGroup("map_ui");
        var legendVBox = new VBoxContainer();
        _legendPanel.AddChild(legendVBox);
        TerrainVisuals.AddLegend(legendVBox);

        legendToggle.Pressed += () => _legendPanel.Visible = !_legendPanel.Visible;
        legendStack.AddChild(_legendPanel);
        legendRow.AddChild(legendStack);
        _foodInfo = new Label
        {
            Name = "FoodInfo", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _foodInfo.AddThemeFontSizeOverride("font_size", 14);
        _foodInfo.AddThemeColorOverride("font_outline_color", new Color("10222b"));
        _foodInfo.AddThemeConstantOverride("outline_size", 5);
        legendRow.AddChild(_foodInfo);
        _shortage = new Label { Name = "FoodWarning", MouseFilter = Control.MouseFilterEnum.Stop };
        _shortage.AddToGroup("map_ui");
        _shortage.AddThemeColorOverride("font_color", new Color("ffbf73"));
        _shortage.AddThemeConstantOverride("outline_size", 5);
        legendRow.AddChild(_shortage);
        _deployment = new Button { Name = "DeploymentWarning", Visible = false };
        _deployment.AddToGroup("map_ui");
        _deployment.Pressed += InspectDeployment;
        legendRow.AddChild(_deployment);
        _fight = new Button
        {
            Name = "Fight", Text = "Fight", CustomMinimumSize = new Vector2(158, 48),
            SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
            TooltipText = "Commit this city and fight. Clear blocked exits first. Draws count as losses.",
        };
        _fight.AddToGroup("map_ui");
        _fight.AddThemeFontSizeOverride("font_size", 22);
        foreach (var (state, color) in new[] { ("normal", "ac4029"), ("hover", "d1532d"),
                     ("pressed", "792b20"), ("disabled", "4f4f52") })
        {
            var style = new StyleBoxFlat { BgColor = new Color(color) };
            style.SetCornerRadiusAll(7);
            _fight.AddThemeStyleboxOverride(state, style);
        }
        _fight.Pressed += () => EmitSignal(SignalName.FightRequested);
        legendRow.AddChild(_fight);
        dock.AddChild(legendRow);

        _selectionRow = new HBoxContainer
        {
            Name = "SelectionActionRow",
            Alignment = BoxContainer.AlignmentMode.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _selectionRow.AddThemeConstantOverride("separation", 8);
        _selectionRow.AddToGroup("map_ui");
        _selectionTitle = new Label { Text = "", MouseFilter = Control.MouseFilterEnum.Pass };
        _selectionRow.AddChild(_selectionTitle);
        _selectionActions = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _selectionActions.AddThemeConstantOverride("separation", 6);
        _selectionRow.AddChild(_selectionActions);
        _upgrades = new HBoxContainer
        {
            Name = "UpgradeChoices", Visible = false, MouseFilter = Control.MouseFilterEnum.Stop,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        _upgrades.AddThemeConstantOverride("separation", 8);
        _upgrades.AddToGroup("map_ui");
        dock.AddChild(_upgrades);
        dock.AddChild(_selectionRow);

        _shopScroll = new ScrollContainer
        {
            Name = "ShopScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _shopScroll.AddToGroup("map_ui");
        _shopRow = new HBoxContainer
        {
            Name = "ShopRow",
            Alignment = BoxContainer.AlignmentMode.Begin,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        _shopRow.AddThemeConstantOverride("separation", 8);
        _shopRow.MouseFilter = Control.MouseFilterEnum.Stop;
        _shopScroll.AddChild(_shopRow);
        dock.AddChild(_shopScroll);

        var categoryPanel = new PanelContainer
        {
            Name = "CategoryPanel",
            MouseFilter = Control.MouseFilterEnum.Stop,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
            CustomMinimumSize = new Vector2(0, CityBuilderUiLayout.CategoryBarHeightPx),
        };
        categoryPanel.AddThemeConstantOverride("margin_left", 8);
        categoryPanel.AddThemeConstantOverride("margin_right", 8);
        categoryPanel.AddThemeConstantOverride("margin_top", 4);
        categoryPanel.AddThemeConstantOverride("margin_bottom", 6);
        categoryPanel.AddToGroup("map_ui");
        _categoryRow = new HBoxContainer
        {
            Name = "CategoryRow",
            Alignment = BoxContainer.AlignmentMode.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _categoryRow.AddThemeConstantOverride("separation", 6);
        categoryPanel.AddChild(_categoryRow);
        dock.AddChild(categoryPanel);

        foreach (var cat in Enum.GetValues<ShopToolbarCategory>())
        {
            var local = cat;
            var btn = new Button
            {
                Text = local.ToString(),
                ToggleMode = true,
            };
            btn.Pressed += () =>
            {
                _interaction?.ToggleCategory(local);
                _map?.NotifyInteractionChanged();
            };
            _categoryButtons[local] = btn;
            _categoryRow.AddChild(btn);
        }

        return dock;
    }

    private void RebuildShopRow()
    {
        if (_session is null || _interaction is null) return;
        foreach (var child in _shopRow.GetChildren())
        {
            _shopRow.RemoveChild(child);
            child.QueueFree();
        }

        var expanded = _interaction.ExpandedCategory;
        _shopScroll.Visible = expanded is not null;
        if (expanded is null) return;

        if (expanded == ShopToolbarCategory.Land)
        {
            AddLandShopButton("Purchase land", CityInteractionMode.BuyLand, _interaction.ToggleBuyLand);
            AddLandShopButton("Clear terrain", CityInteractionMode.ClearTerrain, _interaction.ToggleClearTerrain);
            return;
        }

        foreach (var kind in ShopCategories.KindsInCategory(_session.Config, _session.Run.Shop, expanded.Value))
        {
            var def = _session.Config.Buildings[kind];
            var affordable = _session.Gold >= def.Cost;
            var tint = BuildingVisuals.IconColor(kind, _session.Config);
            var active = _interaction.IsActiveShopKind(kind);
            var btn = CreateShopBuildingButton(kind, def, tint, affordable, active);
            var localKind = kind;
            btn.Pressed += () =>
            {
                _interaction!.TogglePlace(localKind);
                _map?.NotifyInteractionChanged();
            };
            _shopRow.AddChild(btn);
        }
    }

    private static void StyleShopButton(Button button)
    {
        foreach (var (state, background, accent) in new[]
        {
            ("normal", "1c2935", "52758a"), ("hover", "283e51", "ffd37b"),
            ("pressed", "284448", "83e5c1"), ("disabled", "292d34", "535964")
        })
        {
            var style = new StyleBoxFlat
            {
                BgColor = new Color(background), BorderColor = new Color(accent), BorderWidthTop = 3,
                ContentMarginTop = 6, ContentMarginBottom = 6
            };
            style.SetCornerRadiusAll(5);
            button.AddThemeStyleboxOverride(state, style);
        }
    }

    private Button CreateShopBuildingButton(
        string kind,
        BuildingDefinition def,
        Color tint,
        bool affordable,
        bool active)
    {
        var config = _session!.Config;
        var btn = new Button
        {
            Name = $"Shop_{kind}",
            Text = "",
            Disabled = !affordable,
            ToggleMode = true,
            ButtonPressed = active,
            CustomMinimumSize = new Vector2(
                CityBuilderUiLayout.ShopButtonMinWidth,
                CityBuilderUiLayout.ShopButtonMinHeight),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };

        StyleShopButton(btn);
        var pad = (int)CityBuilderUiLayout.ShopCardPaddingPx;
        var margins = new MarginContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        margins.AddThemeConstantOverride("margin_left", pad);
        margins.AddThemeConstantOverride("margin_right", pad);
        margins.AddThemeConstantOverride("margin_top", pad);
        margins.AddThemeConstantOverride("margin_bottom", pad);

        var card = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        card.AddThemeConstantOverride("separation", 4);

        var top = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = CityBuilderUiLayout.ShopCardTopStretchRatio,
            CustomMinimumSize = new Vector2(0, CityBuilderUiLayout.ShopCardTopSectionHeightPx),
        };
        top.AddThemeConstantOverride("separation", 4);

        var preview = new ShopFootprintPreview
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1f,
            CustomMinimumSize = new Vector2(CityBuilderUiLayout.ShopPreviewSize, 0),
        };
        preview.SetBuilding(kind, config, tint);
        top.AddChild(preview);

        var titleColumn = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1f,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        titleColumn.AddThemeConstantOverride("separation", 2);
        titleColumn.AddChild(CreateShopTitleLabel(def.Label));
        titleColumn.AddChild(CreateShopPriceLabel(def.Cost, affordable));
        top.AddChild(titleColumn);

        card.AddChild(top);

        var description = new Label
        {
            Name = "DescriptionSlot",
            Text = ShopBuildingDescriptions.Summary(kind),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ClipText = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = CityBuilderUiLayout.ShopCardBottomStretchRatio,
            CustomMinimumSize = new Vector2(0, CityBuilderUiLayout.ShopCardDescriptionHeightPx),
        };
        description.AddThemeFontSizeOverride("font_size", 13);
        description.AddThemeColorOverride("font_color", new Color(0.82f, 0.82f, 0.78f));
        btn.TooltipText = ShopBuildingDescriptions.TextFor(kind, config) + (def.IsMilitary
            ? "\nShortages, scars and blocked exits can delay deployment." : "");
        card.AddChild(description);

        margins.AddChild(card);
        btn.AddChild(margins);
        CityBuilderUiLayout.ApplyFullRect(margins);
        return btn;
    }

    private static Label CreateShopTitleLabel(string text)
    {
        var label = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Left,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
        };
        label.AddThemeFontSizeOverride("font_size", 15);
        label.AddThemeColorOverride("font_color", Colors.White);
        return label;
    }

    private static Label CreateShopPriceLabel(double cost, bool affordable)
    {
        var label = new Label
        {
            Text = $"{cost}g",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Left,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        label.AddThemeFontSizeOverride("font_size", 13);
        label.AddThemeColorOverride("font_color", affordable ? new Color("f5c739") : new Color("ff9880"));
        return label;
    }

    private void AddLandShopButton(string text, CityInteractionMode mode, Action toggle)
    {
        var active = _interaction!.IsActiveLandTool(mode);
        var btn = new Button
        {
            Text = text,
            ToggleMode = true,
            ButtonPressed = active,
            CustomMinimumSize = new Vector2(140, CityBuilderUiLayout.ShopButtonMinHeight),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        btn.Pressed += () =>
        {
            toggle();
            _map?.NotifyInteractionChanged();
        };
        _shopRow.AddChild(btn);
    }

    private Control BuildCursorTooltip()
    {
        _cursorTooltip = new PanelContainer
        {
            Name = "CursorTooltip",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cursorTooltip.AddThemeConstantOverride("margin_left", 8);
        _cursorTooltip.AddThemeConstantOverride("margin_right", 8);
        _cursorTooltip.AddThemeConstantOverride("margin_top", 4);
        _cursorTooltip.AddThemeConstantOverride("margin_bottom", 4);
        _cursorTooltipLabel = new Label { Text = "" };
        _cursorTooltip.AddChild(_cursorTooltipLabel);
        return _cursorTooltip;
    }

    private void UpdateCursorTooltip(Vector2 viewportPos)
    {
        if (_interaction is null || _cursorTooltip is null)
            return;

        if (!_chromeColumn.Visible || MapInputGuards.IsPointerOverMapUi(GetViewport()))
        {
            _cursorTooltip.Visible = false;
            return;
        }

        var text = _interaction.CursorTooltipText();
        if (string.IsNullOrWhiteSpace(text))
        {
            _cursorTooltip.Visible = false;
            return;
        }

        _cursorTooltipLabel.Text = text;
        _cursorTooltip.Visible = true;
        var size = _cursorTooltip.GetCombinedMinimumSize();
        var viewport = GetViewport().GetVisibleRect().Size;
        var offset = new Vector2(16, 20);
        var pos = viewportPos + offset;
        if (pos.X + size.X > viewport.X - 8f) pos.X = viewportPos.X - size.X - 12f;
        if (pos.Y + size.Y > viewport.Y - 8f) pos.Y = viewportPos.Y - size.Y - 12f;
        _cursorTooltip.Position = pos;
    }

    private Control BuildDebugDock()
    {
        var toggle = new Button
        {
            Name = "DebugToggle",
            Text = "Debug",
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        CityBuilderUiLayout.ApplyTopLeftInset(toggle, CityBuilderUiLayout.HudHeightPx + 4, new Vector2(72, 28));
        toggle.AddToGroup("map_ui");
        _debugPanel = new PanelContainer
        {
            Name = "DebugPanel",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        CityBuilderUiLayout.ApplyTopLeftInset(_debugPanel, CityBuilderUiLayout.HudHeightPx + 36, new Vector2(300, 260));
        _debugPanel.AddToGroup("map_ui");
        var v = new VBoxContainer();
        _debugPanel.AddChild(v);
        _seedInput = new LineEdit { PlaceholderText = "mulberry32-1:1" };
        _seedInput.MouseFilter = Control.MouseFilterEnum.Stop;
        v.AddChild(_seedInput);
        var gen = new Button { Text = "Generate map" };
        gen.Pressed += () =>
        {
            try
            {
                var seed = MapSession.NormalizeSeedInput(_seedInput.Text);
                EmitSignal(SignalName.RegenerateRequested, seed);
            }
            catch (Exception ex)
            {
                _statusLine.Text = ex.Message;
            }
        };
        v.AddChild(gen);
        var random = new Button { Text = "Random seed" };
        random.Pressed += () =>
        {
            var seed = Mulberry32Rng.FormatSeed((uint)new Random().Next(1, 100_000));
            _seedInput.Text = seed;
            EmitSignal(SignalName.RegenerateRequested, seed);
        };
        v.AddChild(random);
        var reset = new Button { Text = "Reset camera" };
        reset.Pressed += () => EmitSignal(SignalName.ResetCameraRequested);
        v.AddChild(reset);
        var grid = new CheckBox { Text = "Grid lines" };
        grid.Toggled += on => { if (_map is not null) _map.Overlay.ShowGridLines = on; };
        v.AddChild(grid);
        var own = new CheckBox { Text = "Ownership borders", ButtonPressed = true };
        own.Toggled += on => { if (_map is not null) _map.Terrain.ShowOwnershipOverlay = on; };
        v.AddChild(own);

        _ranges = new CheckBox { Text = "Show influence ranges", ButtonPressed = true };
        _ranges.Toggled += on =>
        {
            _interaction?.SetInfluenceVisible(on);
            _map?.NotifyInteractionChanged();
        };
        v.AddChild(_ranges);
        v.AddChild(ActionButton("Synergy demo (temporary)", () => InfluenceDemoRequested?.Invoke()));

        _mirrorMatchCheck = new CheckBox { Text = "Mirror match (same city both sides)" };
        v.AddChild(_mirrorMatchCheck);
        var preview = new Button { Text = "Preview battlefield" };
        preview.Pressed += () =>
        {
            var mirror = _mirrorMatchCheck?.ButtonPressed ?? false;
            EmitSignal(SignalName.BattlefieldPreviewRequested, mirror);
        };
        v.AddChild(preview);
        v.AddChild(ActionButton("Opponent Library", () =>
        {
            _debugPanel.Hide();
            LibraryRequested?.Invoke();
        }));

        toggle.Pressed += () => _debugPanel.Visible = !_debugPanel.Visible;
        var wrap = new Control
        {
            Name = "DebugDock",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        CityBuilderUiLayout.ApplyFullRect(wrap);
        wrap.AddChild(toggle);
        wrap.AddChild(_debugPanel);
        _debugDock = wrap;
        return wrap;
    }

    private static Label InfoChip(string text) => new() { Text = text };

    private static Button ActionButton(string text, Action action)
    {
        var btn = new Button { Text = text };
        btn.Pressed += action.Invoke;
        return btn;
    }

    private static VSeparator VSep() => new() { MouseFilter = Control.MouseFilterEnum.Ignore };
}