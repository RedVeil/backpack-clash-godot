using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public class StarterReplayTests
{
    private sealed class Keep(CityState city) : IOpponentProvider
    {
        public OpponentMatch SelectOpponent(MatchmakingContext context) =>
            context.Prepare(city, new(OpponentSource.Scripted, null, "Seed 1 keep"));
    }

    [Fact]
    public void EveryStarterReplaysLegalPurchasesAndRealSettlementsToLastRound()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        var library = new SnapshotLibrary(new MemorySnapshotStore());
        StarterOpponents.Populate(library, config, prepared);
        var rounds = config.WinsToEnd + config.LossesToEnd - 1;
        Assert.Null(library.LastError);
        Assert.Equal(6 * rounds, library.Entries.Count);
        var keep = new Keep(RunBootstrap.CreateProceduralRun(config, prepared).City);
        foreach (var recipe in StarterOpponents.Profiles)
        {
            var run = RunBootstrap.CreateProceduralRun(config, prepared, Mulberry32Rng.FormatSeed(recipe.Seed));
            RunState Execute(GameplayCommand cmd) =>
                Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, cmd)).Run;
            for (int round = 1; round <= rounds; round++)
            {
                run = recipe.Build(run);
                run = Execute(new CommitCityCommand(round <= 2 ? null : keep));
                var entry = library.Entries.Single(e => e.RunId == recipe.Name && e.Round == round);
                var restored = library.Load(entry, config, prepared);
                Assert.NotNull(restored);
                Assert.Equal((run.Wins, run.Losses), (entry.Wins, entry.Losses));
                Assert.Equal(CitySnapshot.Capture(run.City, entry.Rules).ContentId(), entry.ContentId);
                Assert.Contains(restored.Buildings, b => config.Buildings[b.Kind].IsMilitary);
                if (round == rounds) break;
                run = Execute(new BeginBattleCommand());
                var result = run.Commitment!.Combat.RunToCompletion();
                Assert.True(result.PlayerSpawned > 0);
                run = Execute(new ApplyBattleResultCommand(run.Commitment.Id, result));
                run = Execute(new BeginBuildPhaseCommand());
            }
        }
    }
}
