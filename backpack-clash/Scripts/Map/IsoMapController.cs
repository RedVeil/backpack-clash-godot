using BackpackClash.UI;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapController : Node2D
{
    private readonly IsometricGrid _grid = new();
    private MapSession? _session;
    private IsoMapTerrainLayer? _terrain;
    private IsoMapOverlayLayer? _overlay;
    private IsoMapCamera? _camera;
    private Vector2 _lastCameraPosition;
    private Vector2 _lastCameraZoom = Vector2.One;
    private bool _pointerInsideWindow = true;

    [Signal] public delegate void TileHoveredEventHandler(bool onMap, int x, int y);
    [Signal] public delegate void TileSelectedEventHandler(int x, int y);

    public IsoMapTerrainLayer Terrain => _terrain!;
    public IsoMapOverlayLayer Overlay => _overlay!;
    public IsoMapCamera Camera => _camera!;

    public override void _Ready()
    {
        _terrain = new IsoMapTerrainLayer { Name = "Terrain" };
        _overlay = new IsoMapOverlayLayer { Name = "Overlay", ZIndex = 10 };
        _camera = new IsoMapCamera { Name = "IsoCamera" };

        AddChild(_terrain);
        AddChild(_overlay);
        AddChild(_camera);
        _camera.MakeCurrent();
        _camera.ViewChanged += OnCameraViewChanged;
    }

    public void LoadSession(MapSession session, Vector2 viewportSize)
    {
        _session = session;
        _terrain!.SetSession(session);
        _overlay!.SetSession(session);
        ClearPointerState();
        _camera!.FrameMap(session, viewportSize);
        SyncCameraCache();
        UpdateHoverFromPointerState();
    }

    public void ClearPointerState()
    {
        _overlay!.SetHover(null, null);
        _overlay.SetSelection(null, null);
        EmitSignal(SignalName.TileHovered, false, -1, -1);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_session is null) return;

        if (@event is InputEventMouseMotion motion)
            RefreshHover(motion.Position);

        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
            && !ShouldBlockMapInteraction())
        {
            if (TryPickTile(GetViewport().GetMousePosition(), out var x, out var y))
            {
                _overlay!.SetSelection(x, y);
                EmitSignal(SignalName.TileSelected, x, y);
            }

            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        if (_camera is null) return;

        if (_camera.Position != _lastCameraPosition || _camera.Zoom != _lastCameraZoom)
            SyncCameraCache();

        UpdateHoverFromPointerState();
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

        _overlay!.SetHover(x, y);
        EmitSignal(SignalName.TileHovered, true, x, y);
    }

    private void ClearHoverOnly()
    {
        _overlay!.SetHover(null, null);
        EmitSignal(SignalName.TileHovered, false, -1, -1);
    }

    private bool ShouldBlockMapInteraction()
    {
        if (!_pointerInsideWindow) return true;
        return MapInputGuards.IsPointerOverMapUi(GetViewport());
    }

    private void SyncCameraCache()
    {
        if (_camera is null) return;
        _lastCameraPosition = _camera.Position;
        _lastCameraZoom = _camera.Zoom;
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