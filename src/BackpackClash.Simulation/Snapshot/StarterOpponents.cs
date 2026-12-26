using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.Snapshot;

/// <summary>Compact traces of six fixed runs. StarterReplayTests verifies each transition with G09.</summary>
public static class StarterOpponents
{
    private const string Balance = "56d5c35bf8b78ef876a108f9ab58b99a607d6d5a35ebf9cac227fe5e2e0cdec1";

    internal sealed record Recipe(string Name, uint Seed, PlaceBuildingCommand Military, PlaceBuildingCommand Farm,
        PlaceBuildingCommand Specialty, int SpecialtyRound, PlaceBuildingCommand FirstWall, PlaceBuildingCommand SecondWall,
        int[] NetCombatGold, int DamageRound = 0, int DamagedCount = 0)
    {
        internal RunState Build(RunState run)
        {
            if (run.Round == 1)
            {
                Buy(Military);
                Buy(Farm);
            }
            if (run.Round == SpecialtyRound) Buy(Specialty);
            if (run.Round == 3) Upgrade(1);
            if (run.Round == 5) Upgrade(2);
            if (run.Round == 7) Buy(FirstWall);
            if (run.Round == 9) Upgrade(3);
            if (run.Round == 11) Buy(SecondWall);
            return run;

            void Upgrade(int index)
            {
                var b = run.City.Buildings[index];
                Buy(new UpgradeBuildingCommand(b.Id, run.Config.Upgrades[b.Kind][0].Into));
            }

            void Buy(GameplayCommand command)
            {
                run = GameplayCommands.Execute(run, command) switch
                {
                    CommandResult.Success ok => ok.Run,
                    CommandResult.Rejection error => throw new SnapshotValidationException($"{Name} R{run.Round}: {error.Message}"),
                    _ => throw new InvalidOperationException(),
                };
            }
        }
    }

    internal static readonly Recipe[] Profiles =
    [
        new("Mixed", 11, new("barracks", 7, 3, 2), new("farm", 4, 4), new("archery", 1, 3, 2), 2,
            new("wall", 9, 8), new("wall", 9, 9), [60, 12, 2, 2, 17, 17, 17, 17, 17, 17, 17], 2, 3),
        new("Infantry", 18, new("barracks", 7, 4, 2), new("farm", 4, 13), new("barracks", 0, 6, 1), 2,
            new("wall", 10, 4), new("wall", 10, 5), [64, 24, 2, 2, 17, 17, 17, 17, 17, 17, 17], 1, 1),
        new("Cavalry", 37, new("stables", 5, 13), new("farm", 5, 4), new("stables", 2, 3, 2), 2,
            new("wall", 10, 9), new("wall", 10, 14), [72, 36, 5, 5, 20, 20, 20, 20, 15, 15, 15]),
        new("Ranged", 20, new("archery", 10, 11, 1), new("farm", 4, 4), new("archery", 1, 4, 2), 2,
            new("wall", 14, 9), new("wall", 14, 10), [66, 24, 8, 8, 26, 26, 26, 26, 30, 30, 30]),
        new("Defensive", 69, new("barracks", 11, 6), new("farm", 10, 11), new("tower", 1, 11, 2), 1,
            new("wall", 14, 11), new("wall", 13, 8), [60, 60, 18, 18, 36, 36, 36, 36, 36, 36, 36]),
        new("Economy", 16, new("archery", 6, 4, 3), new("farm", 9, 7), new("market", 3, 4), 1,
            new("wall", 12, 12), new("wall", 11, 6), [178, 178, 74, 74, 95, 95, 95, 95, 124, 124, 124]),
    ];

    private const string FoodBalance = "538243e83c70482124dc587a4145852556cf5262f1b4552db16a2e6ac84a833d";
    private const string DeploymentBalance = "7712ca60f7ba56aa528bed8de7d7f141b0a623bbc163ff85076bb021355ac0a1";

    internal static readonly Recipe[] FoodProfiles =
    [
        new("Mixed", 11, new("barracks", 7, 3, 2), new("farm", 4, 4), new("archery", 0, 3), 2,
            new("wall", 9, 8), new("wall", 9, 9), [108, 108, 36, 36, 45, 45, 45, 45, 45, 45, 45]),
        new("Infantry", 1, new("barracks", 0, 10), new("farm", 0, 4), new("barracks", 6, 4, 2), 2,
            new("wall", 10, 7), new("wall", 10, 8), [108, 108, 36, 36, 45, 45, 45, 45, 45, 45, 45]),
        new("Cavalry", 3, new("stables", 0, 9), new("farm", 2, 13), new("stables", 8, 13, 3), 2,
            new("wall", 13, 7), new("wall", 13, 8), [108, 108, 42, 42, 54, 54, 54, 54, 54, 54, 54]),
        new("Ranged", 17, new("archery", 10, 11, 1), new("farm", 4, 13), new("archery", 1, 7, 2), 2,
            new("wall", 14, 8), new("wall", 14, 9), [108, 108, 42, 42, 54, 54, 54, 54, 54, 54, 54]),
        new("Defensive", 69, new("barracks", 11, 6), new("farm", 10, 11), new("tower", 1, 11, 2), 1,
            new("wall", 14, 11), new("wall", 13, 8), [108, 108, 36, 36, 54, 54, 54, 54, 54, 54, 54]),
        new("Economy", 16, new("archery", 6, 4, 3), new("farm", 9, 7), new("market", 3, 4), 1,
            new("wall", 12, 12), new("wall", 11, 6), [220, 220, 90, 90, 111, 111, 111, 111, 140, 140, 140]),
    ];

    public static SnapshotLibrary CreateLibrary(RunState run, ISnapshotStore store, Action<string>? report = null)
    {
        var library = new SnapshotLibrary(store, report);
        Populate(library, run.Config, run.Prepared);
        return library;
    }

    internal static void Populate(SnapshotLibrary library, GameConfigRoot config, PreparedProceduralTerritory prepared)
    {
        var profiles = SnapshotRules.For(config).Config switch
        {
            Balance => Profiles,
            FoodBalance or DeploymentBalance => FoodProfiles,
            _ => []
        };
        foreach (var recipe in profiles)
        {
            try
            {
                var run = RunBootstrap.CreateProceduralRun(config, prepared, Mulberry32Rng.FormatSeed(recipe.Seed))
                    with { InstanceId = recipe.Name };
                while (true)
                {
                    run = recipe.Build(run);
                    var city = run.City with { Buildings = PlacementRuntime.LockAllBuildings(run.City.Buildings) };
                    library.Add(run with { City = city }, SnapshotOrigin.Scripted);
                    if (run.Round > recipe.NetCombatGold.Length) break;

                    // The two opening mirrors cost a loss each. The remaining keep fixtures are wins.
                    var losses = Math.Min(run.Round, 2);
                    run = run with
                    {
                        Wins = run.Round - losses, Losses = losses, Round = run.Round + 1,
                        City = city with
                        {
                            Gold = city.Gold + recipe.NetCombatGold[run.Round - 1] + config.Stipend,
                            Buildings = city.Buildings.Select((b, i) => b with
                            {
                                Scarred = run.Round == recipe.DamageRound && i > 0 && i <= recipe.DamagedCount,
                            }).ToArray(),
                        },
                    };
                }
            }
            catch (Exception ex) { library.Report($"Cannot build {recipe.Name}: {ex.Message}"); }
        }
    }
}
