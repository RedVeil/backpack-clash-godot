using System.Text.Json;
using System.Text.Json.Nodes;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandMovement;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class SandMovementFixtureTests
{
    [Theory]
    [InlineData("contested-tile")]
    [InlineData("forward-chain")]
    public void MovementReplay_MatchesEntireFrozenSummary(string scenario)
    {
        var fixture = G07TestSupport.LoadFixture($"movement/{scenario}.json");
        var input = fixture.Input;
        Assert.Equal("resolveSandMovements", input.GetProperty("resolver").GetString());
        var field = input.GetProperty("field");
        var navigation = input.GetProperty("navigation");
        Assert.Equal("open", navigation.GetProperty("mode").GetString());
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var blocked = navigation.TryGetProperty("blockedCells", out var cells)
            ? cells.Deserialize<HashSet<GridCoord>>(json)! : [];
        var battlefield = new SandBattlefield(
            field.GetProperty("width").GetInt32(), field.GetProperty("height").GetInt32(),
            field.GetProperty("tick").GetInt32(), (cell, _) => !blocked.Contains(cell));
        static SandUnitId ReadId(JsonElement id) =>
            id.ValueKind == JsonValueKind.String ? id.GetString()! : id.GetDouble();

        var units = input.GetProperty("units").EnumerateArray().Select(unit => new SandMovementIntention(
            ReadId(unit.GetProperty("id")),
            (BattleSide)unit.GetProperty("side").GetInt32(),
            unit.GetProperty("anchor").Deserialize<GridCoord>(json),
            unit.GetProperty("occupiedCells").Deserialize<GridCoord[]>(json)!,
            unit.GetProperty("movementBudget").GetDouble(),
            unit.GetProperty("candidates").Deserialize<SandMovementCandidate[]>(json)!)).ToArray();

        var result = new SandMovementResolver().ResolveSandMovements(battlefield, units);
        Assert.Null(result.Diagnostics);
        var summary = JsonSerializer.SerializeToNode(new
        {
            Accepted = result.Accepted.Select(move => new
            {
                Id = (object?)move.Id.Name ?? move.Id.Number,
                move.CandidateIndex, move.FromCells, move.ToCells, move.MovementCost,
            }),
            result.Counts,
            result.InvalidReason,
            result.OccupancySafeguardActivations,
        }, json);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(fixture.Expected.GetRawText()), summary),
            $"Expected {fixture.Expected}, got {summary}");
    }

    [Fact]
    public void PreparedMasks_SideSpecificEligibilityAndPhysicalObstructionChangeAfterRemoval()
    {
        var battle = G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json"));
        var map = battle.Battlefield;
        var buildings = BattlePreparation.NavigationBuildings(battle);
        var manager = new NavigationMaskManager(map, TerrainTableRuntime.FromConfig(battle.Prepared.Procedural));
        var masks = manager.Initialize(buildings);
        var origin = new GridCoord(9, 10);
        var target = new GridCoord(9, 11);
        var index = map.IndexOf(target)!.Value;
        Assert.Contains(index, buildings[1].Cells);
        Assert.Equal(1, masks.Sides[0].FriendlyBuildingBlocked[index]);
        var resolver = new SandMovementResolver();

        bool CanEnter(BattleSide side, bool physical)
        {
            var unit = new SandMovementIntention(42, side, origin, [origin], 1, [new([target], 1)]);
            var field = new SandBattlefield(map.Width, map.Height, manager.Revision, (cell, mover) =>
            {
                Assert.Equal(target, cell);
                Assert.Equal(unit.Id, mover.Id);
                Assert.Equal(side, mover.Side);
                Assert.Same(unit.OccupiedCells, mover.Origin);
                Assert.Same(unit.Candidates[0].DestinationCells, mover.Destination);
                var i = map.IndexOf(cell)!.Value;
                var advance = NavigationMaskGenerator.OrdinaryAdvancePermitted(manager.Masks!, mover.Side);
                return advance[i] != 0 && (!physical || !manager.Buildings.Any(b => b.Alive && b.Cells.Contains(i)));
            });
            return resolver.ResolveSandMovements(field, [unit]).Accepted.Count == 1;
        }

        Assert.False(CanEnter(BattleSide.Player, physical: false));
        Assert.True(CanEnter(BattleSide.Enemy, physical: false));
        Assert.False(CanEnter(BattleSide.Enemy, physical: true));
        Assert.Same(masks, manager.Masks);
        manager.RegenerateAfterRemovals(buildings, [1], 2);
        Assert.True(CanEnter(BattleSide.Player, physical: true));
        Assert.True(CanEnter(BattleSide.Enemy, physical: true));
        Assert.Equal(2, manager.Revision);
    }
}
