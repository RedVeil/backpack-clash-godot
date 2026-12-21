using BackpackClash.Battlefield;
using BackpackClash.Simulation.Sides;
using BackpackClash.UI;
using Godot;

namespace BackpackClash.Map;

/// <summary>Isometric presentation of a prepared G07 battlefield with mask overlay and preview destruction.</summary>
public partial class BattlefieldPreviewController : Node2D
{
    private readonly IsometricGrid _grid = new();
    private readonly BattlefieldOverlaySelection _overlay = new();
    private BattlefieldTerrainLayer? _terrain;
    private BattlefieldBuildingLayer? _buildings;
    private BattlefieldOverlayLayer? _overlayLayer;
    private BattlefieldCursorLayer? _cursor;
    private IsoMapCamera? _camera;
    private BattlefieldPreviewSession? _session;
    private bool _destroyMode;
    private bool _pointerInsideWindow = true;
    private bool _pointerWasOverUi;
    private int? _lastHoverX;
    private int? _lastHoverY;
    private Vector2 _lastCameraPosition;
    private Vector2 _lastCameraZoom = Vector2.One;

    [Signal] public delegate void TileHoveredEventHandler(bool onMap, int x, int y);
    [Signal] public delegate void OverlayChangedEventHandler();
    [Signal] public delegate void BuildingsChangedEventHandler();

    public BattlefieldPreviewSession? Session => _session;
    public BattlefieldOverlaySelection Overlay => _overlay;
    public bool DestroyMode => _destroyMode;
    public IsoMapCamera Camera => _camera!;
    public BattlefieldTerrainLayer Terrain => _terrain!;
    public BattlefieldBuildingLayer Buildings => _buildings!;
    public BattlefieldOverlayLayer OverlayLayer => _overlayLayer!;
    public BattlefieldCursorLayer Cursor => _cursor!;

    public override void _Ready()
    {
        _terrain = new BattlefieldTerrainLayer { Name = "BattlefieldTerrain" };
        _buildings = new BattlefieldBuildingLayer { Name = "BattlefieldBuildings", ZIndex = 5 };
        _overlayLayer = new BattlefieldOverlayLayer { Name = "BattlefieldOverlay", ZIndex = 6 };
        _cursor = new BattlefieldCursorLayer { Name = "BattlefieldCursor", ZIndex = 10 };
        _camera = new IsoMapCamera { Name = "BattlefieldCamera" };

        AddChild(_terrain);
        AddChild(_buildings);
        AddChild(_overlayLayer);
        AddChild(_cursor);
        AddChild(_camera);
        _camera.ViewChanged += OnCameraViewChanged;
    }

    public void LoadPreview(BattlefieldPreviewSession session, Vector2 viewportSize)
    {
        _session = session;
        _overlay.SetKind(BattlefieldOverlayKind.None);
        _overlay.SetSide(BattleSide.Player);
        _destroyMode = false;
        _terrain!.SetBattlefield(session.Battlefield);
        _buildings!.SetSession(session);
        _overlayLayer!.SetData(session, _overlay, forceRedraw: true);
        _cursor!.SetHover(null, null);
        ClearPointerState();
        _camera!.MakeCurrent();
        RefreshFrame(viewportSize);
        SyncCameraCache();
        UpdateHoverFromPointerState();
        EmitSignal(SignalName.OverlayChanged);
        EmitSignal(SignalName.BuildingsChanged);
    }

    public void RefreshFrame(Vector2 viewportSize)
    {
        if (_session is null) return;
        var battlefield = _session.Battlefield;
        _grid.MapWorldBounds(battlefield.Width, battlefield.Height, 0, out var min, out var max);
        _camera!.FrameWorldBounds(
            new Vector2(min.X, min.Y),
            new Vector2(max.X, max.Y),
            viewportSize,
            new Vector2(
                BattlefieldPreviewUiLayout.CameraMarginLeftPx,
                BattlefieldPreviewUiLayout.CameraMarginTopPx),
            new Vector2(
                BattlefieldPreviewUiLayout.CameraMarginRightPx,
                BattlefieldPreviewUiLayout.CameraMarginBottomPx));
        SyncCameraCache();
        UpdateHoverFromPointerState();
    }

