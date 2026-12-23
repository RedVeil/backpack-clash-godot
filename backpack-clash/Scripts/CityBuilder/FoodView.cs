using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.CityBuilder;

/// <summary>One allocation and its matching footprints. Never infer supply from proximity.</summary>
public sealed class FoodView
{
    public FoodAllocation Food { get; }
    public Dictionary<string, SpatialBuilding> Sites { get; }
    public Dictionary<string, string> Names { get; } = [];
    public Dictionary<string, ConsumerSupply> ChangedFrom { get; } = [];
    public Dictionary<string, GridCoord[]> Areas { get; } = [];
    public List<GridCoord> Outputs { get; } = [];
    public string? Candidate { get; }
    public string Projection { get; } = "";

    private FoodView(GameConfigRoot config, FoodAllocation food, IEnumerable<SpatialBuilding> sites,
        int width, int height, FoodPreview? preview = null)
    {
        Food = food;
        Sites = sites.Where(b => food.Consumers.ContainsKey(b.Id) || food.Producers.ContainsKey(b.Id))
            .ToDictionary(b => b.Id);
        foreach (var group in Sites.Values.GroupBy(b => config.Buildings[b.Kind].Label))
        {
            int number = 0;
            foreach (var b in group)
                Names[b.Id] = group.Count() > 1 ? $"{group.Key} #{++number}" : group.Key;
        }
        foreach (var (id, p) in food.Producers)
            Areas[id] = [.. BuildingSpace.AffectedCells(Sites[id], p.Source.Range, width, height)];

        if (preview == null) return;
        Candidate = preview.Quote.BuildingId;
        foreach (var (id, c) in food.Consumers)
            if (preview.Before.Consumers.TryGetValue(id, out var old) &&
                (old.Received != c.Received || old.ProductionSpeed != c.ProductionSpeed))
                ChangedFrom[id] = old;
        Projection = $"Projected city  {Summary(food.Summary)}";
        if (Candidate is { } key && preview.Before.Producers.TryGetValue(key, out var previous)
            && food.Producers.TryGetValue(key, out var next) && previous.Source != next.Source)
            Projection += $"    Capacity {N(previous.Source.Effective)} → {N(next.Source.Effective)}   Range {previous.Source.Range} → {next.Source.Range}";
        if (Candidate is { } target && preview.Before.Consumers.TryGetValue(target, out var prior)
            && food.Consumers.TryGetValue(target, out var after) && prior.Consumer.Demand != after.Consumer.Demand)
            Projection += $"    Demand {N(prior.Consumer.Demand)} → {N(after.Consumer.Demand)}";
    }

    public static FoodView? City(RunState run, GameplayCommand? command = null)
    {
        if (run.Config.Food == null || run.City.Territory.Map is not { } map) return null;
        var preview = command == null ? null : FoodNetwork.Preview(run, command);
        if (preview is { After: null }) return null;
        var sites = run.City.Buildings.Select(b => SpatialBuilding.From(b, run.Config)).ToDictionary(b => b.Id);
        if (preview?.Quote is { BuildingId: { } id, Footprint: { } cells })
        {
            var kind = command switch
            {
                PlaceBuildingCommand place => place.Kind,
                UpgradeBuildingCommand upgrade => upgrade.Into,
                _ => sites[id].Kind
            };
            sites[id] = new(id, kind, run.Config.Buildings[kind].Category,
                [.. cells.Select(c => new GridCoord(c.X, c.Y))]);
        }
        var view = new FoodView(run.Config, preview?.After ?? FoodNetwork.ForCity(run.Config, run.City).Allocation,
            sites.Values, map.Width + map.NeutralWidth, map.Height, preview);
        foreach (var b in run.City.Buildings)
            if (view.Food.Consumers.ContainsKey(b.Id) && b.Id != view.Candidate &&
                BuildingFacing.BuildingOutput(b, run.Config) is { } output)
                view.Outputs.Add(new(output.X, output.Y));
        if (preview?.Quote.Output is { } door) view.Outputs.Add(new(door.X, door.Y));
        return view;
    }

