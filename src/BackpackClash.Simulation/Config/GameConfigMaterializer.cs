using System.Collections.Immutable;
using System.Text.Json;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.Config;

internal static class GameConfigMaterializer
{
    public static GameConfigRoot Materialize(JsonElement body, bool schema2)
    {
        var grid = body.GetProperty("grid").GetInt32();
        var keep = body.GetProperty("keepOrigin");
        var fight = body.GetProperty("fight");
        var shop = body.GetProperty("shop");

        var keepOrigin = new KeepOrigin(keep.GetProperty("x").GetInt32(), keep.GetProperty("y").GetInt32());
        var shopConfig = new ShopConfig(shop.GetProperty("moveFeeFraction").GetDouble());
        var combat = new CombatConfig(
            fight.GetProperty("tick").GetDouble(),
            fight.GetProperty("duration").GetDouble(),
            fight.GetProperty("breakCost").GetDouble(),
            fight.GetProperty("smashBreakCost").GetDouble(),
            fight.GetProperty("avoidBreakCost").GetDouble(),
            fight.GetProperty("neutralTiles").GetInt32(),
            fight.GetProperty("unitSize").GetDouble(),
            fight.GetProperty("engageRange").GetDouble(),
            fight.GetProperty("rangedEngageRange").GetDouble(),
            fight.GetProperty("meleeRange").GetDouble(),
            fight.GetProperty("towerNeutralReach").GetInt32());

        var buildingsElement = body.GetProperty("buildings");
        var buildingKindOrder = buildingsElement.EnumerateObject().Select(p => p.Name).ToImmutableArray();
        var buildings = ConfigImmutability.Freeze(MaterializeBuildings(buildingsElement, schema2));
        var units = ConfigImmutability.Freeze(MaterializeUnits(body.GetProperty("units")));
        var upgrades = ConfigImmutability.Freeze(MaterializeUpgrades(body.GetProperty("upgrades")));
        TerritoryConfig? territory = JsonPlainObject.HasProperty(body, "territory")
            ? MaterializeTerritory(body.GetProperty("territory"))
            : null;

        return new GameConfigRoot(
            body,
            grid,
            body.GetProperty("startGold").GetDouble(),
            body.GetProperty("stipend").GetDouble(),
            body.GetProperty("scarYield").GetDouble(),
            body.GetProperty("winsToEnd").GetInt32(),
            body.GetProperty("lossesToEnd").GetInt32(),
            keepOrigin,
            shopConfig,
            combat,
            buildingKindOrder,
            buildings,
            units,
            upgrades,
            territory);
    }

    private static Dictionary<string, BuildingDefinition> MaterializeBuildings(JsonElement map, bool schema2)
    {
        var result = new Dictionary<string, BuildingDefinition>(StringComparer.Ordinal);
        foreach (var prop in map.EnumerateObject())
        {
            var spec = prop.Value;
            var footprint = ConfigValidatorReading.ReadFootprint(spec, [], $"buildings.{prop.Name}", schema2)
                            ?? throw new InvalidOperationException($"Footprint missing for validated building {prop.Name}.");
            var isMilitary = JsonPlainObject.HasProperty(spec, "spawns");
            footprint = MilitaryFootprintMaterializer.EnsureRotationZeroOutput(footprint, isMilitary);
            var shape = spec.GetProperty("shape").GetString() == "cells" ? BuildingShapeKind.Cells : BuildingShapeKind.Rect;
            result[prop.Name] = new BuildingDefinition(
                prop.Name,
                spec.GetProperty("label").GetString()!,
                spec.GetProperty("cost").GetDouble(),
                spec.GetProperty("hp").GetDouble(),
                spec.GetProperty("loot").GetDouble(),
                spec.GetProperty("scars").GetBoolean(),
                shape,
                footprint,
                JsonPlainObject.HasProperty(spec, "base") ? spec.GetProperty("base").GetBoolean() : null,
                JsonPlainObject.HasProperty(spec, "upgradeOf") ? spec.GetProperty("upgradeOf").GetString() : null,
                JsonPlainObject.HasProperty(spec, "spawns") ? spec.GetProperty("spawns").GetString() : null,
                OptionalDouble(spec, "spawnCount"),
                OptionalDouble(spec, "range"),
                OptionalDouble(spec, "damage"),
                OptionalDouble(spec, "goldPulse"),
                OptionalDouble(spec, "interval"),
                OptionalDouble(spec, "upkeep"));
        }
        return result;
    }