    public void SetOverlayKind(BattlefieldOverlayKind kind)
    {
        if (!_overlay.SetKind(kind)) return;
        RefreshOverlay();
        EmitSignal(SignalName.OverlayChanged);
    }

    public void SetOverlaySide(BattleSide side)
    {
        if (!_overlay.SetSide(side)) return;
        RefreshOverlay();
        EmitSignal(SignalName.OverlayChanged);
    }

    public void SetDestroyMode(bool enabled) => _destroyMode = enabled;

    public bool RemoveBuildingAt(int worldX, int worldY)
    {
        if (_session is null || !_session.TryRemoveBuildingAt(worldX, worldY))
            return false;
        _buildings!.SetSession(_session);
        _overlayLayer!.SetData(_session, _overlay);
        EmitSignal(SignalName.BuildingsChanged);
        UpdateHoverFromPointerState();
        return true;
    }

    public bool ResetBuildings()
    {
        if (_session is null || !_session.ResetBuildings()) return false;
        _buildings!.SetSession(_session);
        _overlayLayer!.SetData(_session, _overlay);
        EmitSignal(SignalName.BuildingsChanged);
        UpdateHoverFromPointerState();
        return true;
    }

    public BattlefieldTileInspection? InspectTile(int worldX, int worldY) =>
        _session is null ? null : BattlefieldTileInspector.Inspect(_session, worldX, worldY, _overlay.Side);

    public string DescribeTile(int worldX, int worldY) =>
        _session is null
            ? "No battlefield loaded."
            : BattlefieldTileInspector.Describe(_session, worldX, worldY, _overlay.Side);

    public bool TryPickTileAtScreen(Vector2 screenPos, out int x, out int y)
    {
        x = y = -1;
        if (_session is null || _camera is null) return false;
        var world = _camera.GetCanvasTransform().AffineInverse() * screenPos;
        return _grid.TryPickTile(
            world.X,
            world.Y,
            _session.Battlefield.Width,
            _session.Battlefield.Height,
            0,
            out x,
            out y);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_session is null) return;
        if (MapInputGuards.IsMapUiTextInputFocused(GetViewport())) return;

        if (@event is InputEventMouseMotion motion)
            RefreshHover(motion.Position);

        if (@event is InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.Left && button.Pressed && !ShouldBlockMapInteraction())
            {
                if (_destroyMode && TryPickTileAtScreen(GetViewport().GetMousePosition(), out var x, out var y))
                    RemoveBuildingAt(x, y);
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

    public void ClearPointerState()
    {
        _lastHoverX = _lastHoverY = null;
        _cursor?.SetHover(null, null);
        EmitSignal(SignalName.TileHovered, false, -1, -1);
    }

    private void OnCameraViewChanged() => UpdateHoverFromPointerState();

    private void RefreshOverlay()
    {
        if (_session is null) return;
        _overlayLayer!.SetData(_session, _overlay);
    }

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

        if (!TryPickTileAtScreen(screenPos, out var x, out var y))
        {
            ClearHoverOnly();
            return;
        }

        if (_lastHoverX == x && _lastHoverY == y) return;
        _lastHoverX = x;
        _lastHoverY = y;
        _cursor!.SetHover(x, y);
        EmitSignal(SignalName.TileHovered, true, x, y);
    }

    private void ClearHoverOnly()
    {
        if (_lastHoverX is null && _lastHoverY is null) return;
        _lastHoverX = _lastHoverY = null;
        _cursor!.SetHover(null, null);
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
        var moved = _camera.Position != _lastCameraPosition || _camera.Zoom != _lastCameraZoom;
        _lastCameraPosition = _camera.Position;
        _lastCameraZoom = _camera.Zoom;
        if (moved) UpdateHoverFromPointerState();
    }
}
