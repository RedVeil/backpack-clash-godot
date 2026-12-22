using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Battlefield;

/// <summary>Immutable launch context plus live combat session for a sandbox or committed round.</summary>
public sealed class BattlePlaybackSession
{
    private BattlePlaybackSession(
        PreparedBattle preparedBattle,
        BattleSession combat,
        BattlePlaybackController controller,
        RunLaunchFingerprint runFingerprint,
        bool mirrorMatch)
    {
        PreparedBattle = preparedBattle;
        Combat = combat;
        Controller = controller;
        RunFingerprint = runFingerprint;
        MirrorMatch = mirrorMatch;
    }

    public PreparedBattle PreparedBattle { get; }
    public BattleSession Combat { get; }
    public BattlePlaybackController Controller { get; }
    public RunLaunchFingerprint RunFingerprint { get; }
    public bool MirrorMatch { get; }

    public bool IsRunBattle { get; private init; }
    public RunState? SettledRun { get; internal set; }

    internal static BattlePlaybackSession ForRun(RunState run)
    {
        var commitment = run.Commitment!;
        return new BattlePlaybackSession(commitment.Prepared, commitment.Combat,
            new BattlePlaybackController(commitment.Combat), RunLaunchFingerprint.FromRun(run),
            commitment.Opponent.Source == OpponentSource.Mirror)
            { IsRunBattle = true };
    }

    public int Width => PreparedBattle.Width;
    public int Height => PreparedBattle.Height;

    public static BattlePlaybackSession Start(
        BattlefieldPreviewSession preview,
        RunLaunchFingerprint runFingerprint,
        bool mirrorMatch)
    {
        preview.ResetPreviewDestruction();
        return FromPrepared(preview.OriginalBattle, runFingerprint, mirrorMatch);
    }

    public static BattlePlaybackSession FromPrepared(
        PreparedBattle prepared,
        RunLaunchFingerprint runFingerprint,
        bool mirrorMatch = false)
    {
        var combat = new BattleSession(
            prepared,
            new BattleOptions(Diagnostics: true, CollectDecisions: true));
        return new BattlePlaybackSession(
            prepared,
            combat,
            new BattlePlaybackController(combat),
            runFingerprint,
            mirrorMatch);
    }

    public BattlePlaybackSession Restart()
    {
        if (IsRunBattle) throw new InvalidOperationException("A committed battle cannot restart.");
        return FromPrepared(PreparedBattle, RunFingerprint, MirrorMatch);
    }
}

public readonly record struct RunLaunchFingerprint(
    string Seed,
    int Gold,
    int BuildingCount,
    int? AcquiredTiles)
{
    public static RunLaunchFingerprint FromRun(RunState run) =>
        new(run.Seed, (int)run.City.Gold, run.City.Buildings.Count, run.City.Territory.Map?.Acquired);
}