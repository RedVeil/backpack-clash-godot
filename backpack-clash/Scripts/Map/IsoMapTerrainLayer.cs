using Godot;

namespace BackpackClash.Map;

public partial class IsoMapTerrainLayer : Node2D
{
    private readonly IsometricGrid _grid = new();
    private MapSession? _session;
    private readonly List<(int X, int Y, int Sort)> _drawOrder = [];
    private bool _showOwnershipOverlay = true;

    public bool ShowOwnershipOverlay
    {
        get => _showOwnershipOverlay;
        set
        {
            _showOwnershipOverlay = value;
            QueueRedraw();
        }
    }

    public void SetSession(MapSession session)
    {
        _session = session;
        _drawOrder.Clear();
        var map = session.Map;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width + map.NeutralWidth; x++)
                _drawOrder.Add((x, y, _grid.DepthSortKey(x, y)));
        }

        _drawOrder.Sort((a, b) => a.Sort.CompareTo(b.Sort));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_session is null) return;
        var map = _session.Map;
        var regions = _showOwnershipOverlay ? new TerritoryRegion[map.Width + map.NeutralWidth, map.Height] : null;
        foreach (var (x, y, _) in _drawOrder)
        {
            var tile = _session.TileAt(x, y);
            if (tile is null) continue;
            TerrainVisuals.DrawTile(this, _grid, x, y, tile.Value.Terrain);
            if (regions is not null)
                regions[x, y] = x >= map.Width ? TerritoryRegion.Neutral
                    : _session.OwnershipCodeAt(x, y) is '1' or '2' ? TerritoryRegion.Player
                    : TerritoryRegion.Unowned;
        }

        if (regions is not null) TerrainVisuals.DrawBorders(this, _grid, regions);
    }

    public void RefreshTerritoryView(MapSession session)
    {
        _session = session;
        QueueRedraw();
    }
}
