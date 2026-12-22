using System.Text.Json;
using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Config.ConfigValidatorReading;

namespace BackpackClash.Simulation.Config;

public static class ConfigValidator
{
    private static readonly string[] RootKeys =
    [
        "buildings", "fight", "grid", "keepOrigin", "lossesToEnd", "scarYield", "shop",
        "economy", "influences", "startGold", "stipend", "territory", "units", "upgrades", "winsToEnd",
    ];

    private static readonly string[] FightKeys =
    [
        "avoidBreakCost", "breakCost", "duration", "engageRange", "meleeRange", "neutralTiles",
        "rangedEngageRange", "smashBreakCost", "tick", "towerNeutralReach", "unitSize",
    ];

    private static readonly string[] BuildingKeys =
    [
        "base", "cells", "cost", "damage", "goldPulse", "h", "hp", "interval", "label", "loot", "output", "range",
        "scars", "shape", "spawnCount", "spawns", "upkeep", "upgradeOf", "w",
    ];

    private static readonly string[] UnitKeys =
    [
        "acquisitionRange", "attackBuildings", "attackKind", "attackRange", "damage", "hp", "interval", "label",
        "order", "peelToUnits", "role", "speed",
    ];

    private static readonly string[] UpgradeKeys = ["cost", "into"];
    private static readonly string[] UnitRoles = ["antiCav", "assault", "hq", "raid", "ranged", "siege"];
    private static readonly string[] UnitOrders = ["hunt", "loot", "rush", "siege", "smash"];
    private static readonly string[] UnitAttackKinds = ["melee", "ranged"];

    private sealed class ParsedBuilding
    {
        public required string Id { get; init; }
        public int? W { get; init; }
        public int? H { get; init; }
        public Footprint? Footprint { get; init; }
        public bool HasOutput { get; init; }
        public Maybe<string> Spawns { get; init; } = Maybe<string>.Absent;
        public Maybe<double> Range { get; init; } = Maybe<double>.Absent;
        public Maybe<double> GoldPulse { get; init; } = Maybe<double>.Absent;
        public Maybe<double> Damage { get; init; } = Maybe<double>.Absent;
        public Maybe<double> Upkeep { get; init; } = Maybe<double>.Absent;
        public Maybe<double> Interval { get; init; } = Maybe<double>.Absent;
        public Maybe<double> SpawnCount { get; init; } = Maybe<double>.Absent;
        public bool? Base { get; init; }
        public Maybe<string> UpgradeOf { get; init; } = Maybe<string>.Absent;
        public bool HasSpawns { get; init; }
        public bool HasRange { get; init; }
        public bool HasGold { get; init; }
    }

    private sealed record ParsedUpgrade(string Into, double Cost);

