using BackpackClash.Battlefield;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sim;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BattlePlaybackTests
{
  private static RunState FreshRun(string seed = "mulberry32-1:17")
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        return RunBootstrap.CreateProceduralRun(config, prepared, seed);
    }

    [Fact]
    public void PlaybackSpeed_DoesNotChangeFinalOutcome()
    {
        Assert.True(BattlefieldPreviewSession.TryCreate(FreshRun(), false, out var preview, out _));
        var baseline = BattlePlaybackSession.Start(
            preview!,
            RunLaunchFingerprint.FromRun(FreshRun()),
            mirrorMatch: false);
        var baseResult = RunWithSpeed(baseline, speedIndex: 2, totalRealSeconds: 120);
        for (var speed = 0; speed < BattlePlaybackController.SpeedSteps.Length; speed++)
        {
            Assert.True(BattlefieldPreviewSession.TryCreate(FreshRun(), false, out preview, out _));
            var session = BattlePlaybackSession.Start(
                preview!,
                RunLaunchFingerprint.FromRun(FreshRun()),
                mirrorMatch: false);
            var result = RunWithSpeed(session, speed, totalRealSeconds: 120);
            Assert.Equal(baseResult.Ticks, result.Ticks);
            Assert.Equal(baseResult.Outcome, result.Outcome);
            Assert.Equal(baseResult.EndReason, result.EndReason);
        }
    }

    [Fact]
    public void VariableFrameDelta_MatchesContinuousAccumulation()
    {
        Assert.True(BattlefieldPreviewSession.TryCreate(FreshRun(), false, out var preview, out _));
        var a = BattlePlaybackSession.Start(preview!, RunLaunchFingerprint.FromRun(FreshRun()), false);
        var b = a.Restart();
        Advance(a, [(1.0 / 30), (1.0 / 30), (1.0 / 30)]);
        Advance(b, [0.1]);
        Assert.Equal(a.Combat.Tick, b.Combat.Tick);
        Assert.Equal(a.Combat.Result?.Outcome, b.Combat.Result?.Outcome);
    }

    [Fact]
    public void Pause_StepAndResume_AdvancesOneTickAtATime()
    {
        var prepared = G07TestSupport.PrepareFixture(
            G07TestSupport.LoadFixture("economy/production-seed-13.json"));
        var session = BattlePlaybackSession.FromPrepared(
            prepared,
            RunLaunchFingerprint.FromRun(FreshRun()),
            mirrorMatch: false);
        Assert.False(session.Combat.IsComplete);
        var startTick = session.Combat.Tick;
        session.Controller.Paused = true;
        Assert.Equal(0, session.Controller.AccumulateRealTime(1));
        Assert.True(session.Controller.StepOnceWhilePaused());
        Assert.Equal(startTick + 1, session.Combat.Tick);
    }

    [Fact]
    public void Restart_IsDeterministic()
    {
        Assert.True(BattlefieldPreviewSession.TryCreate(FreshRun(), false, out var preview, out _));
        var first = BattlePlaybackSession.Start(preview!, RunLaunchFingerprint.FromRun(FreshRun()), false);
        Advance(first, [2.0]);
        var restarted = first.Restart();
        Advance(restarted, [2.0]);
        Assert.Equal(first.Combat.Tick, restarted.Combat.Tick);
        Assert.Equal(
            first.Combat.Current.Units.Length,
            restarted.Combat.Current.Units.Length);
    }

    [Fact]
    public void AttackEvents_AreConsumedOncePerTick()
    {
        Assert.True(BattlefieldPreviewSession.TryCreate(FreshRun(), false, out var preview, out _));
        var session = BattlePlaybackSession.Start(preview!, RunLaunchFingerprint.FromRun(FreshRun()), false);
        var events = new BattlePresentationEvents();
        while (!session.Combat.IsComplete && session.Combat.Tick < 400)
        {
            var before = session.Combat.Current;
            session.Combat.AdvanceTick();
            events.ConsumeFrame(session.Combat.Current, session.Combat.Tick);
            events.Prune(session.Combat.Tick);
            if (session.Combat.Current.Attacks.Length > 0)
            {
                var countAfterRepeat = events.ActiveAttacks.Count;
                events.ConsumeFrame(session.Combat.Current, session.Combat.Tick);
                Assert.Equal(countAfterRepeat, events.ActiveAttacks.Count);
            }

            _ = before;
        }
    }

    [Fact]
    public void MotionPresenter_InterpolatesMovedUnits()
    {
        var motion = new UnitMotionPresenter();
        var before = new BattleFrame(
            0, 0, 0, new BattleResources(0, 0),
            [new BattleUnit(1, BackpackClash.Simulation.Sides.BattleSide.Player, "guard", [new(2, 3)], 10, 10, 0, 0,
                "march", "", null, 2.5, 3.5, false)],
            [], [], [], [], [],
            null, null, []);
        var after = before with
        {
            Tick = 1,
            Units =
            [
                new BattleUnit(1, BackpackClash.Simulation.Sides.BattleSide.Player, "guard", [new(3, 3)], 10, 10, 0, 0,
                    "march", "", null, 3.5, 3.5, true)
            ],
        };
        motion.OnTickAdvanced(before, after, 0.5);
        Assert.True(motion.TryGetVisualCenter(1, after.Units[0], out var center));
        Assert.NotEqual(3.5, center.X);
    }

  private static BattleResult RunWithSpeed(BattlePlaybackSession session, int speedIndex, double totalRealSeconds)
    {
        var ctrl = session.Controller;
        ctrl.SetSpeedIndex(speedIndex);
        var elapsed = 0.0;
        while (!session.Combat.IsComplete && elapsed < totalRealSeconds)
        {
            var step = 1.0 / 60;
            ctrl.AccumulateRealTime(step);
            elapsed += step;
        }

        while (!session.Combat.IsComplete)
            session.Combat.AdvanceTick();
        return session.Combat.Result!;
    }

    private static void Advance(BattlePlaybackSession session, IReadOnlyList<double> deltas)
    {
        foreach (var d in deltas)
        {
            if (session.Combat.IsComplete) break;
            session.Controller.AccumulateRealTime(d);
        }
    }
}