using BackpackClash.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Sides;
using Godot;

namespace BackpackClash.Map;

public partial class IsoMapNavigationMaskLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private IBattlefieldNavigationView? _nav;
    private BattlefieldOverlayKind _overlay = BattlefieldOverlayKind.None;
    private BattleSide _maskSide = BattleSide.Player;
    private int _maskRevision = -1;
    private readonly List<(int X, int Y, int Sort)> _drawOrder = [];

    public BattlefieldOverlayKind Overlay
    {
        get => _overlay;
        set
        {
            if (_overlay == value) return;
            _overlay = value;
            QueueRedraw();
        }
    }

    public BattleSide MaskSide
    {
        get => _maskSide;
        set
        {
            if (_maskSide == value) return;
            _maskSide = value;
            QueueRedraw();
        }
    }

    public void SetNavigationView(IBattlefieldNavigationView view)
    {
        if (!ReferenceEquals(_nav, view) || _drawOrder.Count == 0)
        {
            _drawOrder.Clear();
            for (var y = 0; y < view.Height; y++)
            {
                for (var x = 0; x < view.Width; x++)
                    _drawOrder.Add((x, y, _grid.DepthSortKey(x, y)));
            }

            _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        }

        _nav = view;
        var revision = view.MaskRevision;
        if (_maskRevision != revision || _overlay != BattlefieldOverlayKind.None)
        {
            _maskRevision = revision;
            QueueRedraw();
        }
    }

    public void SetSession(BattlefieldPreviewSession session) =>
        SetNavigationView(new PreviewNavigationView(session));

    public void RefreshOverlay()
    {
        if (_nav is not null)
            _maskRevision = _nav.MaskRevision;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_nav is null || _overlay == BattlefieldOverlayKind.None) return;
        var masks = _nav.Masks;
        short openingMax = 0;
        if (_overlay is BattlefieldOverlayKind.OpeningDistanceUp or BattlefieldOverlayKind.OpeningDistanceDown)
        {
            var layer = masks.Sides[(int)_maskSide];
            var arr = _overlay == BattlefieldOverlayKind.OpeningDistanceUp
                ? layer.OpeningDistanceUp
                : layer.OpeningDistanceDown;
            foreach (var value in arr)
            {
                if (value == NavigationConstants.NoOpeningDistance) continue;
                if (value > openingMax) openingMax = value;
            }
        }

        foreach (var (x, y, _) in _drawOrder)
        {
            var index = y * masks.Width + x;
            var color = ColorForCell(masks, index, openingMax);
            if (color.A <= 0f) continue;
            DrawColoredPolygon(_grid.DiamondCorners(x, y).Select(c => new Vector2(c.X, c.Y)).ToArray(), color);
        }
    }

    private Color ColorForCell(NavigationMaskLayers masks, int index, short openingMax) => _overlay switch
    {
        BattlefieldOverlayKind.PhysicalBlocked when masks.PhysicalBlocked[index] != 0
            => BattlefieldMaskPalette.PhysicalBlocked,
        BattlefieldOverlayKind.Enclosed when masks.Enclosed[index] != 0
            => BattlefieldMaskPalette.Enclosed,
        BattlefieldOverlayKind.GeneralStrategicExclusion when masks.GeneralStrategicExclusion[index] != 0
            => BattlefieldMaskPalette.GeneralStrategicExclusion,
        BattlefieldOverlayKind.GeneralNavigable when masks.GeneralNavigable[index] != 0
            => BattlefieldMaskPalette.GeneralNavigable,
        BattlefieldOverlayKind.FriendlyBuildingBlocked
            when masks.Sides[(int)_maskSide].FriendlyBuildingBlocked[index] != 0
            => BattlefieldMaskPalette.FriendlyBuildingBlocked,
        BattlefieldOverlayKind.DirectionalExclusion
            when masks.Sides[(int)_maskSide].DirectionalExclusion[index] != 0
            => BattlefieldMaskPalette.DirectionalExclusion,
        BattlefieldOverlayKind.AdvancePermitted
            when masks.Sides[(int)_maskSide].AdvancePermitted[index] != 0
            => BattlefieldMaskPalette.AdvancePermitted,
        BattlefieldOverlayKind.OpeningDistanceUp => BattlefieldMaskPalette.OpeningDistance(
            masks.Sides[(int)_maskSide].OpeningDistanceUp[index], openingMax),
        BattlefieldOverlayKind.OpeningDistanceDown => BattlefieldMaskPalette.OpeningDistance(
            masks.Sides[(int)_maskSide].OpeningDistanceDown[index], openingMax),
        _ => Colors.Transparent,
    };
}