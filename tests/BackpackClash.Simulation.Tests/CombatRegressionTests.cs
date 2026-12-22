using System.Text.Json;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;
using Xunit;
using static BackpackClash.Simulation.Tests.CombatBattleFixtureTests;
using static BackpackClash.Simulation.Sides.BattleSide;

namespace BackpackClash.Simulation.Tests;

public class CombatRegressionTests
{
    private static readonly GameConfigRoot Config = G07TestSupport.LoadDev().Config;

    private static PreparedBattle Prepare(string path = Mixed) =>
        G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture(path));

    private static CombatWorld Field(Structure[]? buildings = null, Func<int, int, string>? paint = null) =>
        new(G07TestSupport.AssemblePaintedWorld(8, 14, 1, paint ?? ((_, _) => "grass")),
            TerrainTableRuntime.Provisional, Config.Fight, buildings ?? [], true);

    private static Fighter Unit(int id, BattleSide side, int x, int y, string kind = "guard") =>
        new(id, side, Config.Units[kind], [new(x, y)]) { MoveAcc = 1, Cooldown = 0.01 };

    private static Structure Wall(int x, int y, BattleSide side = Enemy) =>
        new($"wall-{x}-{y}", side, Config.Buildings["wall"], [new(x, y)]);

    [Fact]
    public void SameSeedSteppedAndCompleteSessionsStayIndependentAndPreserveInput()
    {
        var prepared = Prepare();
        var before = prepared.Cities.Select(G07TestSupport.CityFingerprint).ToArray();
        var stepped = new BattleSession(prepared, new(true, true));
        var direct = new BattleSession(prepared, new(true, true));
        var opening = stepped.Current;
        for (int i = 0; i < 100; i++) Assert.True(stepped.AdvanceTick());
        Assert.Equal(0, direct.Current.Tick);
        var paused = JsonSerializer.Serialize(stepped.Current);
        var result = direct.RunToCompletion();
        Assert.Equal(paused, JsonSerializer.Serialize(stepped.Current));
        while (stepped.AdvanceTick()) Assert.Equal(stepped.Tick, stepped.Current.Tick);
        Assert.False(stepped.AdvanceTick());
        Assert.Same(opening, stepped.Frames[0]);
        Assert.Empty(opening.Units);
        Assert.Equal(JsonSerializer.Serialize(result), JsonSerializer.Serialize(stepped.Result));
        Assert.Equal(JsonSerializer.Serialize(direct.Frames), JsonSerializer.Serialize(stepped.Frames));
        Assert.Equal(before, prepared.Cities.Select(G07TestSupport.CityFingerprint));
    }

    [Fact]
    public void ReplayAndDiagnosticsAreObservational()
    {
        var prepared = Prepare();
        var replay = new BattleSession(prepared, new(true, true));
        var headless = new BattleSession(prepared);
        var expected = replay.RunToCompletion();
        Assert.Equal(JsonSerializer.Serialize(expected with { Diagnostics = null }),
            JsonSerializer.Serialize(headless.RunToCompletion()));
        Assert.Empty(headless.Frames);
        Assert.Null(headless.Diagnostics);
        Assert.Equal(JsonSerializer.Serialize(replay.Current), JsonSerializer.Serialize(headless.Current));
        Assert.Equal("keeps", expected.EndReason);
        Assert.Equal(expected.Duration, expected.EnemyKeepDestroyedAt);
        Assert.Equal("win", expected.Outcome);
    }

    [Theory]
    [InlineData(Mixed)]
    [InlineData(Ranged)]
    [InlineData(Destruction)]
    [InlineData(Economy)]
    public void EveryLivingFootprintIsDisjointTraversableAndOutsideBuildings(string path)
    {
        var battle = path == Ranged ? FrozenRangedProjection(G07TestSupport.LoadFixture(path)) : Prepare(path);
        var session = new BattleSession(battle, new(false, true));
        var table = TerrainTableRuntime.FromConfig(battle.Prepared.Procedural);
        var occupied = new HashSet<GridCoord>();
        int revision = 1;
        while (session.AdvanceTick())
        {
            var frame = session.Current;
            if (frame.BuildingDeaths.Length > 0) revision++;
            Assert.Equal(revision, frame.NavigationRevision);
            occupied.Clear();
            foreach (var b in frame.Buildings.Where(b => b.Alive))
                foreach (var c in b.Cells) Assert.True(occupied.Add(c));
            foreach (var u in frame.Units.Where(u => u.Alive))
            foreach (var c in u.Cells)
            {
                Assert.True(occupied.Add(c));
                Assert.True(TerrainMovement.IsTraversable(table,
                    battle.Battlefield.TerrainAtIndex(battle.Battlefield.IndexOf(c)!.Value)!));
            }
        }
        Assert.Equal(0, session.Diagnostics!.Sand.AtomicExecutionFailures);
        Assert.Equal(0, session.Diagnostics.Sand.OccupancySafeguardActivations);
    }

    [Fact]
    public void BothMeleeStrikesLandEvenWhenLethal()
    {
        var world = Field();
        var left = Unit(1, Player, 5, 5);
        var right = Unit(2, Enemy, 6, 5);
        left.Hp = right.Hp = 1;
        world.Add(left);
        world.Add(right);
        world.Step(1);
        Assert.All(world.Units, u => Assert.Equal(1, u.Hp));
        world.ApplyStrikes();
        Assert.Equal(2, world.Attacks.Count);
        Assert.All(world.Units, u => Assert.True(u.Hp <= 0));
    }

    [Fact]
    public void ContestedApproachLoserStaysAndBothStrikeAtActualPositions()
    {
        var world = Field();
        world.Add(Unit(1, Player, 5, 5));
        world.Add(Unit(2, Enemy, 7, 5));
        world.Step(1);
        world.ApplyStrikes();
        Assert.Equal(new GridCoord(5, 5), world.Units[0].Cell);
        Assert.Equal(new GridCoord(6, 5), world.Units[1].Cell);
        Assert.Equal(2, world.Attacks.Count);
        Assert.Equal(world.Attacks[0].From, world.Attacks[1].To);
        Assert.Equal(world.Attacks[0].To, world.Attacks[1].From);
    }

    [Theory]
    [InlineData("archer", 7)]
    [InlineData("lightCav", 3)]
    [InlineData("heavyCav", 3)]
    public void AttackableBuildingBeatsUnitMerelyInAggro(string kind, int enemyY)
    {
        var wall = Wall(6, 7);
        var w = Field([wall]);
        var attacker = Unit(1, Player, 5, 7, kind);
        w.Add(attacker);
        w.Add(Unit(2, Enemy, kind == "archer" ? 14 : 5, enemyY));
        w.Step(1);
        w.ApplyStrikes();
        Assert.Equal(wall.Id, attacker.Plan.Aim?.Building?.Id);
        Assert.Equal(wall.Id, Assert.Single(w.Attacks).BuildingId);
    }

    [Theory]
    [InlineData("guard", "rock", false)]
    [InlineData("guard", "water", false)]
    [InlineData("guard", "forest", true)]
    [InlineData("archer", "rock", false)]
    [InlineData("archer", "forest", false)]
    [InlineData("archer", "water", true)]
    public void AcquisitionAndWaterShots(string kind, string terrain, bool acquired)
    {
        var w = Field(paint: (x, y) => x == 4 && y == 3 ? terrain : "grass");
        var attacker = Unit(1, Player, 2, 3, kind);
        w.Add(attacker);
        w.Add(Unit(2, Enemy, 6, 3));
        w.Step(1);
        w.ApplyStrikes();
        Assert.Equal(acquired, attacker.Plan.Aim != null);
        Assert.Equal(acquired && kind == "archer", w.Attacks.Any(a => a.AttackerId == 1));
    }

    [Fact]
    public void ABlockedPreferredTargetDoesNotHideAnAccessibleBuilding()
    {
        var wall = Wall(3, 10);
        var w = Field([wall], (x, y) => x == 5 && y == 3 ? "rock" : "grass");
        var archer = Unit(1, Player, 3, 3, "archer");
        w.Add(archer);
        w.Add(Unit(2, Enemy, 7, 3));
        w.Step(1);
        w.ApplyStrikes();
        Assert.True(archer.Plan.BuildingFallback);
        Assert.Equal(wall.Id, Assert.Single(w.Attacks).BuildingId);
    }

    [Fact]
    public void SiegePeelAndExplicitBuildingRefusal()
    {
        foreach (var kind in new[] { "catapult", "ballista" })
        {
            var w = Field([Wall(4, 3)]);
            var siege = Unit(1, Player, 3, 3, kind);
            w.Add(siege);
            w.Add(Unit(2, Enemy, 3, 4));
            w.Step(1);
            Assert.Equal(kind == "ballista", siege.Plan.Aim?.Unit != null);
            Assert.Equal(kind == "catapult", siege.Plan.Aim?.Building != null);
        }
        var refuse = Field([Wall(4, 3)]);
        var unit = new Fighter(1, Player, Config.Units["archer"] with { AttackBuildings = false }, [new(3, 3)]);
        refuse.Add(unit);
        refuse.Step(1);
        Assert.Null(unit.Plan.Aim);
    }

    [Fact]
    public void ForestDepartureCostAndChargingDoNotAdvanceShotClock()
    {
        var world = Field(paint: (x, _) => x == 2 ? "forest" : "grass");
        var u = Unit(1, Player, 2, 5);
        world.Add(u);
        world.Step(1);
        Assert.False(u.Moved);
        world.Step(2);
        Assert.True(u.Moved);
        Assert.Equal(1 + 2 * u.Spec.Speed * world.Dt - 2, u.MoveAcc, 10);
        Assert.Equal(0.01, u.Cooldown);
    }

    [Theory]
    [InlineData(6, false, false)]
    [InlineData(8, false, false)]
    [InlineData(10, true, false)]
    [InlineData(10, false, true)]
    public void OnlyEnemyTownWithNoEligibleLaneObjectivePullsTowardKeep(int x, bool correct, bool objective)
    {
        var keep = new Structure("keep", Enemy, Config.Buildings["keep"], [new(17, 9), new(17, 10)]);
        var w = Field(objective ? [keep, Wall(17, 3)] : [keep]);
        var u = Unit(3, Player, x, 1);
        w.Add(u);
        w.Step(1);
        Assert.Equal(correct, u.Plan.Centerward);
        Assert.Equal(objective, u.Plan.LaneObjectiveSuppresses);
        Assert.Equal(correct ? new GridCoord(x, 2) : new GridCoord(x + 1, 1), u.Cell);
    }

    [Fact]
    public void MultiCellSpawnAndMovementCheckEveryCell()
    {
        var session = new BattleSession(Prepare());
        var b = session.World.Buildings.Single(s => s.Side == Player && s.Spec.IsMilitary);
        var output = b.Output!.Value.Cell;
        Assert.False(session.TrySpawn(b, false, [output, b.Cells[0]]));
        Assert.False(session.TrySpawn(b, false, [output, new(-1, 0)]));
        Assert.False(session.TrySpawn(b, false, [output, output]));
        var neighbor = new[] { new GridCoord(output.X, output.Y + 1), new GridCoord(output.X, output.Y - 1),
            new GridCoord(output.X + 1, output.Y) }.First(c => session.World.Free([c]));
        Assert.True(session.TrySpawn(b, false, [output, neighbor]));
        Assert.Equal(new[] { output, neighbor }, Assert.Single(session.World.Units).Cells);

        var w = Field([Wall(4, 4)]);
        var pair = new Fighter(1, Player, Config.Units["guard"] with { AttackBuildings = false },
            [new(3, 3), new(3, 4)]) { MoveAcc = 1 };
        w.Add(pair);
        w.Step(1);
        Assert.DoesNotContain(new GridCoord(4, 3), pair.Plan.Steps);
        Assert.True(pair.Moved);
        Assert.Equal(new GridCoord(pair.Cell.X, pair.Cell.Y + 1), pair.Cells[1]);
        Assert.False(w.Free([new(0, 0), pair.Cells[1]]));
    }

    [Fact]
    public void BlockedOutputMissesPulseWithoutPaymentOrDeferredSpawn()
    {
        var s = new BattleSession(Prepare());
        var b = s.World.Buildings.Single(b => b.Spec.IsMilitary && b.Side == Player);
        var gold = s.Current.Resources.PlayerGold;
        b.Cooldown = 0.01;
        var blocker = new Fighter(99, Player, Config.Units["guard"], [b.Output!.Value.Cell]);
        s.World.Add(blocker);
        s.AdvanceTick();
        Assert.Empty(s.Current.Spawns);
        Assert.Equal(gold, s.Current.Resources.PlayerGold);
        Assert.Equal(0, b.Queue);
        Assert.Equal(0, b.Charge);
        s.AdvanceTick();
        Assert.True(blocker.Moved);
        s.AdvanceTick();
        Assert.Empty(s.Current.Spawns);
        b.Cooldown = 0.01;
        s.AdvanceTick();
        Assert.Single(s.Current.Spawns);
        Assert.Equal(gold - b.Spec.Upkeep, s.Current.Resources.PlayerGold);
    }

    [Fact]
    public void TwoBuildingsFallTogetherAndNextTickEntersOpenedCells()
    {
        var prepared = Prepare();
        var session = new BattleSession(prepared, new(false, true));
        var targets = session.World.Buildings.Where(b => b.Side == Enemy && b.Spec.IsMilitary).ToArray();
        int id = 100;
        foreach (var target in targets)
        {
            var cell = target.Cells.First(c => session.World.Free([new(c.X - 1, c.Y)]));
            var fighter = Unit(id++, Player, cell.X - 1, cell.Y);
            session.World.Add(fighter);
            target.Hp = 1;
        }
        session.AdvanceTick();
        Assert.Equal(2, session.Current.BuildingDeaths.Length);
        Assert.Equal(1, session.Diagnostics!.Sand.MaskRegenerations);
        Assert.All(targets, b => Assert.True(session.World.Free(b.Cells.AsSpan())));
        session.AdvanceTick();
        Assert.Contains(session.Current.Units, u => targets.Any(b => b.Cells.Contains(u.Cell)));
        Assert.Equal(2, session.Current.NavigationRevision);
        Assert.All(targets, b => Assert.False(b.Alive));
    }

    [Fact]
    public void SimultaneousKeepDestructionDrawsAndTimeoutUsesRoundedTicks()
    {
        var battle = Prepare();
        var s = new BattleSession(battle, new(false, true));
        foreach (var keep in s.World.Buildings.Where(b => b.Spec.Id == "keep"))
        {
            var cell = keep.Cells.SelectMany(c => new GridCoord[] { new(c.X - 1, c.Y), new(c.X + 1, c.Y),
                new(c.X, c.Y - 1), new(c.X, c.Y + 1) }).First(c => s.World.Free([c]));
            s.World.Add(Unit(100 + (int)keep.Side, keep.Side == Player ? Enemy : Player, cell.X, cell.Y));
            keep.Hp = 1;
        }
        s.AdvanceTick();
        Assert.Equal("keeps", s.Result!.EndReason);
        Assert.Equal("draw", s.Result.Outcome);
        Assert.Equal(s.TickDuration, s.Result.PlayerKeepDestroyedAt);
        Assert.Equal(s.TickDuration, s.Result.EnemyKeepDestroyedAt);
        var timeout = new BattleSession(battle, new(Duration: 0.125)).RunToCompletion();
        Assert.Equal("timeout", timeout.EndReason);
        Assert.Equal(3, timeout.Ticks);
        Assert.Equal("draw", timeout.Outcome);
    }

    [Fact]
    public void FailedApproachWaitsThreeReadyAttemptsAndReopensBeforeExpiry()
    {
        var world = Field(paint: (x, y) => (x, y) is (1, 3) or (2, 2) or (2, 4) ? "rock" : "grass");
        var pursuer = Unit(1, Player, 2, 3);
        var stationary = Config.Units["guard"] with { Speed = 0 };
        var blocker = new Fighter(2, Player, stationary, [new(3, 3)]);
        world.Add(pursuer);
        world.Add(blocker);
        world.Add(new(3, Enemy, stationary, [new(5, 3)]));
        pursuer.MoveAcc = 0;
        world.Step(1);
        Assert.Equal(0, pursuer.Memory.FailStreak);
        for (int tick = 2; tick <= 4; tick++) world.Step(tick);
        Assert.Equal(12, pursuer.Memory.Quiet["u:3"].Until);
        Assert.Equal(1, world.Stats!.TargetDeprioritizations);
        world.Step(5);
        Assert.Null(pursuer.Plan.Aim);
        blocker.Hp = 0;
        world.RemoveDead();
        world.Step(6);
        Assert.Equal("u:3", pursuer.Plan.Aim?.Key);
        Assert.Equal(new GridCoord(3, 3), pursuer.Cell);
        Assert.Empty(pursuer.Memory.Quiet);
    }

    [Fact]
    public void ExtendedMeleeSelectsHittableCellThroughAllyAndCornerGrazingRayIsBlocked()
    {
        var target = new Structure("wall", Enemy, Config.Buildings["wall"], [new(3, 4), new(2, 5)]);
        var w = Field([target], (x, y) => (x, y) == (5, 4) ? "forest" : "grass");
        w.Add(Unit(1, Player, 2, 3, "pikeman"));
        w.Add(Unit(2, Player, 2, 4));
        w.Step(1);
        w.ApplyStrikes();
        Assert.Equal(new GridCoord(2, 5), w.Attacks.Single(a => a.AttackerId == 1).To);
        Assert.NotNull(w.Blocker(new(4, 4), new(6, 6)));
        Assert.Null(w.Blocker(new(5, 4), new(6, 4)));
        Assert.NotNull(w.Blocker(new(6, 4), new(5, 4)));
    }

    [Fact]
    public void TowerShootsOverFriendlyWallButEnemyWallAndOtherBuildingsBlock()
    {
        var tower = new Structure("tower", Player, Config.Buildings["tower"], [new(4, 3)]);
        foreach (var b in new[] { Wall(5, 3, Player), Wall(5, 3), new Structure("farm", Player,
            Config.Buildings["farm"], [new(5, 3)]) })
        {
            var w = Field([tower, b]);
            w.Add(Unit(1, Enemy, 6, 3));
            w.FireTower(tower, Config.FightTowerNeutralReach, Config.ScarYield);
            Assert.Equal(b.Side == Player && b.Spec.Id == "wall", w.Attacks.Count == 1);
        }
    }

    [Fact]
    public void ZeroGoldCannotPayUpkeepAndAnIdleOpeningEndsAtTickZero()
    {
        var battle = Prepare();
        var player = battle.Cities[0] with { Gold = 0 };
        var session = new BattleSession(battle with { Cities = [player, battle.Cities[1]] });
        session.World.Buildings.Single(b => b.Side == Player && b.Spec.IsMilitary).Cooldown = 0;
        session.AdvanceTick();
        Assert.Empty(session.Current.Spawns);
        Assert.Equal(0, session.Current.Resources.PlayerGold);

        var idle = new BattleSession(battle with
        {
            Cities = battle.Cities.Select(c => c with { Buildings = [c.Buildings[0]] }).ToArray(),
            Buildings = battle.Buildings.Select(side => (IReadOnlyList<PreparedBuilding>)[side[0]]).ToArray()
        }, new(true));
        Assert.False(idle.AdvanceTick());
        Assert.Equal("armies-gone", idle.Result!.EndReason);
        Assert.Equal(0, idle.Tick);
        Assert.Single(idle.Frames);
    }

    [Fact]
    public void ScarredUpgradedBatchChargesOnceAndDrainsOnlyAtFreeOutput()
    {
        var battle = Prepare();
        var city = battle.Cities[0];
        var changed = city.Buildings.Select(b => b.Kind == "barracks"
            ? b with { Kind = "pikemenCamp", Scarred = true } : b).ToArray();
        var body = System.Text.Json.Nodes.JsonNode.Parse(battle.Config.Body.GetRawText())!;
        body["buildings"]!["pikemenCamp"]!["spawnCount"] = 2;
        var config = ConfigDocument.LoadConfig(JsonSerializer.SerializeToElement(body)).Config;
        var prepared = BattlePreparation.PrepareBattle(city with { Buildings = changed }, battle.Cities[1],
            config, battle.Prepared, battle.Seed);
        var s = new BattleSession(Assert.IsType<BattlePreparationResult.Ok>(prepared).Context, new(CollectDecisions: true));
        var b = s.World.Buildings.Single(b => b.Spec.Id == "pikemenCamp");
        b.Cooldown = 0;
        s.AdvanceTick();
        Assert.Equal(config.ScarYield, b.Charge);
        Assert.Empty(s.Current.Spawns);
        b.Cooldown = 0;
        s.AdvanceTick();
        Assert.Equal("pikeman", Assert.Single(s.Current.Spawns).Kind);
        Assert.Single(s.Current.Decisions);
        Assert.Equal(1, b.Queue);
        s.AdvanceTick();
        Assert.Empty(s.Current.Spawns);
        Assert.Equal(1, b.Queue);
        s.AdvanceTick();
        Assert.Single(s.Current.Spawns);
        Assert.Equal(0, b.Queue);
        Assert.Equal(city.Gold - b.Spec.Upkeep, s.Current.Resources.PlayerGold);
    }

    [Theory]
    [InlineData(Player, false)]
    [InlineData(Player, true)]
    [InlineData(Enemy, false)]
    [InlineData(Enemy, true)]
    public void MirroredIdsSuppressAttractionForEitherArmy(BattleSide side, bool reverse)
    {
        Structure[] buildings =
        [
            new("keep-1", Player, Config.Buildings["keep"], [new(0, 9)]),
            new("wall-2", Player, Config.Buildings["wall"], [new(0, 1)]),
            new("keep-1", Enemy, Config.Buildings["keep"], [new(17, 9)]),
            new("wall-2", Enemy, Config.Buildings["wall"], [new(17, 1)])
        ];
        if (reverse) Array.Reverse(buildings);
        var world = Field(buildings);
        var u = Unit(3, side, side == Player ? 10 : 7, 1);
        world.Add(u);
        world.Step(1);
        Assert.True(u.Plan.LaneObjectiveSuppresses);
        Assert.False(u.Plan.HqAttractionEligible);
        Assert.Equal(1, u.Cell.Y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FriendlyFarmCannotMakeEnemyWallLoot(bool reverse)
    {
        var farm = new Structure("shared", Player, Config.Buildings["farm"], [new(1, 5)]);
        var wall = new Structure("shared", Enemy, Config.Buildings["wall"], [new(5, 4)]);
        var loot = new Structure("other", Enemy, Config.Buildings["farm"], [new(5, 6)]);
        var world = Field(reverse ? [loot, wall, farm] : [farm, wall, loot]);
        var raider = Unit(1, Player, 5, 5, "raider");
        world.Add(raider);
        world.Step(1);
        world.ApplyStrikes();
        Assert.Same(loot, raider.Plan.Aim?.Building);
        Assert.Equal("other", Assert.Single(world.Attacks).BuildingId);
    }

    [Fact]
    public void MirrorDestructionPrunesOnlyOpponentsQuietKeyAndPreservesReplayIds()
    {
        var s = new BattleSession(Prepare(), new(true));
        var pair = s.World.Buildings.Where(b => b.Id == "barracks-2").ToArray();
        var friendly = pair.Single(b => b.Side == Player);
        var enemy = pair.Single(b => b.Side == Enemy);
        var cell = enemy.Cells.Select(c => new GridCoord(c.X - 1, c.Y)).First(c => s.World.Free([c]));
        var attacker = Unit(100, Player, cell.X, cell.Y);
        s.World.Add(attacker);
        enemy.Hp = 1;
        s.AdvanceTick();
        var death = Assert.Single(s.Current.BuildingDeaths);
        Assert.Equal((Enemy, enemy.Id), (death.Side, death.Id));
        var strike = Assert.Single(s.Current.Attacks);
        Assert.Equal(Player, strike.Side);
        Assert.Equal(enemy.Id, strike.BuildingId);
        Assert.Equal("b:barracks-2", Assert.Single(s.Current.Units).TargetKey);
        Assert.False(s.World.Free(friendly.Cells.AsSpan()));
        Assert.True(s.World.Free(enemy.Cells.AsSpan()));
        var free = Enumerable.Range(0, s.World.Field.Size).Select(i => s.World.Field.CoordinateAt(i)!.Value)
            .First(c => c.X == 25 && s.World.Free([c]));
        var defender = Unit(101, Enemy, free.X, free.Y);
        s.World.Add(defender);
        attacker.Memory.Quiet[enemy.Key] = new(20, enemy.Cells[0], Access.Temporary);
        defender.Memory.Quiet[friendly.Key] = new(20, friendly.Cells[0], Access.Temporary);
        s.AdvanceTick();
        Assert.Empty(attacker.Memory.Quiet);
        Assert.True(defender.Memory.Quiet.ContainsKey(friendly.Key));
        Assert.True(s.Current.Buildings.Single(b => b.Side == Player && b.Id == friendly.Id).Alive);
        Assert.False(s.Current.Buildings.Single(b => b.Side == Enemy && b.Id == enemy.Id).Alive);
    }
}
