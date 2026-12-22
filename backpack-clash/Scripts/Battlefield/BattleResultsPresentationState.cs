namespace BackpackClash.Battlefield;

/// <summary>Headless-testable results panel visibility (Inspect dismisses until restart).</summary>
public sealed class BattleResultsPresentationState
{
    private bool _dismissed;
    private bool _presentedForCurrentCompletion;
    private int _completionTick = -1;

    public bool IsDismissed => _dismissed;

    public void Reset()
    {
        _dismissed = false;
        _presentedForCurrentCompletion = false;
        _completionTick = -1;
    }

    public bool ShouldShowPanel(bool isComplete, int tick)
    {
        if (!isComplete)
        {
            Reset();
            return false;
        }

        if (_completionTick != tick)
        {
            _completionTick = tick;
            _dismissed = false;
            _presentedForCurrentCompletion = false;
        }

        return !_dismissed;
    }

    public bool TryPresent(bool isComplete, int tick)
    {
        if (!ShouldShowPanel(isComplete, tick)) return false;
        if (_presentedForCurrentCompletion) return false;
        _presentedForCurrentCompletion = true;
        return true;
    }

    public void Dismiss() => _dismissed = true;
}