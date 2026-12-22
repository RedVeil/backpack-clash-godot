using BackpackClash.CityBuilder;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Sim;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public class FoodViewTests
{
    [Fact]
    public void IndirectChangesIncludeConsumersWithoutASharedProducer()
    {
        var run = FoodIntegrationTests.Start();
        PlacedBuilding At(string kind, string id, int x, int y) =>
            PlacedBuilding.Make(run.Config, kind, id, x, y, 0, locked: true);
        run = run with { City = run.City with { Buildings = [
            At("farm", "a", 0, 0), At("farm", "b", 10, 0),
            At("stables", "left", 0, 4), At("stables", "bridge", 5, 0), At("stables", "right", 10, 4),
            At("farm", "isolated", 17, 15), At("archery", "starved", 0, 16)
        ] } };
        var current = FoodView.City(run)!;
        Assert.Equal(2, current.Food.Consumers["bridge"].Suppliers.Length);
        Assert.Equal(6, current.Food.Summary.Unused);
        Assert.Equal(3, current.Food.Summary.Partial);
        Assert.Contains("No supplier in range", current.Inspect("starved"));
        Assert.Contains("Farm #2", current.Inspect("bridge"));
        Assert.DoesNotContain(current.Food.Transfers, t => t.Link == new FoodLink("a", "right"));
        var next = FoodView.City(run, new SetFoodPriorityCommand("left", FoodPriority.High))!;
        Assert.Contains("right", next.ChangedFrom.Keys);
        Assert.Contains("100%", next.Inspect("left"));
        Assert.Contains("50%", next.Inspect("right"));
        Assert.Contains("Stables #3", next.Changes());
        var builder = new CityBuilderInteraction(run);
        builder.SelectBuilding("left");
        Assert.True(builder.TrySetPriority(FoodPriority.High));
        Assert.Equal("left", builder.SelectedBuildingId);
        Assert.Equal(next.Food.Summary, FoodView.City(builder.Run)!.Food.Summary);
        Assert.Equal(FoodPriority.Normal, run.City.Buildings[2].Priority);
    }

    [Fact]
    public void CandidateFollowsRotationRejectionAndCancellation()
    {
        var run = FoodIntegrationTests.Start();
        var builder = new CityBuilderInteraction(run);
        builder.BeginPlace("barracks");
        builder.SetHover(7, 3);
        builder.RotatePlacement();
        builder.RotatePlacement();
        var placement = Assert.IsType<PlaceBuildingCommand>(builder.FoodCandidate);
        var view = FoodView.City(run, placement)!;
        Assert.Equal(2, placement.Rot);
        Assert.Contains("0%", view.Inspect(view.Candidate));
        Assert.True(builder.TryExecuteAt(7, 3, false));
        Assert.Null(builder.FoodCandidate);
        Assert.Null(FoodView.City(builder.Run, placement));
        builder.BeginMove(view.Candidate!);
        builder.SetHover(-10, -10);
        Assert.NotNull(builder.ActiveRejection);
        Assert.Null(builder.FoodCandidate);
        builder.CancelModes();
        Assert.Null(builder.FoodCandidate);
        Assert.Empty(FoodView.City(run)!.Sites);
    }

    [Fact]
    public void LegacyAndZeroDemandDoNotWarn()
    {
        var (config, prepared) = G07TestSupport.LoadDev();
        Assert.Null(FoodView.City(RunBootstrap.CreateProceduralRun(config, prepared, "mulberry32-1:11")));
        Assert.Empty(FoodView.Card(config, "barracks"));
        var run = FoodIntegrationTests.Start(body => body["economy"]!["demands"]!["barracks"] = 0);
        var view = FoodView.City(run, new PlaceBuildingCommand("barracks", 7, 3, 2))!;
        Assert.Contains("Self-sufficient", view.Inspect(view.Candidate));
        Assert.Equal(0, view.Food.Summary.Unsupplied);
        Assert.Equal("+6 Food  •  Range 4", FoodView.Card(run.Config, "farm"));
    }
}
