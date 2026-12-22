using BackpackClash.Battlefield;
using BackpackClash.Map;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.UI;

/// <summary>Collapsible battlefield debug UI: overlays, inspection, destruction toggles.</summary>
public partial class BattlefieldPreviewPanel : PanelContainer
{
    private IsoMapController? _map;
    private BattlefieldPreviewSession? _session;
    private BattleSide _maskSide = BattleSide.Player;
    private OptionButton? _overlaySelect;
    private OptionButton? _sideSelect;
    private Label? _legendLabel;
    private Label? _tileInfo;
    private CheckBox? _destructionToggle;
    private int? _hoverX;
    private int? _hoverY;
    private Label? _diagnostics;
    private BattlePlaybackSession? _battle;
    private int _inspectedRevision;
    private readonly FoodView?[] _food = new FoodView?[2];

    [Signal] public delegate void ExitPreviewRequestedEventHandler();
    [Signal] public delegate void ResetPreviewRequestedEventHandler();
    [Signal] public delegate void StartBattleRequestedEventHandler();

    public void Bind(IsoMapController map)
    {
        _map = map;
        map.BattlefieldTileHovered += OnTileHovered;
    }

    public void SetSession(BattlefieldPreviewSession session)
    {
        _session = session;
        RefreshLegend();
        RefreshTileInfo();
    }

