using System.Text.Json;

namespace BackpackClash.Simulation.Terrain;

public static class ApprovedTerrainRules
{
    public static TerrainTableCheck ValidateApprovedTerrainRules(JsonElement input)
    {
        var generic = TerrainTableValidation.ValidateTerrainTable(input);
        if (!generic.Ok) return generic;

        foreach (var kind in new[] { "rock", "water" })
        {
            var t = input.GetProperty(kind);
            if (t.GetProperty("construction").GetString() != "blocked")
                return Violation(kind, "must block construction");
            if (!t.GetProperty("movement").GetProperty("blocksMovement").GetBoolean())
                return Violation(kind, "must block movement");
        }

        var rockR = input.GetProperty("rock").GetProperty("ranged");
        if (!rockR.GetProperty("blocksOutgoing").GetBoolean()
            || !rockR.GetProperty("blocksIncoming").GetBoolean()
            || !rockR.GetProperty("blocksThrough").GetBoolean())
            return Violation("rock", "must block ranged attacks");

        var waterR = input.GetProperty("water").GetProperty("ranged");
        if (waterR.GetProperty("blocksOutgoing").GetBoolean()
            || waterR.GetProperty("blocksIncoming").GetBoolean()
            || waterR.GetProperty("blocksThrough").GetBoolean())
            return Violation("water", "must allow ranged attacks across it");

        var forest = input.GetProperty("forest");
        var forestMove = forest.GetProperty("movement");
        if (forestMove.GetProperty("blocksMovement").GetBoolean()
            || forestMove.GetProperty("speedModifier").GetDouble() >= 1)
            return Violation("forest", "must be traversable at reduced speed (modifier below 1)");
        if (forest.GetProperty("construction").GetString() != "requires-clearing")
            return Violation("forest", "ordinary construction must require clearing");
        var forestClear = forest.GetProperty("clearing");
        if (!forestClear.GetProperty("clearable").GetBoolean()
            || forestClear.GetProperty("becomes").GetString() != "grass")
            return Violation("forest", "must be clearable and clear to grass");
        var forestR = forest.GetProperty("ranged");
        if (!forestR.GetProperty("blocksIncoming").GetBoolean() || !forestR.GetProperty("blocksThrough").GetBoolean())
            return Violation("forest", "must block incoming and intermediate ranged attacks");
        if (forestR.GetProperty("blocksOutgoing").GetBoolean())
            return Violation("forest", "must allow outgoing ranged attacks");

        var grass = input.GetProperty("grass");
        if (grass.GetProperty("construction").GetString() != "allowed"
            || grass.GetProperty("movement").GetProperty("blocksMovement").GetBoolean())
            return Violation("grass", "must be buildable and traversable");
        var gR = grass.GetProperty("ranged");
        if (gR.GetProperty("blocksOutgoing").GetBoolean() || gR.GetProperty("blocksIncoming").GetBoolean()
            || gR.GetProperty("blocksThrough").GetBoolean())
            return Violation("grass", "must not restrict ranged attacks");

        foreach (var kind in new[] { "fertile", "mineral" })
            if (input.GetProperty(kind).GetProperty("movement").GetProperty("blocksMovement").GetBoolean())
                return Violation(kind, "must be traversable");
        if (input.GetProperty("fertile").GetProperty("construction").GetString() != "allowed")
            return Violation("fertile", "must be buildable");

        foreach (var kind in new[] { "grass", "rock", "water", "fertile", "mineral" })
            if (input.GetProperty(kind).GetProperty("clearing").GetProperty("clearable").GetBoolean())
                return Violation(kind, "only forest is clearable");
        return new TerrainTableCheck(true, "", "", "");
    }

    private static TerrainTableCheck Violation(string terrain, string message) =>
        new(false, "approved-rule-violation", terrain, $"{terrain}: {message}");
}