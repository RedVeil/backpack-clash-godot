using BackpackClash.UI;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapCamera : Camera2D
{
    private readonly IsometricGrid _grid = new();
    private bool _dragging;
    private Vector2 _dragLastScreen;

    [Export] public float PanSpeed { get; set; } = 900f;
    [Export] public float MinZoom { get; set; } = 0.25f;
    [Export] public float MaxZoom { get; set; } = 3f;
    [Export] public float WheelZoomStep { get; set; } = 1.12f;

    [Signal] public delegate void ViewChangedEventHandler();

    public void FrameMap(MapSession session, Vector2 viewportSize) =>
        FrameExtent(session.Map.Width, session.Map.Height, session.Map.NeutralWidth, viewportSize, ViewportInsets.Uniform(48f));

    public void FrameBattlefield(int width, int height, Vector2 viewportSize, ViewportInsets insets) =>
        FrameExtent(width, height, neutralWidth: 0, viewportSize, insets);

    public void ResetView(MapSession session, Vector2 viewportSize) => FrameMap(session, viewportSize);

    public void FrameExtent(
        int cityWidth,
        int mapHeight,
        int neutralWidth,
        Vector2 viewportSize,
        ViewportInsets insets)
    {
        _grid.MapWorldBounds(cityWidth, mapHeight, neutralWidth, out var min, out var max);
        var worldMin = new System.Numerics.Vector2(min.X, min.Y);
        var worldMax = new System.Numerics.Vector2(max.X, max.Y);
        var viewport = new System.Numerics.Vector2(viewportSize.X, viewportSize.Y);
        var (position, zoom) = IsoCameraMath.FrameFitToBounds(
            worldMin,
            worldMax,
            viewport,
            insets,
            MinZoom,
            MaxZoom);
        Zoom = new Vector2(zoom, zoom);
        Position = new Vector2(position.X, position.Y);
        CancelMiddleDrag();
        EmitSignal(SignalName.ViewChanged);
    }

    public void CancelMiddleDrag() => _dragging = false;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (MapInputGuards.IsPointerOverMapUi(GetViewport())) return;

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Middle && mb.Pressed)
            {
                _dragging = true;
                _dragLastScreen = mb.Position;
                GetViewport().SetInputAsHandled();
            }
            else if (mb.Pressed && (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
            {
                ApplyWheelZoom(mb);
                GetViewport().SetInputAsHandled();
            }
        }
        else if (@event is InputEventMouseMotion motion && _dragging)
        {
            var delta = (motion.Position - _dragLastScreen) / Zoom;
            Position -= delta;
            _dragLastScreen = motion.Position;
            EmitSignal(SignalName.ViewChanged);
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: false })
            CancelMiddleDrag();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut || what == NotificationWMMouseExit)
            CancelMiddleDrag();
    }

    public override void _Process(double delta)
    {
        if (_dragging && !Input.IsMouseButtonPressed(MouseButton.Middle))
            CancelMiddleDrag();

        if (MapInputGuards.IsMapUiTextInputFocused(GetViewport())) return;

        var dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up))
            dir.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down))
            dir.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left))
            dir.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right))
            dir.X += 1f;

        if (dir == Vector2.Zero) return;
        dir = dir.Normalized();
        Position += dir * PanSpeed * (float)delta / Zoom.X;
        EmitSignal(SignalName.ViewChanged);
    }

    private void ApplyWheelZoom(InputEventMouseButton mb)
    {
        var factor = mb.ButtonIndex == MouseButton.WheelUp ? WheelZoomStep : 1f / WheelZoomStep;
        var oldZoom = Zoom.X;
        var newZoom = Mathf.Clamp(oldZoom * factor, MinZoom, MaxZoom);
        if (Mathf.IsEqualApprox(oldZoom, newZoom)) return;

        var mouseWorld = GetScreenToWorld(mb.Position);
        var anchor = new System.Numerics.Vector2(mouseWorld.X, mouseWorld.Y);
        var cam = new System.Numerics.Vector2(Position.X, Position.Y);
        var adjusted = IsoCameraMath.CursorAnchoredCameraPosition(cam, anchor, oldZoom, newZoom);
        Position = new Vector2(adjusted.X, adjusted.Y);
        Zoom = new Vector2(newZoom, newZoom);
        EmitSignal(SignalName.ViewChanged);
    }

    private Vector2 GetScreenToWorld(Vector2 screen)
    {
        var canvas = GetCanvasTransform();
        return canvas.AffineInverse() * screen;
    }
}