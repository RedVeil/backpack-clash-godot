using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.UI;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapController : Node2D
{
    private readonly IsometricGrid _grid = new();
    private MapSession? _session;
    private BattlefieldPreviewSession? _battlefield;
    private BattlePlaybackSession? _battle;
    private BattlefieldBattleDriver? _battleDriver;
    private int? _selectedUnitId;
    private CityBuilderInteraction? _interaction;
    private IsoMapTerrainLayer? _terrain;
    private IsoMapBuildingLayer? _buildings;
    private IsoMapPreviewLayer? _preview;
    private IsoMapOverlayLayer? _overlay;
    private IsoMapBattlefieldTerrainLayer? _battleTerrain;
    private IsoMapBattlefieldBuildingLayer? _battleBuildings;
    private IsoMapNavigationMaskLayer? _battleMask;
    private IsoMapBattlefieldOverlayLayer? _battleOverlay;
    private IsoMapBattleUnitLayer? _battleUnits;
    private IsoMapBattleEffectsLayer? _battleEffects;
    private IsoMapCamera? _camera;
    private Vector2 _lastCameraPosition;
    private Vector2 _lastCameraZoom = Vector2.One;
    private bool _pointerInsideWindow = true;
    private int? _lastHoverX;
    private int? _lastHoverY;
    private bool _pointerWasOverUi;

    [Signal] public delegate void InteractionChangedEventHandler();
    [Signal] public delegate void PreviewChangedEventHandler();
    [Signal] public delegate void TileHoveredEventHandler(bool onMap, int x, int y);
    [Signal] public delegate void BattlefieldPreviewChangedEventHandler();
    [Signal] public delegate void BattlefieldTileHoveredEventHandler(bool onMap, int x, int y);
    [Signal] public delegate void BattlePlaybackChangedEventHandler();

    public IsoMapTerrainLayer Terrain => _terrain!;
    public IsoMapOverlayLayer Overlay => _overlay!;
    public IsoMapNavigationMaskLayer BattleMask => _battleMask!;
    public IsoMapBattlefieldOverlayLayer BattleOverlay => _battleOverlay!;
    public IsoMapCamera Camera => _camera!;
    public CityBuilderInteraction? Interaction => _interaction;
    public BattlefieldPreviewSession? Battlefield => _battlefield;
    public bool IsBattlefieldPreview => _battlefield is not null && _battle is null;
    public bool IsBattlePlayback => _battle is not null;
    public BattlePlaybackSession? BattleSession => _battle;
    public BattlefieldBattleDriver? BattleDriver => _battleDriver;
    public int? SelectedUnitId => _selectedUnitId;
    public bool BattlefieldDestructionEnabled { get; set; }

    public FoodLayers Food { get; private set; } = null!;

    public override void _Ready()
    {
        _terrain = new IsoMapTerrainLayer { Name = "Terrain" };
        _buildings = new IsoMapBuildingLayer { Name = "Buildings", ZIndex = 5 };
        _preview = new IsoMapPreviewLayer { Name = "Preview", ZIndex = 8 };
        _overlay = new IsoMapOverlayLayer { Name = "Overlay", ZIndex = 10 };
        _battleTerrain = new IsoMapBattlefieldTerrainLayer { Name = "BattleTerrain", Visible = false };
        _battleBuildings = new IsoMapBattlefieldBuildingLayer { Name = "BattleBuildings", Visible = false, ZIndex = 5 };
        _battleMask = new IsoMapNavigationMaskLayer { Name = "BattleMask", Visible = false, ZIndex = 9 };
        _battleOverlay = new IsoMapBattlefieldOverlayLayer { Name = "BattleOverlay", Visible = false, ZIndex = 11 };
        _battleUnits = new IsoMapBattleUnitLayer { Name = "BattleUnits", Visible = false, ZIndex = 7 };
        _battleEffects = new IsoMapBattleEffectsLayer { Name = "BattleEffects", Visible = false, ZIndex = 12 };
        _camera = new IsoMapCamera { Name = "IsoCamera" };

        AddChild(_terrain);
        AddChild(_buildings);
        AddChild(_preview);
        AddChild(_overlay);
        AddChild(_battleTerrain);
        AddChild(_battleBuildings);
        AddChild(_battleMask);
        AddChild(_battleOverlay);
        AddChild(_battleUnits);
        AddChild(_battleEffects);
        Food = new(this);
        AddChild(_camera);
        _camera.MakeCurrent();
        _camera.ViewChanged += OnCameraViewChanged;
    }

    public void EnterBattlePlayback(BattlePlaybackSession session, Vector2 viewportSize, ViewportInsets insets)
    {
        _battle = session;
        _battleDriver = new BattlefieldBattleDriver(session);
        _selectedUnitId = null;
        BattlefieldDestructionEnabled = false;
        SetCityLayersVisible(false);
        SetBattleLayersVisible(true);
        _battleUnits!.Visible = true;
        _battleEffects!.Visible = true;
        _battleTerrain!.SetField(session.PreparedBattle.Battlefield);
        _battleMask!.Visible = _battleOverlay!.Visible = !session.IsRunBattle;
        ClearPointerState();
        FrameBattlefieldPreview(viewportSize, insets);
        RefreshBattlePlayback();
        EmitSignal(SignalName.BattlePlaybackChanged);
    }

    public void ExitBattlePlayback()
    {
        _battleUnits!.ClearBattle();
        _battleEffects!.ClearBattle();
        _battle = null;
        _battleDriver = null;
        _selectedUnitId = null;
        _battleUnits!.Visible = false;
        _battleEffects!.Visible = false;
        if (_battlefield is null)
        {
            _battleBuildings!.ClearBattle();
            SetBattleLayersVisible(false);
            SetCityLayersVisible(true);
        }
        else
        {
            _battleBuildings!.SetSession(_battlefield);
            _battleMask!.SetSession(_battlefield);
            _battleOverlay!.SetSession(_battlefield);
        }

        EmitSignal(SignalName.BattlePlaybackChanged);
    }

    public void RestartBattlePlayback(BattlePlaybackSession restarted)
    {
        _battle = restarted;
        _battleDriver = new BattlefieldBattleDriver(restarted);
        _selectedUnitId = null;
        RefreshBattlePlayback();
        EmitSignal(SignalName.BattlePlaybackChanged);
    }

    public void RefreshBattlePlayback()
    {
        if (_battle is null || _battleDriver is null) return;
        var frame = _battle.Combat.Current;
        if (_selectedUnitId is int selected
            && !frame.Units.Any(u => u.Id == selected && u.Alive))
            _selectedUnitId = null;
        _battleDriver.SyncPauseSnap();
        _battleBuildings!.SetBattle(_battle, frame);
        if (!_battle.IsRunBattle)
        {
            _battleMask!.SetNavigationView(new CombatNavigationView(_battle));
            _battleMask.RefreshOverlay();
        }
        _battleUnits!.SetBattle(_battle, _battleDriver.Motion, _selectedUnitId);
        _battleEffects!.SetEvents(_battleDriver.Events, _battle, _battleDriver.PresentationClock);
        EmitSignal(SignalName.BattlePlaybackChanged);
    }

    public void SetSelectedUnit(int? unitId)
    {
        _selectedUnitId = unitId;
        RefreshBattlePlayback();
    }

    public void EnterBattlefieldPreview(BattlefieldPreviewSession session, Vector2 viewportSize, ViewportInsets insets)
    {
        _battlefield = session;
        SetCityLayersVisible(false);
        SetBattleLayersVisible(true);
        _battleTerrain!.SetField(session.Battlefield);
        _battleBuildings!.SetSession(session);
        _battleMask!.SetSession(session);
        _battleOverlay!.SetSession(session);
        ClearPointerState();
        _camera!.FrameBattlefield(session.Width, session.Height, viewportSize, insets);
        SyncCameraCache();
        UpdateHoverFromPointerState();
        EmitSignal(SignalName.BattlefieldPreviewChanged);
    }

    public void ExitBattlefieldPreview()
    {
        ExitBattlePlayback();
        _battlefield = null;
        BattlefieldDestructionEnabled = false;
        SetBattleLayersVisible(false);
        _battleUnits!.Visible = false;
        _battleEffects!.Visible = false;
        SetCityLayersVisible(true);
        ClearPointerState();
        EmitSignal(SignalName.BattlefieldPreviewChanged);
    }

    public void RefreshBattlefieldPreview()
    {
        if (_battlefield is null) return;
        _battleBuildings!.SetSession(_battlefield);
        _battleMask!.SetSession(_battlefield);
        _battleMask.RefreshOverlay();
        EmitSignal(SignalName.BattlefieldPreviewChanged);
    }

    public void FrameBattlefieldPreview(Vector2 viewportSize, ViewportInsets insets)
    {
        if (_battle is not null)
            _camera!.FrameBattlefield(_battle.Width, _battle.Height, viewportSize, insets);
        else if (_battlefield is not null)
            _camera!.FrameBattlefield(_battlefield.Width, _battlefield.Height, viewportSize, insets);
        else return;
        SyncCameraCache();
        UpdateHoverFromPointerState();
    }

    private void SetCityLayersVisible(bool visible)
    {
        _terrain!.Visible = visible;
        _buildings!.Visible = visible;
        _preview!.Visible = visible;
        _overlay!.Visible = visible;
    }

    private void SetBattleLayersVisible(bool visible)
    {
        _battleTerrain!.Visible = visible;
        _battleBuildings!.Visible = visible;
        _battleMask!.Visible = visible;
        _battleOverlay!.Visible = visible;
    }

    public void BindInteraction(CityBuilderInteraction interaction) => _interaction = interaction;

    public void LoadSession(MapSession session, Vector2 viewportSize)
    {
        _session = session;
        _terrain!.SetSession(session);
        _buildings!.SetSession(session, _interaction?.SelectedBuildingId);
        if (_interaction is not null)
            _preview!.Bind(session, _interaction);
        _overlay!.SetSession(session);
        _overlay.SetSuppressSingleTileHover(ShouldSuppressTileHover());
        _overlay.SetSelection(null, null);
        ClearPointerState();
        _camera!.FrameMap(session, viewportSize);
        SyncCameraCache();
        UpdateHoverFromPointerState();
    }

    public void RefreshAfterCommand()
    {
        if (_session is null || _interaction is null) return;
        var before = _session;
        _session = _session.WithRun(_interaction.Run);
        if (TerritoryChanged(before, _session))
            _terrain!.RefreshTerritoryView(_session);
        _buildings!.SetSession(_session, _interaction.SelectedBuildingId);
        _preview!.Bind(_session, _interaction, forceRedraw: true);
        EmitSignal(SignalName.InteractionChanged);
    }

    private static bool TerritoryChanged(MapSession before, MapSession after)
    {
        if (before.Map.Acquired != after.Map.Acquired) return true;
        if (before.Territory.Map?.Terrain != after.Territory.Map?.Terrain) return true;
        return !before.Map.Ownership.AsSpan().SequenceEqual(after.Map.Ownership);
    }

    public void RefreshSelectionOnly()
    {
        if (_session is null || _interaction is null) return;
        _buildings!.SetSession(_session, _interaction.SelectedBuildingId);
        _overlay!.SetSelection(null, null);
    }

    public void ClearPointerState()
    {
        _overlay!.SetHover(null, null);
        _overlay.SetSelection(null, null);
        _battleOverlay!.SetHover(null, null);
        _lastHoverX = _lastHoverY = null;
        _interaction?.SetHover(null, null);
        _preview?.RefreshIfPreviewChanged();
        EmitSignal(SignalName.TileHovered, false, -1, -1);
        EmitSignal(SignalName.BattlefieldTileHovered, false, -1, -1);
        EmitSignal(SignalName.PreviewChanged);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (MapInputGuards.IsMapUiTextInputFocused(GetViewport())) return;
        if (IsBattlePlayback)
        {
            HandleBattlePlaybackInput(@event);
            return;
        }

        if (IsBattlefieldPreview)
        {
            HandleBattlefieldInput(@event);
            return;
        }

        if (_session is null || _interaction is null) return;

        if (@event is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Escape)
            {
                _interaction.CancelModes(keepSelection: false);
                AfterInteractionChange(clearSelection: true);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (key.Keycode == Key.R)
            {
                _interaction.RotatePlacement();
                AfterInteractionChange();
                GetViewport().SetInputAsHandled();
                return;
            }

        }

        if (@event is InputEventMouseMotion motion)
            RefreshHover(motion.Position);

        if (@event is InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.Right && button.Pressed)
            {
                _interaction.CancelModes(keepSelection: false);
                AfterInteractionChange(clearSelection: true);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (button.ButtonIndex == MouseButton.Left && button.Pressed && !ShouldBlockMapInteraction())
            {
                if (TryPickTile(button.Position, out var x, out var y))
                {
                    var shift = button.ShiftPressed;
                    var mode = _interaction.Mode;
                    var executed = _interaction.TryExecuteAt(x, y, keepModeAfterSuccess: shift && mode == CityInteractionMode.PlaceBuilding);
                    if (executed)
                        RefreshAfterCommand();
                    else if (mode == CityInteractionMode.Idle)
                        _overlay!.SetSelection(x, y);
                    AfterInteractionChange();
                }

                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void HandleBattlePlaybackInput(InputEvent @event)
    {
        if (_battle is null) return;

        if (@event is InputEventMouseMotion motion)
            RefreshHover(motion.Position);

        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }
            && !ShouldBlockMapInteraction()
            && TryPickTile(GetViewport().GetMousePosition(), out var x, out var y))
        {
            if (TrySelectUnitAt(x, y))
                GetViewport().SetInputAsHandled();
            else
            {
                SetSelectedUnit(null);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private bool TrySelectUnitAt(int worldX, int worldY)
    {
        if (_battle is null) return false;
        int? matchId = null;
        foreach (var unit in _battle.Combat.Current.Units)
        {
            if (!BattleUnitPosition.OccupiesTile(unit, worldX, worldY)) continue;
            matchId = unit.Id;
        }

        if (matchId is not int id) return false;
        SetSelectedUnit(id);
        return true;
    }

    private void HandleBattlefieldInput(InputEvent @event)
    {
        if (_battlefield is null) return;

        if (@event is InputEventMouseMotion motion)
            RefreshHover(motion.Position);

        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }
            && !ShouldBlockMapInteraction()
            && TryPickTile(GetViewport().GetMousePosition(), out var x, out var y))
        {
            if (BattlefieldDestructionEnabled)
            {
                if (_battlefield.TryRemoveBuildingAt(x, y, out var reason))
                    RefreshBattlefieldPreview();
                else if (reason is not null)
                    GD.Print($"[battlefield-preview] {reason}");
            }

            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        if (_battleDriver is not null && _battle is not null)
        {
            _battleDriver.ProcessFrame(delta);
            RefreshBattlePlayback();
        }

        if (_camera is null) return;
        if (_camera.Position != _lastCameraPosition || _camera.Zoom != _lastCameraZoom)
            SyncCameraCache();

        var overUi = ShouldBlockMapInteraction();
        if (overUi && !_pointerWasOverUi)
            ClearHoverOnly();
        _pointerWasOverUi = overUi;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseExit)
        {
            _pointerInsideWindow = false;
            _camera?.CancelMiddleDrag();
            ClearHoverOnly();
        }
        else if (what == NotificationWMMouseEnter)
            _pointerInsideWindow = true;
        else if (what == NotificationApplicationFocusOut)
        {
            _camera?.CancelMiddleDrag();
            ClearHoverOnly();
        }
    }

    public void RefreshFrame(MapSession session, Vector2 viewportSize)
    {
        if (IsBattlefieldPreview)
        {
            FrameBattlefieldPreview(viewportSize, BattlefieldPreviewUiMargins.FrameInsets);
            return;
        }

        _camera?.FrameMap(session, viewportSize);
        SyncCameraCache();
        UpdateHoverFromPointerState();
    }

    private void OnCameraViewChanged() => UpdateHoverFromPointerState();

    private void UpdateHoverFromPointerState()
    {
        if (ShouldBlockMapInteraction())
        {
            ClearHoverOnly();
            return;
        }

        RefreshHover(GetViewport().GetMousePosition());
    }

    private void RefreshHover(Vector2 screenPos)
    {
        if (ShouldBlockMapInteraction())
        {
            ClearHoverOnly();
            return;
        }

        if (!TryPickTile(screenPos, out var x, out var y))
        {
            ClearHoverOnly();
            return;
        }

        if (_lastHoverX == x && _lastHoverY == y) return;

        _lastHoverX = x;
        _lastHoverY = y;
        if (IsBattlePlayback || IsBattlefieldPreview)
        {
            _battleOverlay!.SetHover(x, y);
            EmitSignal(SignalName.BattlefieldTileHovered, true, x, y);
            return;
        }

        _overlay!.SetSuppressSingleTileHover(ShouldSuppressTileHover());
        _overlay!.SetHover(x, y);
        var previewChanged = _interaction?.SetHover(x, y) ?? false;
        if (previewChanged)
        {
            _preview?.RefreshIfPreviewChanged();
            EmitSignal(SignalName.PreviewChanged);
        }

        EmitSignal(SignalName.TileHovered, true, x, y);
    }

    private void ClearHoverOnly()
    {
        if (_lastHoverX is null && _lastHoverY is null && _interaction?.HoverX is null) return;
        _lastHoverX = _lastHoverY = null;
        if (IsBattlePlayback || IsBattlefieldPreview)
        {
            _battleOverlay!.SetHover(null, null);
            EmitSignal(SignalName.BattlefieldTileHovered, false, -1, -1);
            return;
        }

        _overlay!.SetHover(null, null);
        if (_interaction?.SetHover(null, null) == true)
        {
            _preview?.RefreshIfPreviewChanged();
            EmitSignal(SignalName.PreviewChanged);
        }

        EmitSignal(SignalName.TileHovered, false, -1, -1);
    }

    public void NotifyInteractionChanged() => AfterInteractionChange();

    private bool ShouldSuppressTileHover() =>
        _interaction?.Mode is CityInteractionMode.PlaceBuilding or CityInteractionMode.MoveBuilding;

    private void AfterInteractionChange(bool clearSelection = false)
    {
        _overlay?.SetSuppressSingleTileHover(ShouldSuppressTileHover());
        if (clearSelection)
            _overlay?.SetSelection(null, null);
        if (_session is not null && _interaction is not null)
            _buildings!.SetSession(_session, _interaction.SelectedBuildingId);
        _preview?.RefreshIfPreviewChanged();
        EmitSignal(SignalName.InteractionChanged);
        EmitSignal(SignalName.PreviewChanged);
    }

    private bool ShouldBlockMapInteraction()
    {
        if (!_pointerInsideWindow) return true;
        return MapInputGuards.IsPointerOverMapUi(GetViewport());
    }

    private void SyncCameraCache()
    {
        if (_camera is null) return;
        if (_camera.Zoom != _lastCameraZoom) Food.ZoomChanged();
        var moved = _camera.Position != _lastCameraPosition || _camera.Zoom != _lastCameraZoom;
        _lastCameraPosition = _camera.Position;
        _lastCameraZoom = _camera.Zoom;
        if (moved) UpdateHoverFromPointerState();
    }

    private bool TryPickTile(Vector2 screenPos, out int x, out int y)
    {
        x = y = -1;
        if (_camera is null) return false;
        var world = _camera.GetCanvasTransform().AffineInverse() * screenPos;
        if (_battle is not null)
            return _grid.TryPickTile(world.X, world.Y, _battle.Width, _battle.Height, 0, out x, out y);
        if (_battlefield is not null)
        {
            return _grid.TryPickTile(
                world.X,
                world.Y,
                _battlefield.Width,
                _battlefield.Height,
                neutralWidth: 0,
                out x,
                out y);
        }

        if (_session is null) return false;
        return _grid.TryPickTile(
            world.X,
            world.Y,
            _session.Map.Width,
            _session.Map.Height,
            _session.Map.NeutralWidth,
            out x,
            out y);
    }
}