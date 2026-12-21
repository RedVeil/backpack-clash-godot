using BackpackClash.CityBuilder;
using BackpackClash.UI;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapController : Node2D
{
    private readonly IsometricGrid _grid = new();
    private MapSession? _session;
    private CityBuilderInteraction? _interaction;
    private IsoMapTerrainLayer? _terrain;
    private IsoMapBuildingLayer? _buildings;
    private IsoMapPreviewLayer? _preview;
    private IsoMapOverlayLayer? _overlay;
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

    public IsoMapTerrainLayer Terrain => _terrain!;
    public IsoMapOverlayLayer Overlay => _overlay!;
    public IsoMapCamera Camera => _camera!;
    public CityBuilderInteraction? Interaction => _interaction;

    public override void _Ready()
    {
        _terrain = new IsoMapTerrainLayer { Name = "Terrain" };
        _buildings = new IsoMapBuildingLayer { Name = "Buildings", ZIndex = 5 };
        _preview = new IsoMapPreviewLayer { Name = "Preview", ZIndex = 8 };
        _overlay = new IsoMapOverlayLayer { Name = "Overlay", ZIndex = 10 };
        _camera = new IsoMapCamera { Name = "IsoCamera" };

        AddChild(_terrain);
        AddChild(_buildings);
        AddChild(_preview);
        AddChild(_overlay);
        AddChild(_camera);
        _camera.MakeCurrent();
        _camera.ViewChanged += OnCameraViewChanged;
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
        _lastHoverX = _lastHoverY = null;
        _interaction?.SetHover(null, null);
        _preview?.RefreshIfPreviewChanged();
        EmitSignal(SignalName.TileHovered, false, -1, -1);
        EmitSignal(SignalName.PreviewChanged);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_session is null || _interaction is null) return;
        if (MapInputGuards.IsMapUiTextInputFocused(GetViewport())) return;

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
                if (TryPickTile(GetViewport().GetMousePosition(), out var x, out var y))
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

    public override void _Process(double delta)
    {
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
        _camera?.FrameMap(session, viewportSize);
        SyncCameraCache();
        UpdateHoverFromPointerState();
    }

    public void RestoreCamera(Vector2 position, Vector2 zoom)
    {
        if (_camera is null) return;
        _camera.CancelMiddleDrag();
        _camera.Position = position;
        _camera.Zoom = zoom;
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
        var moved = _camera.Position != _lastCameraPosition || _camera.Zoom != _lastCameraZoom;
        _lastCameraPosition = _camera.Position;
        _lastCameraZoom = _camera.Zoom;
        if (moved) UpdateHoverFromPointerState();
    }

    private bool TryPickTile(Vector2 screenPos, out int x, out int y)
    {
        x = y = -1;
        if (_session is null || _camera is null) return false;
        var world = _camera.GetCanvasTransform().AffineInverse() * screenPos;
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