using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class NavigationMaskTests
{
    private static TerrainTableRuntime Table => TerrainTableRuntime.Provisional;

    [Fact]
    public void EnclosedPocket_IsExcludedFromGeneralNavigation()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(16, 10, 2, (x, y) =>
        {
            if (x >= 6 && x <= 9 && y >= 3 && y <= 6 && (x is 6 or 9 || y is 3 or 6)) return "rock";
            return "grass";
        });
        var masks = NavigationMaskGenerator.Generate(battlefield, Table, []);
        var interior = battlefield.IndexOf(8, 4)!.Value;
        Assert.Equal(0, masks.PhysicalBlocked[interior]);
        Assert.Equal(1, masks.Enclosed[interior]);
        Assert.Equal(0, masks.GeneralNavigable[interior]);
        Assert.Equal(1, masks.GeneralStrategicExclusion[interior]);
        Assert.True(masks.Diagnostics.EnclosedPocketCount > 0);
    }

    [Fact]
    public void DirectionalDeadEnd_DoesNotRemoveTheMainHighway()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(18, 10, 2, (x, y) =>
            (x is 8 or 9) && y >= 1 && y <= 6 ? "rock" : "grass");
        var masks = NavigationMaskGenerator.Generate(battlefield, Table, []);
        var highway = battlefield.IndexOf(4, 8)!.Value;
        Assert.Equal(1, masks.GeneralNavigable[highway]);
        Assert.Equal(1, masks.Sides[0].AdvancePermitted[highway]);
        Assert.Equal(1, masks.Sides[1].AdvancePermitted[highway]);
    }

    [Fact]
    public void FriendlyBuildings_BlockPreprocessingWhileEnemyBuildingsStayTransparent()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(12, 8, 2, (_, _) => "grass");
        var friendly = battlefield.IndexOf(4, 3)!.Value;
        var enemy = battlefield.IndexOf(battlefield.Width - 5, 3)!.Value;
        var masks = NavigationMaskGenerator.Generate(battlefield, Table,
        [
            new NavigationBuilding(BattleSide.Player, [friendly]),
            new NavigationBuilding(BattleSide.Enemy, [enemy]),
        ]);
        Assert.Equal(0, masks.Sides[0].Navigable[friendly]);
        Assert.Equal(1, masks.Sides[0].FriendlyBuildingBlocked[friendly]);
        Assert.Equal(0, masks.Sides[0].AdvancePermitted[friendly]);
        Assert.Equal(1, masks.Sides[0].Navigable[enemy]);
        Assert.Equal(0, masks.Sides[0].FriendlyBuildingBlocked[enemy]);
        Assert.Equal(1, masks.Sides[1].FriendlyBuildingBlocked[enemy]);
        Assert.Equal(0, masks.PhysicalBlocked[enemy]);
    }

    [Fact]
    public void SymmetricBattlefield_MirrorsAdvanceMasksForBothArmies()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(14, 9, 2, (x, y) =>
            y == 4 && (x == 15 || x == 16) ? "rock" : "grass");
        var masks = NavigationMaskGenerator.Generate(battlefield, Table, []);
        Assert.Equal(Reflect(masks.PhysicalBlocked, battlefield.Width), masks.PhysicalBlocked);
        Assert.Equal(Reflect(masks.Sides[0].AdvancePermitted, battlefield.Width), masks.Sides[1].AdvancePermitted);
        Assert.Equal(Reflect(masks.Sides[0].OpeningDistanceUp, battlefield.Width), masks.Sides[1].OpeningDistanceUp);
        Assert.Equal(Reflect(masks.Sides[0].OpeningDistanceDown, battlefield.Width), masks.Sides[1].OpeningDistanceDown);
    }

    [Fact]
    public void MaskRegeneration_OpensFriendlyAlleyAfterBuildingRemoval()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(14, 7, 2, (x, y) =>
        {
            if (y == 1 && x is >= 5 and <= 7) return "rock";
            if (y == 5 && x is >= 5 and <= 7) return "rock";
            if (x == 4 && y is >= 2 and <= 4) return "rock";
            return "grass";
        });
        var left = battlefield.IndexOf(5, 3)!.Value;
        var center = battlefield.IndexOf(6, 3)!.Value;
        var right = battlefield.IndexOf(7, 3)!.Value;
        var wall = new NavigationBuilding(BattleSide.Player,
        [
            left, right,
            battlefield.IndexOf(5, 2)!.Value, battlefield.IndexOf(7, 2)!.Value,
            battlefield.IndexOf(5, 4)!.Value, battlefield.IndexOf(7, 4)!.Value,
        ]);
        var manager = new NavigationMaskManager(battlefield, Table);
        var blocked = manager.Initialize([wall]);
        Assert.Equal(1, blocked.Sides[0].Navigable[center]);
        Assert.Equal(0, blocked.Sides[0].AdvancePermitted[center]);
        var opened = manager.RegenerateAfterRemovals([wall], [0], 2);
        Assert.Equal(1, opened.Sides[0].AdvancePermitted[center]);
        Assert.Equal(1, opened.Sides[0].AdvancePermitted[left]);
        Assert.Equal(1, opened.Sides[0].AdvancePermitted[right]);
        Assert.Equal(2, opened.Revision);
    }

    [Fact]
    public void PreparedMasksFixture_MatchesCommittedNavigationLayers()
    {
        var fixture = G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json");
        var battle = G07TestSupport.PrepareFixture(fixture);
        var buildings = BattlePreparation.NavigationBuildings(battle);
        var expectedBuildings = fixture.Input.GetProperty("buildings");
        Assert.Equal(expectedBuildings.GetArrayLength(), buildings.Count);
        for (var i = 0; i < buildings.Count; i++)
        {
            var expected = expectedBuildings[i];
            Assert.Equal(expected.GetProperty("side").GetInt32(), (int)buildings[i].Side);
            Assert.Equal(
                expected.GetProperty("cells").EnumerateArray().Select(v => v.GetInt32()),
                buildings[i].Cells);
        }

        var masks = NavigationMaskGenerator.Generate(
            battle.Battlefield,
            TerrainTableRuntime.FromConfig(battle.Prepared.Procedural),
            buildings,
            1);
        var expectedMasks = fixture.Expected.GetProperty("masks");
        Assert.Equal(fixture.Expected.GetProperty("width").GetInt32(), masks.Width);
        Assert.Equal(fixture.Expected.GetProperty("height").GetInt32(), masks.Height);
        G07TestSupport.AssertByteLayer(expectedMasks.GetProperty("physicalBlocked"), masks.PhysicalBlocked);
        G07TestSupport.AssertByteLayer(expectedMasks.GetProperty("enclosed"), masks.Enclosed);
        G07TestSupport.AssertByteLayer(expectedMasks.GetProperty("generalStrategicExclusion"), masks.GeneralStrategicExclusion);
        G07TestSupport.AssertByteLayer(expectedMasks.GetProperty("generalNavigable"), masks.GeneralNavigable);
        for (var side = 0; side < 2; side++)
        {
            var expectedSide = expectedMasks.GetProperty("sides")[side];
            G07TestSupport.AssertByteLayer(expectedSide.GetProperty("navigable"), masks.Sides[side].Navigable);
            G07TestSupport.AssertByteLayer(expectedSide.GetProperty("friendlyBuildingBlocked"), masks.Sides[side].FriendlyBuildingBlocked);
            G07TestSupport.AssertByteLayer(expectedSide.GetProperty("directionalExclusion"), masks.Sides[side].DirectionalExclusion);
            G07TestSupport.AssertByteLayer(expectedSide.GetProperty("advancePermitted"), masks.Sides[side].AdvancePermitted);
            G07TestSupport.AssertShortLayer(expectedSide.GetProperty("openingDistanceUp"), masks.Sides[side].OpeningDistanceUp);
            G07TestSupport.AssertShortLayer(expectedSide.GetProperty("openingDistanceDown"), masks.Sides[side].OpeningDistanceDown);
        }

        Assert.Equal(expectedMasks.GetProperty("digest").GetString(), NavigationMaskDigest.Compute(masks));
        var diagnostics = expectedMasks.GetProperty("diagnostics");
        Assert.Equal(diagnostics.GetProperty("enclosedPocketCount").GetInt32(), masks.Diagnostics.EnclosedPocketCount);
        Assert.Equal(diagnostics.GetProperty("generalStrategicExclusionCount").GetInt32(), masks.Diagnostics.GeneralStrategicExclusionCount);
        for (var side = 0; side < 2; side++)
        {
            var expectedSide = diagnostics.GetProperty("bySide")[side];
            var actual = masks.Diagnostics.BySide[side];
            Assert.Equal(expectedSide.GetProperty("forwardRouteExists").GetBoolean(), actual.ForwardRouteExists);
            Assert.Equal(expectedSide.GetProperty("friendlyBuildingBlockedCount").GetInt32(), actual.FriendlyBuildingBlockedCount);
            Assert.Equal(expectedSide.GetProperty("directionalExclusionCount").GetInt32(), actual.DirectionalExclusionCount);
            Assert.Equal(expectedSide.GetProperty("forwardFrontierReachable").GetInt32(), actual.ForwardFrontierReachable);
            Assert.Equal(expectedSide.GetProperty("startEdgeNavigable").GetInt32(), actual.StartEdgeNavigable);
        }
    }

    [Fact]
    public void CumulativeRemovals_StayDeadWhenCallerPassesOriginalBuildingList()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(12, 8, 2, (_, _) => "grass");
        var playerBlock = battlefield.IndexOf(3, 4)!.Value;
        var playerAlley = battlefield.IndexOf(4, 4)!.Value;
        var enemyBlock = battlefield.IndexOf(battlefield.Width - 4, 4)!.Value;
        var buildingA = new NavigationBuilding(BattleSide.Player, [playerBlock]);
        var buildingB = new NavigationBuilding(BattleSide.Player, [playerAlley]);
        var buildingC = new NavigationBuilding(BattleSide.Enemy, [enemyBlock]);
        var original = new[] { buildingA, buildingB, buildingC };

        var manager = new NavigationMaskManager(battlefield, Table);
        manager.Initialize(original);
        manager.RegenerateAfterRemovals(original, [0], 2);
        manager.RegenerateAfterRemovals(original, [1], 3);

        Assert.False(manager.Buildings[0].Alive);
        Assert.False(manager.Buildings[1].Alive);
        Assert.True(manager.Buildings[2].Alive);
        Assert.Equal(0, manager.Masks!.Sides[0].FriendlyBuildingBlocked[enemyBlock]);
        Assert.Equal(1, manager.Masks.Sides[1].FriendlyBuildingBlocked[enemyBlock]);

        var aliveOnly = new[] { buildingC with { Alive = true } };
        var expected = NavigationMaskGenerator.Generate(battlefield, Table, aliveOnly, 3);
        AssertMaskLayersEqual(expected, manager.Masks);
    }

    [Fact]
    public void BatchRemoval_MatchesSequentialRemovals()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(12, 8, 2, (_, _) => "grass");
        var buildingA = new NavigationBuilding(BattleSide.Player, [battlefield.IndexOf(3, 4)!.Value]);
        var buildingB = new NavigationBuilding(BattleSide.Player, [battlefield.IndexOf(4, 4)!.Value]);
        var buildingC = new NavigationBuilding(BattleSide.Enemy, [battlefield.IndexOf(battlefield.Width - 4, 4)!.Value]);
        var original = new[] { buildingA, buildingB, buildingC };

        var sequential = new NavigationMaskManager(battlefield, Table);
        sequential.Initialize(original);
        sequential.RegenerateAfterRemovals(original, [0], 2);
        var sequentialMasks = sequential.RegenerateAfterRemovals(original, [1], 3);

        var batched = new NavigationMaskManager(battlefield, Table);
        batched.Initialize(original);
        var batchedMasks = batched.RegenerateAfterRemovals(original, [0, 1], 2);

        AssertMaskLayersEqual(sequentialMasks, batchedMasks);
        Assert.Equal(2, batchedMasks.Revision);
    }

    [Fact]
    public void RepeatedRemoval_IsIdempotent()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(10, 6, 2, (_, _) => "grass");
        var wall = new NavigationBuilding(BattleSide.Player, [battlefield.IndexOf(4, 3)!.Value]);
        var original = new[] { wall };
        var manager = new NavigationMaskManager(battlefield, Table);
        manager.Initialize(original);
        var first = manager.RegenerateAfterRemovals(original, [0], 2);
        var second = manager.RegenerateAfterRemovals(original, [0], 3);
        AssertMaskLayersEqual(first, second);
        Assert.False(manager.Buildings[0].Alive);
    }

    [Fact]
    public void Reinitialize_SameManagerResetsRevisionAndAliveState()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(10, 6, 2, (_, _) => "grass");
        var wall = new NavigationBuilding(BattleSide.Player, [battlefield.IndexOf(4, 3)!.Value]);
        var original = new[] { wall };
        var manager = new NavigationMaskManager(battlefield, Table);
        manager.Initialize(original);
        manager.RegenerateAfterRemovals(original, [0], 2);
        Assert.Equal(2, manager.Revision);
        Assert.False(manager.Buildings[0].Alive);

        var masks = manager.Initialize(original);
        Assert.Equal(1, manager.Revision);
        Assert.True(manager.Buildings[0].Alive);
        Assert.Equal(1, masks.Sides[0].FriendlyBuildingBlocked[wall.Cells[0]]);
    }

    [Fact]
    public void RegenerateAfterRemovals_InvalidRevisionOrIndex_DoesNotMutateAliveState()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(10, 6, 2, (_, _) => "grass");
        var left = new NavigationBuilding(BattleSide.Player, [battlefield.IndexOf(4, 3)!.Value]);
        var right = new NavigationBuilding(BattleSide.Enemy, [battlefield.IndexOf(battlefield.Width - 5, 3)!.Value]);
        var original = new[] { left, right };
        var manager = new NavigationMaskManager(battlefield, Table);
        manager.Initialize(original);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            manager.RegenerateAfterRemovals(original, [1], 0));
        Assert.True(manager.Buildings[0].Alive);
        Assert.True(manager.Buildings[1].Alive);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            manager.RegenerateAfterRemovals(original, [99], 2));
        Assert.True(manager.Buildings[0].Alive);
        Assert.True(manager.Buildings[1].Alive);
    }

    [Fact]
    public void NewManager_DoesNotInheritRemovalHistory()
    {
        var battlefield = G07TestSupport.AssemblePaintedWorld(10, 6, 2, (_, _) => "grass");
        var wall = new NavigationBuilding(BattleSide.Player, [battlefield.IndexOf(4, 3)!.Value]);
        var original = new[] { wall };
        var firstBattle = new NavigationMaskManager(battlefield, Table);
        firstBattle.Initialize(original);
        firstBattle.RegenerateAfterRemovals(original, [0], 2);

        var secondBattle = new NavigationMaskManager(battlefield, Table);
        var masks = secondBattle.Initialize(original);
        Assert.True(secondBattle.Buildings[0].Alive);
        Assert.Equal(1, masks.Revision);
        Assert.Equal(1, masks.Sides[0].FriendlyBuildingBlocked[wall.Cells[0]]);
    }

    [Fact]
    public void DestructionFixture_RegeneratesMasksAfterRemovingTheNamedBuilding()
    {
        var fixture = G07TestSupport.LoadFixture("destruction/mask-regeneration-seed-33.json");
        var battle = G07TestSupport.PrepareFixture(fixture);
        var buildings = BattlePreparation.NavigationBuildings(battle).ToList();
        var table = TerrainTableRuntime.FromConfig(battle.Prepared.Procedural);
        var manager = new NavigationMaskManager(battle.Battlefield, table);
        var before = manager.Initialize(buildings);
        Assert.Equal(fixture.Expected.GetProperty("before").GetProperty("revision").GetInt32(), before.Revision);
        Assert.Equal(fixture.Expected.GetProperty("before").GetProperty("digest").GetString(), NavigationMaskDigest.Compute(before));
        AssertAdvancePermitted(fixture.Expected.GetProperty("before").GetProperty("advancePermitted"), before);

        var removedId = fixture.Input.GetProperty("removedBuildingId").GetString()!;
        var removedIndexes = new List<int>();
        var cursor = 0;
        for (var side = 0; side < 2; side++)
        {
            foreach (var building in battle.Buildings[side])
            {
                if (building.Id == removedId) removedIndexes.Add(cursor);
                cursor++;
            }
        }

        Assert.NotEmpty(removedIndexes);
        var after = manager.RegenerateAfterRemovals(buildings, removedIndexes, 2);
        Assert.Equal(fixture.Expected.GetProperty("after").GetProperty("revision").GetInt32(), after.Revision);
        Assert.Equal(fixture.Expected.GetProperty("after").GetProperty("digest").GetString(), NavigationMaskDigest.Compute(after));
        AssertAdvancePermitted(fixture.Expected.GetProperty("after").GetProperty("advancePermitted"), after);
        Assert.NotEqual(
            fixture.Expected.GetProperty("before").GetProperty("digest").GetString(),
            fixture.Expected.GetProperty("after").GetProperty("digest").GetString());
    }

    private static void AssertMaskLayersEqual(NavigationMaskLayers expected, NavigationMaskLayers actual)
    {
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);
        Assert.Equal(expected.PhysicalBlocked, actual.PhysicalBlocked);
        Assert.Equal(expected.Enclosed, actual.Enclosed);
        Assert.Equal(expected.GeneralStrategicExclusion, actual.GeneralStrategicExclusion);
        Assert.Equal(expected.GeneralNavigable, actual.GeneralNavigable);
        for (var side = 0; side < 2; side++)
        {
            Assert.Equal(expected.Sides[side].Navigable, actual.Sides[side].Navigable);
            Assert.Equal(expected.Sides[side].FriendlyBuildingBlocked, actual.Sides[side].FriendlyBuildingBlocked);
            Assert.Equal(expected.Sides[side].DirectionalExclusion, actual.Sides[side].DirectionalExclusion);
            Assert.Equal(expected.Sides[side].AdvancePermitted, actual.Sides[side].AdvancePermitted);
            Assert.Equal(expected.Sides[side].OpeningDistanceUp, actual.Sides[side].OpeningDistanceUp);
            Assert.Equal(expected.Sides[side].OpeningDistanceDown, actual.Sides[side].OpeningDistanceDown);
        }
    }

    private static void AssertAdvancePermitted(System.Text.Json.JsonElement expected, NavigationMaskLayers masks)
    {
        G07TestSupport.AssertByteLayer(expected[0], masks.Sides[0].AdvancePermitted);
        G07TestSupport.AssertByteLayer(expected[1], masks.Sides[1].AdvancePermitted);
    }

    private static byte[] Reflect(byte[] values, int width)
    {
        var reflected = new byte[values.Length];
        for (var index = 0; index < values.Length; index++)
        {
            var x = index % width;
            var y = index / width;
            reflected[y * width + BattlefieldGeometry.ReflectCell(x, width)] = values[index];
        }
        return reflected;
    }

    private static short[] Reflect(short[] values, int width)
    {
        var reflected = new short[values.Length];
        for (var index = 0; index < values.Length; index++)
        {
            var x = index % width;
            var y = index / width;
            reflected[y * width + BattlefieldGeometry.ReflectCell(x, width)] = values[index];
        }
        return reflected;
    }
}
