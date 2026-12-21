using System.Numerics;
using BackpackClash.Battlefield;
using BackpackClash.Map;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Battlefield.Navigation;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BattlefieldPreviewTests
{
    private static PreparedBattle FixtureBattle() =>
        G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json"));

    private static RunState FixtureRun()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        var fixture = G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json");
        var player = G07TestSupport.LoadCity(fixture.Input.GetProperty("player"), config);
        return new RunState(
            player,
            config,
            prepared,
            "mulberry32-1:1",
            "battlefield-preview-test",
            GameplayPhase.Build,
            false,
            new ShopState([]),
            0);
    }

    private static RunState FreshRun(string seed)
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        return RunBootstrap.CreateProceduralRun(config, prepared, seed);
    }

    [Theory]
    [InlineData(0.4f)]
    [InlineData(1f)]
    [InlineData(2.5f)]
    public void BattlefieldProjectionAndPicking_AreAccurateAtEveryZoom(float zoom)
    {
        var grid = new IsometricGrid();
        const int width = 54;
        const int height = 21;
        var camera = new Vector2(140f, -60f);
        var viewport = new Vector2(1280f, 720f);

        foreach (var (x, y) in new[] { (0, 0), (21, 10), (53, 20), (13, 7), (44, 3) })
        {
            var world = grid.GridToWorldCenter(x, y);
            var screen = viewport * 0.5f + IsoCameraMath.WorldToScreenOffset(world, camera, zoom);
            var recoveredWorld = IsoCameraMath.ScreenToWorld(screen, viewport, camera, zoom);
            Assert.True(grid.TryPickTile(recoveredWorld.X, recoveredWorld.Y, width, height, 0, out var px, out var py));
            Assert.Equal(x, px);
            Assert.Equal(y, py);
        }
    }

    [Fact]
    public void OverlaySelection_DefaultsToNoneAndSwitchesSidesFromMasks()
    {
        var session = new BattlefieldPreviewSession(FixtureBattle());
        var selection = new BattlefieldOverlaySelection();
        Assert.Equal(BattlefieldOverlayKind.None, selection.Kind);
        Assert.Equal(BattleSide.Player, selection.Side);
        Assert.False(selection.SideSpecific);
        Assert.False(selection.Sample(session, 0, 0).Active);

        var masks = session.Masks;
        var size = masks.Width * masks.Height;
        var playerBlocked = FindIndex(size, i => masks.Sides[0].FriendlyBuildingBlocked[i] != 0);
        var enemyBlocked = FindIndex(size, i => masks.Sides[1].FriendlyBuildingBlocked[i] != 0);
        Assert.NotNull(playerBlocked);
        Assert.NotNull(enemyBlocked);
        var playerCoord = session.Battlefield.CoordinateAt(playerBlocked.Value)!.Value;
        var enemyCoord = session.Battlefield.CoordinateAt(enemyBlocked.Value)!.Value;

        selection.SetKind(BattlefieldOverlayKind.FriendlyBuildingBlockers);
        Assert.True(selection.SideSpecific);
        Assert.True(selection.Sample(session, playerCoord.X, playerCoord.Y).Active);
        Assert.False(selection.Sample(session, enemyCoord.X, enemyCoord.Y).Active);
        Assert.Contains("Player", selection.LegendText(session));

        selection.SetSide(BattleSide.Enemy);
        Assert.Equal(BattleSide.Enemy, selection.Side);
        Assert.False(selection.Sample(session, playerCoord.X, playerCoord.Y).Active);
        Assert.True(selection.Sample(session, enemyCoord.X, enemyCoord.Y).Active);
        Assert.Contains("Enemy", selection.LegendText(session));

        selection.SetKind(BattlefieldOverlayKind.AdvancePermitted);
        foreach (var side in new[] { BattleSide.Player, BattleSide.Enemy })
        {
            selection.SetSide(side);
            for (var index = 0; index < size; index++)
            {
                var coord = session.Battlefield.CoordinateAt(index)!.Value;
                var expected = masks.Sides[(int)side].AdvancePermitted[index] != 0;
                Assert.Equal(expected, selection.Sample(session, coord.X, coord.Y).Active);
            }
        }
    }

    [Fact]
    public void EveryOverlayKind_ReadsItsExactMaskLayer()
    {
        var session = new BattlefieldPreviewSession(FixtureBattle());
        var masks = session.Masks;
        var selection = new BattlefieldOverlaySelection();
        var size = masks.Width * masks.Height;
        var probes = new[] { 0, masks.Width - 1, size / 2, size - 1 };

        foreach (var kind in BattlefieldOverlayMasks.AllKinds)
        {
            selection.SetKind(kind);
            foreach (var side in new[] { BattleSide.Player, BattleSide.Enemy })
            {
                selection.SetSide(side);
                foreach (var index in probes)
                {
                    var coord = session.Battlefield.CoordinateAt(index)!.Value;
                    var expected = BattlefieldOverlayMasks.Sample(masks, kind, side, index);
                    var actual = selection.Sample(session, coord.X, coord.Y);
                    Assert.Equal(expected.Active, actual.Active);
                    Assert.Equal(expected.Distance, actual.Distance);
                }

                if (kind is BattlefieldOverlayKind.OpeningDistanceUp or BattlefieldOverlayKind.OpeningDistanceDown)
                {
                    var max = selection.MaxOpeningDistance(session);
                    Assert.True(max >= 0);
                    var layer = masks.Sides[(int)side];
                    var expectedValues = kind == BattlefieldOverlayKind.OpeningDistanceUp
                        ? layer.OpeningDistanceUp
                        : layer.OpeningDistanceDown;
                    var expectedMax = expectedValues.Where(v => v > 0).DefaultIfEmpty((short)0).Max();
                    Assert.Equal(expectedMax, max);
                }
            }
        }
    }

    [Fact]
    public void MirrorMatch_UsesPreparedWorldCoordinatesForMirroredBuildingsAndOutputs()
    {
        var run = FixtureRun();
        var before = G07TestSupport.CityFingerprint(run.City);
        var result = BattlefieldPreviewLauncher.Prepare(run, mirrorMatch: true);
        var ok = Assert.IsType<BattlefieldPreviewPrepareResult.Ok>(result);
        var session = ok.Session;

        Assert.Equal(before, G07TestSupport.CityFingerprint(run.City));
        Assert.Equal(before, G07TestSupport.CityFingerprint(session.Battle.Cities[0]));
        Assert.Equal(before, G07TestSupport.CityFingerprint(session.Battle.Cities[1]));
        Assert.Equal(session.Battle.Buildings[0].Count + session.Battle.Buildings[1].Count, session.Buildings.Count);

        for (var side = 0; side < 2; side++)
        {
            for (var i = 0; i < session.Battle.Buildings[side].Count; i++)
            {
                var prepared = session.Battle.Buildings[side][i];
                var view = session.Buildings[i + (side == 0 ? 0 : session.Battle.Buildings[0].Count)];
                Assert.Equal((BattleSide)side, view.Side);
                Assert.Equal(prepared.Cells, view.Cells);
                Assert.Equal(prepared.Output, view.Output);
                Assert.Equal(session.Battle.Cities[side].Buildings[i].Kind, view.Kind);
            }
        }

        var playerBuildings = session.Buildings
            .Where(building => building.Side == BattleSide.Player)
            .ToDictionary(building => building.Id);
        foreach (var enemy in session.Buildings.Where(building => building.Side == BattleSide.Enemy))
        {
            var player = playerBuildings[enemy.Id];
            Assert.Equal(
                player.Cells.Select(cell => new GridCoord(session.Battlefield.Width - 1 - cell.X, cell.Y)),
                enemy.Cells);
            if (player.Output is null)
            {
                Assert.Null(enemy.Output);
                continue;
            }

            Assert.NotNull(enemy.Output);
            Assert.Equal(
                new GridCoord(session.Battlefield.Width - 1 - player.Output.Value.Cell.X, player.Output.Value.Cell.Y),
                enemy.Output.Value.Cell);
            Assert.Equal(
                BattlefieldGeometry.ReflectFacing(player.Output.Value.Facing),
                enemy.Output.Value.Facing);
        }
    }

    [Fact]
    public void DeterministicOpponent_IsRepeatableAndLeavesPlayerCityUnchanged()
    {
        var run = FreshRun("mulberry32-1:1");
        var before = G07TestSupport.CityFingerprint(run.City);
        var first = Assert.IsType<BattlefieldPreviewPrepareResult.Ok>(
            BattlefieldPreviewLauncher.Prepare(run, mirrorMatch: false));
        var second = Assert.IsType<BattlefieldPreviewPrepareResult.Ok>(
            BattlefieldPreviewLauncher.Prepare(run, mirrorMatch: false));

        Assert.Equal(before, G07TestSupport.CityFingerprint(run.City));
        Assert.Equal(first.Session.Battle.Seed, second.Session.Battle.Seed);
        Assert.Equal(
            first.Session.Buildings.Select(building => (building.Side, building.Kind, string.Join(",", building.Cells), building.Output)),
            second.Session.Buildings.Select(building => (building.Side, building.Kind, string.Join(",", building.Cells), building.Output)));
        Assert.NotEqual(
            G07TestSupport.CityFingerprint(first.Session.Battle.Cities[0]),
            G07TestSupport.CityFingerprint(first.Session.Battle.Cities[1]));
    }

    [Fact]
    public void PreparationFailure_ProducesReadableExplanation()
    {
        var run = FixtureRun();
        var withoutHq = run with
        {
            City = run.City with
            {
                Buildings = run.City.Buildings
                    .Where(building => !BuildingCatalog.IsHeadquartersKind(building.Kind))
                    .ToList(),
            },
        };
        var fail = Assert.IsType<BattlefieldPreviewPrepareResult.Fail>(
            BattlefieldPreviewLauncher.Prepare(withoutHq, mirrorMatch: true));
        Assert.Equal("invalid-headquarters", fail.Code);
        var text = fail.ToReadableMessage();
        Assert.Contains("headquarters", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Player", text);
    }

    [Fact]
    public void ConsecutivePreviewRemovals_RegenerateMasksAndResetRestoresOriginal()
    {
        var battle = FixtureBattle();
        var session = new BattlefieldPreviewSession(battle);
        var initialDigest = NavigationMaskDigest.Compute(session.Masks);
        var initialAlive = session.AliveBuildingCount;
        var initialCells = session.Buildings.ToDictionary(
            building => building.Index,
            building => string.Join(",", building.Cells.Select(cell => $"{cell.X},{cell.Y}")));
        var targets = session.Buildings
            .Where(building => !building.IsHeadquarters)
            .Take(2)
            .ToList();
        Assert.Equal(2, targets.Count);

        Assert.True(session.TryRemoveBuildingAt(targets[0].Cells[0].X, targets[0].Cells[0].Y));
        Assert.False(session.IsAlive(targets[0].Index));
        Assert.Equal(initialAlive - 1, session.AliveBuildingCount);
        Assert.Equal(2, session.MaskRevision);
        Assert.False(session.TryGetBuildingAtWorldCell(targets[0].Cells[0].X, targets[0].Cells[0].Y, out _));
        var expectedAfterFirst = NavigationMaskGenerator.Generate(
            session.Battlefield,
            TerrainTableRuntime.FromConfig(battle.Prepared.Procedural),
            session.OriginalNavigationBuildings.Select((building, index) =>
                index == targets[0].Index ? building with { Alive = false } : building).ToList(),
            2);
        Assert.Equal(NavigationMaskDigest.Compute(expectedAfterFirst), NavigationMaskDigest.Compute(session.Masks));

        Assert.True(session.TryRemoveBuildingAt(targets[1].Cells[0].X, targets[1].Cells[0].Y));
        Assert.False(session.IsAlive(targets[1].Index));
        Assert.Equal(initialAlive - 2, session.AliveBuildingCount);
        Assert.Equal(3, session.MaskRevision);
        Assert.Equal(2, session.RemovedBuildingIndexes.Count);
        var expectedAfterSecond = NavigationMaskGenerator.Generate(
            session.Battlefield,
            TerrainTableRuntime.FromConfig(battle.Prepared.Procedural),
            session.OriginalNavigationBuildings.Select((building, index) =>
                index == targets[0].Index || index == targets[1].Index
                    ? building with { Alive = false }
                    : building).ToList(),
            3);
        Assert.Equal(NavigationMaskDigest.Compute(expectedAfterSecond), NavigationMaskDigest.Compute(session.Masks));

        foreach (var headquarters in session.Buildings.Where(building => building.IsHeadquarters))
            Assert.False(session.TryRemoveBuilding(headquarters.Index));
        Assert.Equal(3, session.MaskRevision);

        Assert.True(session.ResetBuildings());
        Assert.Equal(initialAlive, session.AliveBuildingCount);
        Assert.Equal(1, session.MaskRevision);
        Assert.Equal(initialDigest, NavigationMaskDigest.Compute(session.Masks));
        Assert.True(session.IsAlive(targets[0].Index));
        Assert.True(session.IsAlive(targets[1].Index));
        Assert.Empty(session.RemovedBuildingIndexes);
        Assert.Equal(
            initialCells,
            session.Buildings.ToDictionary(
                building => building.Index,
                building => string.Join(",", building.Cells.Select(cell => $"{cell.X},{cell.Y}"))));
        Assert.False(session.ResetBuildings());
    }

    [Fact]
    public void EnteringAndLeavingPreviewMode_PreservesLiveRunState()
    {
        var run = FixtureRun();
        var before = G07TestSupport.CityFingerprint(run.City);
        var state = new BattlefieldPreviewState();
        Assert.False(state.IsActive);
        Assert.Null(state.Session);

        var entered = Assert.IsType<BattlefieldPreviewPrepareResult.Ok>(
            state.Enter(run, mirrorMatch: true));
        Assert.True(state.IsActive);
        Assert.Same(entered.Session, state.Session);
        Assert.Equal(before, G07TestSupport.CityFingerprint(run.City));

        var removable = state.Session!.Buildings.First(building => !building.IsHeadquarters);
        Assert.True(state.Session.TryRemoveBuildingAt(removable.Cells[0].X, removable.Cells[0].Y));
        Assert.Equal(before, G07TestSupport.CityFingerprint(run.City));

        state.Exit();
        Assert.False(state.IsActive);
        Assert.Null(state.Session);
        Assert.Equal(before, G07TestSupport.CityFingerprint(run.City));
    }

    [Fact]
    public void TileInspection_ReportsPreparedDataAndSelectedSideOpeningDistances()
    {
        var session = new BattlefieldPreviewSession(FixtureBattle());
        var hq = session.Buildings.First(building =>
            building.Side == BattleSide.Player && building.IsHeadquarters);
        var hqCell = hq.Cells[0];
        var playerInfo = BattlefieldTileInspector.Inspect(session, hqCell.X, hqCell.Y, BattleSide.Player);
        Assert.NotNull(playerInfo);
        Assert.Equal(hq.Kind, playerInfo.BuildingKind);
        Assert.Equal(BattleSide.Player, playerInfo.BuildingOwner);
        Assert.True(playerInfo.BuildingIsHeadquarters);
        var local = BattlefieldGeometry.WorldToLocalCell(
            session.Battlefield.Cities[(int)BattleSide.Player],
            hqCell);
        Assert.Equal(local.X, playerInfo.LocalX);
        Assert.Equal(local.Y, playerInfo.LocalY);
        Assert.Equal(BattleSide.Player, playerInfo.LocalCitySide);

        var index = session.Battlefield.IndexOf(hqCell)!.Value;
        var masks = session.Masks;
        Assert.Equal(masks.PhysicalBlocked[index] != 0, playerInfo.PhysicalBlocked);
        Assert.Equal(masks.GeneralNavigable[index] != 0, playerInfo.GeneralNavigable);
        Assert.Equal(masks.Sides[0].AdvancePermitted[index] != 0, playerInfo.PlayerAdvancePermitted);
        Assert.Equal(masks.Sides[1].AdvancePermitted[index] != 0, playerInfo.EnemyAdvancePermitted);
        Assert.Equal(masks.Sides[0].DirectionalExclusion[index] != 0, playerInfo.PlayerDirectionalExclusion);
        Assert.Equal(masks.Sides[1].DirectionalExclusion[index] != 0, playerInfo.EnemyDirectionalExclusion);
        Assert.Equal(masks.Sides[0].OpeningDistanceUp[index], playerInfo.OpeningDistanceUp);
        Assert.Equal(masks.Sides[0].OpeningDistanceDown[index], playerInfo.OpeningDistanceDown);

        var enemyInfo = BattlefieldTileInspector.Inspect(session, hqCell.X, hqCell.Y, BattleSide.Enemy);
        Assert.NotNull(enemyInfo);
        Assert.Equal(BattleSide.Enemy, enemyInfo.OpeningSide);
        Assert.Equal(masks.Sides[1].OpeningDistanceUp[index], enemyInfo.OpeningDistanceUp);
        Assert.Equal(masks.Sides[1].OpeningDistanceDown[index], enemyInfo.OpeningDistanceDown);

        var military = session.Buildings.First(building => building.IsMilitary && building.Output is not null);
        var outputCell = military.Output!.Value.Cell;
        var outputInfo = BattlefieldTileInspector.Inspect(
            session,
            outputCell.X,
            outputCell.Y,
            BattleSide.Player);
        Assert.NotNull(outputInfo);
        Assert.NotNull(outputInfo.MilitaryOutputDescription);
        Assert.Contains(military.Kind, outputInfo.MilitaryOutputDescription);

        var text = playerInfo.ToDisplayText();
        Assert.Contains($"World: ({hqCell.X}, {hqCell.Y})", text);
        Assert.Contains("Physical blocked:", text);
        Assert.Contains("Opening", text);
    }

    private static int? FindIndex(int size, Func<int, bool> predicate)
    {
        for (var i = 0; i < size; i++)
        {
            if (predicate(i)) return i;
        }
        return null;
    }
}
