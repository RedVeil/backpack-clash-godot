using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandMovement;
using BackpackClash.Simulation.Sides;
using Xunit;
using static BackpackClash.Simulation.SandMovement.SandMovementResolver;

namespace BackpackClash.Simulation.Tests;

public sealed partial class SandMovementTests
{
    private readonly SandMovementResolver _resolver = new();
    private static readonly SandBattlefield Open = new(12, 8, 0, (_, _) => true);

    private static SandMovementIntention Ranked(SandUnitId id, GridCoord[] cells, params GridCoord[][] targets) =>
        new(id, BattleSide.Player, cells[0], cells, 1,
            [.. targets.Select(t => new SandMovementCandidate(t, 1)), new(cells, 0)]);

    private static SandMovementIntention Single(SandUnitId id, int x, int y, params GridCoord[] targets) =>
        Ranked(id, [new(x, y)], targets.Select(t => new[] { t }).ToArray());

    private static SandMovementIntention East(SandUnitId id, int x, int y = 1) =>
        Single(id, x, y, new GridCoord(x + 1, y));

    private static SandMovementIntention West(SandUnitId id, int x, int y = 1) =>
        Single(id, x, y, new GridCoord(x - 1, y));

    private SandResolutionResult Resolve(SandMovementIntention[] units, SandBattlefield? field = null,
        SandResolverOptions? options = null)
    {
        var result = _resolver.ResolveSandMovements(field ?? Open, units, options ?? new(Diagnostics: true));
        Assert.Null(result.InvalidReason);
        Assert.Equal(0, result.OccupancySafeguardActivations);
        Assert.Empty(PlacementOverlaps(units, result.Accepted));
        var byId = result.Accepted.ToDictionary(m => m.Id);
        var origins = ProjectOccupancy(units, []);
        foreach (var move in result.Accepted)
        foreach (var cell in move.ToCells)
        {
            if (!origins.TryGetValue(cell, out var owner) || owner == move.Id) continue;
            Assert.True(byId.ContainsKey(owner));
            Assert.DoesNotContain(cell, byId[owner].ToCells);
        }
        return result;
    }

    [Fact]
    public void RelativePriorityKeepsTheSameWinnerAfterReflectionAndInputReordering()
    {
        var relative = new SandResolverOptions(SideRelativePriority: true);
        // On the 12-column field the attacker is 7 columns from home, the defender 2.
        var left = East("attacker", 7);
        var right = West("defender", 9) with { Side = BattleSide.Enemy };
        var reflectedLeft = East("defender", 2);
        var reflectedRight = West("attacker", 4) with { Side = BattleSide.Enemy };
        Assert.Equal("defender", Assert.Single(Resolve([left, right]).Accepted).Id.Name);
        foreach (var pair in new[] { new[] { left, right }, new[] { reflectedLeft, reflectedRight } })
        {
            Assert.Equal("attacker", Assert.Single(Resolve(pair, options: relative).Accepted).Id.Name);
            Array.Reverse(pair);
            Assert.Equal("attacker", Assert.Single(Resolve(pair, options: relative).Accepted).Id.Name);
        }
    }

    [Fact]
    public void IsolatedMove_ReportsFinalEmptyPassAndLeavesInputUntouched()
    {
        var unit = East(5, 2);
        var result = Resolve([unit]);
        var move = Assert.Single(result.Accepted);
        Assert.Equal(new GridCoord(3, 1), Assert.Single(move.ToCells));
        Assert.Equal(new GridCoord(2, 1), Assert.Single(unit.OccupiedCells));
        Assert.Equal(new SandResolutionCounts(2, 0, 0, 0), result.Counts);
        Assert.Same(result.Accepted, result.Diagnostics!.Accepted);
        Assert.Empty(result.Diagnostics.Rejected);
    }

    [Fact]
    public void StaticFailures_SkipToFirstLegalCandidateInOneWave()
    {
        var unit = new SandMovementIntention("a", BattleSide.Player, new(0, 0), [new(0, 0)], 0.75,
            [new([new(-1, 0)], 1), new([new(-1, 0)], 0.5), new([new(0, 1)], 0.5), new([new(1, 0)], 0.75)]);
        var field = Open with { IsNavigable = (cell, _) => cell.Y != 1 };
        var result = Resolve([unit], field, new(MaxPasses: 1, Diagnostics: true));
        Assert.Equal(3, Assert.Single(result.Accepted).CandidateIndex);
        Assert.Equal(new SandResolutionCounts(1, 3, 0, 0), result.Counts);
        Assert.Equal(["insufficient_budget", "out_of_bounds", "not_navigable"],
            result.Diagnostics!.Rejected.Select(r => r.Reason));
        Assert.Equal([0, 1, 2], result.Diagnostics.AlternativeAttempts.Select(a => a.CandidateIndex));
        Assert.Empty(result.Diagnostics.CouldNotMove);
    }

    [Fact]
    public void Stay_IsOrderIndependentAndStopsFurtherAlternativesEvenWithoutBudget()
    {
        var unit = new SandMovementIntention("wide", BattleSide.Enemy, new(1, 1), [new(1, 1), new(2, 1)], 0,
            [new([new(2, 1), new(1, 1)], 5), new([new(2, 1), new(3, 1)], 0)]);
        var result = Resolve([unit, East("poor", 4) with { MovementBudget = 0 }]);
        Assert.Empty(result.Accepted);
        Assert.Equal(new SandResolutionCounts(1, 1, 0, 0), result.Counts);
        Assert.Equal((SandUnitId)"wide", Assert.Single(result.Diagnostics!.CouldNotMove));
    }

