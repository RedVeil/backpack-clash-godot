using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.SandMovement;
using BackpackClash.Simulation.Sides;
using Xunit;
using static BackpackClash.Simulation.SandMovement.SandMovementResolver;

namespace BackpackClash.Simulation.Tests;

public sealed partial class SandMovementTests
{
    [Fact]
    public void Execution_ChargesDisplacementsOnceAndChoosesLeftmostTopAnchor()
    {
        var big = new SandMovementIntention("big", BattleSide.Player, new(1, 1),
            [new(1, 1), new(1, 2), new(2, 1)], 3.5,
            [new([new(3, 1), new(2, 2), new(2, 1)], 1.25)]);
        SandMovementIntention[] units = [East("a", 0) with { MovementBudget = 2 }, big];
        var state = new SandExecutionState(units);
        var moves = Resolve(units).Accepted;
        Assert.Equal(2, moves.Count);
        Assert.Equal(moves, state.ExecuteSandMovements(moves.Reverse().ToArray()).Reverse());
        Assert.Equal(new GridCoord(2, 1), state.Anchors["big"]);
        Assert.Equal(new GridCoord(1, 1), state.Anchors["a"]);
        Assert.Equal(big.Candidates[0].DestinationCells, state.OccupiedByUnit["big"]);
        Assert.NotSame(big.Candidates[0].DestinationCells, state.OccupiedByUnit["big"]);
        Assert.Equal(2.25, state.Budgets["big"]);
        Assert.Equal(1, state.Budgets["a"]);
        AssertRejectedWithoutWrites(state, moves);
    }

    private static void AssertRejectedWithoutWrites(SandExecutionState state, IReadOnlyList<SandResolvedMove> moves)
    {
        var budgets = state.Budgets.ToArray();
        var anchors = state.Anchors.ToArray();
        var footprints = state.OccupiedByUnit.ToDictionary(p => p.Key, p => p.Value.ToArray());
        Assert.Empty(state.ExecuteSandMovements(moves));
        Assert.Equal(budgets, state.Budgets.ToArray());
        Assert.Equal(anchors, state.Anchors.ToArray());
        Assert.Equal(footprints.Count, state.OccupiedByUnit.Count);
        foreach (var (id, footprint) in footprints) Assert.Equal(footprint, state.OccupiedByUnit[id]);
    }

    [Fact]
    public void Execution_RejectsStaleDuplicatePartialOrInconsistentBatchesAtomically()
    {
        SandMovementIntention[] units = [East("a", 1), East("b", 2), East("c", 3)];
        var moves = Resolve(units).Accepted;
        Assert.Equal(3, moves.Count);
        var state = new SandExecutionState(units);
        AssertRejectedWithoutWrites(state, [.. moves, moves[0]]);
        AssertRejectedWithoutWrites(state, [moves[2]]);
        AssertRejectedWithoutWrites(state, [moves[0], moves[1] with { Id = "missing" }]);
        AssertRejectedWithoutWrites(state, [moves[0], moves[1] with { ToCells = moves[0].ToCells }]);
        AssertRejectedWithoutWrites(state, [moves[0], moves[1] with { ToCells = [] }]);
        state.Budgets["a"] = 0.5;
        AssertRejectedWithoutWrites(state, moves);
        state.Budgets["a"] = 1;
        state.OccupiedByUnit["a"] = [new(0, 1)];
        AssertRejectedWithoutWrites(state, moves);
        state.OccupiedByUnit["a"] = [new(1, 1)];
        state.OccupiedByUnit["extra"] = [new(4, 1)];
        AssertRejectedWithoutWrites(state, moves);
        state.OccupiedByUnit["extra"] = [new(2, 1)];
        AssertRejectedWithoutWrites(state, moves);
    }

