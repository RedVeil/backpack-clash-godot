using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Sim;
using Xunit;
using static BackpackClash.Simulation.Sides.BattleSide;

namespace BackpackClash.Simulation.Tests;

public class SpawnProtectionTests
{
    private const string Barracks = "barracks-2";

    private static RunState ActiveRun(bool scarred = false, double speed = 13.5)
    {
        var run = FoodIntegrationTests.Start(body => body["units"]!["guard"]!["speed"] = speed);
        run = FoodIntegrationTests.Execute(run,
            new PlaceBuildingCommand("barracks", 7, 3, 2),
            new PlaceBuildingCommand("farm", 4, 4));
        if (scarred)
            run = run with { City = run.City with { Buildings = run.City.Buildings.Select(b =>
                b.Id == Barracks ? b with { Scarred = true } : b).ToArray() } };
        return FoodIntegrationTests.Execute(run, new CommitCityCommand(), new BeginBattleCommand());
    }

    private static BattleSession OpenBattle()
    {
        var commitment = ActiveRun().Commitment!;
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

    private static readonly GameConfigRoot Config = G07TestSupport.LoadDev().Config;

    private static Structure Site(string id, int x) =>
        new(id, Player, Config.Buildings["barracks"], [new(x, 5), new(x, 6)], new(new(5, 5), x == 4 ? 0 : 2));

    private static CombatWorld Field(bool v4, params Structure[] sites) =>
        new(G07TestSupport.AssemblePaintedWorld(8, 14, 1, (_, _) => "grass"),
            TerrainTableRuntime.Provisional, Config.Fight, sites, true, v4);

    [Theory]
    [InlineData(true, UnitAttackKind.Melee, 1, true)]
    [InlineData(false, UnitAttackKind.Melee, 1, false)]
    [InlineData(true, UnitAttackKind.Ranged, 1, false)]
    [InlineData(true, UnitAttackKind.Ranged, 2, true)]
    [InlineData(true, UnitAttackKind.Melee, 2, true)]
    [InlineData(false, UnitAttackKind.Melee, 2, true)]
    public void OutputExtendsOnlyV4MeleeReach(bool v4, UnitAttackKind kind, int range, bool hits)
    {
        var site = Site(Barracks, 4);
        var world = Field(v4, site);
        var spec = Config.Units["guard"] with { AttackKind = kind, AttackRange = range, Speed = 0 };
        var attacker = new Fighter(53, Enemy, spec, [new(6, 5)]) { Cooldown = 0 };
        world.Add(attacker);
        world.Step(1);
        world.ApplyStrikes();
        Assert.Equal(site.Spec.Hp - (hits ? spec.Damage : 0), site.Hp);
        if (hits)
        {
            var endpoint = v4 && kind == UnitAttackKind.Melee ? new GridCoord(5, 5) : new GridCoord(4, 5);
            Assert.Equal(endpoint, Assert.Single(world.Attacks).To);
            Assert.Equal(endpoint, attacker.Plan.Aim!.Value.Cell);
        }
        else Assert.Empty(world.Attacks);
    }

    [Fact]
    public void EnemyCannotOverlapOutputWithSecondaryCell()
    {
        var world = Field(true, Site(Barracks, 4));
        var unit = new Fighter(1, Enemy, Config.Units["guard"], [new(6, 5), new(5, 5)]);
        Assert.True(world.Free(unit.Cells));
        Assert.Throws<InvalidOperationException>(() => world.Add(unit));
        Field(false, Site(Barracks, 4)).Add(unit);
    }

    [Fact]
    public void SharedOutputRemainsProtectedUntilLastOwnerDies()
    {
        var first = Site("first", 4);
        var second = Site("second", 6);
        var world = Field(true, first, second);
        var cell = first.Output!.Value.Cell;
        Assert.True(world.ReservedOutputBlocks(Enemy, cell));
        first.Hp = 0;
        world.RemoveBuildings([0]);
        Assert.True(world.ReservedOutputBlocks(Enemy, cell));
        Assert.False(world.ReservedOutputBlocks(Player, cell));
        second.Hp = 0;
        world.RemoveBuildings([1]);
        Assert.False(world.ReservedOutputBlocks(Enemy, cell));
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
    public void ScarredProductionCarriesOverflowThroughBlockageAndFoodLoss()
    {
        var session = ActiveRun(scarred: true, speed: 0.1).Commitment!.Combat;
        var b = Military(session);
        Assert.True(b.Scarred);
        var blocker = new Fighter(83, Player, Config.Units["guard"] with { Speed = 0 }, [b.Output!.Value.Cell]);
        session.World.Add(blocker);
        int spawned = 0;
        void Cycle()
        {
            b.Cooldown = 0.01;
            Assert.True(session.AdvanceTick());
            spawned += session.Current.Spawns.Count(s => s.Side == Player && s.BuildingId == b.Id);
        }
        Cycle();
        Assert.Equal(0.75, b.Charge);
        Cycle();
        Assert.Equal(1.5, b.Charge);
        Assert.Equal(0, spawned);
        var frozen = b.Cooldown;
        for (int i = 0; i < 10; i++) session.AdvanceTick();
        Assert.Equal(frozen, b.Cooldown);
        Assert.Equal(1.5, b.Charge);
        blocker.Hp = 0;
        session.AdvanceTick();
        Assert.Single(session.Current.Spawns);
        spawned++;
        Assert.Equal(0.5, b.Charge);
        for (int cycle = 3; cycle <= 8; cycle++)
        {
            foreach (var u in session.World.Units) u.Hp = 0;
            Cycle();
            Assert.Equal(cycle * 0.75, spawned + b.Charge);
        }
        Assert.Equal(6, spawned);
        Cycle();
        session.World.Buildings.Single(x => x.Side == Player && x.Id == "farm-3").Hp = 0;
        Cycle();
        Assert.Equal(0, b.ProductionSpeed);
        Assert.Equal(1.5, b.Charge);
        Assert.False(session.IsComplete);
        foreach (var u in session.World.Units) u.Hp = 0;
        Assert.True(session.AdvanceTick());
        Assert.Equal(b.Id, Assert.Single(session.Current.Spawns).BuildingId);
        Assert.Equal(0.5, b.Charge);
        var cooldown = b.Cooldown;
        session.AdvanceTick();
        Assert.Equal(cooldown, b.Cooldown);
        Assert.Empty(session.Current.Spawns);
    }

    [Fact]
    public void DestroyedProducerCannotReleasePendingOrPrepaidSpawns()
    {
        var session = OpenBattle();
        var b = Military(session);
        b.Charge = 1;
        b.Queue = 1;
        var blocker = new Fighter(84, Player, Config.Units["guard"], [b.Output!.Value.Cell]);
        session.World.Add(blocker);
        session.AdvanceTick();
        b.Hp = blocker.Hp = 0;
        session.AdvanceTick();
        Assert.False(session.World.ReservedOutputBlocks(Enemy, b.Output.Value.Cell));
        Assert.Empty(session.Current.Spawns);
        Assert.Equal(0, session.Current.Buildings.Single(x => x.Side == Player && x.Id == b.Id).Cycle);
    }

    [Fact]
    public void PrepaidQueueIsReadyDespiteFoodLossAndShowsBlockedAtFullProgress()
    {
        var session = OpenBattle();
        var b = Military(session);
        b.Queue = 1;
        session.World.Add(new Fighter(85, Player, Config.Units["guard"] with { Speed = 0 }, [b.Output!.Value.Cell]));
        session.World.Buildings.Single(x => x.Side == Player && x.Id == "farm-3").Hp = 0;
        session.AdvanceTick();
        Assert.Equal(b.Interval, b.Cooldown);
        var food = session.Food(Player).Consumers[b.Id];
        Assert.Equal(0, food.Received);
        var state = session.Current.Buildings.Single(x => x.Side == Player && x.Id == b.Id);
        Assert.Equal(1, state.Cycle);
        Assert.Equal("Spawn ready  •  Output blocked",
            MilitaryProductionStatus.Describe(food, state.Cycle, state.SpawnCharge, state.SpawnQueue, true));
        Assert.Equal("Spawn ready", MilitaryProductionStatus.Describe(food, 1, 1.5, 0, false));
        Assert.Equal("No food", MilitaryProductionStatus.Describe(food, 0.5, 0.5, 0, false));
    }

    [Fact]
    public void BlockedSaveReplaysEveryFrameAndResult()
    {
        // A slow first guard occupies its output across the second production pulse.
        var run = ActiveRun(speed: 0.1);
        var original = run.Commitment!.Combat;
        var repeated = ActiveRun(speed: 0.1).Commitment!.Combat;
        BattleSession? loaded = null;
        while (true)
        {
            if (loaded == null && Military(original).Charge >= 1)
            {
                var state = original.Current.Buildings.Single(x => x.Side == Player && x.Id == Barracks);
                Assert.Equal(1, state.Cycle);
                Assert.Contains(original.Current.Units, u => u.Cells.Contains(state.Output!.Value.Cell));
                var save = RunSaveJson.Read(RunSaveJson.Write(RunSave.Capture(run)));
                loaded = RunReconstruction.Restore(save, run.Config, run.Prepared).Commitment!.Combat;
            }
            var frame = SnapshotJson.Write(original.Current);
            Assert.Equal(frame, SnapshotJson.Write(repeated.Current));
            if (loaded != null) Assert.Equal(frame, SnapshotJson.Write(loaded.Current));
            var advanced = original.AdvanceTick();
            Assert.Equal(advanced, repeated.AdvanceTick());
            if (loaded != null) Assert.Equal(advanced, loaded.AdvanceTick());
            if (!advanced) break;
        }
        Assert.NotNull(loaded);
        Assert.Equal(SnapshotJson.Write(original.Result!), SnapshotJson.Write(loaded.Result!));
        Assert.Equal(SnapshotJson.Write(original.Result!), SnapshotJson.Write(repeated.Result!));
    }
}
