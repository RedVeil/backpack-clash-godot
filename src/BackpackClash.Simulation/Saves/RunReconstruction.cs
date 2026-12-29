using System.Collections.Immutable;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.Saves;

/// <summary>Validate the saved city and record before any battle work. No provider or store is involved.</summary>
public static class RunReconstruction
{
    public static RunState Restore(RunSave save, GameConfigRoot config, PreparedProceduralTerritory prepared)
    {
        var run = Validate(save, config, prepared);
        if (save.Battle is { } battle)
            run = BattleReconstruction.Restore(run, battle);
        if (save.Result != null && save.Result != RunSave.Capture(run).Result)
            throw new InvalidDataException("Replayed battle result mismatch.");
        return run;
    }

    internal static RunState Validate(RunSave save, GameConfigRoot config, PreparedProceduralTerritory prepared)
    {
        var city = RunSaveValidation.Validate(save, config, prepared);
        var run = new RunState(city, config, prepared, save.Seed, save.RunKey, save.Phase, save.Over,
            save.Shop, save.FreeLandUnlocks, save.Round, save.Wins, save.Losses,
            EndReason: save.EndReason, Settlement: save.Settlement)
        {
            InstanceId = save.InstanceId,
            History = [..save.History ?? []],
            Encountered = save.Encountered.ToImmutableHashSet(StringComparer.Ordinal),
        };
        if (save.Battle is { } battle)
            BattleReconstruction.Validate(run, battle, save.Result);
        return run;
    }
}