    [Fact]
    public void Execution_RejectsEntryIntoRetainedAndStationaryCells()
    {
        var big = Ranked("wide", [new(1, 1), new(2, 1)], [[new(2, 1), new(3, 1)]]);
        var intruder = Single("intruder", 2, 0, new GridCoord(2, 1));
        SandMovementIntention[] units = [intruder, big];
        var move = Assert.Single(Resolve(units).Accepted);
        var invalid = new SandResolvedMove(intruder.Id, 0, intruder.OccupiedCells, [new(2, 1)], 1);
        var state = new SandExecutionState(units);
        AssertRejectedWithoutWrites(state, [move, invalid]);
        AssertRejectedWithoutWrites(state, [invalid]);
        Assert.Equal(new GridCoord(2, 1), Assert.Single(PlacementOverlaps(units, [move, invalid])));
        Assert.Equal(new GridCoord(2, 1), Assert.Single(PlacementOverlaps(units, [invalid])));
    }

    [Fact]
    public void DenseSeededGroups_KeepAcceptedOrderAndOccupancyAcrossShufflesAndScratchReuse()
    {
        var rng = new Mulberry32Rng(Mulberry32Rng.FormatSeed(44021));
        for (var tick = 0; tick < 12; tick++)
        {
            var field = new SandBattlefield(54, 21, tick, (cell, _) => (cell.X + cell.Y * 54) % 31 != 0);
            var units = new List<SandMovementIntention>();
            for (var y = 1; y <= 18; y++)
            for (var x = 1; x <= 50; x++)
            {
                if (rng.NextFloat() < 0.2 || !field.IsNavigable(new(x, y), default)) continue;
                var side = rng.NextFloat() < 0.5 ? BattleSide.Player : BattleSide.Enemy;
                var dx = side == BattleSide.Player ? 1 : -1;
                var dy = rng.NextFloat() < 0.5 ? 1 : -1;
                units.Add(Single(y * 54 + x, x, y, new(x + dx, y), new(x, y + dy), new(x, y - dy))
                    with { Side = side });
            }
            Assert.True(units.Count > 600);
            var order = units.ToArray();
            var expected = Resolve(order, field).Accepted;
            Assert.NotEmpty(expected);
            for (var shuffle = 0; shuffle < 4; shuffle++)
            {
                for (var i = order.Length - 1; i > 0; i--)
                {
                    var j = (int)(rng.NextFloat() * (i + 1));
                    (order[i], order[j]) = (order[j], order[i]);
                }
                var result = Resolve(order, field, new());
                Assert.Null(result.Diagnostics);
                Assert.Equal(expected, result.Accepted);
                var projected = ProjectOccupancy(order, result.Accepted);
                Assert.Equal(order.Length, projected.Count);
                var state = new SandExecutionState(order);
                Assert.Equal(expected, state.ExecuteSandMovements(result.Accepted));
                foreach (var (cell, id) in projected)
                    Assert.Equal(cell, Assert.Single(state.OccupiedByUnit[id]));
            }
        }
    }

    [Fact]
    public void FiveHundredTwoByTwoUnits_MoveWithoutOverlaps()
    {
        var units = Enumerable.Range(0, 500).Select(i =>
        {
            var x = 1 + i % 16 * 4;
            var y = 1 + i / 16 * 3;
            return Ranked(i, [new(x, y), new(x + 1, y), new(x, y + 1), new(x + 1, y + 1)],
                [[new(x + 1, y), new(x + 2, y), new(x + 1, y + 1), new(x + 2, y + 1)]]);
        }).ToArray();
        var result = Resolve(units, Open with { Width = 68, Height = 100 });
        Assert.Equal(500, result.Accepted.Count);
        Assert.Equal(2000, ProjectOccupancy(units, result.Accepted).Count);
        Assert.Equal(500, new SandExecutionState(units).ExecuteSandMovements(result.Accepted).Count);
    }

    [Fact]
    public void IndependentResolvers_DoNotShareScratchDuringNavigation()
    {
        var other = new SandMovementResolver();
        var field = Open with
        {
            IsNavigable = (_, _) =>
            {
                Assert.Single(other.ResolveSandMovements(Open, [West(4, 4)]).Accepted);
                return true;
            },
        };
        Assert.Equal(3, Resolve([East(1, 1), East(2, 2), East(3, 3)], field).Accepted.Count);
    }
}
