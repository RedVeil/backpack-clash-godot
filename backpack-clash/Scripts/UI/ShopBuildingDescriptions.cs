using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;

namespace BackpackClash.UI;

/// <summary>Base rates only. The food preview separately projects the selected site's supply.</summary>
public static class ShopBuildingDescriptions
{
    private static string N(double? value) => value?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) ?? "—";

    private static string Targets(UnitDefinition unit) => (unit.TargetsUnits, unit.AttackBuildings) switch
    {
        (true, true) => "Units + buildings",
        (false, true) => "Buildings only",
        (true, false) => "Units only",
        _ => "No targets"
    };

    private static string Attack(UnitDefinition unit) =>
        $"{N(unit.Damage)} dmg / {N(unit.Interval)}s  ·  Range {unit.AttackRange}";

    private static string Effect(string kind) => kind switch
    {
        "frostTower" => "No slow",
        "lightningTower" => "No chain",
        "flameTower" => "No burn",
        "cannon" or "mortar" => "No splash",
        _ => "Single target"
    };

    public static string Summary(string kind) => kind switch
    {
        "farm" => "Produces food and gold",
        "market" => "Earns gold and supplies food",
        "barracks" => "Produces melee units",
        "archery" => "Produces ranged units",
        "stables" => "Produces fast cavalry",
        "workshop" => "Produces siege rams",
        "tower" => "Shoots at enemy units",
        "magicTower" => "Blasts enemy units with magic",
        "wall" => "Blocks movement",
        _ => ""
    };

    public static string TextFor(string kind, GameConfigRoot config)
    {
        var b = config.Buildings[kind];
        var hp = $"{N(b.Hp)} HP";
        var food = FoodView.Card(config, kind);
        if (b.Spawns is { } id)
        {
            var unit = config.Units[id];
            if (config.Food == null) food = $"Upkeep {N(b.Upkeep ?? 0)}g";
            return $"Base: {N(b.SpawnCount ?? 1)} {unit.Label} / {N(b.Interval)}s\n" +
                $"{Targets(unit)}  ·  {unit.AttackKind}\n{Attack(unit)}\n{hp}  ·  {food}".TrimEnd(' ', '·');
        }
        if (b.IsTower)
            return $"{N(b.Damage)} dmg / {N(b.Interval)}s  ·  Range {N(b.Range)}\nNearest visible unit only\n" +
                $"Up to {config.FightTowerNeutralReach} neutral tiles\n{hp}  ·  {Effect(kind)}";
        if (b.IsEco)
            return $"Base: {N(b.GoldPulse)} gold / {N(b.Interval)}s in battle\n{food}\n{hp}";
        if (kind == "wall") return $"Blocks movement\nNo attack or production\n{hp}";
        if (b.Category == BuildingCategory.Support) return $"Support unavailable  ·  {hp}";
        return hp;
    }

    public static string Compare(GameConfigRoot config, string from, string into)
    {
        var a = config.Buildings[from];
        var b = config.Buildings[into];
        static string Change(double? old, double? next) =>
            old == next ? N(next) : $"{N(old)} → {N(next)}";
        var hp = $"Building HP {Change(a.Hp, b.Hp)}";
        var cycle = Change(a.Interval, b.Interval);
        if (a.IsTower && b.IsTower)
        {
            static double? Dps(BuildingDefinition tower) => tower.Damage / tower.Interval;
            return $"{hp}  ·  Range {Change(a.Range, b.Range)}\n" +
                $"Damage {Change(a.Damage, b.Damage)}  ·  Interval {cycle}s\n" +
                $"Base DPS {Change(Dps(a), Dps(b))}  ·  Units only\n{Effect(into)}";
        }
        if (a.Spawns is { } source && b.Spawns is { } target)
        {
            var u = config.Units[source];
            var v = config.Units[target];
            var name = source == target ? $"Same {v.Label}" : $"{u.Label} → {v.Label}";
            var targets = Targets(u) == Targets(v) ? Targets(v) : $"{Targets(u)} → {Targets(v)}";
            var batch = (a.SpawnCount ?? 1) == 1 && (b.SpawnCount ?? 1) == 1
                ? "" : $"Batch {Change(a.SpawnCount ?? 1, b.SpawnCount ?? 1)}  ·  ";
            var demand = config.Food is { } food
                ? $"Food {Change(food.Demands.GetValueOrDefault(from), food.Demands.GetValueOrDefault(into))}"
                : $"Upkeep {Change(a.Upkeep, b.Upkeep)}g";
            return $"{hp}  ·  {demand}\n" +
                $"{name}  ·  {batch}Cycle {cycle}s\n" +
                $"Unit HP {Change(u.Hp, v.Hp)}  ·  Speed {Change(u.Speed, v.Speed)}\n" +
                $"Damage {Change(u.Damage, v.Damage)}  ·  Interval {Change(u.Interval, v.Interval)}s\n" +
                $"{v.AttackKind}  ·  Range {Change(u.AttackRange, v.AttackRange)}\n{targets}";
        }
        var result = $"{hp}\nGold {Change(a.GoldPulse, b.GoldPulse)}  ·  Interval {cycle}s";
        if (config.Food is { } rules && rules.Producers.TryGetValue(from, out var old)
            && rules.Producers.TryGetValue(into, out var next))
            result += $"\nFood {Change(old.Capacity, next.Capacity)}  ·  Range {Change(old.Range, next.Range)}";
        return result;
    }
}
