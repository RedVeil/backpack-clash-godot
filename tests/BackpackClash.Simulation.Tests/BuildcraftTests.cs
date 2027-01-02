using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Territory;
using Xunit;
using static BackpackClash.Simulation.Sides.BattleSide;
using static BackpackClash.Simulation.Tests.FoodIntegrationTests;

namespace BackpackClash.Simulation.Tests;

public class BuildcraftTests
{
    private static readonly GameConfigRoot Config = ClashRules.LoadBuildcraft(G07TestSupport.RepoRoot);
    private static readonly PreparedProceduralTerritory Prepared =
        ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)Config.Territory!).Details, Config.Buildings);
    private static RunState Start(Opening opening = Opening.Quick, uint seed = 42) =>
        new ClashMatch(seed, Rival.Vanguard, Difficulty.Standard, opening).Start(Config, Prepared);
    private static RunState Restore(RunState run) => RunReconstruction.Restore(
        RunSaveJson.Read(RunSaveJson.Write(RunSave.Capture(run))), Config, Prepared);
    private static BattleSession Fight(RunState run) =>
        Execute(run, new CommitCityCommand(), new BeginBattleCommand()).Commitment!.Combat;

    private static RunState Give(RunState run, string id, params Gear[] items)
    {
        // Test an exact drop independent of the seed. Slots and assignments still use the real commands.
        foreach (var kind in items)
        {
            var kit = run.City.Kit!;
            int slot = kit.On(id).Count();
            int number = kit.Items.Length + 1;
            run = run with { City = run.City with { Kit = kit with { Items = kit.Items.Add(new(number, kind)) } } };
            if (kit.Level(id) <= slot) run = Execute(run, new LevelSite(id));
            run = Execute(run, new AssignItem(number, id, slot));
        }
        return run;
    }

    [Theory]
    [InlineData(17)]
    [InlineData(42)]
    [InlineData(91)]
    public void WholeSectorsAreConnectedQuotedAndSaved(uint seed)
    {
        var run = Start(seed: seed);
        var map = run.City.Territory.Map!;
        Assert.Equal((30, 30, 135), (map.Width, map.Height, map.Ownership.Count(c => c == '1')));
        Assert.True(SectorLand.Valid(map));
        Assert.False(GameplayCommands.Evaluate(run, new GameplayBuyTileCommand(-1, 0, 0)).Legal);
        Assert.False(GameplayCommands.Evaluate(run, new GameplayBuyTileCommand(0, 0, 0)).Legal);
        foreach (int price in new[] { 0, 7, 7, 10 })
        {
            var cell = FullMapRuntime.MapTiles(map).Where(t => t.X % 3 == 0 && t.Y % 3 == 0)
                .First(t => GameplayCommands.Evaluate(run, new GameplayBuyTileCommand(t.X, t.Y, price)).Legal);
            Assert.False(GameplayCommands.Evaluate(run, new GameplayBuyTileCommand(cell.X, cell.Y, price + 1)).Legal);
            run = Execute(run, new GameplayBuyTileCommand(cell.X + 2, cell.Y + 1, price));
            var after = run.City.Territory.Map!;
            Assert.Equal(map.Acquired + 9, after.Acquired);
            Assert.All(SectorLand.Cells(new(cell.X, cell.Y)), c => Assert.Equal('2', after.Ownership[c.Y * 30 + c.X]));
            Assert.Equal(after.Terrain, map.Terrain);
            Assert.True(SectorLand.Valid(after));
            map = after;
        }
        Assert.Equal(36, run.City.Gold);
        Assert.Equal(map, Restore(run).City.Territory.Map);
        Assert.Equal(0, run.FreeLandUnlocks);
        Assert.Equal(1, SectorLand.Reward(run, true));
    }

    [Fact]
    public void CannotCloseASectorPocketOrLoadAPartialSector()
    {
        var run = Start();
        var map = run.City.Territory.Map!;
        var data = map.Ownership.ToCharArray();
        foreach (var a in new[] { new GridCoord(3, 6), new(6, 3), new(9, 6), new(9, 9), new(12, 9) })
            foreach (var c in SectorLand.Cells(a)) data[c.Y * 30 + c.X] = '2';
        var ring = map with { Ownership = new(data) };
        Assert.True(SectorLand.Valid(ring));
        run = run with { City = run.City with { Territory = run.City.Territory with { Map = ring } } };
        Assert.Equal("enclosed", GameplayCommands.Evaluate(run, new GameplayBuyTileCommand(7, 10, 0)).Code);
        data[0] = '2';
        Assert.False(SectorLand.Valid(ring with { Ownership = new(data) }));
    }

    [Theory]
    [InlineData(Opening.Twins)]
    [InlineData(Opening.Volley)]
    [InlineData(Opening.Orchard)]
    [InlineData(Opening.Midgame)]
    public void EditableExamplesStartSupplied(Opening opening)
    {
        var run = Restore(Start(opening));
        Assert.Equal(0, new CityReadout(run).Food.Summary.Unsatisfied, 6);
        Assert.DoesNotContain(DeploymentPreview.Inspect(run), w => w.Risk is DeploymentRisk.Blocked or DeploymentRisk.Sealed);
        Assert.True(GameplayCommands.Evaluate(run, new CommitCityCommand()).Legal);
        if (opening == Opening.Midgame) return;
        Assert.Contains(run.City.Kit!.Levels, l => l.Level == 3);
        Assert.All(run.City.Buildings.Skip(1), b => Assert.False(b.Locked));
        var item = run.City.Kit.Items[0];
        Assert.Null(Execute(run, new AssignItem(item.Id, null)).City.Kit!.Items[0].Site);
    }

    [Fact]
    public void RepeatableShopPinsPricesAndUniquePurchases()
    {
        var run = Start();
        var kit = run.City.Kit!;
        Assert.Equal(SnapshotJson.Write(kit), SnapshotJson.Write(Start().City.Kit));
        Assert.Equal(8, kit.Offers.Select(o => o!.Kind).Concat(kit.Gifts).Distinct().Count());
        Assert.All(kit.Gifts.Concat(kit.Offers.Take(4).Select(o => o!.Kind)), g =>
            Assert.Contains(run.City.Buildings, b => Equipment.FitsSite(Config, b.Kind, g)));
        var pin = new HoldOffer(1, kit.Offers[1]!.Kind);
        var rolled = Restore(Execute(run, pin, new RollOffers()));
        Assert.Equal(55, rolled.City.Gold);
        Assert.True(rolled.City.Kit!.Offers[1]!.Held);
        Assert.Equal(kit.Offers[1]!.Kind, rolled.City.Kit.Offers[1]!.Kind);
        Assert.Equal(kit.Gifts.ToArray(), rolled.City.Kit.Gifts.ToArray());
        var buy = new TakeItem(0, rolled.City.Kit.Offers[0]!.Kind);
        var free = new TakeItem(2, kit.Gifts[2], true);
        var claimed = Restore(Execute(rolled, buy, free));
        Assert.Equal(55 - Equipment.Spec(buy.Expected).Price, claimed.City.Gold);
        Assert.False(GameplayCommands.Evaluate(claimed, buy).Legal);
        Assert.False(GameplayCommands.Evaluate(claimed, free).Legal);
        Assert.Equal(new[] { 1, 2 }, claimed.City.Kit!.Items.Select(i => i.Id));
        Assert.All(claimed.City.Kit.Items, i => Assert.Null(i.Site));
        Assert.Equal(rolled.City.Kit.Offers[1], claimed.City.Kit.Deal(Config, claimed.City, 2).Offers[1]);
        var broke = claimed with { City = claimed.City with { Gold = 0 } };
        Assert.False(GameplayCommands.Evaluate(broke, new RollOffers()).Legal);
        Assert.False(GameplayCommands.Evaluate(broke, new LevelSite("barracks-3")).Legal);
    }

    [Fact]
    public void LevelsSwapCompatibilityDuplicateRuleAndSale()
    {
        var run = Start(Opening.Twins);
        var original = run.City.Gold;
        run = Execute(run, new AssignItem(1, "barracks-5", 1));
        Assert.Equal(5, run.City.Kit!.At("barracks-4", 0)!.Id);
        Assert.Equal(1, run.City.Kit.At("barracks-5", 1)!.Id);
        Assert.Equal(original, run.City.Gold);
        Assert.False(GameplayCommands.Evaluate(run, new LevelSite("barracks-4")).Legal);
        Assert.False(GameplayCommands.Evaluate(run, new AssignItem(5, "farm-2")).Legal);
        Assert.False(GameplayCommands.Evaluate(run, new AssignItem(5, "barracks-4", 3)).Legal);
        run = Restore(Execute(run, new UpgradeBuildingCommand("barracks-4", "guardhouse"),
            new MoveBuildingCommand("barracks-4", 16, 14, 0)));
        Assert.Equal(5, run.City.Kit!.At("barracks-4", 0)!.Id);
        var sold = Restore(Execute(run, new SellBuildingCommand("barracks-4")));
        Assert.Equal(3, sold.City.Kit!.Items.Count(i => i.Site == null));
        Assert.Equal(1, sold.City.Kit.Level("barracks-4"));
        var pair = Give(Start(), "barracks-3", Gear.Axe);
        var duplicate = pair.City.Kit! with { Items = [new(1, Gear.Axe, "barracks-3"), new(2, Gear.Axe)] };
        pair = Execute(pair with { City = pair.City with { Kit = duplicate } }, new LevelSite("barracks-3"));
        Assert.False(GameplayCommands.Evaluate(pair, new AssignItem(2, "barracks-3", 1)).Legal);
        var invalid = pair.City.Kit! with { Items = [new(1, Gear.Blade, "farm-2")] };
        Assert.Throws<SnapshotValidationException>(() => Restore(pair with { City = pair.City with { Kit = invalid } }));
    }

    [Fact]
    public void NeverChargeForSlotsThatCannotBeFilledWithDistinctItems()
    {
        var run = Start(Opening.Twins);
        Assert.Equal(1, Equipment.SlotLimit(Config, "temple"));
        Assert.Equal(2, Equipment.SlotLimit(Config, "smithy"));
        Assert.Equal(3, Equipment.SlotLimit(Config, "farm"));
        Assert.False(GameplayCommands.Evaluate(run, new LevelSite("temple-3")).Legal);
        var upgraded = Execute(run, new LevelSite("smithy-6"));
        Assert.Equal(run.City.Gold - 12, upgraded.City.Gold);
        Assert.False(GameplayCommands.Evaluate(upgraded, new LevelSite("smithy-6")).Legal);
    }

    [Fact]
    public void SpecializingMountedArchersStowsMeleeEquipment()
    {
        var run = Execute(Start(Opening.Empty), new PlaceBuildingCommand("stables", 16, 14));
        run = Give(run, "stables-2", Gear.Axe, Gear.Lance);
        run = Restore(Execute(run, new UpgradeBuildingCommand("stables-2", "mountedArchers")));
        Assert.Null(run.City.Kit!.Items[0].Site);
        Assert.Equal(2, run.City.Kit.At("stables-2", 1)!.Id);
        Assert.Equal(2, run.City.Kit.Level("stables-2"));
    }

    [Fact]
    public void EveryCatalogueEntryCanBeAcquiredEquippedAndPersistedOnAnEligibleSite()
    {
        Assert.Equal(Enum.GetValues<Gear>(), Equipment.All.Select(item => item.Kind));
        Assert.Equal(Enum.GetValues<Gear>().Take(35), Equipment.Catalogue.Select(item => item.Kind));
        Assert.Equal(35, Equipment.Catalogue.Length);
        var run = Start(Opening.Empty);
        foreach (var spec in Equipment.Catalogue)
        {
            var b = Config.Buildings.Values.First(b => b.Base == true && Equipment.FitsSite(Config, b.Id, spec.Kind));
            Assert.False(Equipment.FitsSite(Config, "keep", spec.Kind));
            var site = Execute(run, new PlaceBuildingCommand(b.Id, 16, 14));
            var kit = site.City.Kit! with { Offers = [new(spec.Kind), null, null, null, null], Gifts = [] };
            var actual = Restore(Execute(site with { City = site.City with { Kit = kit } },
                new TakeItem(0, spec.Kind), new AssignItem(1, site.City.Buildings[1].Id)));
            Assert.True(new CityReadout(actual).Support[site.City.Buildings[1].Id].Has(spec.Kind));
            Assert.Equal(102 - b.Cost - spec.Price, actual.City.Gold);
        }
    }

    private static RunState Terrain(RunState run, int x, int y, char code)
    {
        var map = run.City.Territory.Map!;
        var data = map.Terrain.ToCharArray();
        data[y * (map.Width + map.NeutralWidth) + x] = code;
        return run with { City = run.City with { Territory = run.City.Territory with { Map = map with { Terrain = new(data) } } } };
    }

    [Fact]
    public void SpatialStatsUseDistinctFamiliesAndLiveTerrain()
    {
        var run = Start();
        var isolated = Give(Execute(run, new MoveBuildingCommand("barracks-3", 17, 15, 0)),
            "barracks-3", Gear.Isolation, Gear.Forest, Gear.Rear);
        var view = new CityReadout(Terrain(isolated, 17, 14, '1'));
        Assert.Equal(36, view.Support["barracks-3"].Power);
        Assert.Equal(40, view.Support["barracks-3"].Armor);
        var neighbor = Execute(isolated, new PlaceBuildingCommand("wall", 16, 16));
        Assert.Equal(0, new CityReadout(neighbor).Support["barracks-3"].Power);

        var pair = Execute(run, new PlaceBuildingCommand("archery", 16, 17));
        pair = Give(pair, "barracks-3", Gear.District, Gear.Training);
        var stats = new CityReadout(pair).Support["barracks-3"];
        Assert.Equal(12, stats.Power);
        Assert.Equal(12, stats.Haste);
        Assert.Equal(1.12, stats.Rate, 5);
    }

    [Fact]
    public void SharedArmorIsOnePassAndFurnaceRespectsRange()
    {
        var run = Start(Opening.Twins);
        run = run with { City = run.City with { Kit = Loadout.Empty, Gold = 150 } };
        run = Give(run, "barracks-4", Gear.Armory, Gear.Plating);
        run = Give(run, "barracks-5", Gear.Armory, Gear.Plating);
        var stats = new CityReadout(run).Support;
        Assert.Equal(70, stats["barracks-4"].Armor);
        Assert.Equal(52, stats["barracks-5"].Armor);
        Assert.Equal(16, stats.Links.Single(l => l.Item == Gear.Armory && l.Target == "barracks-4").Armor);
        run = Give(run, "smithy-6", Gear.Reach, Gear.Furnace);
        var next = new CityReadout(run).Support;
        Assert.Equal(15, next["barracks-4"].Power);
        Assert.Equal(0, next["barracks-5"].Power); // distance four
        var smith = Execute(Start(), new PlaceBuildingCommand("smithy", 16, 18, 1));
        Assert.Equal(0, new CityReadout(smith).Support["barracks-3"].Armor);
        Assert.Equal(24, new CityReadout(Give(smith, "smithy-4", Gear.Reach)).Support["barracks-3"].Armor);
    }

    [Fact]
    public void FoodDemandAndDeliveryChangeTheAllocationGraph()
    {
        var run = Execute(Start(), new MoveBuildingCommand("farm-2", 12, 19, 0));
        Assert.Equal(0, new CityReadout(run).Food.Summary.Allocated);
        run = Give(run, "farm-2", Gear.Fertilizer, Gear.Granary, Gear.Tax);
        run = Give(run, "barracks-3", Gear.Rations);
        var view = new CityReadout(run);
        Assert.Equal(10.5, view.Food.Summary.Available);
        Assert.Equal(2, view.Food.Summary.Allocated);
        Assert.Equal(2, view.Food.Summary.Demand);
        Assert.Equal(3, view.Buildings["farm-2"].GoldPulse);
        Assert.Equal(7, view.Buildings["farm-2"].Producer!.Source.Range);
        var dry = Give(Start(), "farm-2", Gear.Irrigation, Gear.Bazaar);
        var wet = new CityReadout(Terrain(dry, 13, 16, '3'));
        Assert.Equal(11, wet.Food.Summary.Available);
        Assert.Equal(3, wet.Buildings["farm-2"].GoldPulse); // adjacent Keep and Barracks
        Assert.Equal(6, new CityReadout(dry).Food.Summary.Available);
    }

    [Theory]
    [InlineData("signal")]
    [InlineData("infirmary")]
    [InlineData("lookout")]
    [InlineData("toll")]
    [InlineData("quarry")]
    public void NewSupportSourcesHaveRealTargetsAndAreRemovedOnDestruction(string kind)
    {
        var run = Execute(Start(Opening.Empty), new PlaceBuildingCommand("farm", 14, 16),
            new PlaceBuildingCommand("archery", 16, 14), new PlaceBuildingCommand(kind, 16, 17));
        if (kind == "quarry") run = Terrain(run, 19, 18, '5');
        var battle = Fight(run);
        var site = battle.World.Buildings.Single(b => b.Side == Player && b.Spec.Id == kind);
        var troop = battle.World.Buildings.Single(b => b.Side == Player && b.Spec.Id == "archery");
        var farm = battle.World.Buildings.Single(b => b.Side == Player && b.Spec.Id == "farm");
        Assert.Equal(6, site.Cells.Length);
        switch (kind)
        {
            case "signal":
                Assert.Equal(1, troop.Bonus.Signals);
                int deployed = 0;
                while (battle.Time < 12.1 && battle.AdvanceTick())
                    deployed += battle.Current.Spawns.Count(s => s.Side == Player);
                Assert.Equal(3, troop.Waves);
                Assert.Equal(4, troop.Queue + deployed);
                break;
            case "infirmary": Assert.Equal(2, troop.Bonus.Regen); break;
            case "lookout": Assert.Equal(8, troop.Bonus.Apply(Config.Units["archer"]).AttackRange); break;
            case "toll": Assert.Equal(2, farm.GoldPulse); break;
            case "quarry": Assert.True(troop.Bonus.Armor >= 6); break;
        }
        site.Hp = 0;
        battle.AdvanceTick();
        Assert.Equal(Support.None, troop.Bonus);
        Assert.Equal(1, farm.GoldPulse);
    }

    [Fact]
    public void WaveModifiersAndSpawnSnapshotAgreeWithPlanning()
    {
        var run = Start(Opening.Twins);
        var view = new CityReadout(run);
        var battle = Fight(run);
        Assert.Equal(7.5, view.Buildings["barracks-4"].WaveSeconds);
        Assert.Equal(4.05, view.Buildings["barracks-5"].WaveSeconds, 6);
        while (battle.Time < 7.6) battle.AdvanceTick();
        var wave = battle.World.Buildings.Single(b => b.Id == "barracks-4" && b.Side == Player);
        Assert.Equal(6, wave.SpawnCount);
        Assert.Equal(1, wave.Waves);
        var small = battle.World.Units.First(u => u.OriginId == wave.Id);
        Assert.Equal(.65 * 55, small.Spec.Hp);
        Assert.Equal(.65 * 10, small.Spec.Damage);
        var elite = battle.World.Units.First(u => u.OriginId == "barracks-5");
        Assert.Equal(88, elite.Spec.Hp);
        Assert.Equal(14, elite.Spec.Damage);
        Assert.Equal(.8 * Config.Units["guard"].Speed, elite.Spec.Speed);
        Assert.Equal(32 / 132d, elite.Reduction, 6);
    }

    [Fact]
    public void BonusRecruitsDoNotEarnCyclesAndAlarmNeedsKeepDamage()
    {
        var battle = Fight(Give(Start(), "barracks-3", Gear.Rapid, Gear.Reserves, Gear.Alarm));
        var site = battle.World.Buildings.Single(b => b.Side == Player && b.Spec.Id == "barracks");
        Assert.Equal(2, site.Queue);
        Assert.Equal(3, battle.CycleSeconds(Player, site.Id));
        battle.World.Buildings.Single(b => b.Side == Player && b.Id == "keep-1").Hp--;
        Assert.Equal(1.5, battle.CycleSeconds(Player, site.Id));
        while (site.Waves < 3 && !battle.IsComplete) battle.AdvanceTick();
        Assert.Equal(3, site.Waves);
        Assert.Equal(1, site.Queue);
        Assert.Equal(5, battle.FieldCount(Player, site.Id));
        var hungry = Fight(Execute(Give(Start(), "barracks-3", Gear.Rapid), new SellBuildingCommand("farm-2")));
        Assert.All(hungry.World.Buildings, b => Assert.Equal(0, b.Queue));
    }

    [Fact]
    public void DeathOfParentTriggersLastStandOnceOnlyForSurvivingChildren()
    {
        var battle = Fight(Give(Start(), "barracks-3", Gear.Rapid, Gear.LastStand, Gear.Banner));
        battle.AdvanceTick();
        var u = battle.World.Units.First(f => f.Side == Player);
        u.Hp = 1;
        battle.World.Buildings.Single(b => b.Side == Player && b.Id == "barracks-3").Hp = 0;
        battle.AdvanceTick();
        Assert.True(u.LastStand);
        Assert.Equal(1 + .35 * 55, u.Hp);
        Assert.Equal(13.5, u.Damage, 6);
        Assert.False(battle.World.Units.First(f => f.Side == Enemy).LastStand);
        u.Poison = 2;
        u.Hp = 0;
        Assert.True(u.Revive());
        Assert.Equal(0, u.Poison);
        Assert.Equal(.35 * 55, u.Hp);
        Assert.False(u.Revive());
    }

    private static Fighter FighterAt(int x, int y, BattleSide side, string unit, params Gear[] items)
    {
        var kit = Support.None with { Items = items.Aggregate(0UL, (mask, gear) => mask | 1UL << (int)gear) };
        return new Fighter(100 * y + x, side, kit.Apply(Config.Units[unit]), [new(x, y)]) { Kit = kit };
    }

    [Fact]
    public void PoisonRefreshLanceChargeLowHealthHasteAndHealingCaps()
    {
        var world = Fight(Start()).World;
        var horse = FighterAt(1, 1, Player, "lightCav", Gear.Lance, Gear.Blade, Gear.Poison);
        var target = FighterAt(2, 1, Enemy, "ram", Gear.Shield);
        var guard = FighterAt(2, 2, Enemy, "guard", Gear.Axe);
        guard.Hp = guard.Spec.Hp / 2;
        Assert.Equal(1, guard.AttackSpeed);
        guard.Hp -= 1;
        Assert.Equal(1.65, guard.AttackSpeed);
        horse.Hp = 10;
        double first = world.StrikeUnit(horse, target);
        Assert.Equal(11 * 3 * 1.7, first, 6);
        Assert.Equal(10 + first * .3, horse.Hp, 6);
        target.Recover(2);
        Assert.Equal(182 - first - 4, target.Hp, 6);
        Assert.Equal(1, target.AttackSpeed);
        for (int n = 0; n < 4; n++) Assert.Equal(first / 3, world.StrikeUnit(horse, target), 6);
        Assert.Equal(1, target.AttackSpeed);
        Assert.Equal(3, target.Poison);
        double before = target.Hp;
        target.Recover(4);
        Assert.Equal(before - 18, target.Hp, 6);
        Assert.Equal(0, target.Poison);
        horse.Hp = 65;
        world.StrikeUnit(horse, target);
        Assert.Equal(66, horse.Hp);
        horse.Kit = horse.Kit with { Regen = 6 };
        horse.Hp = 32;
        horse.Recover(1);
        Assert.Equal(33, horse.Hp);
    }

    [Fact]
    public void PiercingAndBlastHitsCannotRecurseOrSpreadPoison()
    {
        var world = Fight(Start()).World;
        var bow = FighterAt(0, 0, Player, "archer", Gear.Explosive, Gear.Piercing, Gear.Poison);
        var victim = FighterAt(4, 0, Enemy, "guard", Gear.Shield);
        var behind = FighterAt(5, 0, Enemy, "guard");
        var flank = FighterAt(4, 1, Enemy, "guard");
        var far = FighterAt(6, 0, Enemy, "guard");
        world.Units.AddRange([bow, victim, behind, flank, far]);
        world.StrikeUnit(bow, victim);
        Assert.Equal(55 - 8 * .55, victim.Hp, 6);
        Assert.Equal(55 - 8 * 1.1, behind.Hp, 6);
        Assert.Equal(55 - 8 * .4, flank.Hp, 6);
        Assert.Equal(55, far.Hp);
        Assert.Equal(1, victim.Poison);
        Assert.Equal(0, behind.Poison);
        Assert.Equal(3, world.Attacks.Count);
    }

    [Fact]
    public void BreachSpeedVisionAndRepeaterHaveCosts()
    {
        var run = Give(Start(), "barracks-3", Gear.Hammer, Gear.Boots);
        var bonus = new CityReadout(run).Support["barracks-3"];
        var unit = bonus.Apply(Config.Units["guard"]);
        Assert.Equal(1.8, bonus.StructureHit);
        Assert.Equal(9, new CityReadout(run).Buildings["barracks-3"].Damage);
        Assert.Equal(49.5, unit.Hp);
        Assert.Equal(1.45 * Config.Units["guard"].Speed, unit.Speed);
        var orchard = new CityReadout(Start(Opening.Orchard)).Support["workshop-5"];
        Assert.Equal(1.75, orchard.StructureHit);
        Assert.Equal(.75 * 182, orchard.Apply(Config.Units["ram"]).Hp);
        var volley = new CityReadout(Start(Opening.Volley)).Support["archery-3"].Apply(Config.Units["archer"]);
        Assert.Equal(11, volley.AttackRange);
        Assert.Equal(16, volley.AcquisitionRange);
        Assert.Equal(1.44, volley.Interval, 6);

        var defense = Give(Execute(Start(), new PlaceBuildingCommand("tower", 16, 17)), "tower-4", Gear.Turret);
        Assert.Equal(9.8, new CityReadout(defense).Buildings["tower-4"].Damage, 6);
        var battle = Fight(defense);
        Assert.Equal(.6, battle.CycleSeconds(Player, "tower-4"), 6);
        var ram = FighterAt(19, 17, Enemy, "ram", Gear.Shield);
        battle.World.Units.Add(ram);
        var tower = battle.World.Buildings.Single(b => b.Side == Player && b.Spec.Id == "tower");
        battle.World.FireTower(tower, 0, .85, true);
        Assert.Equal(182 - 9.8 * 1.8 * .55, ram.Hp, 6);
    }

    [Theory]
    [InlineData(Rival.Vanguard, "guardhouse")]
    [InlineData(Rival.Legion, "heavyCavalry")]
    [InlineData(Rival.Guild, "treasury")]
    [InlineData(Rival.Citadel, "crossbowmen")]
    [InlineData(Rival.Siege, "batteringRam")]
    public void OpponentsExpandLegallyWithDeterministicEquipment(Rival strategy, string site)
    {
        var match = new ClashMatch(42, strategy, Difficulty.Standard, Opening.Quick);
        var opponent = new ClashOpponent(match);
        opponent.Build(Config, Prepared, 2);
        var city = opponent.Build(Config, Prepared, 7);
        Assert.True(city.City.Gold >= 0);
        Assert.Contains(city.City.Buildings, b => b.Kind == site);
        Assert.True(city.City.Territory.Map!.Acquired > 0);
        Assert.Contains(city.City.Kit!.Items, i => i.Site != null);
        Assert.True(GameplayCommands.Evaluate(city, new CommitCityCommand()).Legal);
        var rebuilt = new ClashOpponent(match).Build(Config, Prepared, 7);
        Assert.Equal(SnapshotJson.Write(rebuilt.City), SnapshotJson.Write(city.City));
    }

    [Fact]
    public void OfferAndBothArmiesSurviveSaveReplayAndSettlement()
    {
        var run = Start(Opening.Volley);
        var pin = new HoldOffer(1, run.City.Kit!.Offers[1]!.Kind);
        run = Execute(run, pin, new CommitCityCommand(ClashMatch.FromRun(run).Opponent()), new BeginBattleCommand());
        Assert.False(GameplayCommands.Evaluate(run, new AssignItem(1, null)).Legal);
        var combat = run.Commitment!.Combat;
        for (int tick = 0; tick < 330; tick++) combat.AdvanceTick();
        var replay = Restore(run);
        Assert.NotEmpty(replay.Commitment!.Prepared.Cities[1].Kit!.Items);
        Assert.Equal(SnapshotJson.Write(combat.Current), SnapshotJson.Write(replay.Commitment.Combat.Current));
        var result = combat.RunToCompletion();
        Assert.Equal(SnapshotJson.Write(result), SnapshotJson.Write(replay.Commitment.Combat.RunToCompletion()));
        var settled = Restore(Execute(run, new ApplyBattleResultCommand(run.Commitment.Id, result)));
        var next = Restore(Execute(settled, new BeginBuildPhaseCommand()));
        Assert.Equal(2, next.City.Kit!.Round);
        Assert.Equal(3, next.City.Kit.Gifts.Length);
        Assert.Equal(new Offer(pin.Expected, true), next.City.Kit.Offers[1]);
        Assert.Equal(run.City.Kit!.Items.ToArray(), next.City.Kit.Items.ToArray());
        Assert.Equal(5, Config.WinsToEnd);
        Assert.Equal(5, Config.LossesToEnd);
    }
}
