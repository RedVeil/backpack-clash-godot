using BackpackClash.Map;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Territory;
using Godot;

namespace BackpackClash.UI;

public partial class MapViewerUi : CanvasLayer
{
    private Label _seedLabel = null!;
    private LineEdit _seedInput = null!;
    private Label _startingCount = null!;
    private Label _frontierCount = null!;
    private Label _tileInfo = null!;
    private CheckBox _gridToggle = null!;
    private CheckBox _ownershipToggle = null!;
    private IsoMapController? _map;

    [Signal] public delegate void RegenerateRequestedEventHandler(string seed);
    [Signal] public delegate void ResetCameraRequestedEventHandler();

    public void Bind(IsoMapController mapController) => _map = mapController;

    public override void _Ready()
    {
        var margin = new MarginContainer
        {
            AnchorsPreset = (int)Control.LayoutPreset.FullRect,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_top", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_bottom", 12);
        AddChild(margin);

        var rootHBox = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkBegin,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        margin.AddChild(rootHBox);

        rootHBox.AddChild(BuildDebugPanel());
        rootHBox.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
        rootHBox.AddChild(BuildInspectorPanel());
    }

    public void SetSession(MapSession session)
    {
        _seedLabel.Text = $"Seed: {session.RunSeed}";
        _seedInput.Text = session.RunSeed;
        _startingCount.Text = $"Starting tiles: {session.StartingTileCount}";
        _frontierCount.Text = $"Frontier tiles: {session.FrontierCount}";
        UpdateTileInfo(session, 0, 0, false);
    }

    public void UpdateTileInfo(MapSession? session, int x, int y, bool onMap)
    {
        if (session is null || !onMap)
        {
            _tileInfo.Text = "Hover or click a tile.";
            return;
        }

        var tile = session.TileAt(x, y);
        if (tile is null)
        {
            _tileInfo.Text = $"({x}, {y})\nInvalid";
            return;
        }

        var ownership = DescribeOwnership(session, x, y, tile.Value);
        var purchase = session.IsPurchaseFrontier(x, y) ? "Yes" : "No";
        _tileInfo.Text =
            $"Tile ({x}, {y})\nTerrain: {tile.Value.Terrain}\nOwnership: {ownership}\nFrontier purchase: {purchase}";
    }

    private static string DescribeOwnership(MapSession session, int x, int y, MapTile tile)
    {
        if (tile.State == MapTileStateKind.Neutral) return "Neutral";
        return session.OwnershipCodeAt(x, y) switch
        {
            '1' => "Starting territory",
            '2' => "Acquired territory",
            '0' => "Locked",
            _ => tile.State.ToString(),
        };
    }

    private PanelContainer BuildDebugPanel()
    {
        var panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        panel.AddToGroup("map_ui");
        var v = new VBoxContainer();
        panel.AddChild(v);

        var title = new Label { Text = "Map debug" };
        title.AddThemeFontSizeOverride("font_size", 16);
        v.AddChild(title);

        _seedLabel = new Label();
        v.AddChild(_seedLabel);

        _seedInput = new LineEdit { PlaceholderText = "mulberry32-1:1" };
        _seedInput.MouseFilter = Control.MouseFilterEnum.Stop;
        v.AddChild(_seedInput);

        var buttonRow = new HBoxContainer();
        v.AddChild(buttonRow);
        var genButton = new Button { Text = "Generate map" };
        genButton.Pressed += () =>
        {
            try
            {
                var seed = MapSession.NormalizeSeedInput(_seedInput.Text);
                EmitSignal(SignalName.RegenerateRequested, seed);
            }
            catch (Exception ex)
            {
                _seedLabel.Text = ex.Message;
            }
        };
        buttonRow.AddChild(genButton);

        var randomButton = new Button { Text = "Random seed" };
        randomButton.Pressed += () =>
        {
            var rng = new Random();
            var seed = Mulberry32Rng.FormatSeed((uint)rng.Next(1, 100_000));
            _seedInput.Text = seed;
            EmitSignal(SignalName.RegenerateRequested, seed);
        };
        buttonRow.AddChild(randomButton);

        var resetCam = new Button { Text = "Reset camera" };
        resetCam.Pressed += () => EmitSignal(SignalName.ResetCameraRequested);
        v.AddChild(resetCam);

        _startingCount = new Label();
        v.AddChild(_startingCount);
        _frontierCount = new Label();
        v.AddChild(_frontierCount);

        v.AddChild(new Label { Text = "Terrain legend" });
        foreach (var kind in TerrainKinds.All)
        {
            var row = new HBoxContainer();
            var swatch = new ColorRect
            {
                CustomMinimumSize = new Vector2(18, 18),
                Color = MapPalette.Terrain(kind),
            };
            row.AddChild(swatch);
            row.AddChild(new Label { Text = kind, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
            v.AddChild(row);
        }

        _ownershipToggle = new CheckBox { Text = "Ownership overlays", ButtonPressed = true };
        _ownershipToggle.Toggled += on =>
        {
            if (_map is not null) _map.Terrain.ShowOwnershipOverlay = on;
        };
        v.AddChild(_ownershipToggle);

        return panel;
    }

    private PanelContainer BuildInspectorPanel()
    {
        var panel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(220, 0),
        };
        panel.AddToGroup("map_ui");
        var v = new VBoxContainer();
        panel.AddChild(v);

        var title = new Label { Text = "Tile inspector" };
        title.AddThemeFontSizeOverride("font_size", 16);
        v.AddChild(title);

        _tileInfo = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        v.AddChild(_tileInfo);

        _gridToggle = new CheckBox { Text = "Grid lines" };
        _gridToggle.Toggled += on =>
        {
            if (_map is not null) _map.Overlay.ShowGridLines = on;
        };
        v.AddChild(_gridToggle);

        return panel;
    }
}