using BackpackClash.Battlefield;
using BackpackClash.Map;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.UI;

/// <summary>Compact collapsible debug UI for the G07a battlefield preview.</summary>
public partial class BattlefieldPreviewUi : CanvasLayer
{
    private BattlefieldPreviewController? _controller;
    private BattlefieldPreviewSession? _session;
    private readonly BattlefieldOverlaySelection _overlay = new();

    private Control _root = null!;
    private PanelContainer _hud = null!;
    private Button _backButton = null!;
    private Button _resetCameraButton = null!;
    private Button _debugToggle = null!;
    private PanelContainer _debugPanel = null!;
    private OptionButton _overlaySelector = null!;
    private OptionButton _sideSelector = null!;
    private Label _legendTitle = null!;
    private HBoxContainer _legendSwatches = null!;
    private Label _tileInspector = null!;
    private CheckBox _destroyToggle = null!;
    private Label _destroyHint = null!;
    private Button _resetBuildingsButton = null!;
    private Label _statusLabel = null!;
    private bool _hoverOnMap;
    private int? _hoverX;
    private int? _hoverY;
    private BattlefieldPreviewController? _subscribedController;

    [Signal] public delegate void ExitRequestedEventHandler();
    [Signal] public delegate void ResetCameraRequestedEventHandler();

    public bool IsDebugPanelVisible => _debugPanel?.Visible ?? false;
    public BattlefieldOverlayKind SelectedOverlay => _overlay.Kind;
    public BattleSide SelectedSide => _overlay.Side;

