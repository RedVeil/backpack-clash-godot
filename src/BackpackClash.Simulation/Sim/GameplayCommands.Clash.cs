using BackpackClash.Simulation.Config;

namespace BackpackClash.Simulation.Sim;

public sealed record SellBuildingCommand(string BuildingId) : GameplayCommand;

public static partial class GameplayCommands
{
    private static CommandPreview EvaluateSale(RunState run, SellBuildingCommand command)
    {
        if (BuildClosed(run) is { } closed) return closed;
        var b = FindBuilding(run, command.BuildingId);
        if (!run.Config.IsClash || b == null || BuildingCatalog.IsHeadquartersKind(b.Kind))
            return Rejection("cannot-sell", "Choose a building other than the Keep.", new());
        var spec = run.Config.Buildings[b.Kind];
        double invested = spec.UpgradeOf is { } parent
            ? run.Config.Buildings[parent].Cost + run.Config.Upgrades[parent].Single(u => u.Into == b.Kind).Cost
            : spec.Cost;
        if (run.City.Kit is { Army: { } army } loadout)
        {
            string family = spec.UpgradeOf ?? b.Kind;
            invested = PrototypeA.Armies.Price(run.Config, run.City, family);
            if (spec.UpgradeOf != null)
                invested += PrototypeA.Armies.Options(run.Config, run.City, family).Single(o => o.Into == b.Kind).Cost;
            if (loadout.Level(b.Id) == 3) invested += PrototypeA.Armies.AdvanceCost(spec, army.Commander);
        }
        else if (run.City.Kit is { } kit)
            for (int level = 1; level < kit.Level(b.Id); level++) invested += PrototypeA.Equipment.LevelPrice(level);
        return Legal(new CommandQuote
        {
            BuildingId = b.Id, Footprint = b.Cells, GoldDelta = b.Locked ? Math.Floor(invested * 0.6) : invested
        });
    }

    private static RunState Sell(RunState run, SellBuildingCommand command) => run with
    {
        City = run.City with
        {
            Gold = GoldBalance.Add(run.City.Gold, EvaluateSale(run, command).GoldDelta!.Value),
            Kit = run.City.Kit?.Release(command.BuildingId, null, run.Config),
            Buildings = run.City.Buildings.Where(b => b.Id != command.BuildingId).ToArray()
        }
    };
}
