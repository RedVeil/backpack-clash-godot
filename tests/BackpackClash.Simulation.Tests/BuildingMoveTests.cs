using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public class BuildingMoveTests
{
    private const string Barracks = "barracks-2";
    private static readonly MoveBuildingCommand Original = new(Barracks, 7, 3, 2);
    private static readonly MoveBuildingCommand Outside = new(Barracks, 0, 3, 3);

    private static RunState Start() => Execute(MapSession.Generate(G07TestSupport.RepoRoot, "mulberry32-1:11").Run,
        new PlaceBuildingCommand("barracks", 7, 3, 2));

    private static RunState Execute(RunState run, GameplayCommand command)
    {
        var preview = GameplayCommands.Evaluate(run, command);
        Assert.True(preview.Legal, preview.Message);
        var success = Assert.IsType<CommandResult.Success>(GameplayCommands.Execute(run, command));
        Assert.Equal(preview.GoldDelta, success.Preview.GoldDelta);
        return success.Run;
    }

    private static void Reject(RunState run, MoveBuildingCommand command, string code)
    {
        Assert.Equal(code, GameplayCommands.Evaluate(run, command).Code);
        var rejection = Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(run, command));
        Assert.Equal(code, rejection.Code);
        Assert.Same(run, rejection.Run);
    }

    private static RunState Lock(RunState run, int gold) => run with
    {
        City = run.City with { Buildings = PlacementRuntime.LockAllBuildings(run.City.Buildings), Gold = gold }
    };

    private static void Settle(RunCoordinator rounds)
    {
        var fight = rounds.Fight();
        Assert.True(fight.Legal, fight.Message);
        var playback = rounds.Playback!;
        playback.Combat.RunToCompletion();
        rounds.OnFrame(playback);
        Assert.Equal(GameplayPhase.Settled, rounds.Run.Phase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Seed11_PreservesProgressThroughAutosaveAndRoundTwo(bool legacySave)
    {
        var start = Start();
        var library = StarterOpponents.CreateLibrary(start, new MemorySnapshotStore());
        var rounds = new RunCoordinator(new(start), library);
        Settle(rounds);
        Assert.True(rounds.Continue(rounds.Playback!));
        var run = rounds.Run;
        Assert.Equal(64, run.City.Gold);
        for (int y = 5; y <= 7; y++)
        for (int x = 10; x <= (y == 7 ? 10 : 20); x++)
            run = Execute(run, new GameplayBuyTileCommand(x, y, new MapSession(run).LandPrice.Price));
        Assert.Equal(7, run.City.Gold);
        Assert.True(run.City.Buildings[1].Locked);

        if (legacySave)
        {
            // Recreate the exact paid edit accepted before the fix, then use the real save reader.
            var b = run.City.Buildings[1];
            var stuck = PlacedBuilding.Make(run.Config, b.Kind, b.Id, 0, 3, 3,
                scarred: b.Scarred, locked: true, priority: b.Priority);
            run = run with { City = run.City with { Gold = 1, Buildings = [run.City.Buildings[0], stuck] } };
        }
        else
        {
            Assert.Equal(new FootprintCell(4, 2), GameplayCommands.Evaluate(run, Outside).Output);
            Reject(run, Outside, "output-out-of-bounds");
            Assert.Same(run, Execute(run, Original));
        }

        var saves = new RunAutosave(new MemoryRunSaveStore(), run.Config, run.Prepared);
        Assert.True(saves.Save(run), saves.Error);
        var builder = new CityBuilderInteraction(saves.Load().Run!);
        rounds = new RunCoordinator(builder, library, saves);
        if (legacySave)
        {
            Assert.Equal("output-out-of-bounds", rounds.Fight().Code);
            builder.BeginMove(Barracks);
            for (var i = 0; i < 3; i++) builder.RotatePlacement();
            Assert.Equal(2, builder.PlacementRotation);
            builder.SetHover(7, 3);
            Assert.Equal("Cost: free", builder.HoverCostSummary());
            Assert.True(builder.TryExecuteAt(7, 3, false));
            var repaired = saves.Load().Run!;
            Assert.Equal(1, repaired.City.Gold);
            Assert.Equal(7, repaired.City.Buildings[1].X);
            Assert.True(repaired.City.Buildings[1].Locked);
            Reject(repaired, new(Barracks, 6, 3, 2), "insufficient-gold");
            rounds = new RunCoordinator(new(repaired), library, saves);
        }
        else Assert.Equal(7, rounds.Run.City.Gold);
        Settle(rounds);
        Assert.Equal(3, saves.Load().Run!.Round);
    }

    [Fact]
    public void LockedMove_ChecksBothOutputsAndVacatesTheOldFootprint()
    {
        var run = Lock(Execute(Start(), new PlaceBuildingCommand("wall", 0, 3)), 6);
        Reject(run, new("wall-3", 6, 3, 0), "output-blocked");
        Reject(run, new(Barracks, 2, 4, 1), "output-blocked");
        var moved = Execute(run, new MoveBuildingCommand(Barracks, 3, 4, 3));
        Assert.Equal(0, moved.City.Gold);
        Assert.True(GameplayCommands.Evaluate(moved, new CommitCityCommand()).Legal);
        Assert.Same(moved, Execute(moved, new MoveBuildingCommand(Barracks, 3, 4, 3)));
    }

    [Fact]
    public void TemporaryBlocksWarnAndCannotWaiveAnotherBuildingsFee()
    {
        var fresh = Start();
        var builder = new CityBuilderInteraction(fresh);
        builder.BeginMove(Barracks);
        builder.RotatePlacement();
        builder.SetHover(0, 3);
        Assert.Contains("outside", builder.CursorTooltipText());
        Assert.True(builder.TryExecuteAt(0, 3, false));
        Assert.False(GameplayCommands.Evaluate(builder.Run, new CommitCityCommand()).Legal);
        Assert.True(GameplayCommands.Evaluate(Execute(builder.Run, Original), new CommitCityCommand()).Legal);

        var run = Lock(fresh, 50);
        builder.ResetRun(run);
        builder.BeginPlace("wall");
        builder.SetHover(6, 3);
        Assert.Contains("Barracks", builder.CursorTooltipText());
        Assert.Equal(new FootprintCell(6, 3), builder.ActivePreview!.OutputWarning!.Cell);
        Assert.True(builder.TryExecuteAt(6, 3, false));
        var blocked = builder.Run;
        var paid = new MoveBuildingCommand(Barracks, 0, 4, 3);
        Assert.Equal(-6, GameplayCommands.Evaluate(blocked, paid).GoldDelta);
        var fix = new MoveBuildingCommand("wall-3", 0, 3, 0);
        Assert.Equal(blocked.City.Gold, Execute(blocked, fix).City.Gold);

        var stranded = Lock(blocked, 0);
        var repaired = Execute(stranded, fix);
        Assert.True(GameplayCommands.Evaluate(Execute(stranded, paid), new CommitCityCommand()).Legal);
        Assert.True(GameplayCommands.Evaluate(repaired, new CommitCityCommand()).Legal);
        Reject(repaired, new("wall-3", 1, 3, 0), "insufficient-gold");
        Reject(stranded, Outside, "output-out-of-bounds");
    }

    [Fact]
    public void SpecializationKeepsTheFallbackPriceAndOnlyConflictsGetFreeRepairs()
    {
        var run = Execute(Start(), new UpgradeBuildingCommand(Barracks, "guardhouse"));
        run = Execute(run, new PlaceBuildingCommand("wall", 6, 3));
        run = Lock(Execute(run, new PlaceBuildingCommand("wall", 0, 3)), 4);
        var unrelated = new MoveBuildingCommand("wall-4", 1, 3, 0);
        Assert.Equal(-PlacementRuntime.MoveFee(run.Config, "wall"),
            GameplayCommands.Evaluate(run, unrelated).GoldDelta);
        var cleared = Execute(run, new MoveBuildingCommand("wall-3", 2, 3, 0));
        Assert.Equal(4, cleared.City.Gold);
        var move = new MoveBuildingCommand(Barracks, 6, 3, 2);
        Assert.Equal(-4, GameplayCommands.Evaluate(cleared, move).GoldDelta);
        Assert.Equal(0, Execute(cleared, move).City.Gold);
    }

    [Fact]
    public void RotationThatChangesTheDoorStillCostsGoldAndPreservesMetadata()
    {
        var run = Execute(Start(), new PlaceBuildingCommand("archery", 0, 3));
        run = Lock(Execute(run, new SetFoodPriorityCommand("archery-3", FoodPriority.High)), 6);
        var turn = new MoveBuildingCommand("archery-3", 0, 3, 1);
        Assert.Equal(-6, GameplayCommands.Evaluate(run, turn).GoldDelta);
        var moved = Execute(run, turn);
        Assert.Equal(0, moved.City.Gold);
        Assert.Equal(FoodPriority.High, moved.City.Buildings[2].Priority);
        Assert.Same(moved, Execute(moved, turn));
    }
}
