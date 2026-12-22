using BackpackClash.Simulation.SandCombat;

namespace BackpackClash.Battlefield;

/// <summary>Fixed-timestep wrapper around <see cref="BattleSession"/>. Playback speed never changes simulation results.</summary>
public sealed class BattlePlaybackController
{
    public static readonly double[] SpeedSteps = [0.25, 0.5, 1, 2, 4, 8];

    private readonly BattleSession _session;
    private double _accumulator;
    private int _speedIndex = 2;
    private bool _paused;
    private int _maxTicksPerFrame = 64;

    public BattlePlaybackController(BattleSession session) => _session = session;

    public BattleSession Session => _session;

    public bool Paused
    {
        get => _paused;
        set => _paused = value;
    }

    public double PlaybackSpeed => SpeedSteps[_speedIndex];

    public int SpeedIndex => _speedIndex;

    public double Accumulator => _accumulator;

    public int MaxTicksPerFrame
    {
        get => _maxTicksPerFrame;
        set => _maxTicksPerFrame = Math.Clamp(value, 1, 512);
    }

    public Action<BattleFrame, BattleFrame>? TickAdvanced { get; set; }

    public void SetSpeedIndex(int index) => _speedIndex = Math.Clamp(index, 0, SpeedSteps.Length - 1);

    public void IncreaseSpeed() => SetSpeedIndex(_speedIndex + 1);

    public void DecreaseSpeed() => SetSpeedIndex(_speedIndex - 1);

    public void ResetTiming() => _accumulator = 0;

    /// <summary>Advance whole simulation ticks for accumulated real time. Returns ticks advanced this call.</summary>
    public int AccumulateRealTime(double deltaSeconds)
    {
        if (_paused || _session.IsComplete) return 0;
        var tickDuration = _session.TickDuration;
        _accumulator += deltaSeconds * PlaybackSpeed;
        var advanced = 0;
        while (advanced < _maxTicksPerFrame && _accumulator >= tickDuration)
        {
            var before = _session.Current;
            if (!_session.AdvanceTick()) break;
            _accumulator -= tickDuration;
            advanced++;
            TickAdvanced?.Invoke(before, _session.Current);
        }

        if (_accumulator > tickDuration * _maxTicksPerFrame)
            _accumulator = tickDuration * _maxTicksPerFrame;
        return advanced;
    }

    public bool StepOnceWhilePaused()
    {
        if (!_paused || _session.IsComplete) return false;
        var before = _session.Current;
        if (!_session.AdvanceTick()) return false;
        TickAdvanced?.Invoke(before, _session.Current);
        _accumulator = 0;
        return true;
    }
}