using BackpackClash.Battlefield;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.Map;

/// <summary>Transparent navigation-mask overlay. Data is read directly from G07 masks and cached until it changes.</summary>
public partial class BattlefieldOverlayLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private BattlefieldPreviewSession? _session;
    private BattlefieldOverlayKind _kind = BattlefieldOverlayKind.None;
    private BattleSide _side = BattleSide.Player;
    private int _cacheKey = int.MinValue;

    public void SetData(
        BattlefieldPreviewSession? session,
        BattlefieldOverlaySelection selection,
        bool forceRedraw = false)
    {
        var key = session is null
            ? -1
            : HashCode.Combine(session.MaskStateRevision, (int)selection.Kind, (int)selection.Side);
        if (!forceRedraw && ReferenceEquals(_session, session) && key == _cacheKey)
            return;

        _session = session;
        _kind = selection.Kind;
        _side = selection.Side;
        _cacheKey = key;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null || _kind == BattlefieldOverlayKind.None) return;
        var battlefield = _session.Battlefield;
        var masks = _session.Masks;
        var maxOpening = BattlefieldOverlayMasks.MaxOpeningDistance(masks, _kind, _side);
        for (var y = 0; y < battlefield.Height; y++)
        {
            for (var x = 0; x < battlefield.Width; x++)
            {
                var index = y * battlefield.Width + x;
                var sample = BattlefieldOverlayMasks.Sample(masks, _kind, _side, index);
                if (!sample.Active) continue;
                var color = BattlefieldPalette.OverlayColor(_kind, sample, maxOpening);
                if (color.A <= 0f) continue;
                var points = _grid.DiamondCorners(x, y)
                    .Select(c => new Vector2(c.X, c.Y))
                    .ToArray();
                DrawColoredPolygon(points, color);
            }
        }
    }
}
