using System.Text.Json.Nodes;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.CityBuilder;

public static class InfluenceDemo
{
    public static RunState Create(GameConfigRoot original)
    {
        var body = JsonNode.Parse(original.Body.GetRawText())!;
        body["influences"] = JsonNode.Parse("""
            [
              {"id":"Rations","source":"farm","relationship":"withinRange","range":3,
               "targetCategories":["military"],"stat":"spawnCount","magnitude":1,"stacking":"unique"},
              {"id":"Trade","source":"barracks","relationship":"withinRange","range":2,
               "targetKinds":["farm"],"stat":"goldPulse","magnitude":2,"stacking":"additive"},
              {"id":"Shelter","source":"wall","relationship":"adjacent","range":1,
               "targetCategories":["economy"],"stat":"goldPulse","magnitude":1.5,"stacking":"multiplicative"}
            ]
            """);
        var config = ConfigDocument.DeserializeConfig(body.ToJsonString()).Config;
        var prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings);
        var run = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:11");
        foreach (var command in new PlaceBuildingCommand[] { new("barracks", 7, 3, 2), new("farm", 4, 4) })
            run = ((CommandResult.Success)GameplayCommands.Execute(run, command)).Run;
        return run;
    }
}
