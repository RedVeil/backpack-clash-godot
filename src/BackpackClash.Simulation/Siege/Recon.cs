using BackpackClash.Simulation.Geometry;
using System.Collections.Immutable;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public record Concentration(GridCoord Center, string Category, string Size);
/// <summary>Planning projections contain only permitted data. No offensive
/// posts, original IDs, build investments, production orders or hub links.</summary>
public record Recon(Kingdom Visible, ImmutableArray<Concentration> Regions)
{
    public static Recon Survey(Kingdom land, int intel)
    {
        bool Known(Building b) => intel >= 3 || intel >= 1 && b.Kind == Site.Keep || intel >= 2 && b.Kind >= Site.Wall;
        var city = land.City.Where(Known).Select((b, i) => new Building(i + 1, b.Kind, b.At, b.Rotation, b.Scar, Service: b.Service));
        var defenders = land.Posts.Where(p => !p.Attack).ToArray();
        int zone = land.Board.Side / 4;
        var reports = defenders.GroupBy(p => ((p.At.X - Strip) / zone, (p.At.Y - Strip) / zone))
            .Select(g => new Concentration(new(Strip + g.Key.Item1 * zone + zone / 2, Strip + g.Key.Item2 * zone + zone / 2),
                g.Count(p => p.Unit == Product.Archer) * 2 >= g.Count() ? "Bows" : "Melee",
                g.Count() < 6 ? "Light" : g.Count() < 16 ? "Medium" : "Heavy"));
        var visible = new Kingdom(land.Board, [.. city], intel >= 5 ? [.. defenders] : [], 0, 0, land.Life,
            Domain: intel >= 1 ? land.Zone.BordersOnly() : new Territory(land.Board, []));
        return new(visible, intel == 4 ? [.. reports] : []);
    }
}
