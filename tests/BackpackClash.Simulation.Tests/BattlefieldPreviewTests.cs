using BackpackClash.Battlefield;
using BackpackClash.Map;
using BackpackClash.Simulation.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BattlefieldPreviewTests
{
    private static (GameConfigRoot Config, PreparedProceduralTerritory Prepared) LoadDev() => G07TestSupport.LoadDev();

    private static RunState FreshRun(string seed = "mulberry32-1:17")
    {
        var (config, prepared) = LoadDev();
        return RunBootstrap.CreateProceduralRun(config, prepared, seed);
    }

    private static RunFingerprint Fingerprint(RunState run) =>
        new(run.Seed, (int)run.City.Gold, run.City.Buildings.Count, run.City.Territory.Map?.Acquired);

    private readonly record struct RunFingerprint(string Seed, int Gold, int BuildingCount, int? Acquired);

    [Fact]
    public void TryCreate_SucceedsForProceduralRun()
    {
        var run = FreshRun();
        Assert.True(BattlefieldPreviewSession.TryCreate(run, mirrorMatch: false, out var session, out var error));
        Assert.Null(error);
        Assert.Equal(54, session!.Width);
        Assert.Equal(21, session.Height);
    }

    [Fact]
    public void TryCreate_DoesNotMutateRunState()
    {
        var run = FreshRun();
        var before = Fingerprint(run);
        Assert.True(BattlefieldPreviewSession.TryCreate(run, mirrorMatch: true, out _, out _));
        Assert.Equal(before, Fingerprint(run));
    }

    [Fact]
    public void PickTile_WorksOnFullBattlefieldExtent()
    {
        var run = FreshRun();
        Assert.True(BattlefieldPreviewSession.TryCreate(run, false, out var session, out _));
        var grid = new IsometricGrid();
        var center = grid.GridToWorldCenter(26, 10);
        Assert.True(grid.TryPickTile(center.X, center.Y, session!.Width, session.Height, 0, out var x, out var y));
        Assert.Equal(26, x);
        Assert.Equal(10, y);
    }

    [Fact]
    public void MirrorMatch_ProjectsHeadquartersToMirroredWorldCoords()
    {
        var run = FreshRun();
        Assert.True(BattlefieldPreviewSession.TryCreate(run, mirrorMatch: true, out var session, out _));
        var battlefield = session!.Battlefield;
        var player = session.OriginalBattle.Buildings[0]
            .Single(b => BuildingCatalog.IsHeadquartersKind(session.BuildingKind(0, b.Id)));
        var enemy = session.OriginalBattle.Buildings[1]
            .Single(b => BuildingCatalog.IsHeadquartersKind(session.BuildingKind(1, b.Id)));
        Assert.True(player.Cells[0].X < battlefield.Width / 2);
        Assert.True(enemy.Cells[0].X > battlefield.Width / 2);
        var local = player.Cells[0];
        var reflectedX = BattlefieldGeometry.ReflectCell(
                local.X - battlefield.Cities[0].WorldBounds.X,
                battlefield.Cities[1].LocalBounds.W)
            + battlefield.Cities[1].WorldBounds.X;
        Assert.Contains(enemy.Cells, c => c.X == reflectedX && c.Y == local.Y);
    }

    [Fact]
    public void ProbeTile_ReflectsMaskLayersForSelectedSide()
    {
        var battle = G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture("navigation/prepared-masks-seed-23.json"));
        var session = BattlefieldPreviewSession.FromPreparedBattle(battle);
        var masks = session.Masks;
        var found = false;
        for (var y = 0; y < battle.Height && !found; y++)
        {
            for (var x = 0; x < battle.Width && !found; x++)
            {
                var index = y * battle.Width + x;
                if (masks.Sides[0].AdvancePermitted[index] == masks.Sides[1].AdvancePermitted[index])
                    continue;
                found = true;
                var playerProbe = session.ProbeTile(x, y, BattleSide.Player);
                var enemyProbe = session.ProbeTile(x, y, BattleSide.Enemy);
                Assert.Equal(masks.Sides[0].AdvancePermitted[index] != 0, playerProbe.PlayerAdvancePermitted);
                Assert.Equal(masks.Sides[1].AdvancePermitted[index] != 0, enemyProbe.EnemyAdvancePermitted);
            }
        }

        Assert.True(found, "Fixture should include a tile where advance permission differs by side.");
    }

    [Fact]
    public void ConsecutiveRemovals_RegenerateMasksAndHideBuildings()
    {
        var session = BattlefieldPreviewSession.FromPreparedBattle(
            G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture("destruction/mask-regeneration-seed-33.json")));
        var buildings = session.OriginalBattle.Buildings[0];
        var index = FirstNonHeadquartersIndex(session, buildings, 0);
        Assert.True(index >= 0);
        var target = buildings[index];
        var cell = target.Cells[0];
        var revisionBefore = session.MaskManager.Revision;
        Assert.True(session.TryRemoveBuildingAt(cell.X, cell.Y, out _));
        Assert.True(session.MaskManager.Revision > revisionBefore);
        Assert.False(session.IsBuildingAlive(0, index));
        Assert.False(session.TryRemoveBuildingAt(cell.X, cell.Y, out var secondReason));
        Assert.Contains("already", secondReason!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResetPreviewDestruction_RestoresMaskRevisionBaseline()
    {
        var session = BattlefieldPreviewSession.FromPreparedBattle(
            G07TestSupport.PrepareFixture(G07TestSupport.LoadFixture("destruction/mask-regeneration-seed-33.json")));
        var buildings = session.OriginalBattle.Buildings[0];
        var index = FirstNonHeadquartersIndex(session, buildings, 0);
        Assert.True(index >= 0);
        var target = buildings[index];
        Assert.True(session.TryRemoveBuildingAt(target.Cells[0].X, target.Cells[0].Y, out _));
        session.ResetPreviewDestruction();
        Assert.Equal(1, session.MaskManager.Revision);
        Assert.True(session.IsBuildingAlive(0, index));
    }

    [Theory]
    [InlineData(BattlefieldOverlayKind.PhysicalBlocked, false)]
    [InlineData(BattlefieldOverlayKind.AdvancePermitted, true)]
    public void OverlayKind_SideAwareness(BattlefieldOverlayKind kind, bool usesSide) =>
        Assert.Equal(usesSide, BattlefieldMaskPalette.OverlayUsesSide(kind));

    private static int FirstNonHeadquartersIndex(
        BattlefieldPreviewSession session,
        IReadOnlyList<PreparedBuilding> buildings,
        int side)
    {
        for (var i = 0; i < buildings.Count; i++)
        {
            if (!BuildingCatalog.IsHeadquartersKind(session.BuildingKind(side, buildings[i].Id)))
                return i;
        }

        return -1;
    }
}