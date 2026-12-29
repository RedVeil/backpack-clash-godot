using BackpackClash.Simulation.Geometry;
using System.Collections.Immutable;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public sealed partial record Kingdom
{
    public const int SurveyRadius = 7, Vision = 6;
    public bool Known(GridCoord c) => Board.Interior(c) && (Explored.IsDefaultOrEmpty || Explored[c.Index(Width)] != 0);
    public Ground? Discovered(GridCoord c) => Known(c) ? GroundAt(c) : null;
    public static bool Reveals(Site site) => site.Radius() > 0 || site.Tower();
    public IEnumerable<GridCoord> Disc(GridCoord center, int radius) =>
        Rectangle(center.Offset(-radius, -radius), 2 * radius + 1, 2 * radius + 1)
            .Where(c => Board.Interior(c) && (c.X-center.X)*(c.X-center.X)+(c.Y-center.Y)*(c.Y-center.Y) <= radius*radius);
    public Kingdom Discover()
    {
        if (Board.Settlements.IsEmpty) return this;
        var seen = Explored.IsDefaultOrEmpty ? new byte[Map.Length] : Explored.ToArray();
        void Reveal(GridCoord at, int radius)
        {
            foreach (var c in Disc(at, radius)) seen[c.Index(Width)] = 1;
        }
        if (City.IsEmpty) Reveal(Board.Settlements[0].Offset(1,1), 14);
        else
        {
            // Dilate actual terrain-shaped control. Vision can cross a ridge.
            var zone = Zone;
            foreach (var c in Rectangle(new(Strip, Strip), Board.Side, Board.Side))
            {
                if (zone.At(c) == Service.Outside) continue;
                seen[c.Index(Width)] = 1;
                if (zone.At(c.Offset(1,0)) == Service.Outside || zone.At(c.Offset(-1,0)) == Service.Outside ||
                    zone.At(c.Offset(0,1)) == Service.Outside || zone.At(c.Offset(0,-1)) == Service.Outside) Reveal(c, Vision);
            }
            foreach (var b in City.Where(b => b.Service != Service.Outside))
                if (b.Kind.Tower()) Reveal(b.At, 11);
                else if (b.Kind is Site.Outpost or Site.Fortress) Reveal(b.At, b.Kind.Radius() + 8);
        }
        return seen.AsSpan().SequenceEqual(Explored.AsSpan()) ? this : this with { Explored = [.. seen] };
    }

    public string? SurveyError(GridCoord at)
    {
        if (Intel == 0) return "Connect a Scout guild first.";
        if (!Board.Interior(at) || Known(at)) return "Select unexplored land.";
        if (!Disc(at, SurveyRadius + Vision).Any(c => Zone.At(c) != Service.Outside)) return "Choose a site closer to your frontier.";
        return Stock != null ? Shortage(Treasury.Survey) : Allowance < Treasury.SurveyPoints ? "Not enough build points." : null;
    }
    public Kingdom Survey(GridCoord at)
    {
        if (SurveyError(at) != null) return this;
        var seen = Explored.ToBuilder();
        foreach (var c in Disc(at, SurveyRadius)) seen[c.Index(Width)] = 1;
        return this with { Explored = seen.ToImmutable(), Surveys = Surveys + 1,
            Allowance = Stock == null ? Allowance - Treasury.SurveyPoints : 0 };
    }
}
