using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Sim;

namespace BackpackClash;

public sealed class RunCoordinator
{
    private readonly CityBuilderInteraction _builder;
    private readonly SnapshotLibrary _library;
    private readonly RunAutosave? _saves;

    public RunCoordinator(CityBuilderInteraction builder, SnapshotLibrary library, RunAutosave? saves = null)
    {
        _builder = builder;
        _library = library;
        _saves = saves;
        if (saves != null) builder.CityChanged += run => saves.Save(run);
    }

    public RunCoordinator(CityBuilderInteraction builder)
        : this(builder, StarterOpponents.CreateLibrary(builder.Run, new MemorySnapshotStore())) { }

    public RunState Run => _builder.Run;
    public BattlePlaybackSession? Playback { get; private set; }

    public bool Flush() => _saves?.Save(Run) ?? true;

    public CommandPreview Fight(IOpponentProvider? opponent = null)
    {
        var commit = GameplayCommands.Execute(Run, new CommitCityCommand(opponent ?? new LocalOpponentProvider(_library), _library));
        if (commit is CommandResult.Rejection rejected) return rejected.Preview;
        var success = (CommandResult.Success)commit;
        // The proposed encounter is private until durable. No G11 side effects on failure.
        if (_saves != null && (!Flush() || !_saves.Save(success.Run)))
            return success.Preview with { Legal = false, Code = "save-failed", Message = _saves.Error };
        _builder.ResetRun(success.Run);
        AttachPlayback(recovering: false);
        return success.Preview;
    }

    public void Recover()
    {
        if (Playback == null && Run.Phase != GameplayPhase.Build) AttachPlayback(recovering: true);
    }

    private void AttachPlayback(bool recovering)
    {
        if (Run.Phase == GameplayPhase.Committed)
        {
            // The occurrence key is immutable. A crash on either side of this call is retryable.
            if (Run.Config.IsSnapshotRun)
            {
                if (Run.Commitment!.Opponent.Entry != null && !_library.EnsureRecorded(Run)) return;
            }
            else _library.RecordCommit(Run);
            var begin = (CommandResult.Success)GameplayCommands.Execute(Run, new BeginBattleCommand());
            _builder.ResetRun(begin.Run);
            if (!Flush()) recovering = true; // Durable commitment remains sufficient to resume.
        }
        Playback = BattlePlaybackSession.ForRun(Run);
        Playback.Controller.Paused = recovering;
        if (Run.Phase == GameplayPhase.Settled) Playback.SettledRun = Run;
    }

    public void OnFrame(BattlePlaybackSession playback)
    {
        if (Playback != playback || Run.Phase != GameplayPhase.Battle || playback.Combat.Result is not { } result)
            return;
        var command = new ApplyBattleResultCommand(Run.Commitment!.Id, result);
        if (GameplayCommands.Execute(Run, command) is not CommandResult.Success settled)
            throw new InvalidOperationException("The active combat did not match the run commitment.");
        _builder.ResetRun(settled.Run);
        playback.SettledRun = settled.Run;
        Flush(); // A failed write keeps this exact ledger in memory. Continue must retry first.
    }

    public bool Continue(BattlePlaybackSession playback)
    {
        if (Playback != playback || Run.Phase != GameplayPhase.Settled || !Flush()) return false;
        RunState next;
        if (Run.Over && Run.Config.IsSnapshotRun) return false;
        if (Run.Over)
            next = RunBootstrap.StartNextRun(Run);
        else if (GameplayCommands.Execute(Run, new BeginBuildPhaseCommand()) is CommandResult.Success success)
            next = success.Run;
        else return false;
        if (_saves?.Save(next) == false) return false;
        _builder.ResetRun(next);
        Playback = null;
        return true;
    }
}
