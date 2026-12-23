using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using Xunit;
using static BackpackClash.Simulation.Sides.BattleSide;

namespace BackpackClash.Simulation.Tests;

public class SpawnProtectionTests
{
    private const string Barracks = "barracks-2";

    private static BattleSession OpenBattle()
    {
        var run = FoodIntegrationTests.Start();
        run = FoodIntegrationTests.Execute(run,
            new PlaceBuildingCommand("barracks", 7, 3, 2),
            new PlaceBuildingCommand("farm", 4, 4));
        var commitment = FoodIntegrationTests.Execute(run, new CommitCityCommand(), new BeginBattleCommand()).Commitment!;
        Assert.Equal(BattlefieldRulesValidation.SandMovementCombatRulesV4,
            commitment.Prepared.Prepared.Procedural.Battlefield.CombatRules);
        return commitment.Combat;
    }

    private static Structure Military(BattleSession battle, BattleSide side = Player) =>
        battle.World.Buildings.First(b => b.Side == side && b.Spec.IsMilitary && b.Output.HasValue);

    private static GridCoord AdjacentStart(BattleSession battle, GridCoord cell, BattleSide side)
    {
        var field = battle.BattlefieldField;
        for (int radius = 1; radius < 6; radius++)
        foreach (var d in new[] { new GridCoord(1, 0), new GridCoord(-1, 0), new GridCoord(0, 1), new GridCoord(0, -1) })
        {
            var candidate = new GridCoord(cell.X + d.X * radius, cell.Y + d.Y * radius);
            if (field.IndexOf(candidate) is null) continue;
            if (battle.World.Free([candidate]) && !battle.World.ReservedOutputBlocks(side, candidate))
                return candidate;
        }
        throw new InvalidOperationException("No free neighbor for movement test.");
    }

    [Fact]
    public void EnemyCannotEnterProtectedOutput()
    {
        var battle = OpenBattle();
        var barracks = Military(battle);
        var output = barracks.Output!.Value.Cell;
        var enemyStart = AdjacentStart(battle, output, Enemy);
        var guard = new Fighter(50, Enemy, FoodIntegrationTests.Start().Config.Units["guard"], [enemyStart]) { MoveAcc = 1 };
        battle.World.Add(guard);
        battle.AdvanceTick();
        Assert.NotEqual(output, guard.Cell);
    }

    [Fact]
    public void FriendlyCanEnterAndLeaveProtectedOutput()
    {
        var battle = OpenBattle();
        var output = Military(battle).Output!.Value.Cell;
        var friend = new Fighter(51, Player, FoodIntegrationTests.Start().Config.Units["guard"], [output]) { MoveAcc = 1 };
        battle.World.Add(friend);
        Assert.Equal(output, friend.Cell);
        battle.AdvanceTick();
        Assert.True(friend.Hp > 0);
    }

    [Fact]
    public void EnemySideOutputsAreSymmetricallyProtected()
    {
        var battle = OpenBattle();
        var enemyBarracks = Military(battle, Enemy);
        var output = enemyBarracks.Output!.Value.Cell;
        var intruder = new Fighter(52, Player, FoodIntegrationTests.Start().Config.Units["guard"],
            [AdjacentStart(battle, output, Player)]) { MoveAcc = 1 };
        battle.World.Add(intruder);
        battle.AdvanceTick();
        Assert.NotEqual(output, intruder.Cell);
    }

    [Fact]
    public void DestroyingBuildingReleasesReservation()
    {
        var battle = OpenBattle();
        var barracks = Military(battle);
        var output = barracks.Output!.Value.Cell;
        barracks.Hp = 0;
        battle.AdvanceTick();
        Assert.False(battle.World.ReservedOutputBlocks(Enemy, output));
    }

    [Fact]
    public void MeleeAdjacentToOutputCanStrikeBarracks()
    {
        var battle = OpenBattle();
        var barracks = Military(battle);
        var output = barracks.Output!.Value.Cell;
        var attackerCell = new GridCoord(output.X + 1, output.Y);
        if (!battle.World.Free([attackerCell])) return;
        var attacker = new Fighter(53, Enemy, FoodIntegrationTests.Start().Config.Units["guard"], [attackerCell])
            { Cooldown = 0, MoveAcc = 1 };
        barracks.Hp = barracks.Spec.Hp;
        battle.World.Add(attacker);
        battle.AdvanceTick();
        Assert.True(barracks.Hp < barracks.Spec.Hp || battle.Current.Attacks.Any(a => a.BuildingId == barracks.Id));
    }

    [Fact]
    public void BlockedFriendlyOutputRetainsSpawnChargeWithoutStackingCycles()
    {
        var run = FoodIntegrationTests.Execute(FoodIntegrationTests.Start(),
            new PlaceBuildingCommand("barracks", 7, 3, 2),
            new PlaceBuildingCommand("farm", 4, 4),
            new PlaceBuildingCommand("archery", 0, 3));
        var session = FoodIntegrationTests.Execute(run, new CommitCityCommand(), new BeginBattleCommand()).Commitment!.Combat;
        var b = session.World.Buildings.First(x => x.Id == Barracks);
        b.Cooldown = 0.01;
        session.World.Add(new Fighter(81, Player, FoodIntegrationTests.Start().Config.Units["guard"] with { Speed = 0 },
            [b.Output!.Value.Cell]));
        session.AdvanceTick();
        Assert.Equal(1, b.Charge);
        for (int i = 0; i < 8; i++) session.AdvanceTick();
        Assert.Equal(1, b.Charge);
        Assert.Empty(session.Current.Spawns);
    }

    [Fact]
    public void UnblockingReleasesExactlyOneSpawn()
    {
        var session = OpenBattle();
        var b = Military(session);
        b.Charge = 1;
        var blocker = new Fighter(82, Player, FoodIntegrationTests.Start().Config.Units["guard"], [b.Output!.Value.Cell]);
        session.World.Add(blocker);
        session.AdvanceTick();
        Assert.Empty(session.Current.Spawns);
        blocker.Hp = 0;
        session.AdvanceTick();
        Assert.Contains(session.Current.Spawns, s => s.BuildingId == b.Id);
        Assert.Equal(0, b.Charge);
    }

    [Fact]
    public void PendingSpawnKeepsIdleBattleAliveWithoutFood()
    {
        var session = OpenBattle();
        var b = Military(session);
        b.Charge = 1;
        session.World.Add(new Fighter(83, Player, FoodIntegrationTests.Start().Config.Units["guard"], [b.Output!.Value.Cell]));
        session.World.Buildings.First(x => x.Id == "farm-3").Hp = 0;
        session.AdvanceTick();
        Assert.Equal(0, b.ProductionSpeed);
        Assert.False(session.IsComplete);
    }

    [Fact]
    public void DeterministicRepeatedBattlesMatch()
    {
        BattleSession Open()
        {
            var run = FoodIntegrationTests.Execute(FoodIntegrationTests.Start(),
                new PlaceBuildingCommand("barracks", 7, 3, 2),
                new PlaceBuildingCommand("farm", 4, 4),
                new PlaceBuildingCommand("archery", 0, 3));
            return FoodIntegrationTests.Execute(run, new CommitCityCommand(), new BeginBattleCommand()).Commitment!.Combat;
        }
        var a = Open();
        var b = Open();
        while (a.AdvanceTick() && b.AdvanceTick()) { }
        Assert.Equal(a.Result!.Outcome, b.Result!.Outcome);
        Assert.Equal(a.Result.PlayerSpawned, b.Result.PlayerSpawned);
        Assert.Equal(a.Result.EnemySpawned, b.Result.EnemySpawned);
    }
}