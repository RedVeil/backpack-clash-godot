using BackpackClash.Simulation.Snapshot;
using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Sim;

namespace BackpackClash;

/// <summary>Publishes a new state to the existing builder only after the whole transition succeeds.</summary>
public sealed class RunCoordinator(CityBuilderInteraction builder, SnapshotLibrary library)
{
    private readonly IOpponentProvider _provider = new LocalOpponentProvider(library);

    public RunCoordinator(CityBuilderInteraction builder)
        : this(builder, StarterOpponents.CreateLibrary(builder.Run, new MemorySnapshotStore())) { }

    public RunState Run => builder.Run;
    public BattlePlaybackSession? Playback { get; private set; }

    public CommandPreview Fight(IOpponentProvider? opponent = null)
    {
        var commit = GameplayCommands.Execute(Run, new CommitCityCommand(opponent ?? _provider, library));
        if (commit is CommandResult.Rejection rejected) return rejected.Preview;
        var begin = GameplayCommands.Execute(((CommandResult.Success)commit).Run, new BeginBattleCommand());
        if (begin is CommandResult.Rejection failed) return failed.Preview;

        var success = (CommandResult.Success)begin;
        Playback = BattlePlaybackSession.ForRun(success.Run);
        builder.ResetRun(success.Run);
        return success.Preview;
    }

    public void OnFrame(BattlePlaybackSession playback)
    {
        if (Playback != playback || Run.Phase != GameplayPhase.Battle || playback.Combat.Result is not { } result)
            return;
        var command = new ApplyBattleResultCommand(Run.Commitment!.Id, result);
        if (GameplayCommands.Execute(Run, command) is not CommandResult.Success settled)
            throw new InvalidOperationException("The active combat did not match the run commitment.");
        builder.ResetRun(settled.Run);
        playback.SettledRun = settled.Run;
    }

    public bool Continue(BattlePlaybackSession playback)
    {
        if (Playback != playback || Run.Phase != GameplayPhase.Settled) return false;
        if (Run.Over)
            builder.ResetRun(RunBootstrap.StartNextRun(Run));
        else if (GameplayCommands.Execute(Run, new BeginBuildPhaseCommand()) is CommandResult.Success next)
            builder.ResetRun(next.Run);
        else
            return false;
        Playback = null;
        return true;
    }
}