    public void ClearSession()
    {
        _session = null;
        _hoverX = _hoverY = null;
        if (_tileInfo is not null)
            _tileInfo.Text = "";
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        AddToGroup("map_ui");
        CityBuilderUiLayout.ApplyCenterRightPanel(this, 300f, CityBuilderUiLayout.HudHeightPx + 8f, 12f);

        var root = new VBoxContainer();
        AddChild(root);

        var header = new HBoxContainer();
        root.AddChild(header);
        var title = new Label { Text = "Debug preview", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        header.AddChild(title);
        var collapse = new Button { Text = "−" };
        collapse.Pressed += () => Visible = false;
        header.AddChild(collapse);

        var back = new Button { Text = "Back to city builder" };
        back.Pressed += () => EmitSignal(SignalName.ExitPreviewRequested);
        root.AddChild(back);

        var start = new Button { Text = "Start battle" };
        start.Pressed += () => EmitSignal(SignalName.StartBattleRequested);
        root.AddChild(start);

        _overlaySelect = new OptionButton();
        foreach (BattlefieldOverlayKind kind in Enum.GetValues(typeof(BattlefieldOverlayKind)))
            _overlaySelect.AddItem(BattlefieldMaskPalette.OverlayLabel(kind), (int)kind);
        _overlaySelect.ItemSelected += idx => ApplyOverlay((BattlefieldOverlayKind)(int)idx);
        root.AddChild(_overlaySelect);

        _sideSelect = new OptionButton();
        _sideSelect.AddItem("Player", (int)BattleSide.Player);
        _sideSelect.AddItem("Enemy", (int)BattleSide.Enemy);
        _sideSelect.ItemSelected += idx =>
        {
            _maskSide = (BattleSide)(int)idx;
            ApplyOverlay(CurrentOverlay());
            RefreshTileInfo();
        };
        root.AddChild(_sideSelect);

        _legendLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        root.AddChild(_legendLabel);

        _destructionToggle = new CheckBox { Text = "Simulate building destruction (click tiles)" };
        _destructionToggle.Toggled += on =>
        {
            if (_map is not null)
                _map.BattlefieldDestructionEnabled = on;
        };
        root.AddChild(_destructionToggle);

        var resetBtn = new Button { Text = "Reset preview destruction" };
        resetBtn.Pressed += () => EmitSignal(SignalName.ResetPreviewRequested);
        root.AddChild(resetBtn);

        var resetCam = new Button { Text = "Reset camera" };
        resetCam.Pressed += () =>
        {
            if (_map?.Battlefield is not null)
                _map.FrameBattlefieldPreview(GetViewport().GetVisibleRect().Size, BattlefieldPreviewUiMargins.FrameInsets);
        };
        root.AddChild(resetCam);

        var grid = new CheckBox { Text = "Grid lines" };
        grid.Toggled += on =>
        {
            if (_map is not null)
                _map.BattleOverlay.ShowGridLines = on;
        };
        root.AddChild(grid);

        root.AddChild(new Label { Text = "Hovered tile" });
        _tileInfo = new Label
        {
            Name = "TileInfo",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(0, 160),
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        root.AddChild(scroll);
        scroll.AddChild(_tileInfo);

        var diagToggle = new CheckBox { Text = "Simulation diagnostics (collapsed)", ButtonPressed = false };
        root.AddChild(diagToggle);
        _diagnostics = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(0, 120),
        };
        diagToggle.Toggled += on => _diagnostics.Visible = on;
        root.AddChild(_diagnostics);
    }

    public void SetBattlePlayback(BattlePlaybackSession? battle)
    {
        _battle = battle;
        RefreshTileInfo();
        RefreshDiagnostics();
        if (_destructionToggle is not null)
            _destructionToggle.Disabled = battle is not null;
    }

    public void RefreshBattleUi()
    {
        RefreshDiagnostics();
        if (_battle != null && _battle.Combat.LiveNavigationRevision != _inspectedRevision) RefreshTileInfo();
        RefreshUnitInspection();
    }

    private void RefreshDiagnostics()
    {
        if (_diagnostics is null) return;
        if (_battle is null)
        {
            _diagnostics.Text = "";
            return;
        }

        var combat = _battle.Combat;
        var frame = combat.Current;
        var living = frame.Units.Count(u => u.Alive);
        var sand = combat.Diagnostics?.Sand;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Tick {frame.Tick}  t={frame.Time:0.00}s");
        sb.AppendLine($"Living units {living}  peak {combat.Diagnostics?.PeakLivingUnits ?? 0}");
        if (sand is not null)
        {
            sb.AppendLine($"Steps {sand.SuccessfulSteps}  rejected {sand.RejectedIntentions}");
            sb.AppendLine($"Contested {sand.ContestedDestinations}  blockers {sand.StationaryBlockers}");
            sb.AppendLine($"Mask regen {sand.MaskRegenerations}");
            if (sand.OccupancySafeguardActivations > 0)
                sb.AppendLine($"Safeguards {sand.OccupancySafeguardActivations}");
            if (sand.AtomicExecutionFailures > 0)
                sb.AppendLine($"Atomic failures {sand.AtomicExecutionFailures}");
        }

        _diagnostics.Text = sb.ToString().TrimEnd();
    }

    private void RefreshUnitInspection()
    {
        if (_tileInfo is null || _map?.SelectedUnitId is not int id || _battle is null)
            return;
        BattleUnit? selected = null;
        foreach (var unit in _battle.Combat.Current.Units)
        {
            if (unit.Id == id) selected = unit;
        }

        if (selected is not { Alive: true } living) return;
        var decision = _battle.Combat.FindDecision(id);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Unit {living.Id} ({living.Side}) {living.Kind}");
        sb.AppendLine($"HP {(int)living.Hp}/{(int)living.MaxHp}  cell {living.Cell}");
        sb.AppendLine($"Intent {living.Intent}  target {living.Target}");
        if (decision is not null)
        {
            sb.AppendLine($"Behavior {decision.Behavior}  aim {decision.AimKey}");
            sb.AppendLine($"Candidates {decision.Candidates.Length}  lane {decision.LaneMin}-{decision.LaneMax}");
            sb.AppendLine($"HQ eligible {decision.HqAttractionEligible}");
        }

        _tileInfo.Text = sb.ToString().TrimEnd();
    }

    private void OnTileHovered(bool onMap, int x, int y)
    {
        if (!onMap)
            _hoverX = _hoverY = null;
        else
        {
            _hoverX = x;
            _hoverY = y;
        }

        RefreshTileInfo();
    }

    private void RefreshTileInfo()
    {
        _inspectedRevision = _battle?.Combat.LiveNavigationRevision ?? 0;
        if (_tileInfo is null) return;
        if (_session is null || _hoverX is not int hx || _hoverY is not int hy)
        {
            _tileInfo.Text = "";
            return;
        }

        var tile = _session.ProbeTile(hx, hy, _maskSide);
        var text = tile.Format(_maskSide);
        if (tile.BuildingId is { } id && tile.BuildingSide is { } side)
        {
            if (_session.OriginalBattle.Config.Food != null)
            {
                var live = _battle?.Combat.Food(side) ?? _session.Food(side);
                int index = (int)side;
                if (!ReferenceEquals(_food[index]?.Food, live))
                    _food[index] = FoodView.Battle(_session.OriginalBattle, live, index);
                var view = _food[index]!;
                if (view.Sites.ContainsKey(id))
                    text = $"{side} {view.Inspect(id, true)}\n{FoodView.Summary(live.Summary)}\n{text}";
            }
            var layout = _battle == null ? _session.Influence(side) : _battle.Combat.Influence(side);
            if (layout != null)
            {
                if (!layout.Space.Buildings.Any(b => b.Id == id))
                    text = $"{side} {id} destroyed · No active effects";
                else
                {
                    var view = new InfluenceView(layout.Inspect(id, _session.Width, _session.Height));
                    text = $"{side} influence\n{view.Details}\n\n{text}";
                }
            }
        }
        _tileInfo.Text = text;
    }

    private BattlefieldOverlayKind CurrentOverlay() =>
        (BattlefieldOverlayKind)(_overlaySelect?.GetSelectedId() ?? 0);

    private void ApplyOverlay(BattlefieldOverlayKind kind)
    {
        if (_map is null) return;
        _map.BattleMask.Overlay = kind;
        var usesSide = BattlefieldMaskPalette.OverlayUsesSide(kind);
        if (_sideSelect is not null)
            _sideSelect.Visible = usesSide;
        if (usesSide)
            _map.BattleMask.MaskSide = _maskSide;
        _map.BattleMask.RefreshOverlay();
        RefreshLegend();
    }

    private void RefreshLegend()
    {
        if (_legendLabel is null) return;
        var kind = CurrentOverlay();
        if (kind == BattlefieldOverlayKind.None)
        {
            _legendLabel.Text = "Overlay: none";
            return;
        }

        var color = kind switch
        {
            BattlefieldOverlayKind.PhysicalBlocked => BattlefieldMaskPalette.PhysicalBlocked,
            BattlefieldOverlayKind.Enclosed => BattlefieldMaskPalette.Enclosed,
            BattlefieldOverlayKind.GeneralStrategicExclusion => BattlefieldMaskPalette.GeneralStrategicExclusion,
            BattlefieldOverlayKind.GeneralNavigable => BattlefieldMaskPalette.GeneralNavigable,
            BattlefieldOverlayKind.FriendlyBuildingBlocked => BattlefieldMaskPalette.FriendlyBuildingBlocked,
            BattlefieldOverlayKind.DirectionalExclusion => BattlefieldMaskPalette.DirectionalExclusion,
            BattlefieldOverlayKind.AdvancePermitted => BattlefieldMaskPalette.AdvancePermitted,
            BattlefieldOverlayKind.OpeningDistanceUp or BattlefieldOverlayKind.OpeningDistanceDown
                => BattlefieldMaskPalette.OpeningDistance(4, 8),
            _ => Colors.White,
        };
        _legendLabel.Text =
            $"{BattlefieldMaskPalette.OverlayLabel(kind)}{(BattlefieldMaskPalette.OverlayUsesSide(kind) ? $" ({_maskSide})" : "")}\n" +
            $"RGBA {(int)(color.R * 255)},{(int)(color.G * 255)},{(int)(color.B * 255)},{color.A:0.00}";
    }
}

public static class BattlefieldPreviewUiMargins
{
    public const float RightPanel = 320f;
    private const float EdgeMargin = 48f;
    private const float PanelPadding = 16f;
    private const float BattleBottomChrome = 72f;

    public static ViewportInsets FrameInsets { get; } = new(
        EdgeMargin,
        EdgeMargin,
        RightPanel + PanelPadding,
        EdgeMargin);

    public static ViewportInsets BattleFrameInsets { get; } = new(
        EdgeMargin + 52f,
        EdgeMargin,
        RightPanel + PanelPadding,
        EdgeMargin + BattleBottomChrome);
}