using Godot;

namespace BackpackClash.Map;

public partial class IsoMapController : Node2D
{
    private readonly IsometricGrid _grid = new();
    private MapSession? _session;
    private IsoMapTerrainLayer? _terrain;
    private IsoMapOverlayLayer? _overlay;
    private IsoMapCamera? _camera;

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
    }

    public void LoadSession(MapSession session, Vector2 viewportSize)
    {
        _session = session;
        _terrain!.SetSession(session);
        _overlay!.SetSession(session);
        _camera!.FrameMap(session, viewportSize);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (_session is null) return;
        if (IsPointerOverUi()) return;

        if (@event is InputEventMouseMotion motion)
            UpdateHover(motion.Position);

        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            if (TryPickTile(GetViewport().GetMousePosition(), out var x, out var y))
            {
                _overlay!.SetSelection(x, y);
                EmitSignal(SignalName.TileSelected, x, y);
            }

            GetViewport().SetInputAsHandled();
        }
    }

    public void RefreshFrame(MapSession session, Vector2 viewportSize) =>
        _camera?.FrameMap(session, viewportSize);

    private void UpdateHover(Vector2 screenPos)
    {
        if (!TryPickTile(screenPos, out var x, out var y))
        {
            _overlay!.SetHover(null, null);
            EmitSignal(SignalName.TileHovered, false, -1, -1);
            return;
        }

        _overlay!.SetHover(x, y);
        EmitSignal(SignalName.TileHovered, true, x, y);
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

    private bool IsPointerOverUi()
    {
        var control = GetViewport().GuiGetHoveredControl();
        while (control is not null)
        {
            if (control.IsInGroup("map_ui")) return true;
            control = control.GetParent() as Control;
        }

        return false;
    }
}