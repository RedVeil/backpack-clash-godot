using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Fixtures;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class BuildCommandsTests
{
    private static string RepoRoot => GodotFixturePaths.ResolveRepositoryRoot();

    private static RunState FreshRun(string seed = "mulberry32-1:1") =>
        RunBootstrap.CreateProceduralRun(LoadConfig(), LoadPrepared(), seed);

    private static GameConfigRoot LoadConfig()
    {
        var manifest = GodotFixtureLoader.LoadManifest(RepoRoot);
        return ConfigDocument.LoadConfig(manifest.ConfigDocument.GetProperty("config")).Config;
    }

    private static PreparedProceduralTerritory LoadPrepared()
    {
        var config = LoadConfig();
        var procedural = (TerritoryConfig.Procedural)config.Territory;
        return ProceduralTerritoryRules.Prepare(procedural.Details, config.Buildings);
    }

    [Fact]
    public void Execute_Rejection_KeepsSameRunReference()
    {
        var run = FreshRun();
        var before = run;
        var result = GameplayCommands.Execute(run, new PlaceBuildingCommand("farm", 0, 0));
        var rejection = Assert.IsType<CommandResult.Rejection>(result);
        Assert.Same(before, rejection.Run);
    }

    [Fact]
    public void PreviewAndExecute_AgreeOnLegalPlace()
    {
        var run = FreshRun();
        var farm = new PlaceBuildingCommand("farm", 0, 4);
        var preview = GameplayCommands.Evaluate(run, farm);
        Assert.True(preview.Legal);
        var executed = GameplayCommands.Execute(run, farm);
        var success = Assert.IsType<CommandResult.Success>(executed);
        Assert.Equal(preview.GoldDelta, success.Preview.GoldDelta);
        Assert.Equal(preview.BuildingId, success.Preview.BuildingId);
    }

    [Fact]
    public void WrongPhase_RejectsPlacement()
    {
        var run = FreshRun() with { Phase = GameplayPhase.Committed };
        var preview = GameplayCommands.Evaluate(run, new PlaceBuildingCommand("wall", 2, 2));
        Assert.False(preview.Legal);
        Assert.Equal("wrong-phase", preview.Code);
    }

    [Fact]
    public void LockedBuilding_MoveChargesFee()
    {
        var run = FreshRun();
        var keep = run.City.Buildings[0];
        Assert.True(keep.Locked);
        var moved = GameplayCommands.Evaluate(
            run, new MoveBuildingCommand(keep.Id, keep.X, keep.Y + 1, keep.Rot));
        Assert.False(moved.Legal);
        Assert.Equal("immovable", moved.Code);
    }

    [Fact]
    public void InsufficientGold_RejectsPurchase()
    {
        var run = FreshRun() with { City = FreshRun().City with { Gold = 0 } };
        var preview = GameplayCommands.Evaluate(run, new PlaceBuildingCommand("keep", 0, 0));
        Assert.False(preview.Legal);
        Assert.Equal("not-shop-kind", preview.Code);
        preview = GameplayCommands.Evaluate(run, new PlaceBuildingCommand("wall", 0, 0));
        Assert.Equal("insufficient-gold", preview.Code);
    }

    [Fact]
    public void DeterministicSequence_Repeats()
    {
        var run = FreshRun("mulberry32-1:1");
        var attempt = new PlaceBuildingCommand("wall", 2, 2);
        var previewA = GameplayCommands.Evaluate(run, attempt);
        var previewB = GameplayCommands.Evaluate(run, attempt);
        Assert.Equal(previewA.Code, previewB.Code);
        Assert.Equal(previewA.Legal, previewB.Legal);
        var rejectA = GameplayCommands.Execute(run, attempt);
        var rejectB = GameplayCommands.Execute(run, attempt);
        Assert.IsType<CommandResult.Rejection>(rejectA);
        Assert.IsType<CommandResult.Rejection>(rejectB);
        Assert.Equal(((CommandResult.Rejection)rejectA).Code, ((CommandResult.Rejection)rejectB).Code);
    }
}