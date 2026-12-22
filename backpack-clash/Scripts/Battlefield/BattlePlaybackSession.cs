using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Battlefield;

/// <summary>Immutable launch context plus live combat session created from a reset battlefield preview.</summary>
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
        var combat = new BattleSession(
            PreparedBattle,
            new BattleOptions(Diagnostics: true, CollectDecisions: true));
        return new BattlePlaybackSession(
            PreparedBattle,
            combat,
            new BattlePlaybackController(combat),
            RunFingerprint,
            MirrorMatch);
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