using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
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

    private static RunLaunchFingerprint Fingerprint(RunState run) => RunLaunchFingerprint.FromRun(run);

    [Fact]
    public void LogicalCenter_UsesOccupiedCells_NotTargetTrace()
    {
        var unit = new BattleUnit(
            1, BattleSide.Player, "guard", [new GridCoord(2, 3)], 10, 10, 0, 0,
            "engage", "enemy", "u:2", 15.5, 8.5, false);
        var center = BattleUnitPosition.LogicalCenter(unit);
        Assert.Equal(2.5, center.X);
        Assert.Equal(3.5, center.Y);
        Assert.NotEqual(unit.TargetX, center.X);
    }

    [Fact]
    public void PlaybackSpeed_DoesNotChangeFinalOutcome_OnMilitaryBattle()
    {
        var baseline = MilitaryBattleSession();
        var baseResult = RunWithSpeed(baseline, speedIndex: 2, maxWallSeconds: 180);
        AssertCombatOccurred(baseResult);
        for (var speed = 0; speed < BattlePlaybackController.SpeedSteps.Length; speed++)
        {
            var session = MilitaryBattleSession();
            var result = RunWithSpeed(session, speed, maxWallSeconds: 180);
            Assert.Equal(baseResult.Ticks, result.Ticks);
            Assert.Equal(baseResult.Outcome, result.Outcome);
            Assert.Equal(baseResult.EndReason, result.EndReason);
        }
    }

    [Fact]
    public void VariableFrameDelta_MatchesContinuousAccumulation()
    {
        Assert.True(BattlefieldPreviewSession.TryCreate(FreshRun(), false, out var preview, out _));
        var a = BattlePlaybackSession.Start(preview!, Fingerprint(FreshRun()), false);
        var b = a.Restart();
        Advance(a, [(1.0 / 30), (1.0 / 30), (1.0 / 30)]);
        Advance(b, [0.1]);
        Assert.Equal(a.Combat.Tick, b.Combat.Tick);
        Assert.Equal(a.Combat.Result?.Outcome, b.Combat.Result?.Outcome);
    }

    [Fact]
    public void MultipleTicksPerRenderedFrame_ConsumesEachAttackBatchOnce()
    {
        var prepared = G07TestSupport.PrepareFixture(
            G07TestSupport.LoadFixture("economy/production-seed-13.json"));
        var session = BattlePlaybackSession.FromPrepared(prepared, Fingerprint(FreshRun()), false);
        var driver = new BattlefieldBattleDriver(session);
        session.Controller.MaxTicksPerFrame = 8;
        var safety = 0;
        while (!session.Combat.IsComplete && session.Combat.Tick < 250 && safety++ < 500)
        {
            driver.ProcessFrame(session.Combat.TickDuration * 4);
            var ticks = session.Combat.Current.Tick;
            var before = driver.Events.ActiveAttacks.Count;
            driver.Events.ConsumeFrame(session.Combat.Current, ticks);
            driver.Events.ConsumeFrame(session.Combat.Current, ticks);
            Assert.Equal(before, driver.Events.ActiveAttacks.Count);
        }
    }

    [Fact]
    public void Pause_StepAndResume_AdvancesOneTickAtATime()
    {
        var prepared = G07TestSupport.PrepareFixture(
            G07TestSupport.LoadFixture("economy/production-seed-13.json"));
        var session = BattlePlaybackSession.FromPrepared(prepared, Fingerprint(FreshRun()), false);
        Assert.False(session.Combat.IsComplete);
        var startTick = session.Combat.Tick;
        session.Controller.Paused = true;
        Assert.Equal(0, session.Controller.AccumulateRealTime(1));
        Assert.True(session.Controller.StepOnceWhilePaused());
        Assert.Equal(startTick + 1, session.Combat.Tick);
    }

    [Fact]
    public void PausedAndStep_UseLogicalPositionWithoutResidualMotion()
    {
        var motion = new UnitMotionPresenter();
        var before = FrameWithUnit(1, 2, 3, 20.5, 20.5, moved: false);
        var after = FrameWithUnit(1, 3, 3, 20.5, 20.5, moved: true);
        motion.OnTickAdvanced(before, after, 0.5);
        motion.SetSnapLogical(true);
        motion.TryGetVisualCenter(1, after.Units[0], out var center);
        Assert.Equal(3.5, center.X);
        Assert.Equal(3.5, center.Y);
    }

    [Fact]
    public void MotionPresenter_InterpolatesMovedUnits_WhenTargetsDiffer()
    {
        var motion = new UnitMotionPresenter();
        var before = FrameWithUnit(1, 2, 3, 20.5, 20.5, moved: false);
        var after = FrameWithUnit(1, 3, 3, 20.5, 20.5, moved: true);
        motion.OnTickAdvanced(before, after, 0.5);
        Assert.True(motion.TryGetVisualCenter(1, after.Units[0], out var center));
        Assert.Equal(2.5, center.X, 1);
        Assert.NotEqual(20.5, center.X);
    }

    [Fact]
    public void Restart_IsDeterministic()
    {
        Assert.True(BattlefieldPreviewSession.TryCreate(FreshRun(), false, out var preview, out _));
        var first = BattlePlaybackSession.Start(preview!, Fingerprint(FreshRun()), false);
        Advance(first, [2.0]);
        var restarted = first.Restart();
        Advance(restarted, [2.0]);
        Assert.Equal(first.Combat.Tick, restarted.Combat.Tick);
        Assert.Equal(first.Combat.Current.Units.Length, restarted.Combat.Current.Units.Length);
    }

    [Fact]
    public void AttackEvents_AreConsumedOncePerTick()
    {
        Assert.True(BattlefieldPreviewSession.TryCreate(FreshRun(), false, out var preview, out _));
        var session = BattlePlaybackSession.Start(preview!, Fingerprint(FreshRun()), false);
        var events = new BattlePresentationEvents();
        session.Controller.Paused = true;
        while (!session.Combat.IsComplete && session.Combat.Tick < 400)
        {
            if (!session.Controller.StepOnceWhilePaused()) break;
            events.ConsumeFrame(session.Combat.Current, session.Combat.Tick);
            events.Prune(session.Combat.Tick);
            if (session.Combat.Current.Attacks.Length > 0)
            {
                var countAfterRepeat = events.ActiveAttacks.Count;
                events.ConsumeFrame(session.Combat.Current, session.Combat.Tick);
                Assert.Equal(countAfterRepeat, events.ActiveAttacks.Count);
            }
        }
    }

    [Fact]
    public void SelectedUnit_ClearsWhenUnitNotAlive()
    {
        int? selected = 7;
        var frame = new BattleFrame(
            1, 0.1, 0, new BattleResources(0, 0),
            [new BattleUnit(7, BattleSide.Player, "guard", [new(1, 1)], 0, 10, 0, 0, "", "", null, 2, 2, false)],
            [], [], [new(7, BattleSide.Player, "guard", 1, new(1, 1))], [], [], null, null, []);
        if (!frame.Units.Any(u => u.Id == selected && u.Alive))
            selected = null;
        Assert.Null(selected);
    }

    [Fact]
    public void BuildingHitFlash_UsesDefenderSideKey()
    {
        var events = new BattlePresentationEvents();
        var attack = new BattleAttack(
            BattleSide.Player, 1, null, null, "barracks-1", default, new(0, 0), new(1, 1), 4);
        var frame = new BattleFrame(
            3, 0.3, 0, new BattleResources(0, 0), [], [], [], [], [], [attack],
            null, null, []);
        events.ConsumeFrame(frame, 1);
        Assert.Contains(events.HitFlashes, f => f.BuildingKey == BattlePresentationEvents.BuildingKey(BattleSide.Enemy, "barracks-1"));
    }

    [Fact]
    public void OpposingDuplicateBuildingIds_RenderLookupBySide()
    {
        Assert.True(BattlefieldPreviewSession.TryCreate(FreshRun(), mirrorMatch: true, out var preview, out _));
        var session = BattlePlaybackSession.Start(preview!, Fingerprint(FreshRun()), mirrorMatch: true);
        var playerIds = session.PreparedBattle.Buildings[0].Select(b => b.Id).ToHashSet();
        foreach (var id in session.PreparedBattle.Buildings[1].Select(b => b.Id))
            Assert.Contains(id, playerIds);
        var frame = session.Combat.Current;
        var keyed = frame.Buildings.GroupBy(b => (b.Side, b.Id)).Count();
        Assert.Equal(frame.Buildings.Length, keyed);
    }

    [Fact]
    public void ExitBattle_DoesNotMutateCityBuilderRun()
    {
        var interaction = new CityBuilderInteraction(FreshRun());
        var before = Fingerprint(interaction.Run);
        Assert.True(BattlefieldPreviewSession.TryCreate(interaction.Run, mirrorMatch: false, out var preview, out _));
        var battle = BattlePlaybackSession.Start(preview!, before, mirrorMatch: false);
        Advance(battle, [1.5]);
        var after = Fingerprint(interaction.Run);
        Assert.Equal(before, after);
    }

    [Fact]
    public void RepeatedPlaybackEntryExit_KeepsRunStable()
    {
        var interaction = new CityBuilderInteraction(FreshRun());
        var baseline = Fingerprint(interaction.Run);
        for (var i = 0; i < 3; i++)
        {
            Assert.True(BattlefieldPreviewSession.TryCreate(interaction.Run, false, out var preview, out _));
            var session = BattlePlaybackSession.Start(preview!, baseline, false);
            Advance(session, [0.5]);
            _ = session.Restart();
            Assert.Equal(baseline, Fingerprint(interaction.Run));
        }
    }

    [Fact]
    public void EmptyTileSelection_ReturnsNoUnitMatch()
    {
        Assert.False(BattleUnitPosition.OccupiesTile(
            new BattleUnit(1, BattleSide.Player, "guard", [new(1, 1)], 1, 1, 0, 0, "", "", null, 9, 9, false),
            5, 5));
    }

    [Fact]
    public void ResultsDismissal_SurvivesRepeatedRefresh()
    {
        var state = new BattleResultsPresentationState();
        Assert.True(state.TryPresent(true, 120));
        state.Dismiss();
        for (var i = 0; i < 20; i++)
        {
            Assert.False(state.ShouldShowPanel(true, 120));
            Assert.False(state.TryPresent(true, 120));
        }
    }

    [Fact]
    public void ResultsDismissal_ResetsOnNewBattle()
    {
        var state = new BattleResultsPresentationState();
        state.Dismiss();
        state.Reset();
        Assert.True(state.ShouldShowPanel(true, 40));
        Assert.True(state.TryPresent(true, 40));
    }

    [Fact]
    public void Accumulator_PreservesBacklogWhenPerFrameCapReached()
    {
        var session = MilitaryBattleSession();
        var tick = session.Combat.TickDuration;
        session.Controller.MaxTicksPerFrame = 2;
        var advanced = session.Controller.AccumulateRealTime(tick * 10);
        Assert.Equal(2, advanced);
        Assert.Equal(2, session.Combat.Tick);
        Assert.InRange(session.Controller.Accumulator, tick * 7.5, tick * 8.5);
        var backlog = session.Controller.Accumulator;
        var midTick = session.Combat.Tick;
        session.Controller.AccumulateRealTime(tick * 2);
        Assert.True(session.Combat.Tick > midTick);
        Assert.True(session.Controller.Accumulator > 0 || session.Combat.Tick >= midTick + 2);
        Assert.True(backlog >= tick * 7.5);
    }

    [Fact]
    public void LargeFrameDelta_RecoversBacklogAcrossFrames()
    {
        var session = MilitaryBattleSession();
        session.Controller.MaxTicksPerFrame = 3;
        session.Controller.Paused = false;
        var tick = session.Combat.TickDuration;
        var before = session.Combat.Tick;
        session.Controller.AccumulateRealTime(tick * 20);
        Assert.True(session.Combat.Tick >= before + 3);
        var mid = session.Combat.Tick;
        session.Controller.AccumulateRealTime(tick * 20);
        Assert.True(session.Combat.Tick > mid);
    }

    [Fact]
    public void AdvanceInterpolation_ChainsNextSegment_WhenElapsedExactlyCompletesDuration()
    {
        const double duration = 0.1;
        var motion = new UnitMotionPresenter();
        motion.OnTickAdvanced(FrameAt(1, 0, 0), FrameAt(1, 1, 0, moved: true), duration);
        motion.OnTickAdvanced(FrameAt(1, 1, 0), FrameAt(1, 1, 1, moved: true), duration);
        motion.OnTickAdvanced(FrameAt(1, 1, 1), FrameAt(1, 2, 1, moved: true), duration);
        var logical = FrameAt(1, 2, 1).Units[0];

        motion.AdvanceInterpolation(duration, duration);
        motion.TryGetVisualCenter(1, logical, out var first);
        Assert.Equal(1.5, first.X, 2);
        Assert.Equal(0.5, first.Y, 2);

        motion.AdvanceInterpolation(duration, duration);
        Assert.True(motion.TryGetVisualCenter(1, logical, out var second));
        Assert.Equal(1.5, second.X, 2);
        Assert.InRange(second.Y, 0.5, 1.5);
        Assert.True(second.Y >= first.Y - 0.001);

        motion.AdvanceInterpolation(duration, duration);
        motion.TryGetVisualCenter(1, logical, out var third);
        Assert.Equal(2.5, third.X, 2);
        Assert.Equal(1.5, third.Y, 2);
        Assert.True(third.X >= second.X - 0.001);
    }

    [Fact]
    public void MotionPresenter_ConsumesMultipleSegmentsInOneRenderedFrame()
    {
        var motion = new UnitMotionPresenter();
        var u = FrameWithUnit(1, 0, 0, 9, 9, false);
        for (var step = 1; step <= 3; step++)
        {
            var before = FrameWithUnit(1, step - 1, 0, 9, 9, false);
            var after = FrameWithUnit(1, step, 0, 9, 9, true);
            motion.OnTickAdvanced(before with { Tick = step - 1 }, after with { Tick = step }, 0.1);
        }

        motion.AdvanceInterpolation(0.35, 0.1);
        var logical = FrameWithUnit(1, 3, 0, 9, 9, true).Units[0];
        motion.TryGetVisualCenter(1, logical, out var center);
        Assert.Equal(3.5, center.X, 1);
    }

    private static BattlePlaybackSession MilitaryBattleSession()
    {
        var prepared = G07TestSupport.PrepareFixture(
            G07TestSupport.LoadFixture("economy/production-seed-13.json"));
        return BattlePlaybackSession.FromPrepared(prepared, Fingerprint(FreshRun()), mirrorMatch: false);
    }

    private static void AssertCombatOccurred(BattleResult result)
    {
        Assert.True(result.PlayerSpawned > 0 || result.EnemySpawned > 0);
        Assert.True(
            result.UnitDeaths.Length > 0
            || result.PlayerDestroyedIds.Length > 0
            || result.EnemyDestroyedIds.Length > 0);
    }

    private static BattleFrame FrameAt(int id, int x, int y, bool moved = false) =>
        FrameWithUnit(id, x, y, x + 9.5, y + 9.5, moved);

    private static BattleFrame FrameWithUnit(int id, int x, int y, double targetX, double targetY, bool moved) =>
        new(0, 0, 0, new BattleResources(0, 0),
            [new BattleUnit(id, BattleSide.Player, "guard", [new(x, y)], 10, 10, 0, 0,
                "march", "", null, targetX, targetY, moved)],
            [], [], [], [], [], null, null, []);

    private static BattleResult RunWithSpeed(BattlePlaybackSession session, int speedIndex, double maxWallSeconds)
    {
        var ctrl = session.Controller;
        ctrl.SetSpeedIndex(speedIndex);
        var elapsed = 0.0;
        var step = 1.0 / 60;
        while (!session.Combat.IsComplete && elapsed < maxWallSeconds)
        {
            ctrl.AccumulateRealTime(step);
            elapsed += step;
        }

        Assert.True(session.Combat.IsComplete, "Playback controller should reach battle completion within wall time.");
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