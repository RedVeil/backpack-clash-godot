using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Siege.Rules;
using System.Collections.Immutable;

namespace BackpackClash.Simulation.Siege;

public enum Edge { North, East, South, West }
public readonly record struct Landing(Product Unit, Edge Edge, int Along, int Depth)
{
    public const int Scale = 10000;
    public GridCoord Position(Board map)
    {
        int start = Strip + (Along * (map.Side - 1) + Scale / 2) / Scale;
        var s = Unit.Stats();
        return Edge switch
        {
            Edge.North => new(start, Strip - s.Height - Depth),
            Edge.South => new(start, map.End + Depth),
            Edge.East => new(map.End + Depth, start),
            _ => new(Strip - s.Width - Depth, start)
        };
    }

    public static Landing Encode(Post p, Board map)
    {
        Edge edge = Deployment.Side(p.At, map) ?? throw new InvalidDataException("Invalid entry edge.");
        var stats = p.Unit.Stats();
        int slot = edge is Edge.North or Edge.South ? p.At.X : p.At.Y;
        int depth = edge switch
        {
            Edge.North => Strip - p.At.Y - stats.Height,
            Edge.South => p.At.Y - map.End,
            Edge.East => p.At.X - map.End,
            _ => Strip - p.At.X - stats.Width
        };
        return new(p.Unit, edge, ((slot - Strip) * Scale + (map.Side - 1) / 2) / (map.Side - 1), depth);
    }
}
public sealed record Transfer(ImmutableArray<Post> Orders, int Moved, int ChangedEdge);
public static class Deployment
{
    public static Edge? Side(GridCoord c, Board map)
    {
        if (!c.Inside(map.Width)) return null;
        if (c.X >= Strip && c.X < map.End)
            return c.Y < Strip ? Edge.North : c.Y >= map.End ? Edge.South : null;
        if (c.Y >= Strip && c.Y < map.End) return c.X < Strip ? Edge.West : Edge.East;
        return null;
    }
    public static GridCoord Inward(this Edge edge) => edge switch
    {
        Edge.North => new(0, 1),
        Edge.South => new(0, -1),
        Edge.West => new(1, 0),
        _ => new(-1, 0)
    };
    public static IEnumerable<GridCoord> StripCells(Board map, Edge side)
    {
        var start = side switch
        {
            Edge.North => new GridCoord(Strip, 0),
            Edge.South => new(Strip, map.End),
            Edge.West => new(0, Strip),
            _ => new(map.End, Strip)
        };
        bool horizontal = side is Edge.North or Edge.South;
        return Rectangle(start, horizontal ? map.Side : Strip, horizontal ? Strip : map.Side);
    }

    public static bool Entry(Post post, Board map)
    {
        if (Side(post.At, map) is not { } edge) return false;
        foreach (var c in post.Cells)
        {
            if (Side(c, map) != edge) return false;
            var step = edge.Inward();
            var mouth = edge switch
            {
                Edge.North => new GridCoord(c.X, Strip),
                Edge.South => new(c.X, map.End - 1),
                Edge.West => new(Strip, c.Y),
                _ => new(map.End - 1, c.Y)
            };
            if (!map.At(mouth).Passable() || !map.At(mouth.Offset(step.X, step.Y)).Passable()) return false;
        }
        return true;
    }

    public static Transfer Apply(IEnumerable<Landing> orders, Board target)
    {
        var used = new HashSet<GridCoord>();
        var posts = ImmutableArray.CreateBuilder<Post>();
        int relocated = 0, switched = 0;
        // Reserve valid originals first. Relocated soldiers must not dislodge
        // an intact formation. Wide bodies get first choice among ties.
        var pending = new List<Landing>();
        bool Place(Landing l, GridCoord c)
        {
            var p = new Post(l.Unit, c, true);
            if (!Entry(p, target) || p.Cells.Any(used.Contains)) return false;
            used.UnionWith(p.Cells);
            posts.Add(p);
            return true;
        }
        foreach (var l in orders)
            if (!Place(l, l.Position(target))) pending.Add(l);
        foreach (var l in pending.OrderByDescending(x => x.Unit.Stats().Width * x.Unit.Stats().Height))
        {
            var p = l.Position(target);
            bool placed = false;
            foreach (var side in Enum.GetValues<Edge>().OrderBy(x => x == l.Edge ? 0 : 1))
            {
                var cells = StripCells(target, side).OrderBy(c => Math.Abs(c.X - p.X) + Math.Abs(c.Y - p.Y));
                if (!cells.Any(c => Place(l, c))) continue;
                relocated++;
                if (side != l.Edge) switched++;
                placed = true;
                break;
            }
            if (!placed) throw new InvalidDataException("No room to transfer the complete invasion.");
        }
        return new(posts.ToImmutable(), relocated, switched);
    }
}
