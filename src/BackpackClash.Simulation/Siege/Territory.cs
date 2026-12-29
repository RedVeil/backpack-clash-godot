using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public enum Service { Outside, Disrupted, Linked }

/// <summary>Terrain-limited influence, independent of production. The physical
/// network survives a raid, but only intact hubs relay full service.</summary>
public sealed class Territory
{
    private readonly Board _board;
    private readonly Service[] _area;
    private readonly int[] _owner;
    private readonly List<(GridCoord From, GridCoord To)> _links = [];
    public IReadOnlyList<(GridCoord From, GridCoord To)> Links => _links;
    public Service At(GridCoord p) => !_board.Interior(p) ? Service.Outside : _area[p.Index(_board.Width)];
    public Service Status(Building b) => b.Kind == Site.Keep ? Service.Linked : b.Cells.Min(At);
    public IEnumerable<GridCoord> ChangedFrom(Territory other, bool gain)
    {
        for (int i = 0; i < _area.Length; i++)
            if (gain ? _area[i] > other._area[i] : _area[i] < other._area[i])
                yield return new(i % _board.Width, i / _board.Width);
    }

    private Territory(Territory original) { _area = original._area; _board = original._board; _owner = []; }
    internal Territory BordersOnly() => new(this);
    internal string Encode() => Convert.ToBase64String(Array.ConvertAll(_area, s => (byte)s));

    public Territory(Board board, IEnumerable<Building> city, Func<GridCoord, bool>? visible = null)
    {
        _board = board;
        int w = board.Width;
        _area = new Service[board.Tiles.Length];
        _owner = new int[_area.Length];
        var hubs = city.Where(b => b.Kind.Radius() > 0).ToArray();
        if (hubs.Length == 0) return;
        var depth = new int[_area.Length];
        var queue = new Queue<int>();
        int[] steps = [1, -1, w, -w];
        void Network(Service service)
        {
            var pending = hubs.Where(b => service == Service.Disrupted || !b.Scar).ToList();
            while (pending.Count > 0)
            {
                int next = pending.FindIndex(b => b.Kind == Site.Keep || Status(b) >= service);
                if (next < 0) break;
                var b = pending[next];
                pending.RemoveAt(next);
                if (service == Service.Linked && b.Kind != Site.Keep)
                {
                    int parent = _owner[b.At.Index(w)];
                    if (parent > 0) _links.Add((hubs.First(h => h.Id == parent).At, b.At));
                }
                Array.Fill(depth, -1);
                foreach (var c in b.Cells) { queue.Enqueue(c.Index(w)); depth[c.Index(w)] = 0; }
                while (queue.TryDequeue(out int i))
                {
                    if (_area[i] < service) { _area[i] = service; _owner[i] = b.Id; }
                    if (depth[i] >= b.Kind.Radius()) continue;
                    foreach (int step in steps)
                    {
                        int j = i + step;
                        if (depth[j] >= 0 || !board.Interior(new(j % w, j / w)) || visible != null && !visible(new(j % w, j / w)) || !board.Tiles[j].Passable()) continue;
                        depth[j] = depth[i] + 1;
                        queue.Enqueue(j);
                    }
                }
            }
        }
        Network(Service.Linked);
        if (hubs.Any(b => b.Scar)) Network(Service.Disrupted);
    }
}