    private static Dictionary<string, UnitDefinition> MaterializeUnits(JsonElement map)
    {
        var result = new Dictionary<string, UnitDefinition>(StringComparer.Ordinal);
        foreach (var prop in map.EnumerateObject())
        {
            var spec = prop.Value;
            result[prop.Name] = new UnitDefinition(
                prop.Name,
                spec.GetProperty("hp").GetDouble(),
                spec.GetProperty("damage").GetDouble(),
                spec.GetProperty("interval").GetDouble(),
                spec.GetProperty("speed").GetDouble(),
                ParseRole(spec.GetProperty("role").GetString()!),
                ParseOrder(spec.GetProperty("order").GetString()!),
                spec.GetProperty("peelToUnits").GetBoolean(),
                spec.GetProperty("attackBuildings").GetBoolean(),
                spec.GetProperty("label").GetString()!,
                JsonPlainObject.HasProperty(spec, "attackKind")
                    ? ParseAttackKind(spec.GetProperty("attackKind").GetString()!)
                    : null,
                JsonPlainObject.HasProperty(spec, "attackRange") ? spec.GetProperty("attackRange").GetInt32() : null,
                JsonPlainObject.HasProperty(spec, "acquisitionRange") ? spec.GetProperty("acquisitionRange").GetDouble() : null);
        }
        return result;
    }

    private static Dictionary<string, ImmutableArray<UpgradeOption>> MaterializeUpgrades(JsonElement map)
    {
        var result = new Dictionary<string, ImmutableArray<UpgradeOption>>(StringComparer.Ordinal);
        foreach (var prop in map.EnumerateObject())
        {
            var options = prop.Value.EnumerateArray()
                .Select(row => new UpgradeOption(row.GetProperty("into").GetString()!, row.GetProperty("cost").GetDouble()))
                .ToImmutableArray();
            result[prop.Name] = options;
        }
        return result;
    }

