using System.Text.Json;
using BackpackClash.Simulation.Geometry;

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

        var buildings = MaterializeBuildings(body.GetProperty("buildings"), schema2);
        var units = MaterializeUnits(body.GetProperty("units"));
        var upgrades = MaterializeUpgrades(body.GetProperty("upgrades"));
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
            var role = ParseRole(spec.GetProperty("role").GetString()!);
            var order = ParseOrder(spec.GetProperty("order").GetString()!);
            UnitAttackKind? attackKind = JsonPlainObject.HasProperty(spec, "attackKind")
                ? ParseAttackKind(spec.GetProperty("attackKind").GetString()!)
                : null;
            result[prop.Name] = new UnitDefinition(
                prop.Name,
                spec.GetProperty("hp").GetDouble(),
                spec.GetProperty("damage").GetDouble(),
                spec.GetProperty("interval").GetDouble(),
                spec.GetProperty("speed").GetDouble(),
                role,
                order,
                spec.GetProperty("peelToUnits").GetBoolean(),
                spec.GetProperty("attackBuildings").GetBoolean(),
                spec.GetProperty("label").GetString()!,
                attackKind,
                JsonPlainObject.HasProperty(spec, "attackRange") ? spec.GetProperty("attackRange").GetInt32() : null,
                JsonPlainObject.HasProperty(spec, "acquisitionRange") ? spec.GetProperty("acquisitionRange").GetDouble() : null);
        }
        return result;
    }

    private static Dictionary<string, IReadOnlyList<UpgradeOption>> MaterializeUpgrades(JsonElement map)
    {
        var result = new Dictionary<string, IReadOnlyList<UpgradeOption>>(StringComparer.Ordinal);
        foreach (var prop in map.EnumerateObject())
        {
            var options = prop.Value.EnumerateArray()
                .Select(row => new UpgradeOption(row.GetProperty("into").GetString()!, row.GetProperty("cost").GetDouble()))
                .ToList();
            result[prop.Name] = options;
        }
        return result;
    }

    private static TerritoryConfig MaterializeTerritory(JsonElement section)
    {
        var mode = section.GetProperty("mode").GetString();
        if (mode == "legacy") return new TerritoryConfig.Legacy();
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
            modifiers);

        var marketEl = section.GetProperty("market");
        var market = new MarketConfig(
            marketEl.GetProperty("offerCount").GetInt32(),
            marketEl.GetProperty("maxGenerationAttempts").GetInt32(),
            marketEl.GetProperty("refresh").GetString()!,
            JsonPlainObject.HasProperty(marketEl, "reroll")
                ? marketEl.GetProperty("reroll").GetProperty("cost").GetDouble()
                : null);

        var battlefieldEl = section.GetProperty("battlefield");
        var battlefield = new BattlefieldTerritoryConfig(
            battlefieldEl.GetProperty("combatRules").GetString()!,
            battlefieldEl.GetProperty("maxWidth").GetInt32(),
            battlefieldEl.GetProperty("maxHeight").GetInt32(),
            battlefieldEl.GetProperty("minHeight").GetInt32());

        var fullMapEl = section.GetProperty("fullMap");
        var fullMap = new FullMapTerritoryConfig(
            fullMapEl.GetProperty("width").GetInt32(),
            fullMapEl.GetProperty("height").GetInt32(),
            fullMapEl.GetProperty("neutralWidth").GetInt32(),
            fullMapEl.GetProperty("version").GetString()!,
            fullMapEl.GetProperty("freeUnlocksPerReward").GetInt32());

        var construction = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (JsonPlainObject.HasProperty(section, "constructionRules"))
        {
            foreach (var prop in section.GetProperty("constructionRules").EnumerateObject())
            {
                var allowed = prop.Value.GetProperty("allowedTerrain").EnumerateArray()
                    .Select(el => el.GetString()!)
                    .ToList();
                construction[prop.Name] = allowed;
            }
        }

        return new TerritoryConfig.Procedural(new ProceduralTerritoryConfig(
            limits, terrain, pricing, market, battlefield, fullMap, construction));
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
        return new TerrainKindProperties(
            kind,
            construction,
            movement,
            ranged,
            clearing,
            el.GetProperty("foodBonus").GetDouble());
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