using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class CityBuilderInteractionTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static CityBuilderInteraction FreshInteraction(string seed = "mulberry32-1:1") =>
        new(RunBootstrap.CreateProceduralRun(LoadConfig(), LoadPrepared(), seed));

    private static GameConfigRoot LoadConfig()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        return ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config")).Config;
    }

    private static PreparedProceduralTerritory LoadPrepared()
    {
        var config = LoadConfig();
        return ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory).Details, config.Buildings);
    }

    [Fact]
    public void CancelPlacement_ClearsModeAndPreview()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        session.SetHover(0, 4);
        Assert.Equal(CityInteractionMode.PlaceBuilding, session.Mode);
        Assert.NotNull(session.ActivePreview);
        session.CancelModes();
        Assert.Equal(CityInteractionMode.Idle, session.Mode);
        Assert.Null(session.ActivePreview);
    }

    [Fact]
    public void PlacePreviewAndExecute_MatchGameplayCommands()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        session.SetHover(0, 4);
        var preview = session.ActivePreview;
        Assert.NotNull(preview);
        Assert.True(preview.Legal);
        var goldBefore = session.Run.City.Gold;
        Assert.True(session.TryExecuteAt(0, 4, keepModeAfterSuccess: false));
        Assert.True(session.Run.City.Gold < goldBefore);
        Assert.Equal(CityInteractionMode.Idle, session.Mode);
    }

    [Fact]
    public void RejectedPlace_DoesNotSpendGold()
    {
        var session = FreshInteraction();
        var broke = session.Run with { City = session.Run.City with { Gold = 0 } };
        session.ResetRun(broke);
        session.BeginPlace("farm");
        session.SetHover(0, 4);
        Assert.False(session.TryExecuteAt(0, 4, keepModeAfterSuccess: false));
        Assert.Equal(0, session.Run.City.Gold);
    }

    [Fact]
    public void RegenerateRun_ResetsSelection()
    {
        var session = FreshInteraction();
        session.SelectBuilding(session.Run.City.Buildings[0].Id);
        session.ResetRun(session.Run);
        Assert.Null(session.SelectedBuildingId);
        Assert.Equal(CityInteractionMode.Idle, session.Mode);
    }

    [Fact]
    public void Rotate_IncrementsPlacementRotation()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        Assert.Equal(0, session.PlacementRotation);
        session.RotatePlacement();
        Assert.Equal(1, session.PlacementRotation);
        session.RotatePlacement();
        Assert.Equal(2, session.PlacementRotation);
    }

    [Fact]
    public void BuyLand_PreviewMatchesExecute_OnFrontier()
    {
        var session = FreshInteraction();
        session.BeginBuyLand();
        var map = session.Run.City.Territory.Map!;
        int? fx = null;
        int? fy = null;
        for (var y = 0; y < map.Height && fx is null; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                if (!FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(x, y))) continue;
                fx = x;
                fy = y;
                break;
            }
        }

        Assert.NotNull(fx);
        session.SetHover(fx, fy);
        var preview = session.ActivePreview;
        Assert.NotNull(preview);
        if (!preview.Legal) return;
        var goldBefore = session.Run.City.Gold;
        Assert.True(session.TryExecuteAt(fx.Value, fy!.Value, keepModeAfterSuccess: false));
        Assert.True(session.Run.City.Territory.Map!.Acquired > map.Acquired);
        Assert.True(session.Run.City.Gold <= goldBefore);
        Assert.Equal(CityInteractionMode.BuyLand, session.Mode);
    }
}