    public static FoodView Battle(PreparedBattle field, FoodAllocation live, int side)
    {
        var kinds = field.Cities[side].Buildings.ToDictionary(b => b.Id, b => b.Kind);
        var view = new FoodView(field.Config, live, field.Buildings[side].Select(b => new SpatialBuilding(
            b.Id, kinds[b.Id], field.Config.Buildings[kinds[b.Id]].Category, [.. b.Cells])), field.Width, field.Height);
        foreach (var b in field.Buildings[side])
            if (live.Consumers.ContainsKey(b.Id) && b.Output is { } output)
                view.Outputs.Add(output.Cell);
        return view;
    }

    public static string N(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    public static string Percent(double value) => value switch
    {
        > 0 and < 0.005 => "<1%",
        >= 0.995 and < 1 => ">99%",
        _ => $"{value:0%}"
    };
    public static string Summary(FoodSummary s) =>
        $"Food  {N(s.Allocated)}/{N(s.Demand)}   •   Capacity {N(s.Available)}";
    public static string Breakdown(FoodSummary s) =>
        $"Total capacity {N(s.Available)}   •   Allocated {N(s.Allocated)}   •   Unused {N(s.Unused)}\n" +
        $"Total demand {N(s.Demand)}   •   Unmet {N(s.Unsatisfied)}\n" +
        $"Partially supplied {s.Partial}   •   Unsupplied {s.Unsupplied}\n" +
        "Toggle coverage and supply lines. Spare food may be out of range.\n+ allocated/capacity   •   % food speed   •   Blue outline: in range   •   Mint line: supplying";

    public static string Card(GameConfigRoot config, string kind)
    {
        if (config.Food is not { } rules) return "";
        if (rules.Producers.TryGetValue(kind, out var p)) return $"+{p.Capacity} Food  •  Range {p.Range}";
        return rules.Demands.TryGetValue(kind, out var demand) ? $"Requires {demand} Food" : "";
    }

    public string Number(string id)
    {
        var name = Names[id];
        int i = name.LastIndexOf('#');
        return i < 0 ? "" : name[i..] + " ";
    }

    public string Changes() => string.Join("\n", ChangedFrom.Select(pair =>
        $"{Names[pair.Key]}  {Percent(pair.Value.ProductionSpeed)} → {Percent(Food.Consumers[pair.Key].ProductionSpeed)}"));

    public string Inspect(string? id, bool full = false, MilitaryProductionView? production = null)
    {
        if (id == null || !Names.TryGetValue(id, out var name)) return "";
        if (Food.Producers.TryGetValue(id, out var p))
        {
            var s = p.Source;
            var bonus = s.TerrainBonus > 0 ? $" + {N(s.Effective - s.Capacity)} terrain" : "";
            return $"{name}    Food capacity {N(s.Capacity)}{bonus}    Allocated {N(p.Allocated)}/{N(s.Effective)}    Unused {N(p.Remaining)}    Range {s.Range}";
        }
        var c = Food.Consumers[id];
        var suppliers = c.Consumer.Demand == 0 ? "Self-sufficient" : c.Suppliers.IsEmpty
            ? Food.Transfers.Any(t => t.Link.Consumer == id) ? "No supply allocated" : "No supplier in range"
            : "From " + string.Join(", ", c.Suppliers.Take(full ? int.MaxValue : 3)
                .Select(t => $"{Names[t.Link.Producer]} {N(t.Amount)}")) +
                (!full && c.Suppliers.Length > 3 ? $" +{c.Suppliers.Length - 3} more" : "");
        var line = $"{name}    Food {N(c.Received)}/{N(c.Consumer.Demand)}    Food speed {Percent(c.ProductionSpeed)}    {c.Consumer.Priority}    {suppliers}";
        if (production is { } prod)
        {
            var status = MilitaryProductionStatus.Describe(c, prod.Cycle, prod.SpawnCharge, prod.Queue, prod.OutputBlocked);
            if (!string.IsNullOrEmpty(status)) line += $"\n{status}";
        }
        return line;
    }
}