    private static TerritoryConfig MaterializeTerritory(JsonElement section)
    {
        if (section.GetProperty("mode").GetString() == "legacy")
            return new TerritoryConfig.Legacy();

        var limitsEl = section.GetProperty("limits");
        var limits = new TerritoryLimitsConfig(
            limitsEl.GetProperty("maxWidth").GetInt32(),
            limitsEl.GetProperty("maxHeight").GetInt32(),
            JsonPlainObject.HasProperty(limitsEl, "minAttachmentTiles")
                ? limitsEl.GetProperty("minAttachmentTiles").GetInt32()
                : null);

        var terrain = new Dictionary<string, TerrainKindProperties>(StringComparer.Ordinal);
        foreach (var prop in section.GetProperty("terrain").EnumerateObject())
            terrain[prop.Name] = ParseTerrainKind(prop.Name, prop.Value);

        var pricingEl = section.GetProperty("pricing");
        var modifiers = new Dictionary<string, double>(StringComparer.Ordinal);
        if (JsonPlainObject.HasProperty(pricingEl, "terrainModifiers"))
        {
            foreach (var prop in pricingEl.GetProperty("terrainModifiers").EnumerateObject())
                modifiers[prop.Name] = prop.Value.GetDouble();
        }
        var pricing = new PricingConfig(
            pricingEl.GetProperty("baseTilePrice").GetDouble(),
            pricingEl.GetProperty("expansionRate").GetDouble(),
            ConfigImmutability.Freeze(modifiers));

        var marketEl = section.GetProperty("market");
        var market = new MarketConfig(
            marketEl.GetProperty("offerCount").GetInt32(),
            marketEl.GetProperty("maxGenerationAttempts").GetInt32(),
            marketEl.GetProperty("refresh").GetString()!,
            JsonPlainObject.HasProperty(marketEl, "reroll")
                ? marketEl.GetProperty("reroll").GetProperty("cost").GetDouble()
                : null);

        var starting = MaterializeStarting(section.GetProperty("starting"));
        var parcel = MaterializeParcel(section.GetProperty("parcel"));
        var battlefield = MaterializeBattlefield(section.GetProperty("battlefield"));
        var fullMap = MaterializeFullMap(section.GetProperty("fullMap"));

        var construction = new Dictionary<string, BuildingTerrainRule>(StringComparer.Ordinal);
        if (JsonPlainObject.HasProperty(section, "constructionRules"))
        {
            foreach (var prop in section.GetProperty("constructionRules").EnumerateObject())
            {
                var allowed = prop.Value.GetProperty("allowedTerrain").EnumerateArray()
                    .Select(el => el.GetString()!)
                    .ToImmutableArray();
                construction[prop.Name] = new BuildingTerrainRule(allowed);
            }
        }

        return new TerritoryConfig.Procedural(new ProceduralTerritoryConfig(
            limits,
            ConfigImmutability.Freeze(terrain),
            pricing,
            market,
            starting,
            parcel,
            battlefield,
            fullMap,
            ConfigImmutability.Freeze(construction)));
    }

    private static StartingTerritoryConfig MaterializeStarting(JsonElement el)
    {
        var shapeEl = el.GetProperty("shape");
        var shape = new StartingShapeConfig(
            shapeEl.GetProperty("minFillRatio").GetDouble(),
            shapeEl.GetProperty("maxFillRatio").GetDouble(),
            shapeEl.GetProperty("maxAspectRatio").GetDouble(),
            shapeEl.GetProperty("minThickness").GetDouble());
        var buildableEl = el.GetProperty("buildable");
        var buildable = new StartingBuildableConfig(
            buildableEl.GetProperty("minTiles").GetDouble(),
            buildableEl.GetProperty("minRectWidth").GetInt32(),
            buildableEl.GetProperty("minRectHeight").GetInt32(),
            JsonPlainObject.HasProperty(buildableEl, "minFraction")
                ? buildableEl.GetProperty("minFraction").GetDouble()
                : null);
        var terrain = MaterializeTerrainParams(el.GetProperty("terrain"));
        TileRange? tileRange = null;
        if (JsonPlainObject.HasProperty(el, "tileRange"))
        {
            var tr = el.GetProperty("tileRange");
            tileRange = new TileRange(tr.GetProperty("min").GetInt32(), tr.GetProperty("max").GetInt32());
        }
        int? tileCount = JsonPlainObject.HasProperty(el, "tileCount") ? el.GetProperty("tileCount").GetInt32() : null;
        int? maxAttempts = JsonPlainObject.HasProperty(el, "maxAttempts") ? el.GetProperty("maxAttempts").GetInt32() : null;
        StartingAcceptanceConfig? acceptance = JsonPlainObject.HasProperty(el, "acceptance")
            ? MaterializeStartingAcceptance(el.GetProperty("acceptance"))
            : null;
        return new StartingTerritoryConfig(shape, buildable, terrain, tileRange, tileCount, maxAttempts, acceptance);
    }

