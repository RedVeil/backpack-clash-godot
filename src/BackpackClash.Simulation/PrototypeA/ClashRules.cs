using System.Text.Json.Nodes;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.PrototypeA;

/// <summary>Variant overlay on the validated G14 catalogue. Never write into the migration fixture.</summary>
public static class ClashRules
{
    public const string Version = "backpack-clash:compact-v1";

    public const string Buildcraft = "backpack-clash:sectors-v2";

    public static GameConfigRoot LoadBuildcraft(string root)
    {
        var body = JsonNode.Parse(Load(root).Body.GetRawText())!;
        body["startGold"] = 102;
        body["stipend"] = 42;
        body["winsToEnd"] = 5;
        body["lossesToEnd"] = 5;
        body["fight"]!["duration"] = 112;
        var territory = body["territory"]!;
        territory["battlefield"]!["combatRules"] = Buildcraft;
        var map = territory["fullMap"]!;
        map["width"] = 30;
        map["height"] = 30;
        map["freeUnlocksPerReward"] = 1;
        map["pricing"]!["basePrice"] = 7;
        map["pricing"]!["priceIncreaseAmount"] = 3;
        map["pricing"]!["priceIncreaseInterval"] = 27;
        territory["starting"]!["tileRange"] = new JsonObject { ["min"] = 126, ["max"] = 144 };
        var buildings = body["buildings"]!;
        foreach (var (id, label, cost) in new[] {
            ("infirmary", "Infirmary", 20), ("signal", "Signal post", 21), ("lookout", "Lookout", 18),
            ("toll", "Toll house", 16), ("quarry", "Stoneworks", 14) })
        {
            var site = buildings["academy"]!.DeepClone();
            site["label"] = label;
            site["cost"] = cost;
            buildings[id] = site;
        }
        buildings["keep"]!["hp"] = 1600;
        buildings["guardhouse"]!["interval"] = 2.65;
        buildings["workshop"]!["cost"] = 30;
        buildings["workshop"]!["interval"] = 5;
        buildings["batteringRam"]!["interval"] = 3.9;
        body["units"]!["ram"]!["hp"] = 182;
        return ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
    }

