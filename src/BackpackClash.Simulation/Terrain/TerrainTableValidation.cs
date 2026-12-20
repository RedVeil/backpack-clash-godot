using System.Text.Json;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.Terrain;

public readonly record struct TerrainTableCheck(bool Ok, string Code, string Terrain, string Message);

public static class TerrainTableValidation
{
    public const double MaxSpeedModifier = 1;

    private static readonly string[] ConstructionModes = ["allowed", "requires-clearing", "blocked"];

    public static TerrainTableCheck ValidateTerrainTable(JsonElement table)
    {
        if (table.ValueKind != JsonValueKind.Object)
            return new TerrainTableCheck(false, "missing-terrain", "", "terrain table is not an object");
        foreach (var prop in table.EnumerateObject())
        {
            if (!TerrainKinds.IsKind(prop.Name))
                return new TerrainTableCheck(false, "unknown-terrain", prop.Name, $"{prop.Name}: not a terrain kind");
        }
        foreach (var kind in TerrainKinds.All)
        {
            if (!table.TryGetProperty(kind, out var def))
                return Bad("missing-terrain", kind, "no definition");
            var check = CheckProperties(kind, def);
            if (!check.Ok) return check;
        }
        foreach (var kind in TerrainKinds.All)
        {
            var c = table.GetProperty(kind).GetProperty("clearing");
            if (c.GetProperty("clearable").GetBoolean())
            {
                var becomes = c.GetProperty("becomes").GetString()!;
                if (table.GetProperty(becomes).GetProperty("clearing").GetProperty("clearable").GetBoolean())
                    return Bad("invalid-clearing", kind, $"clearing result {becomes} is itself clearable");
            }
        }
        return new TerrainTableCheck(true, "", "", "");
    }

    private static TerrainTableCheck Bad(string code, string terrain, string message) =>
        new(false, code, terrain, $"{terrain}: {message}");

    private static bool IsObject(JsonElement v) => v.ValueKind == JsonValueKind.Object;
    private static bool IsFiniteNumber(JsonElement v) =>
        v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && !double.IsNaN(d) && !double.IsInfinity(d);

    private static TerrainTableCheck CheckProperties(string kind, JsonElement p)
    {
        if (!IsObject(p)) return Bad("missing-terrain", kind, "definition is not an object");
        var construction = p.TryGetProperty("construction", out var cEl) ? cEl.GetString() : null;
        if (construction is null || !ConstructionModes.Contains(construction))
            return Bad("invalid-construction", kind, "construction must be allowed, requires-clearing or blocked");

        if (!p.TryGetProperty("movement", out var m) || !IsObject(m)
            || m.TryGetProperty("blocksMovement", out var bm) == false || bm.ValueKind != JsonValueKind.True
                && bm.ValueKind != JsonValueKind.False)
            return Bad("invalid-movement", kind, "movement.blocksMovement must be a boolean");
        if (bm.GetBoolean())
        {
            if (m.TryGetProperty("speedModifier", out _))
                return Bad("invalid-movement", kind, "blocked terrain must not define a speedModifier");
        }
        else if (!m.TryGetProperty("speedModifier", out var sm) || !IsFiniteNumber(sm)
                 || sm.GetDouble() <= 0 || sm.GetDouble() > MaxSpeedModifier)
            return Bad("invalid-movement", kind, $"speedModifier must be a finite number in (0, {MaxSpeedModifier}]");

        if (!p.TryGetProperty("ranged", out var r) || !IsObject(r)
            || !BoolProp(r, "blocksOutgoing") || !BoolProp(r, "blocksIncoming") || !BoolProp(r, "blocksThrough"))
            return Bad("invalid-ranged", kind, "ranged needs boolean blocksOutgoing, blocksIncoming and blocksThrough");

        if (!p.TryGetProperty("clearing", out var cl) || !IsObject(cl)
            || cl.TryGetProperty("clearable", out var clearable) == false
            || (clearable.ValueKind != JsonValueKind.True && clearable.ValueKind != JsonValueKind.False))
            return Bad("invalid-clearing", kind, "clearing.clearable must be a boolean");
        if (clearable.GetBoolean())
        {
            if (!cl.TryGetProperty("cost", out var cost) || !IsFiniteNumber(cost) || cost.GetDouble() < 0)
                return Bad("invalid-clearing", kind, "clearing cost must be a finite number >= 0");
            if (!cl.TryGetProperty("becomes", out var becomes) || !TerrainKinds.IsKind(becomes.GetString()))
                return Bad("invalid-clearing", kind, "clearing.becomes must be a terrain kind");
            if (becomes.GetString() == kind)
                return Bad("invalid-clearing", kind, "clearing must change the terrain");
        }

        if (!p.TryGetProperty("foodBonus", out var fb) || !IsFiniteNumber(fb) || fb.GetDouble() < 0)
            return Bad("invalid-food-bonus", kind, "foodBonus must be a finite number >= 0");
        return new TerrainTableCheck(true, "", "", "");
    }

    private static bool BoolProp(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False);
}