    private static ParcelGenerationConfig MaterializeParcel(JsonElement el)
    {
        var shapeEl = el.GetProperty("shape");
        var weightsEl = shapeEl.GetProperty("weights");
        var shapeWeights = new ParcelShapeWeights(
            JsonPlainObject.HasProperty(weightsEl, "rectangle") ? weightsEl.GetProperty("rectangle").GetDouble() : null,
            JsonPlainObject.HasProperty(weightsEl, "elongated") ? weightsEl.GetProperty("elongated").GetDouble() : null,
            JsonPlainObject.HasProperty(weightsEl, "lShaped") ? weightsEl.GetProperty("lShaped").GetDouble() : null,
            JsonPlainObject.HasProperty(weightsEl, "stepped") ? weightsEl.GetProperty("stepped").GetDouble() : null);
        var shape = new ParcelShapeConfig(
            shapeWeights,
            shapeEl.GetProperty("compactMaxAspect").GetDouble(),
            shapeEl.GetProperty("elongatedMinAspect").GetDouble(),
            shapeEl.GetProperty("steppedMinFill").GetDouble());
        ParcelBuildableConfig? buildable = null;
        if (JsonPlainObject.HasProperty(el, "buildable"))
        {
            var b = el.GetProperty("buildable");
            var rects = JsonPlainObject.HasProperty(b, "rects")
                ? b.GetProperty("rects").EnumerateArray().Select(r => new ParcelRectRequirement(
                    r.GetProperty("minParcelTiles").GetInt32(),
                    r.GetProperty("width").GetInt32(),
                    r.GetProperty("height").GetInt32())).ToImmutableArray()
                : ImmutableArray<ParcelRectRequirement>.Empty;
            buildable = new ParcelBuildableConfig(
                JsonPlainObject.HasProperty(b, "minTiles") ? b.GetProperty("minTiles").GetDouble() : null,
                JsonPlainObject.HasProperty(b, "minFraction") ? b.GetProperty("minFraction").GetDouble() : null,
                rects);
        }
        int? maxAttempts = JsonPlainObject.HasProperty(el, "maxAttempts") ? el.GetProperty("maxAttempts").GetInt32() : null;
        return new ParcelGenerationConfig(
            el.GetProperty("minTiles").GetInt32(),
            el.GetProperty("maxTiles").GetInt32(),
            el.GetProperty("maxWidth").GetInt32(),
            el.GetProperty("maxHeight").GetInt32(),
            shape,
            MaterializeTerrainParams(el.GetProperty("terrain")),
            buildable,
            maxAttempts);
    }

    private static BattlefieldTerritoryConfig MaterializeBattlefield(JsonElement el)
    {
        var neutralEl = el.GetProperty("neutral");
        var clusterEl = neutralEl.GetProperty("cluster");
        var neutralTerrain = new Dictionary<string, NeutralTerrainFractionWeights>(StringComparer.Ordinal);
        foreach (var prop in neutralEl.GetProperty("terrain").EnumerateObject())
        {
            neutralTerrain[prop.Name] = new NeutralTerrainFractionWeights(
                prop.Value.GetProperty("weight").GetDouble(),
                prop.Value.GetProperty("minFraction").GetDouble(),
                prop.Value.GetProperty("maxFraction").GetDouble());
        }
        var neutral = new NeutralBattlefieldConfig(
            neutralEl.GetProperty("regions").EnumerateArray().Select(v => v.GetString()!).ToImmutableArray(),
            ConfigImmutability.Freeze(neutralTerrain),
            new NeutralClusterConfig(
                clusterEl.GetProperty("probability").GetDouble(),
                clusterEl.GetProperty("minSize").GetInt32(),
                clusterEl.GetProperty("maxSize").GetInt32()),
            neutralEl.GetProperty("minTraversableFraction").GetDouble(),
            neutralEl.GetProperty("minRoutes").GetInt32(),
            neutralEl.GetProperty("maxAttempts").GetInt32());
        var separationEl = el.GetProperty("separation");
        return new BattlefieldTerritoryConfig(
            el.GetProperty("combatRules").GetString()!,
            el.GetProperty("maxWidth").GetInt32(),
            el.GetProperty("maxHeight").GetInt32(),
            el.GetProperty("minHeight").GetInt32(),
            new BattlefieldSeparation(separationEl.GetProperty("min").GetInt32(), separationEl.GetProperty("max").GetInt32()),
            neutral);
    }

