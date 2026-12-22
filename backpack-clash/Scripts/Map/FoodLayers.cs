using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Geometry;
using Godot;
using static BackpackClash.CityBuilder.FoodView;

namespace BackpackClash.Map;

/// <summary>Two shared draw lists, below buildings and above placement feedback.</summary>
public sealed class FoodLayers
{
    private readonly Node2D _coverage = new() { Name = "FoodCoverage", ZIndex = 3 };
    private readonly Node2D _badges = new() { Name = "FoodBadges", ZIndex = 13 };
    private readonly IsometricGrid _grid = new();
    private readonly Dictionary<string, Vector2> _centers = [];
    private readonly List<Rect2> _labels = [];
    private static readonly Color Mint = new("82ffce"), Amber = new("ffc45b"), Red = new("ff8179");
    private FoodView? _view;
    private InfluenceView? _influence;
    private string? _focus;
    private bool _overlay;

    public FoodLayers(Node2D parent)
    {
        parent.AddChild(_coverage);
        parent.AddChild(_badges);
        _coverage.Draw += DrawNetwork;
        _badges.Draw += DrawBadges;
    }

    public void Show(FoodView? view, string? focus = null, bool overlay = false, InfluenceView? influence = null)
    {
        if (_view == view && _focus == focus && _overlay == overlay && _influence == influence) return;
        _influence = influence;
        if (_view != view)
        {
            _centers.Clear();
            if (view != null)
                foreach (var (id, site) in view.Sites)
                    _centers[id] = site.Cells.Aggregate(Vector2.Zero, (sum, c) => sum + Point(c)) / site.Cells.Length;
        }
        (_view, _focus, _overlay) = (view, focus, overlay);
        _coverage.QueueRedraw();
        _badges.QueueRedraw();
    }

    public void ZoomChanged() => _badges.QueueRedraw();

    private Vector2 Point(GridCoord c)
    {
        var p = _grid.GridToWorldCenter(c.X, c.Y);
        return new(p.X, p.Y);
    }

    private void DrawNetwork()
    {
        if (_view == null) return;
        // G13 paints its own cells above the buildings. Do not tint them twice.
        var covered = _influence?.Inspection.Area.ToHashSet() ?? new HashSet<GridCoord>();
        foreach (var (id, cells) in _view.Areas.OrderByDescending(pair => pair.Key == _focus))
        {
            if (!_overlay && id != _focus) continue;
            foreach (var c in cells)
                if (covered.Add(c))
                    _coverage.DrawColoredPolygon(_grid.DiamondCorners(c.X, c.Y).Select(v => new Vector2(v.X, v.Y)).ToArray(),
                        new Color("5ce3ca", id == _focus ? 0.32f : 0.15f));
        }

        foreach (var t in _view.Food.Transfers)
        {
            var (a, b) = t.Link;
            var related = a == _focus || b == _focus;
            if (t.Amount <= 0 || !related && !_overlay) continue;
            var color = new Color(Mint, related ? 1f : _focus == null ? 0.68f : 0.2f);
            _coverage.DrawLine(_centers[a], _centers[b], color, related ? 4 : 2, true);
        }
    }

    private void Outline(string id, Color color)
    {
        var cells = _view!.Sites[id].Cells;
        foreach (var c in cells)
        {
            var p = Point(c);
            var x = Vector2.Right * _grid.HalfW;
            var y = Vector2.Down * _grid.HalfH;
            if (!cells.Contains(new(c.X, c.Y - 1))) _badges.DrawLine(p - y, p + x, color, 2, true);
            if (!cells.Contains(new(c.X + 1, c.Y))) _badges.DrawLine(p + x, p + y, color, 2, true);
            if (!cells.Contains(new(c.X, c.Y + 1))) _badges.DrawLine(p + y, p - x, color, 2, true);
            if (!cells.Contains(new(c.X - 1, c.Y))) _badges.DrawLine(p - x, p - y, color, 2, true);
        }
    }

    private void DrawBadges()
    {
        if (_view == null) return;
        _labels.Clear();
        float zoom = _badges.GetCanvasTransform().Scale.X;
        foreach (var door in _view.Outputs)
            _labels.Add(new Rect2((Point(door) - new Vector2(11, 9)) * zoom, new Vector2(22, 18) * zoom));
        var contacts = new HashSet<string>();
        foreach (var t in _view.Food.Transfers)
        {
            var (a, b) = t.Link;
            if (a != _focus && b != _focus) continue;
            var other = a == _focus ? b : a;
            contacts.Add(other);
            Outline(other, t.Amount > 0 ? Mint : new Color("80beff"));
        }

        foreach (var (id, old) in _view.ChangedFrom)
        {
            var next = _view.Food.Consumers[id];
            var color = next.ProductionSpeed > old.ProductionSpeed ? Mint : next.Received == 0 ? Red : Amber;
            Outline(id, color);
            Badge(id, $"{Percent(old.ProductionSpeed)} → {Percent(next.ProductionSpeed)}", color);
        }
        foreach (var (id, c) in _view.Food.Consumers)
        {
            if (_view.ChangedFrom.ContainsKey(id)) continue;
            if (!_overlay && c.Satisfaction >= 1 && id != _focus && !contacts.Contains(id)) continue;
            Badge(id, Percent(c.Satisfaction), c.Satisfaction >= 1 ? Mint : c.Received == 0 ? Red : Amber);
        }
        foreach (var (id, p) in _view.Food.Producers)
            if (_overlay || id == _focus || contacts.Contains(id))
                Badge(id, $"+ {N(p.Allocated)}/{N(p.Source.Effective)}", new Color("9edfff"));

        foreach (var t in _view.Food.Transfers)
        {
            var (a, b) = t.Link;
            if (t.Amount > 0 && (a == _focus || b == _focus))
            {
                var middle = (_centers[a] + _centers[b]) / 2;
                if (!Label(middle, N(t.Amount), Mint, optional: true))
                    Label(middle - new Vector2(0, 24), N(t.Amount), Mint, optional: true);
            }
        }
    }

    private void Badge(string id, string text, Color color)
    {
        var top = _view!.Sites[id].Cells.Min(c => Point(c).Y);
        Label(new(_centers[id].X, top - 30), _view.Number(id) + text, color, optional: false);
    }

    private bool Label(Vector2 position, string text, Color color, bool optional)
    {
        // Work in screen-sized units while retaining the map's camera translation.
        float zoom = _badges.GetCanvasTransform().Scale.X;
        var font = ThemeDB.FallbackFont;
        int size = zoom < 0.7f ? 11 : 13;
        var width = font.GetStringSize(text, fontSize: size).X + 10;
        var box = new Rect2((position * zoom - new Vector2(width / 2, 10)).Round(), new(width, 20));
        for (int i = 0; _labels.Any(b => b.Intersects(box)); i++)
        {
            if (optional || i == 3) return false;
            box.Position -= new Vector2(0, 21);
        }
        _labels.Add(box);
        _badges.DrawSetTransform(box.Position / zoom, 0, Vector2.One / zoom);
        _badges.DrawRect(new(Vector2.Zero, box.Size), new Color("10222bf2"));
        _badges.DrawString(font, new(5, 15), text, fontSize: size, modulate: color);
        _badges.DrawSetTransform(Vector2.Zero);
        return true;
    }
}
