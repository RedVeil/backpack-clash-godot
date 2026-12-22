using BackpackClash.Simulation.SandCombat;

namespace BackpackClash.Battlefield;

/// <summary>Connects simulation ticks to cosmetic motion and attack consumption.</summary>
public sealed class BattlefieldBattleDriver
{
    private double _presentationClock;

    public BattlefieldBattleDriver(BattlePlaybackSession session)
    {
        Session = session;
        Session.Controller.TickAdvanced = OnTickAdvanced;
    }

    public BattlePlaybackSession Session { get; }

    public UnitMotionPresenter Motion { get; } = new();

    public BattlePresentationEvents Events { get; } = new();

    public double PresentationClock => _presentationClock;

    public void ResetPresentation()
    {
        _presentationClock = 0;
        Motion.Clear();
        Events.Clear();
    }

    public void ProcessFrame(double deltaSeconds)
    {
        _presentationClock += deltaSeconds;
        var tickDuration = Session.Combat.TickDuration;
        Motion.AdvanceInterpolation(deltaSeconds, tickDuration / Math.Max(0.001, Session.Controller.PlaybackSpeed));
        if (!Session.Controller.Paused && !Session.Combat.IsComplete)
            Session.Controller.AccumulateRealTime(deltaSeconds);
        Events.ConsumeFrame(Session.Combat.Current, _presentationClock);
        Events.Prune(_presentationClock);
    }

    private void OnTickAdvanced(BattleFrame before, BattleFrame after)
    {
        var tickDuration = Session.Combat.TickDuration / Math.Max(0.001, Session.Controller.PlaybackSpeed);
        Motion.OnTickAdvanced(before, after, tickDuration);
        Events.ConsumeFrame(after, _presentationClock);
    }
}