    private static FullMapTerritoryConfig MaterializeFullMap(JsonElement el)
    {
        var pricingEl = el.GetProperty("pricing");
        var pricing = new FullMapPricingConfig(
            pricingEl.GetProperty("basePrice").GetInt32(),
            pricingEl.GetProperty("priceIncreaseInterval").GetInt32(),
            pricingEl.GetProperty("priceIncreaseAmount").GetInt32());
        return new FullMapTerritoryConfig(
            el.GetProperty("width").GetInt32(),
            el.GetProperty("height").GetInt32(),
            el.GetProperty("neutralWidth").GetInt32(),
            el.GetProperty("version").GetString()!,
            el.GetProperty("freeUnlocksPerReward").GetInt32(),
            el.GetProperty("maxAttempts").GetInt32(),
            pricing,
            MaterializeMapClusterRegion(el.GetProperty("land")),
            MaterializeMapClusterRegion(el.GetProperty("neutral")));
    }

    private static MapClusterTerrainRegion MaterializeMapClusterRegion(JsonElement el)
    {
        var groups = new Dictionary<string, GroupSizeRange>(StringComparer.Ordinal);
        foreach (var prop in el.GetProperty("groups").EnumerateObject())
            groups[prop.Name] = new GroupSizeRange(prop.Value.GetProperty("min").GetInt32(), prop.Value.GetProperty("max").GetInt32());
        return new MapClusterTerrainRegion(
            ParseWeights(el.GetProperty("weights")),
            JsonPlainObject.HasProperty(el, "weightJitter") ? el.GetProperty("weightJitter").GetDouble() : null,
            JsonPlainObject.HasProperty(el, "composition") ? MaterializeComposition(el.GetProperty("composition")) : null,
            ConfigImmutability.Freeze(groups));
    }

    private static TerrainGenerationParams MaterializeTerrainParams(JsonElement el) =>
        new(
            ParseWeights(el.GetProperty("weights")),
            el.GetProperty("clustering").GetDouble(),
            JsonPlainObject.HasProperty(el, "weightJitter") ? el.GetProperty("weightJitter").GetDouble() : null,
            JsonPlainObject.HasProperty(el, "composition") ? MaterializeComposition(el.GetProperty("composition")) : null);

