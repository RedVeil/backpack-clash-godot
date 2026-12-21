using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandMovement;
using Xunit;
using static BackpackClash.Simulation.SandMovement.SandMovementResolver;

namespace BackpackClash.Simulation.Tests;

public sealed partial class SandMovementTests
{
    [Theory]
    [InlineData(false, 120)]
    [InlineData(true, 5040)]
    public void PermanentBlockOverridesDeferral_InEverySubmissionOrder(bool multiLevel, int permutations)
    {
        var escape = Single("escape", 5, 3, new(4, 3), new(5, 4));
        escape = escape with { Candidates = [escape.Candidates[0], new([new(5, 4)], 0.75)] };
        var backup = East("backup", 4) with { Candidates = [new([new(5, 1)], 0.5)] };
        var wide = Ranked("wide", [new(6, 1), new(6, 2), new(6, 3)], [[new(5, 1), new(5, 2), new(5, 3)]]);
        var blocked = West("blocked", 5, 2);
        SandMovementIntention[] units = multiLevel
            ? [escape, blocked, wide, backup, Ranked("wall", [new(3, 2), new(3, 3), new(4, 3)]),
                West("link", 4, 2), West("follower", 7, 1)]
            : [escape, blocked, wide, backup, Ranked("wall", [new(4, 2), new(4, 3)])];

        SandResolvedMove[] expected =
        [
            new(escape.Id, 1, escape.OccupiedCells, escape.Candidates[1].DestinationCells, 0.75),
            new(backup.Id, 0, backup.OccupiedCells, backup.Candidates[0].DestinationCells, 0.5),
        ];
        var occupancy = ProjectOccupancy(units, expected);
        var checkedOrders = 0;
        CheckOrders(0);
        Assert.Equal(permutations, checkedOrders);

        void CheckOrders(int start)
        {
            if (start == units.Length)
            {
                // Both the permanent block and its effect on the follower must settle in wave one.
                var first = Resolve(units, options: new(MaxPasses: 1));
                Assert.Equal(expected[1], Assert.Single(first.Accepted));
                var failures = multiLevel ? 5 : 3;
                Assert.Equal(new SandResolutionCounts(1, failures, failures, 0), first.Counts);

                var result = Resolve(units);
                Assert.Equal(expected, result.Accepted);
                var state = new SandExecutionState(units);
                Assert.Equal(expected, state.ExecuteSandMovements(result.Accepted));
                Assert.Equal(occupancy, ProjectOccupancy(units, result.Accepted));
                foreach (var (cell, owner) in occupancy) Assert.Contains(cell, state.OccupiedByUnit[owner]);
                foreach (var unit in units)
                {
                    var cost = unit.Id == escape.Id ? 0.75 : unit.Id == backup.Id ? 0.5 : 0;
                    Assert.Equal(unit.MovementBudget - cost, state.Budgets[unit.Id]);
                }
                checkedOrders++;
                return;
            }

            for (var i = start; i < units.Length; i++)
            {
                (units[start], units[i]) = (units[i], units[start]);
                CheckOrders(start + 1);
                (units[start], units[i]) = (units[i], units[start]);
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LongChain_SettlesInOneWaveInEitherDirection(bool east)
    {
        const int length = 2048;
        var units = Enumerable.Range(1, length).Select(x => east ? East(x, x) : West(x, x)).ToArray();
        if (!east) Array.Reverse(units);
        var result = Resolve(units, Open with { Width = length + 2 }, new(MaxPasses: 1));
        Assert.Equal(new SandResolutionCounts(1, 0, 0, 0), result.Counts);
        Assert.Equal(length, result.Accepted.Count);
        Assert.Equal(Enumerable.Range(1, length).Reverse().Select(x => new GridCoord(x + (east ? 1 : -1), 1)),
            result.Accepted.Select(move => move.ToCells[0]));
    }

    [Fact]
    public void PermanentBlock_PropagatesThroughEntireChainInOneWave()
    {
        var units = Enumerable.Range(1, 500).Select(x => East(x, x)).Append(Single(501, 501, 1)).ToArray();
        var result = Resolve(units, Open with { Width = 503 }, new(1, true));
        Assert.Empty(result.Accepted);
        Assert.Equal(new SandResolutionCounts(1, 500, 500, 0), result.Counts);
        Assert.Equal(500, result.Diagnostics!.CouldNotMove.Count);
        Assert.Equal(new SandDependencyFailure(1, 2), result.Diagnostics.DependencyFailures[0]);
        Assert.Equal(new SandStationaryBlocker(500, new(501, 1), 501), result.Diagnostics.StationaryBlockers[^1]);
    }

    [Fact]
    public void LateralEscape_ReleasesFollowersAfterStationaryBlock()
    {
        var front = Single("front", 4, 1, new(5, 1), new(4, 2));
        SandMovementIntention[] units = [East("a", 2), East("b", 3), front, Single("wall", 5, 1)];
        Assert.Empty(Resolve(units, options: new(MaxPasses: 1)).Accepted);
        var result = Resolve(units);
        Assert.Equal(["front", "b", "a"], result.Accepted.Select(m => m.Id.ToString()));
        Assert.Equal([1, 0, 0], result.Accepted.Select(m => m.CandidateIndex));
        Assert.Equal(new GridCoord(4, 2), result.Accepted[0].ToCells[0]);
        Assert.Equal(new SandResolutionCounts(3, 1, 1, 0), result.Counts);
        Assert.Equal(result.Accepted, Resolve(units.Reverse().ToArray()).Accepted);
    }

    [Fact]
    public void DeferredPreferredClaim_ReservesTileUntilOccupantChoosesAlternative()
    {
        var high = Ranked("H", [new(7, 1), new(7, 2)], [[new(6, 1), new(6, 2)]]);
        var mover = Single("M", 6, 2, new(6, 3), new(5, 2));
        SandMovementIntention[] units = [East("L", 5), Single("S", 6, 3), high, mover];
        var result = Resolve(units);
        Assert.Equal(["H", "M"], result.Accepted.Select(m => m.Id.ToString()));
        Assert.Equal(high.Candidates[0].DestinationCells, result.Accepted[0].ToCells);
        Assert.Equal(1, result.Accepted[1].CandidateIndex);
        Assert.Equal(new SandResolutionCounts(3, 2, 1, 0), result.Counts);
        Assert.Equal(result.Accepted, Resolve(units.Reverse().ToArray()).Accepted);
    }

    [Fact]
    public void PreferredClaimLosesDependency_BackupReceivesTileWithinSameWave()
    {
        var high = Ranked("H", [new(8, 1), new(8, 2)], [[new(7, 1), new(7, 2)]]);
        var mover = Single("M", 7, 2, new GridCoord(7, 3));
        SandMovementIntention[] units = [high, East("L", 6), mover, West("Z", 8, 3)];
        var result = Resolve(units, options: new(1, true));
        Assert.Equal(["Z", "L"], result.Accepted.Select(m => m.Id.ToString()));
        Assert.Equal(new GridCoord(7, 1), result.Accepted[1].ToCells[0]);
        Assert.Equal(new SandResolutionCounts(1, 2, 1, 1), result.Counts);
        Assert.Equal(new SandDependencyFailure("H", "M"), Assert.Single(result.Diagnostics!.DependencyFailures));
        Assert.Equal(result.Accepted, Resolve(units.Reverse().ToArray()).Accepted);
    }

    [Fact]
    public void MultiCellClaim_RequiresAllDependenciesAndKeepsRetainedCells()
    {
        var big = Ranked("big", [new(1, 1), new(2, 1), new(1, 2), new(2, 2)],
            [[new(2, 1), new(3, 1), new(2, 2), new(3, 2)]]);
        var intruder = Single("intruder", 2, 0, new GridCoord(2, 1));
        SandMovementIntention[] units = [East("bottom", 3, 2), big, East("top", 3), intruder, East("follow", 0)];
        var result = Resolve(units);
        Assert.Equal(["top", "bottom", "big", "follow"], result.Accepted.Select(m => m.Id.ToString()));
        var occupancy = ProjectOccupancy(units, result.Accepted);
        Assert.Equal(big.Id, occupancy[new(2, 1)]);
        Assert.Equal((SandUnitId)"follow", occupancy[new(1, 1)]);
        var blocked = Resolve(units, Open with { IsNavigable = (cell, _) => cell != new GridCoord(4, 2) });
        Assert.Equal((SandUnitId)"top", Assert.Single(blocked.Accepted).Id);
        Assert.Contains(new SandStationaryBlocker("big", new(3, 1), "bottom"), blocked.Diagnostics!.StationaryBlockers);
    }

    [Fact]
    public void SwapAndPartialFootprintExchange_AreBothRejected()
    {
        var swap = Resolve([East("a", 2), West("b", 3)]);
        Assert.Empty(swap.Accepted);
        Assert.All(swap.Diagnostics!.Rejected, r => Assert.Equal("direct_swap", r.Reason));
        Assert.Equal(2, Assert.Single(swap.Diagnostics.Cycles).Ids.Count);
        var left = Ranked("left", [new(1, 1), new(2, 1)], [[new(2, 1), new(2, 2)]]);
        var right = Ranked("right", [new(1, 2), new(2, 2)], [[new(1, 1), new(1, 2)]]);
        var partial = Resolve([left, right]);
        Assert.Empty(partial.Accepted);
        Assert.Single(partial.Diagnostics!.Cycles);
    }

    [Fact]
    public void Cycle_RejectsAllMembersThenTriesAlternative()
    {
        SandMovementIntention[] units =
        [
            East("a", 2, 2), Single("b", 3, 2, new(3, 3), new(4, 2)),
            West("c", 3, 3), Single("d", 2, 3, new GridCoord(2, 2)),
        ];
        var result = Resolve(units);
        Assert.Equal(new SandResolutionCounts(3, 4, 0, 0), result.Counts);
        Assert.All(result.Diagnostics!.Rejected, r => Assert.Equal("dependency_cycle", r.Reason));
        Assert.Equal(["a", "b", "c", "d"], Assert.Single(result.Diagnostics.Cycles).Ids.Select(id => id.ToString()));
        var move = Assert.Single(result.Accepted);
        Assert.Equal((SandUnitId)"b", move.Id);
        Assert.Equal(1, move.CandidateIndex);
    }

    [Fact]
    public void AllDeferred_PromotesTogetherWithoutARejection()
    {
        var slider = Single("A", 5, 1, new(4, 1), new(6, 1));
        var wide = Ranked("B", [new(3, 1), new(4, 1)], [new(4, 1), new(5, 1)], [new(2, 1), new(3, 1)]);
        var result = Resolve([wide, slider]);
        Assert.Equal(new SandResolutionCounts(3, 0, 0, 0), result.Counts);
        Assert.Empty(result.Diagnostics!.AlternativeAttempts);
        Assert.Equal(2, result.Accepted.Count);
        Assert.All(result.Accepted, m => Assert.Equal(1, m.CandidateIndex));
        Assert.Equal(result.Accepted, Resolve([slider, wide]).Accepted);
    }

    [Fact]
    public void DefaultCap_StopsBeforeSixtyFifthWave()
    {
        Assert.Equal(64, DefaultMaxPasses);
        var unit = East("mover", 2);
        var moves = Enumerable.Repeat(unit.Candidates[0], 64).Append(new SandMovementCandidate([new(2, 2)], 1));
        SandMovementIntention[] units = [unit with { Candidates = moves.ToArray() }, Single("wall", 3, 1)];
        var result = _resolver.ResolveSandMovements(Open, units);
        Assert.Empty(result.Accepted);
        Assert.Equal(new SandResolutionCounts(64, 64, 64, 0), result.Counts);
        Assert.Equal(64, Assert.Single(Resolve(units, options: new(MaxPasses: 65)).Accepted).CandidateIndex);
    }
}