    public static GameConfigRoot Load(string root)
    {
        var source = GodotFixtureLoader.LoadManifest(root).ConfigDocument.GetProperty("config");
        var body = JsonNode.Parse(FoodRules.NormalGame(source).Body.GetRawText())!;
        body["startGold"] = 86;
        body["stipend"] = 34;
        body["scarYield"] = 0.85;
        body["winsToEnd"] = 3;
        body["lossesToEnd"] = 3;
        body["shop"]!["moveFeeFraction"] = 0.10;
        body["fight"]!["duration"] = 105;
        var territory = body["territory"]!;
        territory["battlefield"]!["combatRules"] = Version;
        territory["fullMap"]!["freeUnlocksPerReward"] = 4;
        var start = territory["starting"]!;
        start["tileRange"] = new JsonObject { ["min"] = 72, ["max"] = 79 };
        start["buildable"]!["minRectWidth"] = 8;
        start["buildable"]!["minRectHeight"] = 8;
        start["terrain"]!["composition"]!["min"]!["forest"] = 0;
        start["terrain"]!["composition"]!["max"]!["grass"] = 1;

        var buildings = body["buildings"]!.AsObject();
        // Reuse catalogue IDs throughout a family, including saved specialization ancestry.
        foreach (var (id, node) in buildings)
        {
            var b = node!.AsObject();
            var family = b["upgradeOf"]?.GetValue<string>() ?? id;
            var (width, height) = family switch
            {
                "keep" => (4, 4), "barracks" or "archery" => (3, 3),
                "workshop" or "stables" => (4, 2), "wall" => (1, 1),
                "smithy" or "academy" or "temple" => (2, 3),
                _ => (2, 2)
            };
            b.Remove("cells");
            b.Remove("output");
            if (family == "archery")
            {
                b.Remove("w");
                b.Remove("h");
                b["shape"] = "cells";
                var cells = new JsonArray();
                for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++)
                    if (x != 0 || y != 0) cells.Add(new JsonObject { ["x"] = x, ["y"] = y });
                b["cells"] = cells;
                b["output"] = new JsonObject { ["x"] = 3, ["y"] = 1, ["facing"] = 0 };
            }
            else
            {
                b["shape"] = "rect";
                b["w"] = width;
                b["h"] = height;
            }
            if (family is "smithy" or "temple" or "academy") b["scars"] = false;
            if (b["loot"]?.GetValue<int>() > 0) b["loot"] = 2;
            if (b["goldPulse"] != null)
            {
                b["goldPulse"] = id switch { "market" or "merchantGuild" => 2, "tradingPost" => 3,
                    "treasury" => 4, "plantation" => 2, _ => 1 };
                b["interval"] = id switch { "merchantGuild" => 6, "market" => 9, "ranch" => 8, "tradingPost" => 8, "treasury" => 9, _ => 12 };
            }
            if (b["range"] != null) b["range"] = id switch
            {
                "mortar" => 15, "archerTower" => 13, "cannon" => 8, _ => 10
            };
        }
        buildings["keep"]!["label"] = "Keep";
        buildings["keep"]!["hp"] = 1350;
        buildings["academy"]!["label"] = "Drill yard";
        buildings["academy"]!["cost"] = 19;
        buildings["temple"]!["label"] = "Mill";
        buildings["temple"]!["cost"] = 14;
        buildings["hospital"]!["label"] = "Gristmill";
        buildings["warShrine"]!["label"] = "Windmill";
        buildings["sanctuary"]!["label"] = "Roller mill";
        buildings["smithy"]!["label"] = "Smith";
        buildings["smithy"]!["cost"] = 16;
        buildings["farm"]!["cost"] = 14;
        buildings["guardhouse"]!["interval"] = 2.25;
        buildings["stables"]!["interval"] = 3.4;
        buildings["lightCavalry"]!["interval"] = 2.55;
        buildings["heavyCavalry"]!["interval"] = 3.7;
        buildings["batteringRam"]!["interval"] = 4.5;
        buildings["skirmishers"]!["interval"] = 2.35;
        buildings["raiderCamp"]!["interval"] = 2.45;
        buildings["frostTower"]!["interval"] = 0.8;
        buildings["frostTower"]!["range"] = 13;
        buildings["flameTower"]!["interval"] = 1;
        buildings["lightningTower"]!["damage"] = 42;
        foreach (var (id, options) in body["upgrades"]!.AsObject())
        foreach (var option in options!.AsArray())
            option!["cost"] = id switch
            {
                "temple" or "smithy" => 12, "farm" or "market" => 15,
                "tower" or "magicTower" => 18, _ => 21
            };
        // Lengthen the crossing so a first volley and interception are visible.
        foreach (var (id, unit) in body["units"]!.AsObject())
            unit!["speed"] = Math.Round(unit["speed"]!.GetValue<double>() * 0.38, 2);
        body["units"]!["lightCav"]!["hp"] = 66;
        body["units"]!["heavyCav"]!["hp"] = 96;
        body["units"]!["ram"]!["hp"] = 145;
        return ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
    }

    // In this variant damage slows cycles uniformly. Never round small gold pulses to zero
    // or skip the first military wave because a partially earned charge is below one.
    public static double ProductionRate(GameConfigRoot config, Support bonus, double foodFraction, bool scarred) =>
        foodFraction * bonus.Rate * (scarred ? config.ScarYield : 1);

    // The generator reserves an owned grass court. Anchor the Keep in its rear corner.
    public static PlacedBuilding Headquarters(FullMap map, GameConfigRoot config)
    {
        if (config.IsBuildcraft)
            return PlacedBuilding.Make(config, "keep", "keep-1", SectorLand.Home, SectorLand.Home, 0, locked: true);
        for (int x = 0; x <= map.Width - 8; x++)
        for (int y = 0; y <= map.Height - 8; y++)
            if (Enumerable.Range(0, 64).All(i => FullMapRuntime.MapTileAt(map, new(x + i % 8, y + i / 8))
                is { Terrain: "grass", State: MapTileStateKind.Owned }))
                return PlacedBuilding.Make(config, "keep", "keep-1", x, y, 0, locked: true);
        throw new InvalidOperationException("Missing reserved opening court.");
    }
}