    public static IReadOnlyList<ConfigIssue> ValidateConfig(JsonElement value)
    {
        var issues = new List<ConfigIssue>();
        if (value.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ConfigIssue("type", "$", "Configuration must be an object."));
            return issues;
        }
        RejectUnknown(value, RootKeys, issues);
        var grid = RequireNumber(value, "grid", issues,
            new NumRule { Integer = true, Min = ConfigLimits.Grid.Min, Max = ConfigLimits.Grid.Max });
        RequireNumber(value, "startGold", issues, new NumRule { Min = ConfigLimits.Gold.Min, Max = ConfigLimits.Gold.Max });
        RequireNumber(value, "stipend", issues, new NumRule { Min = ConfigLimits.Gold.Min, Max = ConfigLimits.Gold.Max });
        RequireNumber(value, "scarYield", issues, new NumRule { Min = ConfigLimits.Fraction.Min, Max = ConfigLimits.Fraction.Max });
        RequireNumber(value, "winsToEnd", issues,
            new NumRule { Integer = true, Min = ConfigLimits.Caps.Min, Max = ConfigLimits.Caps.Max });
        RequireNumber(value, "lossesToEnd", issues,
            new NumRule { Integer = true, Min = ConfigLimits.Caps.Min, Max = ConfigLimits.Caps.Max });
        var origin = ReadOrigin(value, issues);
        ReadShop(value, issues);
        var fight = ReadFight(value, issues);
        JsonElement? territoryEl = JsonPlainObject.HasProperty(value, "territory") ? value.GetProperty("territory") : null;
        var units = ReadUnits(value, issues, UnitAttackValidation.TerritoryRequiresUnitAttackFields(territoryEl));
        var schema2 = JsonPlainObject.HasProperty(value, "territory");
        var buildings = ReadBuildings(value, issues, grid is null ? null : (int)grid, schema2);
        var upgrades = ReadUpgrades(value, issues);
        InfluenceConfig.Read(value, issues);
        FoodRules.Read(value, issues);
        if (JsonPlainObject.HasProperty(value, "territory"))
        {
            var buildingFootprints = buildings?.ToDictionary(
                b => b.Key,
                b => ((int?)b.Value.W, (int?)b.Value.H));
            TerritorySectionValidator.ValidateTerritorySection(value.GetProperty("territory"), buildingFootprints, issues);
        }
        if (fight.BreakCost is not null && fight.Smash is not null && fight.BreakCost != fight.Smash)
            issues.Add(new ConfigIssue("contradiction", "fight.breakCost",
                "fight.breakCost must equal fight.smashBreakCost. breakCost is the unused alias of smashBreakCost."));
        if (grid is not null && fight.Neutral is not null && fight.Smash is not null && fight.Avoid is not null)
            CheckFlowDistance(issues, (int)grid, (int)fight.Neutral, (int)fight.Smash, (int)fight.Avoid);
        if (fight.Duration is not null && fight.Tick is not null)
            CheckTickCount(issues, fight.Duration.Value, fight.Tick.Value);
        Relate(issues, grid is null ? null : (int)grid, origin, units, buildings, upgrades);
        return issues;
    }

    public static int LanePathSteps(int grid, int neutralTiles) => (grid + neutralTiles + grid) * grid - 1;

    public static int MaxBreakCost(int grid, int neutralTiles)
    {
        var steps = LanePathSteps(grid, neutralTiles);
        var sentinel = (int)Math.Floor((ConfigLimits.FlowUnreachable - 1) / (double)steps);
        var int32 = (int)Math.Floor(ConfigLimits.FlowInt32Max / (double)steps);
        return Math.Min(sentinel, int32);
    }

    public static bool AccumulatedExceeds(int steps, int edge, long limit)
    {
        if (edge > limit) return true;
        if (steps <= 0) return false;
        return steps > (int)Math.Floor(limit / (double)edge);
    }

    private sealed class ParsedFight
    {
        public double? BreakCost { get; init; }
        public double? Smash { get; init; }
        public double? Avoid { get; init; }
        public double? Tick { get; init; }
        public double? Duration { get; init; }
        public double? Neutral { get; init; }
    }

    private static ParsedFight ReadFight(JsonElement record, List<ConfigIssue> issues)
    {
        var empty = new ParsedFight();
        var fight = RequireObject(record, "fight", issues);
        if (fight is null) return empty;
        RejectUnknown(fight.Value, FightKeys, issues, "fight");
        var step = new NumRule { Integer = true, Min = ConfigLimits.StepCost.Min, Max = ConfigLimits.StepCost.Max };
        var distance = new NumRule
        {
            ExclusiveMin = true, Min = ConfigLimits.Distance.MinExclusive, Max = ConfigLimits.Distance.Max,
        };
        RequireNumber(fight.Value, "unitSize", issues,
            new NumRule { ExclusiveMin = true, Min = ConfigLimits.UnitSize.MinExclusive, Max = ConfigLimits.UnitSize.Max }, "fight");
        RequireNumber(fight.Value, "engageRange", issues, distance, "fight");
        RequireNumber(fight.Value, "rangedEngageRange", issues, distance, "fight");
        RequireNumber(fight.Value, "meleeRange", issues, distance, "fight");
        RequireNumber(fight.Value, "towerNeutralReach", issues,
            new NumRule { Min = ConfigLimits.Reach.Min, Max = ConfigLimits.Reach.Max }, "fight");
        return new ParsedFight
        {
            BreakCost = RequireNumber(fight.Value, "breakCost", issues, step, "fight"),
            Smash = RequireNumber(fight.Value, "smashBreakCost", issues, step, "fight"),
            Avoid = RequireNumber(fight.Value, "avoidBreakCost", issues, step, "fight"),
            Tick = RequireNumber(fight.Value, "tick", issues,
                new NumRule { ExclusiveMin = true, Min = ConfigLimits.Tick.MinExclusive }, "fight"),
            Duration = RequireNumber(fight.Value, "duration", issues,
                new NumRule { ExclusiveMin = true, Min = ConfigLimits.Duration.MinExclusive }, "fight"),
            Neutral = RequireNumber(fight.Value, "neutralTiles", issues,
                new NumRule { Integer = true, Min = ConfigLimits.NeutralTiles.Min, Max = ConfigLimits.NeutralTiles.Max }, "fight"),
        };
    }

    private static (int X, int Y)? ReadOrigin(JsonElement record, List<ConfigIssue> issues)
    {
        var origin = RequireObject(record, "keepOrigin", issues);
        if (origin is null) return null;
        RejectUnknown(origin.Value, ["x", "y"], issues, "keepOrigin");
        var x = RequireNumber(origin.Value, "x", issues,
            new NumRule { Integer = true, Min = ConfigLimits.Origin.Min, Max = ConfigLimits.Origin.Max }, "keepOrigin");
        var y = RequireNumber(origin.Value, "y", issues,
            new NumRule { Integer = true, Min = ConfigLimits.Origin.Min, Max = ConfigLimits.Origin.Max }, "keepOrigin");
        if (x is null || y is null) return null;
        return ((int)x, (int)y);
    }

    private static void ReadShop(JsonElement record, List<ConfigIssue> issues)
    {
        var shop = RequireObject(record, "shop", issues);
        if (shop is null) return;
        RejectUnknown(shop.Value, ["moveFeeFraction"], issues, "shop");
        RequireNumber(shop.Value, "moveFeeFraction", issues,
            new NumRule { Min = ConfigLimits.Fraction.Min, Max = ConfigLimits.Fraction.Max }, "shop");
    }

    private static HashSet<string>? ReadUnits(JsonElement record, List<ConfigIssue> issues, bool requireAttackFields)
    {
        var units = RequireObject(record, "units", issues);
        if (units is null) return null;
        var ids = new HashSet<string>();
        foreach (var prop in units.Value.EnumerateObject())
        {
            var id = prop.Name;
            var path = $"units.{id}";
            if (!Identifier.IsMatch(id))
            {
                issues.Add(new ConfigIssue("type", path,
                    $"{path} must use an identifier of letters and digits, starting with a letter."));
                continue;
            }
            if (prop.Value.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new ConfigIssue("type", path, $"{path} must be an object."));
                continue;
            }
            ids.Add(id);
            var spec = prop.Value;
            RejectUnknown(spec, UnitKeys, issues, path);
            RequireNumber(spec, "hp", issues, new NumRule { ExclusiveMin = true, Min = ConfigLimits.Hp.MinExclusive, Max = ConfigLimits.Hp.Max }, path);
            RequireNumber(spec, "damage", issues, new NumRule { Min = ConfigLimits.Stat.Min, Max = ConfigLimits.Stat.Max }, path);
            RequireNumber(spec, "interval", issues,
                new NumRule { ExclusiveMin = true, Min = ConfigLimits.Interval.MinExclusive, Max = ConfigLimits.Interval.Max }, path);
            RequireNumber(spec, "speed", issues,
                new NumRule { ExclusiveMin = true, Min = ConfigLimits.Speed.MinExclusive, Max = ConfigLimits.Speed.Max }, path);
            RequireEnum(spec, "role", issues, UnitRoles, path);
            RequireEnum(spec, "order", issues, UnitOrders, path);
            RequireBoolean(spec, "peelToUnits", issues, path);
            RequireBoolean(spec, "attackBuildings", issues, path);
            if (UnitAttackValidation.UnitAttackFieldsPartial(spec))
                issues.Add(new ConfigIssue("contradiction", path,
                    $"{path} must declare attackKind, attackRange and acquisitionRange together or omit all three."));
            var declareAttack = requireAttackFields || UnitAttackValidation.UnitAttackFieldsDeclared(spec);
            if (declareAttack)
            {
                RequireEnum(spec, "attackKind", issues, UnitAttackKinds, path);
                RequireNumber(spec, "attackRange", issues,
                    new NumRule { Integer = true, Min = ConfigLimits.Reach.Min + 1, Max = ConfigLimits.Distance.Max }, path);
                RequireNumber(spec, "acquisitionRange", issues,
                    new NumRule { ExclusiveMin = true, Min = ConfigLimits.Distance.MinExclusive, Max = ConfigLimits.Distance.Max }, path);
            }
            RequireLabel(spec, "label", issues, path);
        }
        return ids;
    }

    private static Dictionary<string, ParsedBuilding>? ReadBuildings(
        JsonElement record, List<ConfigIssue> issues, int? grid, bool schema2)
    {
        var buildingsEl = RequireObject(record, "buildings", issues);
        if (buildingsEl is null) return null;
        if (!JsonPlainObject.HasProperty(buildingsEl.Value, ConfigVersion.HeadquartersKind))
            issues.Add(new ConfigIssue("required", $"buildings.{ConfigVersion.HeadquartersKind}",
                $"buildings.{ConfigVersion.HeadquartersKind} is required."));
        var buildings = new Dictionary<string, ParsedBuilding>();
        foreach (var prop in buildingsEl.Value.EnumerateObject())
        {
            var id = prop.Name;
            var path = $"buildings.{id}";
            if (!Identifier.IsMatch(id))
            {
                issues.Add(new ConfigIssue("type", path,
                    $"{path} must use an identifier of letters and digits, starting with a letter."));
                continue;
            }
            if (prop.Value.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new ConfigIssue("type", path, $"{path} must be an object."));
                continue;
            }
            var spec = prop.Value;
            RejectUnknown(spec, BuildingKeys.Distinct().ToArray(), issues, path);
            var footprint = ReadFootprint(spec, issues, path, schema2);
            var w = footprint?.W;
            var h = footprint?.H;
            RequireNumber(spec, "cost", issues, new NumRule { Min = ConfigLimits.Gold.Min, Max = ConfigLimits.Gold.Max }, path);
            RequireNumber(spec, "hp", issues, new NumRule { ExclusiveMin = true, Min = ConfigLimits.Hp.MinExclusive, Max = ConfigLimits.Hp.Max }, path);
            RequireNumber(spec, "loot", issues, new NumRule { Min = ConfigLimits.Stat.Min, Max = ConfigLimits.Stat.Max }, path);
            RequireBoolean(spec, "scars", issues, path);
            RequireLabel(spec, "label", issues, path);
            var parsed = ReadBuildingExtras(spec, issues, path, id, footprint);
            buildings[id] = parsed;
            if (grid is not null && w is not null && h is not null && (w > grid || h > grid))
                issues.Add(new ConfigIssue("contradiction", path,
                    $"{path} footprint {w}×{h} does not fit on a grid of {grid}."));
        }
        return buildings;
    }

    private static ParsedBuilding ReadBuildingExtras(
        JsonElement spec, List<ConfigIssue> issues, string path, string id, Footprint? footprint)
    {
        var hasSpawns = JsonPlainObject.HasProperty(spec, "spawns");
        var hasRange = JsonPlainObject.HasProperty(spec, "range");
        var hasGold = JsonPlainObject.HasProperty(spec, "goldPulse");
        return new ParsedBuilding
        {
            Id = id,
            W = footprint?.W,
            H = footprint?.H,
            Footprint = footprint,
            HasOutput = JsonPlainObject.HasProperty(spec, "output"),
            HasSpawns = hasSpawns,
            HasRange = hasRange,
            HasGold = hasGold,
            Spawns = hasSpawns ? ReadMaybeIdent(spec.GetProperty("spawns"), $"{path}.spawns", issues) : Maybe<string>.Absent,
            Range = hasRange
                ? ReadMaybeNumber(spec.GetProperty("range"), $"{path}.range", issues,
                    new NumRule { ExclusiveMin = true, Min = ConfigLimits.Distance.MinExclusive, Max = ConfigLimits.Distance.Max })
                : Maybe<double>.Absent,
            GoldPulse = hasGold
                ? ReadMaybeNumber(spec.GetProperty("goldPulse"), $"{path}.goldPulse", issues,
                    new NumRule { Min = ConfigLimits.Stat.Min, Max = ConfigLimits.Stat.Max })
                : Maybe<double>.Absent,
            Damage = ReadOptionalNumber(spec, "damage", path, issues, new NumRule { Min = ConfigLimits.Stat.Min, Max = ConfigLimits.Stat.Max }),
            Upkeep = ReadOptionalNumber(spec, "upkeep", path, issues, new NumRule { Min = ConfigLimits.Gold.Min, Max = ConfigLimits.Gold.Max }),
            Interval = ReadOptionalNumber(spec, "interval", path, issues,
                new NumRule { ExclusiveMin = true, Min = ConfigLimits.Interval.MinExclusive, Max = ConfigLimits.Interval.Max }),
            SpawnCount = ReadOptionalNumber(spec, "spawnCount", path, issues,
                new NumRule { Integer = true, Min = ConfigLimits.SpawnCount.Min, Max = ConfigLimits.SpawnCount.Max }),
            Base = ReadOptionalBoolean(spec, "base", path, issues),
            UpgradeOf = JsonPlainObject.HasProperty(spec, "upgradeOf")
                ? ReadMaybeIdent(spec.GetProperty("upgradeOf"), $"{path}.upgradeOf", issues)
                : Maybe<string>.Absent,
        };
    }

    private static Dictionary<string, List<ParsedUpgrade>>? ReadUpgrades(JsonElement record, List<ConfigIssue> issues)
    {
        var upgradesEl = RequireObject(record, "upgrades", issues);
        if (upgradesEl is null) return null;
        var upgrades = new Dictionary<string, List<ParsedUpgrade>>();
        foreach (var prop in upgradesEl.Value.EnumerateObject())
        {
            var id = prop.Name;
            var path = $"upgrades.{id}";
            if (!Identifier.IsMatch(id))
            {
                issues.Add(new ConfigIssue("type", path,
                    $"{path} must use an identifier of letters and digits, starting with a letter."));
                continue;
            }
            if (prop.Value.ValueKind != JsonValueKind.Array)
            {
                issues.Add(new ConfigIssue("type", path, $"{path} must be an array."));
                continue;
            }
            var parsed = new List<ParsedUpgrade>();
            var index = 0;
            foreach (var row in prop.Value.EnumerateArray())
            {
                var rowPath = $"{path}[{index}]";
                if (row.ValueKind != JsonValueKind.Object)
                {
                    issues.Add(new ConfigIssue("type", rowPath, $"{rowPath} must be an object."));
                    index++;
                    continue;
                }
                RejectUnknown(row, UpgradeKeys, issues, rowPath);
                var into = RequireIdent(row, "into", issues, rowPath);
                var cost = RequireNumber(row, "cost", issues, new NumRule { Min = ConfigLimits.Gold.Min, Max = ConfigLimits.Gold.Max }, rowPath);
                if (into is not null && cost is not null) parsed.Add(new ParsedUpgrade(into, cost.Value));
                index++;
            }
            upgrades[id] = parsed;
        }
        return upgrades;
    }

    private static void Relate(
        List<ConfigIssue> issues,
        int? grid,
        (int X, int Y)? origin,
        HashSet<string>? units,
        Dictionary<string, ParsedBuilding>? buildings,
        Dictionary<string, List<ParsedUpgrade>>? upgrades)
    {
        if (buildings is null || units is null || upgrades is null) return;
        if (buildings.TryGetValue(ConfigVersion.HeadquartersKind, out var keep) && grid is not null && origin is not null
            && keep.W is not null && keep.H is not null)
        {
            if (origin.Value.X + keep.W > grid || origin.Value.Y + keep.H > grid)
                issues.Add(new ConfigIssue("contradiction", "keepOrigin",
                    $"keep at keepOrigin ({origin.Value.X}, {origin.Value.Y}) with footprint {keep.W}×{keep.H} does not fit on a {grid}×{grid} grid."));
        }
        foreach (var (id, building) in buildings)
        {
            CheckClass(issues, id, building, units);
            CheckSpecialization(issues, id, building, buildings, upgrades);
        }
        var claimed = new Dictionary<string, string>();
        foreach (var (baseId, options) in upgrades)
        {
            if (!buildings.ContainsKey(baseId))
                issues.Add(new ConfigIssue("reference", $"upgrades.{baseId}",
                    $"upgrades.{baseId} refers to unknown building \"{baseId}\"."));
            buildings.TryGetValue(baseId, out var parent);
            var seen = new HashSet<string>();
            for (var index = 0; index < options.Count; index++)
            {
                var option = options[index];
                var path = $"upgrades.{baseId}[{index}].into";
                if (seen.Contains(option.Into))
                    issues.Add(new ConfigIssue("duplicate", path, $"{path} repeats specialization \"{option.Into}\"."));
                else if (claimed.TryGetValue(option.Into, out var other))
                    issues.Add(new ConfigIssue("duplicate", path,
                        $"{path} names \"{option.Into}\", which is already an upgrade of {other}."));
                else claimed[option.Into] = baseId;
                seen.Add(option.Into);
                if (option.Into == ConfigVersion.HeadquartersKind)
                    issues.Add(new ConfigIssue("contradiction", path,
                        $"{path} cannot specialize a building into {ConfigVersion.HeadquartersKind}."));
                if (!buildings.TryGetValue(option.Into, out var target))
                {
                    issues.Add(new ConfigIssue("reference", path, $"{path} refers to unknown building \"{option.Into}\"."));
                    continue;
                }
                if (target.UpgradeOf.Status == MaybeStatus.Ok && target.UpgradeOf.Value != baseId)
                    issues.Add(new ConfigIssue("contradiction", path,
                        $"{path} names \"{option.Into}\", whose upgradeOf is \"{target.UpgradeOf.Value}\" rather than \"{baseId}\"."));
                if (target.UpgradeOf.Status == MaybeStatus.Absent)
                    issues.Add(new ConfigIssue("contradiction", path,
                        $"{path} names \"{option.Into}\", which does not set upgradeOf to \"{baseId}\"."));
                if (parent?.Footprint is not null && target.Footprint is not null
                    && !FootprintGeometry.SameFootprint(parent.Footprint, target.Footprint))
                    issues.Add(new ConfigIssue("contradiction", $"buildings.{option.Into}",
                        FootprintMismatch(option.Into, target, baseId, parent)));
            }
        }
    }

    private static string FootprintMismatch(string into, ParsedBuilding target, string baseId, ParsedBuilding parent)
    {
        var rects = target.Footprint!.Cells.Length == target.W! * target.H!
                    && parent.Footprint!.Cells.Length == parent.W! * parent.H!;
        var sizes = rects
            ? $"footprint {target.W}×{target.H} does not match {baseId} footprint {parent.W}×{parent.H}"
            : $"occupied cells or output do not match {baseId}";
        return $"buildings.{into} {sizes}. Specializations keep the base footprint.";
    }

    private static void CheckClass(List<ConfigIssue> issues, string id, ParsedBuilding building, HashSet<string> units)
    {
        var markers = (building.HasSpawns ? 1 : 0) + (building.HasRange ? 1 : 0) + (building.HasGold ? 1 : 0);
        if (markers > 1)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}",
                $"buildings.{id} sets more than one of spawns, range, and goldPulse. Those markers are mutually exclusive."));
        if (building.HasOutput && !building.HasSpawns)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}.output",
                $"buildings.{id}.output needs spawns. Only a military building has an output tile."));
        if (building.HasSpawns && !building.HasOutput && building.Footprint is not null
            && !FootprintGeometry.IsSolidRectangle(building.Footprint))
            issues.Add(new ConfigIssue("required", $"buildings.{id}.output",
                $"buildings.{id}.output is required. An irregular military footprint has no midpoint to calculate."));
        if (id == ConfigVersion.HeadquartersKind && markers > 0)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}",
                $"buildings.{id} cannot produce units, pulse gold, or attack. It is only the headquarters."));
        if (id == ConfigVersion.WallKind && markers > 0)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}",
                $"buildings.{id} is the obstacle kind and cannot also be an economy, military, or tower building."));
        if (building.SpawnCount.Status != MaybeStatus.Absent && !building.HasSpawns)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}.spawnCount",
                $"buildings.{id}.spawnCount is set without spawns. spawnCount is the military batch size."));
        if (building.Upkeep.Status != MaybeStatus.Absent && !building.HasSpawns)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}.upkeep",
                $"buildings.{id}.upkeep is set without spawns. upkeep is the gold paid when a military pulse fires."));
        if (building.Damage.Status != MaybeStatus.Absent && !building.HasRange)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}.damage",
                $"buildings.{id}.damage is set without range. Building damage is tower damage."));
        if (building.Spawns.Status == MaybeStatus.Ok && !units.Contains(building.Spawns.Value!))
            issues.Add(new ConfigIssue("reference", $"buildings.{id}.spawns",
                $"buildings.{id}.spawns refers to unknown unit \"{building.Spawns.Value}\"."));
        if (markers != 1) return;
        if (building.HasSpawns && building.Spawns.Status == MaybeStatus.Ok)
        {
            RequireCompanion(issues, building.Interval, $"buildings.{id}.interval", "spawns");
            RequireCompanion(issues, building.Upkeep, $"buildings.{id}.upkeep", "spawns");
        }
        if (building.HasRange && building.Range.Status == MaybeStatus.Ok)
        {
            RequireCompanion(issues, building.Interval, $"buildings.{id}.interval", "range");
            RequireCompanion(issues, building.Damage, $"buildings.{id}.damage", "range");
        }
        if (building.HasGold && building.GoldPulse.Status == MaybeStatus.Ok)
            RequireCompanion(issues, building.Interval, $"buildings.{id}.interval", "goldPulse");
    }

    private static void RequireCompanion(List<ConfigIssue> issues, Maybe<double> field, string path, string marker)
    {
        if (field.Status == MaybeStatus.Absent)
            issues.Add(new ConfigIssue("required", path, $"{path} is required when {marker} is set."));
    }

    private static void CheckSpecialization(
        List<ConfigIssue> issues, string id, ParsedBuilding building,
        Dictionary<string, ParsedBuilding> buildings, Dictionary<string, List<ParsedUpgrade>> upgrades)
    {
        if (id == ConfigVersion.HeadquartersKind && building.Base == true)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}.base",
                $"buildings.{id} cannot be a shop building. The run places the headquarters."));
        if (building.UpgradeOf.Status != MaybeStatus.Ok) return;
        var parentId = building.UpgradeOf.Value!;
        if (id == ConfigVersion.HeadquartersKind)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}.upgradeOf",
                $"buildings.{id} cannot be a specialization."));
        if (building.Base == true)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}",
                $"buildings.{id} cannot be a shop base and a specialization."));
        if (parentId == id)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}.upgradeOf",
                $"buildings.{id}.upgradeOf cannot name itself."));
        if (!buildings.ContainsKey(parentId))
        {
            issues.Add(new ConfigIssue("reference", $"buildings.{id}.upgradeOf",
                $"buildings.{id}.upgradeOf refers to unknown building \"{parentId}\"."));
            return;
        }
        var parent = buildings[parentId];
        if (parent.UpgradeOf.Status == MaybeStatus.Ok)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}.upgradeOf",
                $"buildings.{id}.upgradeOf chains through \"{parentId}\", which is itself a specialization. Schema 1 upgrades are one step."));
        var listed = upgrades.TryGetValue(parentId, out var options) && options.Any(o => o.Into == id);
        if (!listed)
            issues.Add(new ConfigIssue("contradiction", $"buildings.{id}.upgradeOf",
                $"buildings.{id}.upgradeOf is \"{parentId}\", but upgrades.{parentId} does not list it."));
    }

    private static void CheckFlowDistance(List<ConfigIssue> issues, int grid, int neutral, int smash, int avoid)
    {
        var steps = LanePathSteps(grid, neutral);
        var edge = Math.Max(ConfigLimits.OpenTileCost, Math.Max(smash, avoid));
        var exceedsSentinel = AccumulatedExceeds(steps, edge, ConfigLimits.FlowUnreachable - 1);
        var exceedsInt32 = AccumulatedExceeds(steps, edge, ConfigLimits.FlowInt32Max);
        if (!exceedsSentinel && !exceedsInt32) return;
        var path = avoid > smash ? "fight.avoidBreakCost" : "fight.smashBreakCost";
        var width = grid + neutral + grid;
        issues.Add(new ConfigIssue("contradiction", path,
            $"{path} of {edge} can sum to more than a flow field can store over {steps} steps on a {width}×{grid} lane. Distances live in an Int32Array (at most {ConfigLimits.FlowInt32Max}) and a distance of {ConfigLimits.FlowUnreachable} or more is unreachable."));
    }

    private static void CheckTickCount(List<ConfigIssue> issues, double duration, double tick)
    {
        var ratio = duration / tick;
        var ticks = double.IsFinite(ratio) ? (int)Math.Round(ratio) : int.MaxValue;
        if (ticks >= 1 && ticks <= ConfigLimits.MaxSimTicks) return;
        var shown = double.IsFinite(ratio) ? ticks.ToString() : "a non-finite count";
        issues.Add(new ConfigIssue("contradiction", "fight.duration",
            $"fight.duration {duration} and fight.tick {tick} round to {shown} ticks. The fight loop runs Math.round(duration / tick) iterations, from 1 to {ConfigLimits.MaxSimTicks}."));
    }
}