    [Fact]
    public void InvalidInput_RejectsWholeSubmissionBeforeWaves()
    {
        var wide = Ranked("wide", [new(1, 1), new(2, 1)]);
        foreach (var (other, reason) in new[] { (East("wide", 2), "duplicate-id"), (East("other", 2), "overlapping-start") })
        {
            var result = _resolver.ResolveSandMovements(Open, [wide, other, East("legal", 6)], new(Diagnostics: true));
            Assert.Equal(reason, result.InvalidReason);
            Assert.Empty(result.Accepted);
            Assert.Null(result.Counts);
            Assert.Equal(0, result.Diagnostics!.PassCount);
            Assert.Empty(result.Diagnostics.Rejected);
            Assert.Equal(0, result.OccupancySafeguardActivations);
        }
        Assert.Null(_resolver.ResolveSandMovements(Open, []).Counts);
        Assert.Null(_resolver.ResolveSandMovements(Open with { Width = 0 }, [wide]).Counts);
        Assert.Equal(2, Resolve([East(1, 1), East("1", 3)]).Accepted.Count);
    }

    [Theory]
    [InlineData(0, "top")]
    [InlineData(1, "bottom")]
    public void Contests_UseRightmostColumnThenAlternatingVerticalOrder(int tick, string winner)
    {
        var field = Open with { Tick = tick };
        var target = new GridCoord(4, 3);
        var top = Single("top", 4, 2, target);
        var bottom = Single("bottom", 4, 4, target);
        var left = East("left", 3, 3);
        var right = West("right", 5, 3) with { Side = BattleSide.Enemy };
        var three = Resolve([bottom, left, top], field);
        Assert.Equal((SandUnitId)winner, Assert.Single(three.Accepted).Id);
        Assert.Equal(2, three.Counts!.Contested);
        var four = Resolve([left, top, right, bottom], field);
        Assert.Equal(right.Id, Assert.Single(four.Accepted).Id);
        Assert.Equal(3, four.Counts!.Contested);
        Assert.All(four.Diagnostics!.Contested, c => Assert.Equal(right.Id, c.WinnerId));
        Assert.Equal(four.Accepted, Resolve([bottom, right, top, left], field).Accepted);
    }

    [Fact]
    public void EqualEvaluationAnchors_CompareNumericIdsAsOrdinalText()
    {
        // The reference ignores out-of-bounds origins in occupancy but still uses them for ordering.
        // This exercises a tie without submitting overlapping in-bounds footprints.
        var two = West(2, Open.Width);
        var ten = West(10, Open.Width);
        var result = Resolve([two, ten]);
        Assert.Equal(ten.Id, Assert.Single(result.Accepted).Id);
        Assert.Equal(result.Accepted, Resolve([ten, two]).Accepted);
    }

    [Fact]
    public void FootprintPriority_IgnoresLogicalAnchorAndRowsOutsideRightmostColumn()
    {
        var wide = Ranked("wide", [new(2, 1), new(3, 4), new(3, 2)], [[new(3, 1), new(4, 4), new(4, 2)]]);
        var middle = East("middle", 3, 3);
        var above = East("above", 3, 0);
        Assert.Equal(["above", "wide", "middle"], Resolve([middle, wide, above]).Accepted.Select(m => m.Id.ToString()));
        Assert.Equal(["wide", "middle", "above"],
            Resolve([above, middle, wide], Open with { Tick = 1 }).Accepted.Select(m => m.Id.ToString()));
    }

    [Fact]
    public void LaterCellContest_CallbackCanSuppressAlternativeWithoutCountingContest()
    {
        var wide = Ranked("wide", [new(2, 2), new(2, 3)], [new(3, 2), new(3, 3)], [new(2, 1), new(2, 2)]);
        var rival = Ranked("rival", [new(4, 4), new(4, 3)], [[new(3, 4), new(3, 3)]]);
        var field = Open with { Tick = 1 };
        var ordinary = Resolve([wide, rival], field);
        Assert.Equal(1, ordinary.Accepted.Single(m => m.Id == wide.Id).CandidateIndex);
        Assert.Equal(0, ordinary.Counts!.Contested);
        Assert.Equal("contested_destination", Assert.Single(ordinary.Diagnostics!.Rejected).Reason);
        var calls = 0;
        var result = Resolve([wide, rival], field, new(Diagnostics: true, ShouldRemainStationary: context =>
        {
            calls++;
            Assert.Same(wide, context.Unit);
            Assert.Same(rival, context.LostContestTo);
            Assert.Same(wide.Candidates[0], context.LostCandidate);
            Assert.Equal(new GridCoord(3, 3), context.WinnerProjectedAnchor);
            return true;
        }));
        Assert.Equal(1, calls);
        Assert.Equal(rival.Id, Assert.Single(result.Accepted).Id);
        Assert.Equal(new SandResolutionCounts(2, 1, 0, 0), result.Counts);
        Assert.Equal("behavior_remain_stationary", Assert.Single(result.Diagnostics!.Rejected).Reason);
        Assert.Empty(result.Diagnostics.AlternativeAttempts);
    }
}
