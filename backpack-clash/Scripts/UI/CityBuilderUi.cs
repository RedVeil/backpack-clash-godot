using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Territory;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.UI;

public partial class CityBuilderUi : CanvasLayer
{
    private IsoMapController? _map;
    private CityBuilderInteraction? _interaction;
    private MapSession? _session;

    private Label _goldLabel = null!;
    private Label _roundLabel = null!;
    private Label _freeLandLabel = null!;
    private Label _contextPanel = null!;
    private Label _statusLine = null!;
    private HBoxContainer _shopRow = null!;
    private HBoxContainer _categoryRow = null!;
    private VBoxContainer _upgradeRow = null!;
    private PanelContainer _debugPanel = null!;
    private PanelContainer _legendPanel = null!;
    private LineEdit _seedInput = null!;

    [Signal] public delegate void RegenerateRequestedEventHandler(string seed);
    [Signal] public delegate void ResetCameraRequestedEventHandler();

    public void Bind(IsoMapController map, CityBuilderInteraction interaction)
    {
        _map = map;
        _interaction = interaction;
        map.InteractionChanged += OnInteractionChanged;
    }

    public override void _Ready()
    {
        var root = new Control
        {
            AnchorsPreset = (int)Control.LayoutPreset.FullRect,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(root);

        root.AddChild(BuildTopBar());
        root.AddChild(BuildBottomToolbar());
        root.AddChild(BuildContextPanel());
        root.AddChild(BuildDebugDock());
        root.AddChild(BuildLegendToggle());
    }

    public void SetSession(MapSession session)
    {
        _session = session;
        RefreshHud();
        RebuildShopRow();
        RefreshContext();
    }

    private void OnInteractionChanged()
    {
        if (_session is not null && _interaction is not null)
            _session = _session.WithRun(_interaction.Run);
        RefreshHud();
        RefreshContext();
        _statusLine.Text = DescribeModeStatus();
    }

    private void RefreshHud()
    {
        if (_session is null) return;
        _goldLabel.Text = $"Gold: {(int)_session.Gold}";
        _roundLabel.Text = $"Round: {_session.Round}";
        _freeLandLabel.Text = $"Free land unlocks: {_session.FreeLandUnlocks}";
    }

    private void RefreshContext()
    {
        if (_session is null || _interaction is null)
        {
            _contextPanel.Text = "Select a building or choose an action.";
            return;
        }

        var builder = new System.Text.StringBuilder();
        var selected = _interaction.SelectedBuilding;
        if (selected is not null)
        {
            var def = _session.Config.Buildings[selected.Kind];
            builder.AppendLine(def.Label);
            builder.AppendLine($"Kind: {selected.Kind}");
            builder.AppendLine($"HP: {def.Hp}  Cost paid: {def.Cost}");
            if (!selected.Locked)
                builder.AppendLine($"Move fee: {PlacementRuntime.MoveFee(_session.Config, selected.Kind)} gold");
            var output = BuildingFacing.ResolvedOutput(selected, _session.Config);
            if (output is not null)
                builder.AppendLine($"Military output: ({output.Value.Cell.X}, {output.Value.Cell.Y}) facing {output.Value.Facing}");
            RebuildUpgradeButtons(selected);
        }
        else
        {
            foreach (var child in _upgradeRow.GetChildren())
                child.QueueFree();
        }

        if (selected is null && _interaction.Mode == CityInteractionMode.PlaceBuilding && _interaction.PlacementKind is not null)
        {
            var kind = _interaction.PlacementKind;
            var def = _session.Config.Buildings[kind];
            builder.AppendLine($"Placing {def.Label} ({def.Cost} gold)");
            builder.AppendLine("R: rotate   F: cycle output   Esc / RMB: cancel");
            builder.AppendLine("Shift+click: place repeatedly");
        }
        else if (_interaction.Mode == CityInteractionMode.MoveBuilding)
        {
            builder.AppendLine("Move building — click destination");
            builder.AppendLine("R: rotate   Esc / RMB: cancel");
        }
        else if (_interaction.Mode == CityInteractionMode.BuyLand)
        {
            var quote = _session.LandPrice;
            builder.AppendLine($"Buy land — price {quote.Price} gold");
            builder.AppendLine($"Purchases until increase: {quote.Remaining}");
            builder.AppendLine("Frontier tiles highlighted. Esc / RMB: exit");
        }
        else if (_interaction.Mode == CityInteractionMode.ClearTerrain)
        {
            builder.AppendLine("Clear terrain — click owned clearable tiles");
            builder.AppendLine("Esc / RMB: exit");
        }
        else
        {
            builder.AppendLine("Click a building to inspect it.");
            builder.AppendLine("Choose Economy / Military / Defense to build.");
        }

        if (_interaction.ActiveRejection is not null)
            builder.AppendLine($"\n{_interaction.ActiveRejection}");

        _contextPanel.Text = builder.ToString().TrimEnd();
    }

    private string DescribeModeStatus()
    {
        if (_interaction is null) return "";
        return _interaction.Mode switch
        {
            CityInteractionMode.PlaceBuilding => "Placement mode",
            CityInteractionMode.MoveBuilding => "Move mode",
            CityInteractionMode.BuyLand => "Land purchase mode",
            CityInteractionMode.ClearTerrain => "Terrain clearing mode",
            _ => "",
        };
    }

    private Control BuildTopBar()
    {
        var bar = new PanelContainer
        {
            AnchorsPreset = (int)Control.LayoutPreset.TopWide,
            OffsetBottom = 40,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        bar.AddToGroup("map_ui");
        var h = new HBoxContainer();
        bar.AddChild(h);
        _goldLabel = new Label { Text = "Gold: —" };
        _roundLabel = new Label { Text = "Round: —" };
        _freeLandLabel = new Label { Text = "Free land: —" };
        h.AddChild(_goldLabel);
        h.AddChild(VSep());
        h.AddChild(_roundLabel);
        h.AddChild(VSep());
        h.AddChild(_freeLandLabel);
        h.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        _statusLine = new Label { Text = "" };
        h.AddChild(_statusLine);
        return bar;
    }

    private Control BuildBottomToolbar()
    {
        var dock = new VBoxContainer
        {
            AnchorsPreset = (int)Control.LayoutPreset.BottomWide,
            OffsetTop = -140,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _shopRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _shopRow.MouseFilter = Control.MouseFilterEnum.Stop;
        _shopRow.AddToGroup("map_ui");
        dock.AddChild(_shopRow);

        var categoryPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        categoryPanel.AddToGroup("map_ui");
        _categoryRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        categoryPanel.AddChild(_categoryRow);
        dock.AddChild(categoryPanel);

        foreach (var cat in Enum.GetValues<ShopToolbarCategory>())
        {
            var local = cat;
            var btn = new Button { Text = local.ToString() };
            btn.Pressed += () =>
            {
                _interaction?.SelectCategory(local);
                RebuildShopRow();
                OnInteractionChanged();
            };
            _categoryRow.AddChild(btn);
        }

        return dock;
    }

    private void RebuildUpgradeButtons(PlacedBuilding selected)
    {
        foreach (var child in _upgradeRow.GetChildren())
            child.QueueFree();
        if (_session is null || _interaction is null) return;
        foreach (var upgrade in BuildingUpgrade.UpgradeOptions(_session.Config, selected.Kind))
        {
            var into = upgrade.Into;
            var preview = GameplayCommands.Evaluate(
                _interaction.Run, new UpgradeBuildingCommand(selected.Id, into));
            var btn = new Button
            {
                Text = $"Upgrade: {upgrade.Label} ({upgrade.Cost}g)",
                Disabled = !preview.Legal,
            };
            btn.Pressed += () =>
            {
                if (_interaction!.TryUpgradeSelected(into))
                {
                    _map?.RefreshAfterCommand();
                    OnInteractionChanged();
                    RebuildShopRow();
                }
            };
            _upgradeRow.AddChild(btn);
        }
    }

    private void RebuildShopRow()
    {
        if (_session is null || _interaction is null) return;
        foreach (var child in _shopRow.GetChildren())
            child.QueueFree();

        if (_interaction.SelectedCategory == ShopToolbarCategory.Land)
        {
            AddShopAction("Purchase land", () =>
            {
                _interaction.BeginBuyLand();
                _map?.RefreshAfterCommand();
                OnInteractionChanged();
            });
            AddShopAction("Clear terrain", () =>
            {
                _interaction.BeginClearTerrain();
                _map?.RefreshAfterCommand();
                OnInteractionChanged();
            });
            return;
        }

        foreach (var kind in ShopCategories.KindsInCategory(
                     _session.Config, _session.Run.Shop, _interaction.SelectedCategory))
        {
            var def = _session.Config.Buildings[kind];
            var affordable = _session.Gold >= def.Cost;
            var label = $"{def.Label}\n{def.Cost}g";
            var btn = new Button
            {
                Text = label,
                Disabled = !affordable,
                TooltipText = kind,
            };
            btn.Pressed += () =>
            {
                _interaction.BeginPlace(kind);
                OnInteractionChanged();
            };
            _shopRow.AddChild(btn);
        }
    }

    private void AddShopAction(string text, Action onPressed)
    {
        var btn = new Button { Text = text };
        btn.Pressed += onPressed.Invoke;
        _shopRow.AddChild(btn);
    }

    private Control BuildContextPanel()
    {
        var panel = new PanelContainer
        {
            AnchorsPreset = (int)Control.LayoutPreset.CenterRight,
            OffsetLeft = -280,
            OffsetTop = 48,
            OffsetBottom = -160,
            CustomMinimumSize = new Vector2(260, 0),
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        panel.AddToGroup("map_ui");
        var v = new VBoxContainer();
        panel.AddChild(v);
        _contextPanel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        v.AddChild(_contextPanel);
        _upgradeRow = new VBoxContainer();
        v.AddChild(_upgradeRow);
        v.AddChild(ActionButton("Move", () =>
        {
            if (_interaction?.SelectedBuildingId is not null)
            {
                _interaction.BeginMove(_interaction.SelectedBuildingId);
                OnInteractionChanged();
            }
        }));
        v.AddChild(ActionButton("Cancel selection / mode", () =>
        {
            _interaction?.CancelModes(keepSelection: false);
            _map?.NotifyInteractionChanged();
            OnInteractionChanged();
        }));
        return panel;
    }

    private static Button ActionButton(string text, Action action)
    {
        var btn = new Button { Text = text };
        btn.Pressed += action.Invoke;
        return btn;
    }

    private Control BuildDebugDock()
    {
        var toggle = new Button
        {
            Text = "Debug",
            AnchorsPreset = (int)Control.LayoutPreset.TopLeft,
            OffsetTop = 48,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        toggle.AddToGroup("map_ui");
        _debugPanel = new PanelContainer
        {
            Visible = false,
            AnchorsPreset = (int)Control.LayoutPreset.TopLeft,
            OffsetTop = 80,
            OffsetRight = 300,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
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
        var own = new CheckBox { Text = "Ownership overlays", ButtonPressed = true };
        own.Toggled += on => { if (_map is not null) _map.Terrain.ShowOwnershipOverlay = on; };
        v.AddChild(own);

        toggle.Pressed += () => _debugPanel.Visible = !_debugPanel.Visible;
        var wrap = new Control { AnchorsPreset = (int)Control.LayoutPreset.FullRect, MouseFilter = Control.MouseFilterEnum.Ignore };
        wrap.AddChild(toggle);
        wrap.AddChild(_debugPanel);
        return wrap;
    }

    private Control BuildLegendToggle()
    {
        var toggle = new Button
        {
            Text = "Legend",
            AnchorsPreset = (int)Control.LayoutPreset.BottomLeft,
            OffsetBottom = -8,
            OffsetTop = -36,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        toggle.AddToGroup("map_ui");
        _legendPanel = new PanelContainer
        {
            Visible = false,
            AnchorsPreset = (int)Control.LayoutPreset.BottomLeft,
            OffsetBottom = -150,
            OffsetRight = 220,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _legendPanel.AddToGroup("map_ui");
        var v = new VBoxContainer();
        _legendPanel.AddChild(v);
        foreach (var kind in TerrainKinds.All)
        {
            var row = new HBoxContainer();
            row.AddChild(new ColorRect { CustomMinimumSize = new Vector2(16, 16), Color = MapPalette.Terrain(kind) });
            row.AddChild(new Label { Text = kind });
            v.AddChild(row);
        }
        toggle.Pressed += () => _legendPanel.Visible = !_legendPanel.Visible;
        var wrap = new Control { AnchorsPreset = (int)Control.LayoutPreset.FullRect, MouseFilter = Control.MouseFilterEnum.Ignore };
        wrap.AddChild(toggle);
        wrap.AddChild(_legendPanel);
        return wrap;
    }

    private static VSeparator VSep() => new() { MouseFilter = Control.MouseFilterEnum.Ignore };
}