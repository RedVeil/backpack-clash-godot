using System.Text.Json;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Market;
using BackpackClash.Simulation.Territory;
using BackpackClash.Simulation.Territory.Generate;

namespace BackpackClash.Simulation.Config;

internal static class TerritorySectionValidator
{
    public static void ValidateTerritorySection(
        JsonElement value,
        IReadOnlyDictionary<string, (int? W, int? H)>? buildings,
        List<ConfigIssue> issues)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ConfigIssue("type", "territory", "territory must be an object."));
            return;
        }
        if (!JsonPlainObject.HasProperty(value, "mode"))
        {
            issues.Add(new ConfigIssue("required", "territory.mode", "territory.mode is required."));
            return;
        }
        var mode = value.GetProperty("mode").GetString();
        if (mode == "legacy")
        {
            UnknownKeys(value, ["mode"], "territory", issues);
            return;
        }
        if (mode != "procedural")
        {
            issues.Add(new ConfigIssue("type", "territory.mode", "territory.mode must be \"legacy\" or \"procedural\"."));
            return;
        }
        UnknownKeys(value, [
            "battlefield", "constructionRules", "fullMap", "limits", "market", "mode", "parcel", "pricing", "starting",
            "terrain",
        ], "territory", issues);

        var limits = ReadLimits(value, issues);
        var table = ReadTerrain(value, issues);
        ReadPricing(value, issues);
        ReadMarket(value, issues);
        var keep = buildings is not null && buildings.TryGetValue(ConfigVersion.HeadquartersKind, out var k) ? k : default;
        ReadStarting(value, limits, table, keep, issues);
        ReadParcel(value, table, issues);
        ReadConstructionRules(value, buildings, issues);
        if (JsonPlainObject.HasProperty(value, "battlefield"))
            BattlefieldRulesValidation.ValidateBattlefieldSection(value.GetProperty("battlefield"), issues);

        JsonElement? field = JsonPlainObject.HasProperty(value, "battlefield") ? value.GetProperty("battlefield") : null;
        JsonElement? fullMap = JsonPlainObject.HasProperty(value, "fullMap") ? value.GetProperty("fullMap") : null;
        if (JsonPlainObject.HasProperty(value, "fullMap") && issues.Count == 0 && limits is not null && table is not null
            && keep.W is not null && keep.H is not null)
        {
            var buildable = TerritoryRules.BuildableTerrains(table.Value);
            var start = value.GetProperty("starting");
            var reason = FullMapConfigValidation.FullMapConfigIssue(fullMap, start, buildable, keep.W.Value, keep.H.Value);
            if (reason is not null)
                issues.Add(new ConfigIssue("range", "territory.fullMap", reason));
            else if (fullMap is null || field is null)
            { }
            else if (ContradictFullMap(field.Value, fullMap.Value, limits.Value, keep.W.Value, keep.H.Value))
                issues.Add(new ConfigIssue("contradiction", "territory.fullMap",
                    "Full-map dimensions and combat rules must fit the battlefield and territory limits."));
        }
        else if (!JsonPlainObject.HasProperty(value, "fullMap") && field is not null
                 && field.Value.TryGetProperty("combatRules", out var cr))
        {
            var rules = cr.GetString();
            if (BattlefieldRulesValidation.IsFullMapCombatRules(rules)
                || rules == BattlefieldRulesValidation.FullMapV2AttackRangesCombatRules)
                issues.Add(new ConfigIssue("required", "territory.fullMap", "Full-map combat requires complete-map settings."));
        }
    }

    private static bool ContradictFullMap(JsonElement field, JsonElement fullMap, TerritoryLimits limits, int keepW, int keepH)
    {
        if (!field.TryGetProperty("combatRules", out var cr)) return true;
        var rules = cr.GetString();
        var version = fullMap.TryGetProperty("version", out var v) ? v.GetString() : null;
        if (!BattlefieldRulesValidation.IsFullMapCombatRules(rules)
            && !BattlefieldRulesValidation.IsUnitAttackRangesCombatRules(rules)
            && !BattlefieldRulesValidation.IsSandMovementCombatRules(rules))
            return true;
        if (rules == BattlefieldRulesValidation.FullMapCombatRulesV2 && version != FullMapVersions.V2) return true;
        if (rules == BattlefieldRulesValidation.FullMapV2AttackRangesCombatRules && version != FullMapVersions.V2) return true;
        if (BattlefieldRulesValidation.IsSandMovementCombatRules(rules) && version != FullMapVersions.V2) return true;
        if (rules == BattlefieldRulesValidation.FullMapCombatRules && version != FullMapVersions.V1) return true;
        if (BattlefieldRulesValidation.IsUnitAttackRangesCombatRules(rules) && version != FullMapVersions.V1) return true;
        if (!fullMap.TryGetProperty("width", out var w) || !w.TryGetInt32(out var fw)) return true;
        if (!fullMap.TryGetProperty("height", out var h) || !h.TryGetInt32(out var fh)) return true;
        if (!fullMap.TryGetProperty("neutralWidth", out var n) || !n.TryGetInt32(out var nw)) return true;
        if (!field.TryGetProperty("maxWidth", out var mw) || !mw.TryGetInt32(out var maxW)) return true;
        if (!field.TryGetProperty("maxHeight", out var mh) || !mh.TryGetInt32(out var maxH)) return true;
        if (!field.TryGetProperty("neutral", out var neutral)
            || !neutral.TryGetProperty("minRoutes", out var minRoutes) || !minRoutes.TryGetInt32(out var mr))
            return true;
        return fw > limits.MaxWidth || fh > limits.MaxHeight
               || 2 * (fw + nw) > maxW || fh > maxH || fh < mr;
    }

    private static TerritoryLimits? ReadLimits(JsonElement section, List<ConfigIssue> issues)
    {
        const string path = "territory.limits";
        if (!section.TryGetProperty("limits", out var raw))
        {
            issues.Add(new ConfigIssue("required", path, $"{path} is required."));
            return null;
        }
        if (raw.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ConfigIssue("type", path, $"{path} must be an object."));
            return null;
        }
        UnknownKeys(raw, ["maxHeight", "maxWidth", "minAttachmentTiles"], path, issues);
        var check = TerritoryLimitsValidation.ValidateLimits(raw);
        if (!check.Ok)
        {
            issues.Add(new ConfigIssue("range", path, $"{path}: {check.Message}"));
            return null;
        }
        raw.TryGetProperty("maxWidth", out var w);
        raw.TryGetProperty("maxHeight", out var h);
        int? min = null;
        if (raw.TryGetProperty("minAttachmentTiles", out var minEl) && minEl.TryGetInt32(out var m)) min = m;
        return new TerritoryLimits(w.GetInt32(), h.GetInt32(), min);
    }

    private static JsonElement? ReadTerrain(JsonElement section, List<ConfigIssue> issues)
    {
        const string path = "territory.terrain";
        if (!section.TryGetProperty("terrain", out var raw))
        {
            issues.Add(new ConfigIssue("required", path, $"{path} is required."));
            return null;
        }
        var check = ApprovedTerrainRules.ValidateApprovedTerrainRules(raw);
        if (!check.Ok)
        {
            var code = check.Code == "approved-rule-violation" ? "contradiction" : "range";
            issues.Add(new ConfigIssue(code, path, $"{path}: {check.Message}"));
            return null;
        }
        return raw;
    }

    private static void ReadPricing(JsonElement section, List<ConfigIssue> issues)
    {
        const string path = "territory.pricing";
        if (!section.TryGetProperty("pricing", out var raw)) { issues.Add(new ConfigIssue("required", path, $"{path} is required.")); return; }
        if (raw.ValueKind != JsonValueKind.Object) { issues.Add(new ConfigIssue("type", path, $"{path} must be an object.")); return; }
        UnknownKeys(raw, ["baseTilePrice", "expansionRate", "terrainModifiers"], path, issues);
        if (raw.TryGetProperty("terrainModifiers", out var mods) && mods.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in mods.EnumerateObject())
            {
                if (!TerrainKinds.IsKind(prop.Name))
                    issues.Add(new ConfigIssue("unknown-field", $"{path}.terrainModifiers.{prop.Name}",
                        $"{prop.Name} is not a terrain kind."));
            }
        }
        var check = MarketValidation.ValidatePricing(raw);
        if (!check.Ok) issues.Add(new ConfigIssue("range", path, $"{path}: {check.Message}"));
    }

    private static void ReadMarket(JsonElement section, List<ConfigIssue> issues)
    {
        const string path = "territory.market";
        if (!section.TryGetProperty("market", out var raw)) { issues.Add(new ConfigIssue("required", path, $"{path} is required.")); return; }
        if (raw.ValueKind != JsonValueKind.Object) { issues.Add(new ConfigIssue("type", path, $"{path} must be an object.")); return; }
        UnknownKeys(raw, ["maxGenerationAttempts", "offerCount", "refresh", "reroll"], path, issues);
        if (!JsonPlainObject.HasProperty(raw, "refresh"))
            issues.Add(new ConfigIssue("required", $"{path}.refresh", $"{path}.refresh is required."));
        else if (raw.GetProperty("refresh").GetString() is not ("each-build-phase" or "manual"))
            issues.Add(new ConfigIssue("type", $"{path}.refresh", $"{path}.refresh must be one of each-build-phase, manual."));
        if (JsonPlainObject.HasProperty(raw, "reroll"))
        {
            var reroll = raw.GetProperty("reroll");
            if (reroll.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new ConfigIssue("type", $"{path}.reroll", $"{path}.reroll must be an object with a cost."));
                return;
            }
            UnknownKeys(reroll, ["cost"], $"{path}.reroll", issues);
        }
        var check = MarketValidation.ValidateMarketConfig(raw);
        if (!check.Ok)
            issues.Add(new ConfigIssue("range", path,
                $"{path}: {check.Message} (offerCount 0..{MarketConstants.MaxOfferCount}, maxGenerationAttempts 1..{MarketConstants.MaxGenerationAttempts})"));
    }

    private static void ReadStarting(
        JsonElement section,
        TerritoryLimits? limits,
        JsonElement? table,
        (int? W, int? H) keep,
        List<ConfigIssue> issues)
    {
        const string path = "territory.starting";
        if (!section.TryGetProperty("starting", out var raw)) { issues.Add(new ConfigIssue("required", path, $"{path} is required.")); return; }
        if (raw.ValueKind != JsonValueKind.Object) { issues.Add(new ConfigIssue("type", path, $"{path} must be an object.")); return; }
        UnknownKeys(raw, [
            "acceptance", "buildable", "maxAttempts", "shape", "terrain", "tileCount", "tileRange",
        ], path, issues);
        if (raw.TryGetProperty("buildable", out var buildable) && buildable.ValueKind == JsonValueKind.Object)
        {
            UnknownKeys(buildable, ["minFraction", "minRectHeight", "minRectWidth", "minTiles"], $"{path}.buildable", issues);
            if (JsonPlainObject.HasProperty(buildable, "terrains"))
                issues.Add(new ConfigIssue("unknown-field", $"{path}.buildable.terrains",
                    "buildable terrain is derived from territory.terrain and is not stated in the document."));
        }
        CheckNestedKeys(raw, path, new Dictionary<string, string[]>
        {
            ["shape"] = ["maxAspectRatio", "maxFillRatio", "minFillRatio", "minThickness"],
            ["acceptance"] = ["maxTerrainFraction", "minBuildableFraction", "minFrontierTiles", "minLargestBuildableRectArea"],
            ["tileRange"] = ["max", "min"],
        }, issues);
        CheckTerrainParamKeys(raw.TryGetProperty("terrain", out var terr) ? terr : default, $"{path}.terrain", issues);
        if (limits is null || table is null) return;
        var buildableTerrains = TerritoryRules.BuildableTerrains(table.Value);
        var check = GenerationParamsValidation.ValidateStartingParams(raw, limits.Value, buildableTerrains);
        if (!check.Ok)
        {
            var code = check.Code == "unsatisfiable" ? "contradiction" : "range";
            issues.Add(new ConfigIssue(code, path, $"{path}: {check.Message}"));
            return;
        }
        CheckTileRangeFullyFeasible(raw, limits.Value, buildableTerrains, path, issues);
        CheckHeadquartersFits(raw, keep, issues);
    }

    private static void ReadParcel(JsonElement section, JsonElement? table, List<ConfigIssue> issues)
    {
        const string path = "territory.parcel";
        if (!section.TryGetProperty("parcel", out var raw)) { issues.Add(new ConfigIssue("required", path, $"{path} is required.")); return; }
        if (raw.ValueKind != JsonValueKind.Object) { issues.Add(new ConfigIssue("type", path, $"{path} must be an object.")); return; }
        UnknownKeys(raw, [
            "buildable", "maxAttempts", "maxHeight", "maxTiles", "maxWidth", "minTiles", "shape", "terrain",
        ], path, issues);
        if (JsonPlainObject.HasProperty(raw, "id"))
            issues.Add(new ConfigIssue("unknown-field", $"{path}.id", "The market assigns parcel ids; the document has none."));
        CheckNestedKeys(raw, path, new Dictionary<string, string[]> { ["shape"] = ["compactMaxAspect", "elongatedMinAspect", "steppedMinFill", "weights"] }, issues);
        CheckTerrainParamKeys(raw.TryGetProperty("terrain", out var terr) ? terr : default, $"{path}.terrain", issues);
        if (raw.TryGetProperty("buildable", out var buildable))
        {
            if (buildable.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new ConfigIssue("type", $"{path}.buildable", $"{path}.buildable must be an object."));
                return;
            }
            UnknownKeys(buildable, ["minFraction", "minTiles", "rects"], $"{path}.buildable", issues);
            if (JsonPlainObject.HasProperty(buildable, "terrains"))
                issues.Add(new ConfigIssue("unknown-field", $"{path}.buildable.terrains",
                    "buildable terrain is derived from territory.terrain and is not stated in the document."));
            if (buildable.TryGetProperty("rects", out var rects) && rects.ValueKind == JsonValueKind.Array)
            {
                var i = 0;
                foreach (var rect in rects.EnumerateArray())
                {
                    if (rect.ValueKind == JsonValueKind.Object)
                        UnknownKeys(rect, ["height", "minParcelTiles", "width"], $"{path}.buildable.rects[{i}]", issues);
                    i++;
                }
            }
        }
        if (table is null) return;
        var buildableTerrains = TerritoryRules.BuildableTerrains(table.Value);
        var check = GenerationParamsValidation.ValidateParcelParams(raw, buildableTerrains);
        if (!check.Ok)
        {
            var code = check.Code == "unsatisfiable" ? "contradiction" : "range";
            issues.Add(new ConfigIssue(code, path, $"{path}: {check.Message}"));
        }
    }

    private static void ReadConstructionRules(
        JsonElement section,
        IReadOnlyDictionary<string, (int? W, int? H)>? buildings,
        List<ConfigIssue> issues)
    {
        if (!JsonPlainObject.HasProperty(section, "constructionRules")) return;
        const string path = "territory.constructionRules";
        var raw = section.GetProperty("constructionRules");
        if (raw.ValueKind != JsonValueKind.Object)
        {
            issues.Add(new ConfigIssue("type", path, $"{path} must be an object keyed by building id."));
            return;
        }
        foreach (var prop in raw.EnumerateObject())
        {
            var rulePath = $"{path}.{prop.Name}";
            if (buildings is not null && !buildings.ContainsKey(prop.Name))
                issues.Add(new ConfigIssue("reference", rulePath, $"{rulePath} names unknown building \"{prop.Name}\"."));
            if (prop.Name == ConfigVersion.HeadquartersKind)
                issues.Add(new ConfigIssue("contradiction", rulePath,
                    $"{rulePath}: the headquarters uses the terrain table so its starting placement stays guaranteed."));
            if (prop.Value.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new ConfigIssue("type", rulePath, $"{rulePath} must be an object."));
                continue;
            }
            UnknownKeys(prop.Value, ["allowedTerrain"], rulePath, issues);
            if (!prop.Value.TryGetProperty("allowedTerrain", out var kinds) || kinds.ValueKind != JsonValueKind.Array
                || kinds.GetArrayLength() == 0)
            {
                issues.Add(new ConfigIssue("type", $"{rulePath}.allowedTerrain",
                    $"{rulePath}.allowedTerrain must list one or more terrain kinds."));
                continue;
            }
            var seen = new HashSet<string>();
            foreach (var k in kinds.EnumerateArray())
            {
                var s = k.GetString();
                if (!TerrainKinds.IsKind(s))
                    issues.Add(new ConfigIssue("type", $"{rulePath}.allowedTerrain",
                        $"{rulePath}.allowedTerrain must list one or more terrain kinds."));
                else if (!seen.Add(s!))
                    issues.Add(new ConfigIssue("duplicate", $"{rulePath}.allowedTerrain",
                        $"{rulePath}.allowedTerrain repeats a terrain kind."));
            }
        }
    }

    private static void CheckTileRangeFullyFeasible(
        JsonElement raw, TerritoryLimits limits, IReadOnlyList<string> buildableTerrains, string path, List<ConfigIssue> issues)
    {
        if (!raw.TryGetProperty("tileRange", out var range) || range.ValueKind != JsonValueKind.Object) return;
        if (!range.TryGetProperty("min", out var minEl) || !minEl.TryGetInt32(out var rmin)
            || !range.TryGetProperty("max", out var maxEl) || !maxEl.TryGetInt32(out var rmax)) return;
        var feasible = new HashSet<int>(GenerationParamsValidation.FeasibleStartingSizes(raw, limits, buildableTerrains));
        var missing = new List<int>();
        for (var n = rmin; n <= rmax; n++)
            if (!feasible.Contains(n)) missing.Add(n);
        if (missing.Count == 0) return;
        var shown = string.Join(", ", missing.Take(6));
        var tail = missing.Count > 6 ? $" and {missing.Count - 6} more" : "";
        issues.Add(new ConfigIssue("contradiction", $"{path}.tileRange",
            $"{path}.tileRange {rmin}..{rmax} contains counts no territory can satisfy ({shown}{tail}), so the range would silently shrink. Narrow the range or relax the constraints."));
    }

    private static void CheckHeadquartersFits(JsonElement raw, (int? W, int? H) keep, List<ConfigIssue> issues)
    {
        if (keep.W is null || keep.H is null) return;
        if (!raw.TryGetProperty("buildable", out var buildable)) return;
        var rw = buildable.GetProperty("minRectWidth").GetInt32();
        var rh = buildable.GetProperty("minRectHeight").GetInt32();
        var upright = rw >= keep.W && rh >= keep.H;
        var turned = rw >= keep.H && rh >= keep.W;
        if (upright || turned) return;
        issues.Add(new ConfigIssue("contradiction", "territory.starting.buildable",
            $"The reserved buildable block {rw}×{rh} cannot hold the headquarters footprint {keep.W}×{keep.H}, so a procedural run could start without a legal headquarters."));
    }

    private static void CheckNestedKeys(JsonElement record, string parent, IReadOnlyDictionary<string, string[]> allowed, List<ConfigIssue> issues)
    {
        foreach (var (key, keys) in allowed)
        {
            if (record.TryGetProperty(key, out var child) && child.ValueKind == JsonValueKind.Object)
                UnknownKeys(child, keys, $"{parent}.{key}", issues);
        }
    }

    private static void CheckTerrainParamKeys(JsonElement value, string path, List<ConfigIssue> issues)
    {
        if (value.ValueKind != JsonValueKind.Object) return;
        UnknownKeys(value, ["clustering", "composition", "weightJitter", "weights"], path, issues);
        if (value.TryGetProperty("composition", out var composition) && composition.ValueKind == JsonValueKind.Object)
        {
            UnknownKeys(composition, ["groups", "max", "min"], $"{path}.composition", issues);
            if (composition.TryGetProperty("groups", out var groups) && groups.ValueKind == JsonValueKind.Array)
            {
                var i = 0;
                foreach (var group in groups.EnumerateArray())
                {
                    if (group.ValueKind == JsonValueKind.Object)
                        UnknownKeys(group, ["kinds", "max", "min"], $"{path}.composition.groups[{i}]", issues);
                    i++;
                }
            }
        }
    }

    private static void UnknownKeys(JsonElement record, IReadOnlyList<string> allowed, string parent, List<ConfigIssue> issues)
    {
        foreach (var prop in record.EnumerateObject())
        {
            if (allowed.Contains(prop.Name)) continue;
            issues.Add(new ConfigIssue("unknown-field", $"{parent}.{prop.Name}",
                $"{parent}.{prop.Name} is not part of the territory section."));
        }
    }
}