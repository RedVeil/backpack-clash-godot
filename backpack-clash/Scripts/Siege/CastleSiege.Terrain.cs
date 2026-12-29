using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege
{
    // Bake static scenery once per view. Repaint on camera/board changes
    // only, keeping transient intelligence, input and troops out of the cache.
    private readonly SubViewport[] _terrain = new SubViewport[3];
    private readonly (Board? Board, Vector2 Pan, float Zoom, Vector2 Size, bool Away, System.Collections.Immutable.ImmutableArray<byte> Seen, bool Reveal)[] _cache = new (Board?, Vector2, float, Vector2, bool, System.Collections.Immutable.ImmutableArray<byte>, bool)[3];
    private readonly int[] _ruins = new int[3];
    private void CreateTerrainLayers()
    {
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            var target = new SubViewport { Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
            AddChild(target); _terrain[i] = target;
            // Keep the landscape draw list when a building falls. On Large
            // this avoids reissuing 9,216 terrain tiles for each wall breach.
            void LayerCanvas(bool buildings)
            {
                var canvas = new Node2D();
                target.AddChild(canvas);
                canvas.Draw += () =>
                {
                    if ((index == 0) != Planning) return;
                    bool away = _away;
                    if (!Planning) _away = index == 1;
                    _surface = canvas;
                    if (buildings) Settlement(true);
                    else Landscape();
                    _surface = this;
                    _away = away;
                };
            }
            LayerCanvas(false);
            if (index != 0) LayerCanvas(true);
        }
    }

    private void Map()
    {
        var index = Planning ? 0 : _away ? 1 : 2;
        var target = _terrain[index];
        Vector2 size = Planning ? new(954, 645) : new(WindowWidth, WindowHeight);
        var key = (City.Board, _offset, _zoom, size, _away, City.Explored, _reveal);
        int ruins = Planning ? 0 : Field.Events.Count(e => e.Destroyed);
        bool cameraChanged = _cache[index] != key;
        if (cameraChanged || _ruins[index] != ruins)
        {
            _cache[index] = key;
            _ruins[index] = ruins;
            target.Size = (Vector2I)size;
            if (cameraChanged) target.GetChild<Node2D>(0).QueueRedraw();
            if (!Planning) target.GetChild<Node2D>(1).QueueRedraw();
            target.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }
        _surface.DrawTexture(target.GetTexture(), Vector2.Zero);
        if (Planning) Layers();
        if (!Planning || _away && ShowPosts) Entries();
        Settlement();
    }

    private void Entries()
    {
        var board = City.Board;
        foreach (var edge in Enum.GetValues<Edge>())
        {
            var inward = edge.Inward();
            var dir = (AxisX * inward.X + AxisY * inward.Y).Normalized();
            foreach (var c in Deployment.StripCells(board, edge))
            {
                if (!Planning) continue;
                var point = Pos(c);
                if (!VisibleAt(point, Half * 3)) continue;
                var post = new Post(_brush ?? Product.Militia, c, true);
                bool legal = Deployment.Entry(post, board);
                Tile(point, legal ? Visitor.Darkened((c.X + c.Y) % 2 == 0 ? .42f : .51f) : C("4f3d48"), 1.02f);
                if (!legal) continue;
                int along = edge is Edge.North or Edge.South ? c.X : c.Y;
                if (along % 5 != 1 || Landing.Encode(post, board).Depth != 0) continue;
                Arrow(point - dir * Half, dir, Pale);
            }
            if (Planning)
            {
                var pos = Pos(new Landing(Product.Militia, edge, 5000, 3).Position(board));
                if (_zoom < 1.4f) Tag(pos - dir * 36, edge.ToString().ToUpperInvariant(), _multi || _edge == edge ? Gold : Blue);
            }
            else
            {
                var wave = Field.Units.Where(u => u.Invader && Deployment.Side(u.Order.At, board) == edge).ToArray();
                if (wave.Length == 0) continue;
                var point = Pos(wave[wave.Length / 2].Order.At);
                Arrow(point, dir, Visitor);
                Tag(point - dir * 15, $"{edge.ToString()[0]}  {wave.Length}", Visitor);
            }
        }
    }

    private void Arrow(Vector2 at, Vector2 dir, Color tint)
    {
        float length = Math.Max(Half, 7);
        Stroke(at - dir * length, at + dir * length, tint, 2);
        foreach (int sign in new[] { -1, 1 }) Stroke(at + dir * length, at + dir.Orthogonal() * length * .6f * sign, tint, 2);
    }

    private void Layers()
    {
        var zone = City.Zone;
        bool borders = _away ? _intel && _game.Player.Intel > 0 : _layer is Layer.Borders or Layer.Expansion || _build != null || _brush != null;
        var board = City.Board;
        foreach (var c in Rectangle(new(Strip, Strip), board.Side, board.Side))
        {
            var p = Pos(c);
            if (!VisibleAt(p, 3 * Half)) continue;
            if (Concealed(c)) continue;
            var tile = City.GroundAt(c);
            if (!tile.Passable()) continue;
            if (borders && zone.At(c) != Service.Outside)
            {
                bool dim = zone.At(c) == Service.Disrupted;
                var color = dim ? Gold : Local;
                if (dim || !_away && _layer == Layer.Expansion) Tile(p, dim ? C("ff9c374c") : C("10ffe02e"));
                void Border(GridCoord other, Vector2 start, Vector2 end)
                {
                    if (zone.At(other) == Service.Outside) Stroke(p + start, p + end, color, 2);
                }
                Border(c.Offset(-1, 0), North, -East);
                Border(c.Offset(1, 0), -North, East);
                Border(c.Offset(0, 1), -North, -East);
                Border(c.Offset(0, -1), North, East);
            }
            else if (!_away && !Founding && zone.At(c) == Service.Outside) Tile(p, C("08182852"));
            if ((!_away && _layer == Layer.Deposits || _build?.Spec().Node == tile) && tile is > Ground.Grass and < Ground.River)
                Tile(p, C("ffce452d"), 1, Gold);
        }
        if (!_away && (_layer == Layer.Expansion || _build?.Radius() > 0 || _remove))
            foreach (var link in zone.Links) _surface.DrawDashedLine(Pos(link.From), Pos(link.To), Pale, 2, 6);
        if (!_away && _layer == Layer.Coverage)
            foreach (var b in City.City.Where(b => b.Kind.Reach() > 0 && b.Service != Service.Outside)) ShowRange(b);
        if (!_away && _remove && _selected > 0)
            Influence(City.Dismantle(City.City[_selected - 1].At));
        if (Founding && !_away && !_reveal)
            foreach (var c in Rectangle(board.Settlements[0].Offset(-3,-3), 7,7))
                if (City.Preview(Site.Keep,c).Error == null) Tile(Pos(c), C("ffcd6996"), 1, Gold);
        if (_reveal && !_away) Tag(new(460, 92), "DEBUG    /    FULL MAP    •    F9", Gold);
    }

    private void Influence(Kingdom revised)
    {
        foreach (bool gain in new[] { false, true })
            foreach (var c in revised.Zone.ChangedFrom(City.Zone, gain))
                if (City.Known(c)) Tile(Pos(c), gain ? C("65ff916d") : C("e352489f"));
        if (revised.City.Length >= City.City.Length)
            foreach (var link in revised.Zone.Links) _surface.DrawDashedLine(Pos(link.From), Pos(link.To), Gold, 2, 6);
    }

    private WallPlan WallOrder(Site kind) => City.WallStroke(kind, _anchor ?? Hover, Hover, _erase);
}