    private static ImmutableDictionary<string, double> ParseWeights(JsonElement el)
    {
        var weights = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var prop in el.EnumerateObject()) weights[prop.Name] = prop.Value.GetDouble();
        return ConfigImmutability.Freeze(weights);
    }

    private static CompositionConstraints MaterializeComposition(JsonElement el)
    {
        var min = JsonPlainObject.HasProperty(el, "min")
            ? ConfigImmutability.Freeze(el.GetProperty("min").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble()))
            : ImmutableDictionary<string, double>.Empty;
        var max = JsonPlainObject.HasProperty(el, "max")
            ? ConfigImmutability.Freeze(el.GetProperty("max").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble()))
            : ImmutableDictionary<string, double>.Empty;
        var groups = JsonPlainObject.HasProperty(el, "groups")
            ? el.GetProperty("groups").EnumerateArray().Select(g =>
            {
                var kinds = g.GetProperty("kinds").EnumerateArray().Select(k => k.GetString()!).ToImmutableArray();
                double? gMin = JsonPlainObject.HasProperty(g, "min") ? g.GetProperty("min").GetDouble() : null;
                double? gMax = JsonPlainObject.HasProperty(g, "max") ? g.GetProperty("max").GetDouble() : null;
                return new TerrainCompositionGroup(kinds, gMin, gMax);
            }).ToImmutableArray()
            : ImmutableArray<TerrainCompositionGroup>.Empty;
        return new CompositionConstraints(min, max, groups);
    }

    private static StartingAcceptanceConfig MaterializeStartingAcceptance(JsonElement el)
    {
        ImmutableDictionary<string, double>? maxTerrain = JsonPlainObject.HasProperty(el, "maxTerrainFraction")
            ? ConfigImmutability.Freeze(el.GetProperty("maxTerrainFraction").EnumerateObject()
                .ToDictionary(p => p.Name, p => p.Value.GetDouble()))
            : null;
        return new StartingAcceptanceConfig(
            JsonPlainObject.HasProperty(el, "minBuildableFraction") ? el.GetProperty("minBuildableFraction").GetDouble() : null,
            JsonPlainObject.HasProperty(el, "minLargestBuildableRectArea") ? el.GetProperty("minLargestBuildableRectArea").GetDouble() : null,
            JsonPlainObject.HasProperty(el, "minFrontierTiles") ? el.GetProperty("minFrontierTiles").GetInt32() : null,
            maxTerrain);
    }

    private static TerrainKindProperties ParseTerrainKind(string kind, JsonElement el)
    {
        var construction = el.GetProperty("construction").GetString() switch
        {
            "allowed" => ConstructionRuleKind.Allowed,
            "requires-clearing" => ConstructionRuleKind.RequiresClearing,
            "blocked" => ConstructionRuleKind.Blocked,
            _ => ConstructionRuleKind.Blocked,
        };
        var movementEl = el.GetProperty("movement");
        var movement = movementEl.GetProperty("blocksMovement").GetBoolean()
            ? new TerrainMovementRule(true, 1)
            : new TerrainMovementRule(false, movementEl.GetProperty("speedModifier").GetDouble());
        var rangedEl = el.GetProperty("ranged");
        var ranged = new TerrainRangedRule(
            rangedEl.GetProperty("blocksOutgoing").GetBoolean(),
            rangedEl.GetProperty("blocksIncoming").GetBoolean(),
            rangedEl.GetProperty("blocksThrough").GetBoolean());
        var clearingEl = el.GetProperty("clearing");
        var clearing = clearingEl.GetProperty("clearable").GetBoolean()
            ? new TerrainClearingRule(true, clearingEl.GetProperty("cost").GetDouble(),
                clearingEl.GetProperty("becomes").GetString())
            : new TerrainClearingRule(false, 0, null);
        return new TerrainKindProperties(kind, construction, movement, ranged, clearing, el.GetProperty("foodBonus").GetDouble());
    }

    private static double? OptionalDouble(JsonElement el, string key) =>
        JsonPlainObject.HasProperty(el, key) ? el.GetProperty(key).GetDouble() : null;

    private static UnitRoleKind ParseRole(string value) => value switch
    {
        "hq" => UnitRoleKind.Hq,
        "raid" => UnitRoleKind.Raid,
        "assault" => UnitRoleKind.Assault,
        "ranged" => UnitRoleKind.Ranged,
        "siege" => UnitRoleKind.Siege,
        "antiCav" => UnitRoleKind.AntiCav,
        _ => throw new InvalidOperationException($"Unknown unit role {value}"),
    };

    private static UnitOrderKind ParseOrder(string value) => value switch
    {
        "smash" => UnitOrderKind.Smash,
        "rush" => UnitOrderKind.Rush,
        "hunt" => UnitOrderKind.Hunt,
        "loot" => UnitOrderKind.Loot,
        "siege" => UnitOrderKind.Siege,
        _ => throw new InvalidOperationException($"Unknown unit order {value}"),
    };

    private static UnitAttackKind ParseAttackKind(string value) => value switch
    {
        "melee" => UnitAttackKind.Melee,
        "ranged" => UnitAttackKind.Ranged,
        _ => throw new InvalidOperationException($"Unknown attack kind {value}"),
    };
}