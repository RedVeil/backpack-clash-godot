using BackpackClash.CityBuilder;
using BackpackClash.Map;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;
using BackpackClash.UI;
using Xunit;

namespace BackpackClash.Simulation.Tests;

public sealed class OpeningShopTests
{
    private static RunState Start() => MapSession.Generate(G07TestSupport.RepoRoot, "mulberry32-1:17").Run;

    [Fact]
    public void NormalShopHasNineDescribedPurchasesAndTwentyFourPaidChoices()
    {
        var run = Start();
        var config = run.Config;
        var kinds = Enum.GetValues<ShopToolbarCategory>()
            .SelectMany(c => ShopCategories.KindsInCategory(config, run.Shop, c)).ToArray();
        Assert.Equal(new[] { "farm", "market", "archery", "barracks", "stables", "workshop",
            "magicTower", "tower", "wall" }, kinds);
        var choices = 0;
        foreach (var kind in kinds)
        {
            var summary = ShopBuildingDescriptions.Summary(kind);
            Assert.False(string.IsNullOrWhiteSpace(summary));
            Assert.DoesNotContain(summary, char.IsDigit);
            Assert.DoesNotContain('\n', summary);
            Assert.Contains("HP", ShopBuildingDescriptions.TextFor(kind, config));
            foreach (var option in BuildingUpgrade.UpgradeOptions(config, kind))
            {
                Assert.False(ShopCatalog.IsUnfinished(config, option.Into));
                Assert.Contains("→", ShopBuildingDescriptions.Compare(config, kind, option.Into));
                choices++;
            }
        }
        Assert.Equal(24, choices);
    }

    [Theory]
    [InlineData("academy")]
    [InlineData("smithy")]
    [InlineData("temple")]
    public void SupportCannotTakeGoldButOldBuildingsStillLoad(string kind)
    {
        var run = Start();
        var builder = new CityBuilderInteraction(run);
        builder.BeginPlace(kind);
        Assert.Equal(CityInteractionMode.Idle, builder.Mode);
        // Recreate a pre-restriction building with the frozen catalogue and the same map.
        var old = run with { Config = G07TestSupport.LoadDev().Config };
        var placement = FullMapRuntime.MapTiles(old.City.Territory.Map!)
            .Select(t => new PlaceBuildingCommand(kind, t.X, t.Y))
            .First(c => GameplayCommands.Evaluate(old, c).Legal);
        void Reject(RunState state, GameplayCommand command)
        {
            Assert.Equal("unfinished", GameplayCommands.Evaluate(state, command).Code);
            var rejected = Assert.IsType<CommandResult.Rejection>(GameplayCommands.Execute(state, command));
            Assert.Same(state, rejected.Run);
        }
        Reject(run, placement);
        var city = FoodIntegrationTests.Execute(old, placement).City;
        var store = new MemoryRunSaveStore();
        var saves = new RunAutosave(store, run.Config, run.Prepared);
        Assert.True(saves.Save(run with { City = city }));
        var restored = Assert.IsType<RunState>(saves.Load().Run);
        var building = restored.City.Buildings[^1];
        Assert.Equal(kind, building.Kind);
        foreach (var option in BuildingUpgrade.UpgradeOptions(run.Config, kind))
            Reject(restored, new UpgradeBuildingCommand(building.Id, option.Into));
    }

    [Fact]
    public void ComparesRealTowerDamageAndSameUnitProduction()
    {
        var config = Start().Config;
        string Compare(string a, string b) => ShopBuildingDescriptions.Compare(config, a, b);
        var frost = Compare("magicTower", "frostTower");
        Assert.Contains("Base DPS 10.67 → 7.5", frost);
        Assert.Contains("No slow", frost);
        Assert.Contains("Base DPS 10.67 → 15", Compare("magicTower", "lightningTower"));
        var ram = Compare("workshop", "batteringRam");
        Assert.Contains("Same Ram", ram);
        Assert.Contains("6 → 6.5s", ram);
        Assert.Contains("Building HP 240 → 260", ram);
        Assert.Contains("Buildings only", ram);
        Assert.Contains("Units + buildings", Compare("workshop", "siegeBallista"));
        Assert.Contains("Food 2 → 0", Compare("market", "treasury"));
        Assert.Contains("Range 3 → 0", Compare("market", "treasury"));
    }

    [Fact]
    public void CardsFollowConfigAndCombatTargetEligibility()
    {
        var config = FoodIntegrationTests.Start(body =>
        {
            body["units"]!["ram"]!["peelToUnits"] = true;
            body["units"]!["ram"]!["damage"] = 17;
            body["buildings"]!["workshop"]!["interval"] = 5;
            body["buildings"]!["farm"]!["goldPulse"] = 8;
        }).Config;
        var card = ShopBuildingDescriptions.TextFor("workshop", config);
        Assert.Contains("1 Ram / 5s", card);
        Assert.Contains("17 dmg", card);
        Assert.Contains("Units + buildings", card);
        Assert.Contains("8 gold / 4s", ShopBuildingDescriptions.TextFor("farm", config));
        Assert.Contains("No attack", ShopBuildingDescriptions.TextFor("wall", config));
    }
}
