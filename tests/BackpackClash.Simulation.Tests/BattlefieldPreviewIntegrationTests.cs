using BackpackClash.Battlefield;
using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BattlefieldPreviewIntegrationTests
{
    private static (GameConfigRoot Config, PreparedProceduralTerritory Prepared) LoadDev() => G07TestSupport.LoadDev();

    private static CityBuilderInteraction FreshInteraction(string seed = "mulberry32-1:17")
    {
        var (config, prepared) = LoadDev();
        return new CityBuilderInteraction(RunBootstrap.CreateProceduralRun(config, prepared, seed));
    }

    private static void PlaceFarm(CityBuilderInteraction interaction)
    {
        interaction.BeginPlace("farm");
        for (var y = 0; y < 16; y++)
        {
            for (var x = 0; x < 8; x++)
            {
                if (interaction.TryExecuteAt(x, y, keepModeAfterSuccess: false))
                    return;
            }
        }

        throw new InvalidOperationException("No legal farm placement found.");
    }

    [Fact]
    public void MirrorMatchPreview_UsesCurrentRun_NotStaleMapSessionSnapshot()
    {
        var interaction = FreshInteraction();
        var staleSession = new MapSession(interaction.Run);
        PlaceFarm(interaction);

        Assert.NotEqual(staleSession.Run.City.Buildings.Count, interaction.Run.City.Buildings.Count);
        Assert.True(
            BattlefieldPreviewSession.TryCreate(interaction.Run, mirrorMatch: true, out var current, out var error),
            error);
        Assert.True(
            BattlefieldPreviewSession.TryCreate(staleSession.Run, mirrorMatch: true, out var stale, out _));

        var cityCount = interaction.Run.City.Buildings.Count;
        Assert.Equal(cityCount, current!.OriginalBattle.Buildings[0].Count);
        Assert.Equal(cityCount, current.OriginalBattle.Buildings[1].Count);
        Assert.True(current.OriginalBattle.Buildings[0].Count > stale!.OriginalBattle.Buildings[0].Count);
    }

    [Fact]
    public void MirrorMatchPreview_AfterPlacements_ExposesAllBuildingsForRenderAndInspection()
    {
        var interaction = FreshInteraction();
        var before = interaction.Run.City.Buildings.Count;
        PlaceFarm(interaction);
        Assert.True(interaction.Run.City.Buildings.Count > before);

        var sessionRun = interaction.Run;
        var runFingerprintBefore = Fingerprint(sessionRun);
        Assert.True(
            BattlefieldPreviewSession.TryCreate(sessionRun, mirrorMatch: true, out var preview, out var error),
            error);

        var cityCount = sessionRun.City.Buildings.Count;
        Assert.Equal(cityCount, preview!.OriginalBattle.Buildings[0].Count);
        Assert.Equal(cityCount, preview.OriginalBattle.Buildings[1].Count);
        Assert.Equal(cityCount * 2, preview.AliveBuildingCount());

        for (var side = 0; side < 2; side++)
        {
            var list = preview.OriginalBattle.Buildings[side];
            for (var i = 0; i < list.Count; i++)
            {
                Assert.True(preview.IsBuildingAlive(side, i));
                var building = list[i];
                var anchor = building.Cells[0];
                var probe = preview.ProbeTile(anchor.X, anchor.Y, BattleSide.Player);
                Assert.Equal(building.Id, probe.BuildingId);
                Assert.Equal(preview.BuildingKind(side, building.Id), probe.BuildingKind);
                Assert.Equal((BattleSide)side, probe.BuildingSide);
            }
        }

        Assert.Equal(runFingerprintBefore, Fingerprint(sessionRun));
    }

    [Fact]
    public void MapSession_WithRun_KeepsBuilderStateAfterPreviewEntryPattern()
    {
        var interaction = FreshInteraction();
        PlaceFarm(interaction);
        var session = new MapSession(interaction.Run);
        var synced = session.WithRun(interaction.Run);
        var fingerprint = Fingerprint(synced.Run);
        Assert.True(BattlefieldPreviewSession.TryCreate(synced.Run, mirrorMatch: true, out _, out _));
        Assert.Equal(fingerprint, Fingerprint(synced.Run));
        Assert.Equal(fingerprint.BuildingCount, synced.Run.City.Buildings.Count);
    }

    private static RunFingerprint Fingerprint(RunState run) =>
        new(run.Seed, (int)run.City.Gold, run.City.Buildings.Count, run.City.Territory.Map?.Acquired);

    private readonly record struct RunFingerprint(string Seed, int Gold, int BuildingCount, int? Acquired);
}