    public override void _Ready()
    {
        _root = new Control { Name = "UiRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        BattlefieldPreviewUiLayout.ApplyFullRect(_root);
        AddChild(_root);

        _root.AddChild(BuildHud());
        _root.AddChild(BuildDebugDock());
    }

    public void Bind(BattlefieldPreviewController controller)
    {
        if (_subscribedController is not null)
        {
            _subscribedController.TileHovered -= OnTileHovered;
            _subscribedController.OverlayChanged -= OnOverlayChanged;
            _subscribedController.BuildingsChanged -= OnBuildingsChanged;
        }

        _controller = controller;
        _subscribedController = controller;
        controller.TileHovered += OnTileHovered;
        controller.OverlayChanged += OnOverlayChanged;
        controller.BuildingsChanged += OnBuildingsChanged;
        SyncFromController();
    }

    public void ShowForSession(BattlefieldPreviewSession session)
    {
        _session = session;
        _hoverOnMap = false;
        _hoverX = _hoverY = null;
        _debugPanel.Visible = false;
        _destroyToggle.ButtonPressed = false;
        _destroyHint.Visible = false;
        _overlaySelector.Selected = (int)BattlefieldOverlayKind.None;
        _sideSelector.Selected = (int)BattleSide.Player;
        _overlay.SetKind(BattlefieldOverlayKind.None);
        _overlay.SetSide(BattleSide.Player);
        _tileInspector.Text = "Hover a battlefield tile.";
        SyncFromSelection();
        UpdateStatus();
    }

    public void SetDebugPanelVisible(bool visible) => _debugPanel.Visible = visible;

    public void SelectOverlay(BattlefieldOverlayKind kind)
    {
        if (_controller is not null)
            _controller.SetOverlayKind(kind);
        else
        {
            _overlay.SetKind(kind);
            SyncFromSelection();
        }
    }

    public void SelectSide(BattleSide side)
    {
        if (_controller is not null)
            _controller.SetOverlaySide(side);
        else
        {
            _overlay.SetSide(side);
            SyncFromSelection();
        }
    }

    public void SetDestroyBuildings(bool enabled)
    {
        _destroyToggle.ButtonPressed = enabled;
        _controller?.SetDestroyMode(enabled);
        _destroyHint.Visible = enabled;
    }

    private Control BuildHud()
    {
        _hud = new PanelContainer
        {
            Name = "BattlefieldHud",
            MouseFilter = Control.MouseFilterEnum.Stop,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, BattlefieldPreviewUiLayout.HudHeightPx),
        };
        BattlefieldPreviewUiLayout.ApplyTopWide(_hud, BattlefieldPreviewUiLayout.HudHeightPx);
        _hud.AddThemeConstantOverride("margin_left", 12);
        _hud.AddThemeConstantOverride("margin_right", 12);
        _hud.AddThemeConstantOverride("margin_top", 6);
        _hud.AddThemeConstantOverride("margin_bottom", 6);
        _hud.AddToGroup("map_ui");

        var row = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Begin,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        row.AddThemeConstantOverride("separation", 8);
        _hud.AddChild(row);

        _backButton = new Button
        {
            Name = "BackButton",
            Text = "Back to City Builder",
            CustomMinimumSize = new Vector2(164, 30),
        };
        _backButton.Pressed += () => EmitSignal(SignalName.ExitRequested);
        row.AddChild(_backButton);

        _resetCameraButton = new Button
        {
            Name = "ResetCameraButton",
            Text = "Reset camera",
            CustomMinimumSize = new Vector2(108, 30),
        };
        _resetCameraButton.Pressed += () => EmitSignal(SignalName.ResetCameraRequested);
        row.AddChild(_resetCameraButton);

        row.AddChild(new VSeparator());
        var title = new Label
        {
            Text = "Battlefield Preview — read only (preview destruction is temporary)",
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.AddChild(title);
        row.AddChild(new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        return _hud;
    }

    private Control BuildDebugDock()
    {
        var wrap = new Control
        {
            Name = "BattlefieldDebugDock",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        BattlefieldPreviewUiLayout.ApplyFullRect(wrap);

        _debugToggle = new Button
        {
            Name = "BattlefieldDebugToggle",
            Text = "Battlefield Debug",
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        BattlefieldPreviewUiLayout.ApplyTopLeftInset(
            _debugToggle,
            BattlefieldPreviewUiLayout.DebugToggleTopPx,
            new Vector2(
                BattlefieldPreviewUiLayout.DebugToggleWidthPx,
                BattlefieldPreviewUiLayout.DebugToggleHeightPx));
        _debugToggle.AddToGroup("map_ui");
        wrap.AddChild(_debugToggle);

        _debugPanel = new PanelContainer
        {
            Name = "BattlefieldDebugPanel",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        BattlefieldPreviewUiLayout.ApplyTopLeftInset(
            _debugPanel,
            BattlefieldPreviewUiLayout.DebugPanelTopPx,
            new Vector2(
                BattlefieldPreviewUiLayout.DebugPanelWidthPx,
                BattlefieldPreviewUiLayout.DebugPanelHeightPx));
        _debugPanel.AddToGroup("map_ui");
        wrap.AddChild(_debugPanel);

        var margin = new MarginContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        margin.AddThemeConstantOverride("margin_left", 8);
        margin.AddThemeConstantOverride("margin_right", 8);
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        _debugPanel.AddChild(margin);

        var scroll = new ScrollContainer
        {
            Name = "BattlefieldDebugScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        margin.AddChild(scroll);

        var content = new VBoxContainer
        {
            Name = "BattlefieldDebugContent",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        content.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(content);

        var navTitle = new Label { Text = "Navigation masks" };
        navTitle.AddThemeFontSizeOverride("font_size", 15);
        content.AddChild(navTitle);

        _overlaySelector = new OptionButton
        {
            Name = "OverlaySelector",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 28),
        };
        foreach (var kind in BattlefieldOverlayMasks.AllKinds)
            _overlaySelector.AddItem(BattlefieldOverlayMasks.Label(kind));
        _overlaySelector.ItemSelected += index =>
        {
            var kind = BattlefieldOverlayMasks.AllKinds[(int)index];
            if (_controller is not null)
                _controller.SetOverlayKind(kind);
            else
            {
                _overlay.SetKind(kind);
                SyncFromSelection();
            }
        };
        content.AddChild(_overlaySelector);

        var sideRow = new HBoxContainer();
        sideRow.AddThemeConstantOverride("separation", 6);
        sideRow.AddChild(new Label { Text = "Side:" });
        _sideSelector = new OptionButton
        {
            Name = "OverlaySideSelector",
            CustomMinimumSize = new Vector2(120, 28),
        };
        _sideSelector.AddItem("Player");
        _sideSelector.AddItem("Enemy");
        _sideSelector.ItemSelected += index =>
        {
            var side = (BattleSide)(int)index;
            if (_controller is not null)
                _controller.SetOverlaySide(side);
            else
            {
                _overlay.SetSide(side);
                SyncFromSelection();
            }
        };
        sideRow.AddChild(_sideSelector);
        content.AddChild(sideRow);

        var legendPanel = new PanelContainer
        {
            Name = "OverlayLegendPanel",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        var legendBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        legendBox.AddThemeConstantOverride("separation", 4);
        legendPanel.AddChild(legendBox);
        _legendTitle = new Label
        {
            Name = "OverlayLegendText",
            Text = "No navigation overlay.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _legendTitle.AddThemeFontSizeOverride("font_size", 11);
        legendBox.AddChild(_legendTitle);
        _legendSwatches = new HBoxContainer
        {
            Name = "OverlayLegendSwatches",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _legendSwatches.AddThemeConstantOverride("separation", 4);
        legendBox.AddChild(_legendSwatches);
        content.AddChild(legendPanel);

        content.AddChild(new HSeparator());

        var inspectTitle = new Label { Text = "Tile inspection" };
        inspectTitle.AddThemeFontSizeOverride("font_size", 15);
        content.AddChild(inspectTitle);
        _tileInspector = new Label
        {
            Name = "TileInspector",
            Text = "Hover a battlefield tile.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 150),
        };
        _tileInspector.AddThemeFontSizeOverride("font_size", 11);
        content.AddChild(_tileInspector);

        content.AddChild(new HSeparator());

        _destroyToggle = new CheckBox
        {
            Name = "DestroyBuildingsToggle",
            Text = "Destroy buildings (preview only)",
            CustomMinimumSize = new Vector2(0, 28),
        };
        _destroyToggle.Toggled += OnDestroyToggled;
        content.AddChild(_destroyToggle);

        _destroyHint = new Label
        {
            Name = "DestroyHint",
            Text = "Click a non-HQ building on the map to remove it. Masks regenerate immediately.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Visible = false,
        };
        _destroyHint.AddThemeFontSizeOverride("font_size", 11);
        content.AddChild(_destroyHint);

        _resetBuildingsButton = new Button
        {
            Name = "ResetBuildingsButton",
            Text = "Reset buildings",
            CustomMinimumSize = new Vector2(140, 28),
        };
        _resetBuildingsButton.Pressed += () => _controller?.ResetBuildings();
        content.AddChild(_resetBuildingsButton);

        _statusLabel = new Label
        {
            Name = "PreviewStatus",
            Text = "",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 11);
        content.AddChild(_statusLabel);

        _debugToggle.Pressed += () => _debugPanel.Visible = !_debugPanel.Visible;
        return wrap;
    }

    private void OnDestroyToggled(bool enabled)
    {
        _controller?.SetDestroyMode(enabled);
        _destroyHint.Visible = enabled;
    }

    private void OnTileHovered(bool onMap, int x, int y)
    {
        _hoverOnMap = onMap;
        _hoverX = onMap ? x : null;
        _hoverY = onMap ? y : null;
        UpdateTileInspector();
    }

    private void OnOverlayChanged() => SyncFromController();

    private void OnBuildingsChanged()
    {
        _session = _controller?.Session ?? _session;
        UpdateStatus();
        UpdateLegend();
        UpdateTileInspector();
    }

    private void SyncFromController()
    {
        if (_controller is not null)
        {
            _overlay.SetKind(_controller.Overlay.Kind);
            _overlay.SetSide(_controller.Overlay.Side);
            _session = _controller.Session ?? _session;
            if (_destroyToggle is not null)
                _destroyToggle.SetPressedNoSignal(_controller.DestroyMode);
        }

        if (_overlaySelector is not null)
            _overlaySelector.Selected = (int)_overlay.Kind;
        if (_sideSelector is not null)
        {
            _sideSelector.Selected = (int)_overlay.Side;
            _sideSelector.Disabled = !_overlay.SideSpecific;
        }
        SyncFromSelection();
    }

    private void SyncFromSelection()
    {
        if (_overlaySelector is not null)
            _overlaySelector.Selected = (int)_overlay.Kind;
        if (_sideSelector is not null)
        {
            _sideSelector.Selected = (int)_overlay.Side;
            _sideSelector.Disabled = !_overlay.SideSpecific;
        }
        UpdateLegend();
        UpdateTileInspector();
    }

    private void UpdateLegend()
    {
        if (_legendTitle is null || _legendSwatches is null) return;
        foreach (var child in _legendSwatches.GetChildren())
            child.QueueFree();

        if (_session is null)
        {
            _legendTitle.Text = "Load a prepared battlefield to inspect masks.";
            return;
        }

        _legendTitle.Text = _overlay.LegendText(_session);
        if (_overlay.Kind == BattlefieldOverlayKind.None) return;

        if (_overlay.Kind is BattlefieldOverlayKind.OpeningDistanceUp or BattlefieldOverlayKind.OpeningDistanceDown)
        {
            var max = Math.Max((short)1, _overlay.MaxOpeningDistance(_session));
            AddSwatch(BattlefieldPalette.OpeningColor(1, max), "1");
            AddSwatch(BattlefieldPalette.OpeningColor((short)Math.Max(1, max / 2), max), (max / 2).ToString());
            AddSwatch(BattlefieldPalette.OpeningColor(max, max), max.ToString());
            return;
        }

        var color = BattlefieldPalette.OverlayColor(
            _overlay.Kind,
            new BattlefieldOverlaySample(true),
            0);
        AddSwatch(color, "visible");
    }

    private void AddSwatch(Color color, string label)
    {
        var swatch = new ColorRect
        {
            CustomMinimumSize = new Vector2(18, 12),
            Color = color,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _legendSwatches.AddChild(swatch);
        var text = new Label { Text = label, MouseFilter = Control.MouseFilterEnum.Ignore };
        text.AddThemeFontSizeOverride("font_size", 10);
        _legendSwatches.AddChild(text);
    }

    private void UpdateTileInspector()
    {
        if (_tileInspector is null) return;
        if (!_hoverOnMap || _hoverX is not int x || _hoverY is not int y || _controller is null)
        {
            _tileInspector.Text = "Hover a battlefield tile.";
            return;
        }

        _tileInspector.Text = _controller.DescribeTile(x, y);
    }

    private void UpdateStatus()
    {
        if (_statusLabel is null) return;
        if (_session is null)
        {
            _statusLabel.Text = "";
            return;
        }

        var removed = _session.HasRemovals ? $" · removed {_session.RemovedBuildingIndexes.Count}" : "";
        _statusLabel.Text =
            $"Battlefield {_session.Battlefield.Width}×{_session.Battlefield.Height} · alive buildings {_session.AliveBuildingCount} · mask rev {_session.MaskRevision}{removed}";
    }

    private static VSeparator VSep() => new() { MouseFilter = Control.MouseFilterEnum.Ignore };
}
