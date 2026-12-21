using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Terrain;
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
    public void Wall_IsDefenseCategory()
    {
        var config = LoadConfig();
        Assert.Equal(
            ShopToolbarCategory.Defense,
            ShopCategories.CategoryFor(config.Buildings["wall"], "wall"));
    }

    [Fact]
    public void SelectCategory_CancelsPlacement()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        session.SelectCategory(ShopToolbarCategory.Military);
        Assert.Equal(CityInteractionMode.Idle, session.Mode);
    }

    [Fact]
    public void SelectCategory_ToLand_CancelsPlacement()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        session.SelectCategory(ShopToolbarCategory.Land);
        Assert.Equal(CityInteractionMode.Idle, session.Mode);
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
    }

    [Fact]
    public void MoveBuilding_CancelRestoresIdleWithoutSpendingGold()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        Assert.True(session.TryExecuteAt(0, 4, keepModeAfterSuccess: false));
        var farm = session.Run.City.Buildings.First(b => b.Kind == "farm");
        var gold = session.Run.City.Gold;
        session.BeginMove(farm.Id);
        session.CancelModes(keepSelection: false);
        Assert.Equal(CityInteractionMode.Idle, session.Mode);
        Assert.Equal(gold, session.Run.City.Gold);
    }

    [Fact]
    public void MoveFee_IsZeroForUnlockedBuilding()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        Assert.True(session.TryExecuteAt(0, 4, keepModeAfterSuccess: false));
        var farm = session.Run.City.Buildings.First(b => b.Kind == "farm");
        Assert.False(farm.Locked);
        Assert.Equal(0, CityBuilderInteraction.DisplayedMoveFee(farm, session.Run.Config));
    }

    [Fact]
    public void SetHover_SameTile_DoesNotBumpPreviewRevision()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        session.SetHover(0, 4);
        var rev = session.PreviewRevision;
        Assert.False(session.SetHover(0, 4));
        Assert.Equal(rev, session.PreviewRevision);
    }

    [Fact]
    public void PreviewInvalidates_WhenRotationChanges()
    {
        var session = FreshInteraction();
        session.BeginPlace("barracks");
        session.SetHover(2, 3);
        var rev = session.PreviewRevision;
        session.RotatePlacement();
        Assert.True(session.PreviewRevision > rev);
    }

    [Fact]
    public void SetOutputFacing_NotAvailableDuringMoveMode()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        Assert.True(session.TryExecuteAt(0, 4, keepModeAfterSuccess: false));
        var farm = session.Run.City.Buildings.First(b => b.Kind == "farm");
        session.BeginMove(farm.Id);
        Assert.Equal(CityInteractionMode.MoveBuilding, session.Mode);
        Assert.False(session.SetOutputFacing(2));
    }

    [Fact]
    public void UpgradeSelected_ChangesKindWhenLegal()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        Assert.True(session.TryExecuteAt(0, 4, keepModeAfterSuccess: false));
        var farm = session.Run.City.Buildings.First(b => b.Kind == "farm");
        session.SelectBuilding(farm.Id);
        var options = BuildingUpgrade.UpgradeOptions(session.Run.Config, farm.Kind);
        if (options.Count == 0) return;
        var into = options[0].Into;
        var preview = GameplayCommands.Evaluate(session.Run, new UpgradeBuildingCommand(farm.Id, into));
        if (!preview.Legal) return;
        Assert.True(session.TryUpgradeSelected(into));
        Assert.Equal(into, session.Run.City.Buildings.First(b => b.Id == farm.Id).Kind);
    }

    [Fact]
    public void ClearTerrain_ExecuteWhenLegal()
    {
        var session = FreshInteraction();
        var map = session.Run.City.Territory.Map!;
        int? tx = null;
        int? ty = null;
        var table = TerrainTableRuntime.FromConfig(session.Run.Procedural);
        var index = TerritoryParcelGeometry.BuildOccupancyIndex(session.Run.City.Territory);
        for (var y = 0; y < map.Height && tx is null; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                var tile = index.TileAt(x, y);
                if (tile is null) continue;
                if (!table[tile.Value.Terrain].Clearing.Clearable) continue;
                tx = x;
                ty = y;
                break;
            }
        }

        if (tx is null) return;
        session.BeginClearTerrain();
        session.SetHover(tx, ty);
        var preview = session.ActivePreview;
        Assert.NotNull(preview);
        Assert.True(preview.Legal, preview.Message);
        Assert.True(session.TryExecuteAt(tx.Value, ty!.Value, keepModeAfterSuccess: false));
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
        Assert.True(preview.Legal, preview?.Message ?? "preview illegal");
        var acquiredBefore = map.Acquired;
        var goldBefore = session.Run.City.Gold;
        Assert.True(session.TryExecuteAt(fx.Value, fy!.Value, keepModeAfterSuccess: false));
        Assert.True(session.Run.City.Territory.Map!.Acquired > acquiredBefore);
        Assert.True(session.Run.City.Gold <= goldBefore);
        Assert.Equal(CityInteractionMode.BuyLand, session.Mode);
    }

    [Fact]
    public void ConsecutiveLandPurchases_RefreshFrontierCount()
    {
        var session = FreshInteraction();
        session.BeginBuyLand();
        var map = session.Run.City.Territory.Map!;
        var frontierBefore = TileLand.CountPurchaseFrontier(map);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            int? fx = null;
            int? fy = null;
            for (var y = 0; y < session.Run.City.Territory.Map!.Height && fx is null; y++)
            {
                for (var x = 0; x < session.Run.City.Territory.Map.Width; x++)
                {
                    if (!FullMapRuntime.IsPurchaseFrontier(session.Run.City.Territory.Map, new GridCoord(x, y))) continue;
                    fx = x;
                    fy = y;
                    break;
                }
            }

            if (fx is null) break;
            session.SetHover(fx, fy);
            if (session.ActivePreview is not { Legal: true }) break;
            Assert.True(session.TryExecuteAt(fx.Value, fy!.Value, keepModeAfterSuccess: false));
        }

        var frontierAfter = TileLand.CountPurchaseFrontier(session.Run.City.Territory.Map!);
        Assert.True(frontierAfter >= 0);
        if (frontierBefore > 0)
            Assert.NotEqual(frontierBefore, frontierAfter);
    }
}