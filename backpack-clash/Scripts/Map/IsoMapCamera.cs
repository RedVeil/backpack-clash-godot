using Godot;

namespace BackpackClash.Map;

public partial class IsoMapCamera : Camera2D
{
    private readonly IsometricGrid _grid = new();
    private Vector2 _panVelocity;
    private bool _dragging;
    private Vector2 _dragLastScreen;

    [Export] public float PanSpeed { get; set; } = 900f;
    [Export] public float MinZoom { get; set; } = 0.25f;
    [Export] public float MaxZoom { get; set; } = 3f;
    [Export] public float WheelZoomStep { get; set; } = 1.12f;

    public void FrameMap(MapSession session, Vector2 viewportSize)
    {
        _grid.MapWorldBounds(
            session.Map.Width,
            session.Map.Height,
            session.Map.NeutralWidth,
            out var min,
            out var max);
        var worldMin = new Vector2(min.X, min.Y);
        var worldMax = new Vector2(max.X, max.Y);
        var size = worldMax - worldMin;
        var centre = (worldMin + worldMax) * 0.5f;
        var margin = 48f;
        var zoomX = (viewportSize.X - margin * 2f) / Math.Max(size.X, 1f);
        var zoomY = (viewportSize.Y - margin * 2f) / Math.Max(size.Y, 1f);
        var zoom = Mathf.Clamp(Mathf.Min(zoomX, zoomY), MinZoom, MaxZoom);
        Zoom = new Vector2(zoom, zoom);
        Position = centre;
        _panVelocity = Vector2.Zero;
    }

    public void ResetView(MapSession session, Vector2 viewportSize) => FrameMap(session, viewportSize);

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Middle)
            {
                _dragging = mb.Pressed;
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
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        var dir = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up))
            dir.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down))
            dir.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left))
            dir.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right))
            dir.X += 1f;

        if (dir != Vector2.Zero)
        {
            dir = dir.Normalized();
            Position += dir * PanSpeed * (float)delta / Zoom.X;
        }
    }

    private void ApplyWheelZoom(InputEventMouseButton mb)
    {
        var factor = mb.ButtonIndex == MouseButton.WheelUp ? WheelZoomStep : 1f / WheelZoomStep;
        var oldZoom = Zoom.X;
        var newZoom = Mathf.Clamp(oldZoom * factor, MinZoom, MaxZoom);
        if (Mathf.IsEqualApprox(oldZoom, newZoom)) return;

        var mouseScreen = mb.Position;
        var mouseWorld = GetScreenToWorld(mouseScreen);
        var ratio = newZoom / oldZoom;
        Position = mouseWorld - (mouseWorld - Position) * ratio;
        Zoom = new Vector2(newZoom, newZoom);
    }

    private Vector2 GetScreenToWorld(Vector2 screen)
    {
        var canvas = GetCanvasTransform();
        return canvas.AffineInverse() * screen;
    }
}