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

    private static (int X, int Y) FirstLegalFarmSpot(RunState run)
    {
        var map = run.City.Territory.Map!;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                if (GameplayCommands.Evaluate(run, new PlaceBuildingCommand("farm", x, y)).Legal)
                    return (x, y);
            }
        }

        throw new InvalidOperationException("No legal farm placement found.");
    }

    private static GridCoord? FirstFrontier(RunState run)
    {
        var map = run.City.Territory.Map!;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                if (FullMapRuntime.IsPurchaseFrontier(map, new GridCoord(x, y)))
                    return new GridCoord(x, y);
            }
        }

        return null;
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
    public void ToggleCategory_SwitchingExpandedCategory_CancelsPlacement()
    {
        var session = FreshInteraction();
        session.ToggleCategory(ShopToolbarCategory.Economy);
        session.BeginPlace("farm");
        session.ToggleCategory(ShopToolbarCategory.Military);
        Assert.Equal(CityInteractionMode.Idle, session.Mode);
        Assert.Equal(ShopToolbarCategory.Military, session.ExpandedCategory);
    }

    [Fact]
    public void ToggleCategory_Collapse_CancelsPlacementInThatCategory()
    {
        var session = FreshInteraction();
        session.ToggleCategory(ShopToolbarCategory.Economy);
        session.BeginPlace("farm");
        session.ToggleCategory(ShopToolbarCategory.Economy);
        Assert.Equal(CityInteractionMode.Idle, session.Mode);
        Assert.Null(session.ExpandedCategory);
    }

    [Fact]
    public void TogglePlace_ActiveKindAgain_CancelsPlacement()
    {
        var session = FreshInteraction();
        session.ToggleCategory(ShopToolbarCategory.Economy);
        session.TogglePlace("farm");
        Assert.Equal(CityInteractionMode.PlaceBuilding, session.Mode);
        session.TogglePlace("farm");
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
        session.BeginPlace("barracks");
        Assert.Equal(0, session.PlacementRotation);
        session.RotatePlacement();
        Assert.NotEqual(0, session.PlacementRotation);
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
    public void MovePreviewFacing_UsesProposedRotation()
    {
        var baseRun = RunBootstrap.CreateProceduralRun(LoadConfig(), LoadPrepared(), "mulberry32-1:17");
        var session = new CityBuilderInteraction(baseRun with { City = baseRun.City with { Gold = 500 } });
        (int X, int Y) spot = (-1, -1);
        var map = session.Run.City.Territory.Map!;
        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                if (!GameplayCommands.Evaluate(session.Run, new PlaceBuildingCommand("barracks", x, y)).Legal) continue;
                spot = (x, y);
                break;
            }

            if (spot.X >= 0) break;
        }

        Assert.True(spot.X >= 0);
        session.BeginPlace("barracks");
        Assert.True(session.TryExecuteAt(spot.X, spot.Y, keepModeAfterSuccess: false));
        var barracks = session.Run.City.Buildings.First(b => b.Kind == "barracks");
        session.BeginMove(barracks.Id);
        session.SetHover(spot.X, spot.Y + 1);
        var facingInitial = session.MovePreviewOutputFacing();
        session.RotatePlacement();
        var facingRotated = session.MovePreviewOutputFacing();
        Assert.NotNull(facingInitial);
        Assert.NotNull(facingRotated);
        Assert.NotEqual(facingInitial, facingRotated);
    }

    [Fact]
    public void RotatePlacement_UsesDistinctRotationCycle_ForMaterializedMilitary()
    {
        var session = FreshInteraction();
        session.ToggleCategory(ShopToolbarCategory.Military);
        session.BeginPlace("archery");
        var seen = new HashSet<int> { session.PlacementRotation };
        for (var i = 0; i < 4; i++)
        {
            session.RotatePlacement();
            seen.Add(session.PlacementRotation);
        }

        Assert.Equal(4, seen.Count);
    }

    [Fact]
    public void SuppressTileHoverDuringPlacement_IsModeDriven()
    {
        var session = FreshInteraction();
        session.BeginPlace("farm");
        Assert.Equal(CityInteractionMode.PlaceBuilding, session.Mode);
        session.CancelModes();
        Assert.Equal(CityInteractionMode.Idle, session.Mode);
    }

    [Fact]
    public void UpgradeSelected_ChangesKindWhenLegal()
    {
        var config = LoadConfig();
        var prepared = LoadPrepared();
        var run0 = RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:17");
        var session = new CityBuilderInteraction(run0 with { City = run0.City with { Gold = 500 } });
        var spot = FirstLegalFarmSpot(session.Run);
        session.BeginPlace("farm");
        Assert.True(session.TryExecuteAt(spot.X, spot.Y, keepModeAfterSuccess: false));
        var farm = session.Run.City.Buildings.First(b => b.Kind == "farm");
        session.SelectBuilding(farm.Id);
        var options = BuildingUpgrade.UpgradeOptions(config, "farm");
        Assert.NotEmpty(options);
        var into = options[0].Into;
        session.SelectBuilding(farm.Id);
        var preview = GameplayCommands.Evaluate(session.Run, new UpgradeBuildingCommand(farm.Id, into));
        Assert.True(preview.Legal, preview.Message);
        Assert.True(session.TryUpgradeSelected(into));
        Assert.Equal(into, session.Run.City.Buildings.First(b => b.Id == farm.Id).Kind);
    }

    [Fact]
    public void ClearTerrain_ExecuteWhenLegal()
    {
        var baseRun = RunBootstrap.CreateProceduralRun(LoadConfig(), LoadPrepared(), "mulberry32-1:17");
        var session = new CityBuilderInteraction(baseRun with { City = baseRun.City with { Gold = 500 } });
        MapTile? forest = null;
        foreach (var mapTile in FullMapRuntime.MapTiles(session.Run.City.Territory.Map!))
        {
            if (mapTile.State == MapTileStateKind.Owned && mapTile.Terrain == "forest")
            {
                forest = mapTile;
                break;
            }
        }

        Assert.NotNull(forest);
        session.BeginClearTerrain();
        session.SetHover(forest.Value.X, forest.Value.Y);
        var preview = session.ActivePreview;
        Assert.NotNull(preview);
        Assert.True(preview.Legal, preview.Message);
        Assert.True(session.TryExecuteAt(forest.Value.X, forest.Value.Y, keepModeAfterSuccess: false));
        var cleared = FullMapRuntime.MapTileAt(
            session.Run.City.Territory.Map!, new GridCoord(forest.Value.X, forest.Value.Y));
        Assert.Equal("grass", cleared!.Value.Terrain);
    }

    [Fact]
    public void BuyLand_PreviewMatchesExecute_OnFrontier()
    {
        var session = FreshInteraction();
        session.BeginBuyLand();
        var frontier = FirstFrontier(session.Run);
        Assert.NotNull(frontier);
        session.SetHover(frontier.Value.X, frontier.Value.Y);
        var preview = session.ActivePreview;
        Assert.NotNull(preview);
        Assert.True(preview.Legal, preview?.Message ?? "preview illegal");
        var acquiredBefore = session.Run.City.Territory.Map!.Acquired;
        var goldBefore = session.Run.City.Gold;
        Assert.True(session.TryExecuteAt(frontier.Value.X, frontier.Value.Y, keepModeAfterSuccess: false));
        Assert.True(session.Run.City.Territory.Map.Acquired > acquiredBefore);
        Assert.True(session.Run.City.Gold <= goldBefore);
        Assert.Equal(CityInteractionMode.BuyLand, session.Mode);
    }

    [Fact]
    public void ConsecutiveLandPurchases_ExecuteTwoSuccessfulBuys()
    {
        var session = FreshInteraction();
        session.BeginBuyLand();
        var purchases = 0;
        while (purchases < 2)
        {
            var frontier = FirstFrontier(session.Run);
            Assert.NotNull(frontier);
            session.SetHover(frontier.Value.X, frontier.Value.Y);
            var preview = session.ActivePreview;
            Assert.NotNull(preview);
            Assert.True(preview.Legal, preview.Message);
            Assert.True(session.TryExecuteAt(frontier.Value.X, frontier.Value.Y, keepModeAfterSuccess: false));
            purchases++;
        }

        Assert.Equal(2, purchases);
        Assert.Equal(2, session.Run.City.Territory.Map!.Acquired);
    }
}