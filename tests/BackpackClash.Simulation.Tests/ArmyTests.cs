using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Territory;
using Xunit;
using static BackpackClash.Simulation.Sides.BattleSide;
using static BackpackClash.Simulation.Tests.FoodIntegrationTests;

namespace BackpackClash.Simulation.Tests;

public class ArmyTests
{
    private static readonly GameConfigRoot Config = ArmyCatalogue.Load(G07TestSupport.RepoRoot);
    private static readonly PreparedProceduralTerritory Prepared =
        ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)Config.Territory!).Details, Config.Buildings);
    private static Army ArmyOf(Commander commander) => new(Armies.Leader(commander).Race, commander);
    private static RunState Start(Commander commander, Opening opening = Opening.Empty, uint seed = 42) =>
        new ClashMatch(seed, Rival.Vanguard, Difficulty.Standard, opening, ArmyOf(commander), Army.Resolve(seed)).Start(Config, Prepared);
    private static RunState Restore(RunState run) => RunReconstruction.Restore(
        RunSaveJson.Read(RunSaveJson.Write(RunSave.Capture(run))), Config, Prepared);

    private static RunState Item(RunState run, Gear gear, string id, int slot = 0)
    {
        var kit = run.City.Kit!;
        var item = new Item(kit.Items.Length + 1, gear);
        return Execute(run with { City = run.City with { Kit = kit with { Items = kit.Items.Add(item) } } },
            new AssignItem(item.Id, id, slot));
    }
    private static RunState Flat(RunState run, params (int x, int y, char code)[] changes)
    {
        var map = run.City.Territory.Map!;
        var cells = new string('0', map.Terrain.Length).ToCharArray();
        foreach (var (x,y,code) in changes) cells[x + y * (map.Width + map.NeutralWidth)] = code;
        return run with { City = run.City with { Territory = run.City.Territory with { Map = map with { Terrain = new(cells) } } } };
    }

    [Theory]
    [InlineData(17)]
    [InlineData(42)]
    [InlineData(91)]
    public void EveryOpeningIsSuppliedLegalAndRestorable(uint seed)
    {
        var terrain = Start(Commander.Marshal, seed: seed).City.Territory.Map;
        foreach (var leader in Armies.Leaders)
        foreach (var opening in Enum.GetValues<Opening>())
        {
            var run = Restore(Start(leader.Id, opening, seed));
            Assert.Equal(leader.Id, ClashMatch.FromRun(run).Player!.Commander);
            Assert.Equal(Army.Resolve(seed), ClashMatch.FromRun(run).Enemy);
            Assert.Equal(terrain, run.City.Territory.Map);
            Assert.DoesNotContain(DeploymentPreview.Inspect(run), w => w.Risk is DeploymentRisk.Blocked or DeploymentRisk.Sealed);
            Assert.True(run.City.Gold >= 0);
            var view = new CityReadout(run);
            Assert.True(view.Food.Summary.Unsatisfied < .001, $"{leader.Id} {opening}");
            Assert.Equal(opening != Opening.Empty, view.Food.Summary.Demand > 0);
            if (opening == Opening.Quick)
                Assert.Equal(0, new CityReadout(Flat(run)).Food.Summary.Unsatisfied);
        }
    }

    [Fact]
    public void SeededRivalsRespectFixedChoicesAndLeaveTheMapAlone()
    {
        foreach (var seed in new uint[] { 17, 42, 91 })
        {
            var random = Army.Resolve(seed);
            var expected = new ClashMatch(seed, Rival.Guild, Difficulty.Standard, Opening.Quick,
                ArmyOf(Commander.Marshal)).Start(Config, Prepared);
            Assert.Equal(random, ClashMatch.FromRun(Restore(expected)).Enemy);
            foreach (var race in Enum.GetValues<Race>())
            {
                var rival = Army.Resolve(seed, race);
                Assert.Equal(race, Armies.Leader(rival.Commander).Race);
                Assert.Equal(rival, Army.Resolve(seed, race));
                var fixedGame = new ClashMatch(seed, Rival.Guild, Difficulty.Standard, Opening.Quick,
                    ArmyOf(Commander.Marshal), rival).Start(Config, Prepared);
                Assert.Equal(expected.City.Territory.Map, fixedGame.City.Territory.Map);
                Assert.Equal(expected.City.Kit!.Gifts.ToArray(), fixedGame.City.Kit!.Gifts.ToArray());
            }
        }
    }

    [Fact]
    public void InvalidSelectionsAndStaleSnapshotsAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => Army.Resolve(17, Race.Orks, Commander.Marshal));
        Assert.Throws<InvalidDataException>(() => new ClashMatch(42, Rival.Siege, Difficulty.Standard, Opening.Quick,
            new(Race.Humans, Commander.Engineer)).Start(Config, Prepared));
        var run = Start(Commander.Horde, Opening.Quick);
        Assert.Throws<InvalidDataException>(() => Restore(run with
            { City = run.City with { Kit = run.City.Kit! with { Army = ArmyOf(Commander.Merchant) } } }));
        var old = ClashRules.LoadBuildcraft(G07TestSupport.RepoRoot);
        var prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)old.Territory!).Details, old.Buildings);
        var a2 = new ClashMatch(42, Rival.Legion, Difficulty.Standard, Opening.Volley).Start(old, prepared);
        var save = RunSave.Capture(a2);
        Assert.Throws<IncompatibleSaveException>(() => RunReconstruction.Restore(save, Config, Prepared));
        Assert.Equal(RunSaveJson.Write(save), RunSaveJson.Write(RunSave.Capture(RunReconstruction.Restore(save, old, prepared))));
    }

    [Theory]
    [InlineData(Commander.Marshal)]
    [InlineData(Commander.Merchant)]
    [InlineData(Commander.Castellan)]
    [InlineData(Commander.Beastmaster)]
    [InlineData(Commander.Horde)]
    [InlineData(Commander.Warlord)]
    [InlineData(Commander.Forge)]
    [InlineData(Commander.Engineer)]
    [InlineData(Commander.Mountain)]
    public void RosterBranchCostsSlotsAndRefunds(Commander commander)
    {
        var run = Start(commander);
        run = run with { City = run.City with { Gold = 500 } };
        foreach (var kind in Config.BuildingKindOrder.Where(k => Config.Buildings[k].Base == true))
        {
            var place = new PlaceBuildingCommand(kind,16,14);
            if (!run.Shop.Kinds.Contains(kind))
            {
                Assert.False(GameplayCommands.Evaluate(run, place).Legal);
                continue;
            }
            var built = Execute(run, place);
            string id = built.City.Buildings[^1].Id;
            Assert.Equal(run.City.Gold - Armies.Price(Config, run.City, kind), built.City.Gold);
            Assert.Equal(500, Execute(built, new SellBuildingCommand(id)).City.Gold);
            Assert.False(GameplayCommands.Evaluate(built, new AdvanceSite(id)).Legal);
            Assert.False(GameplayCommands.Evaluate(built, new LevelSite(id)).Legal);
            Assert.False(GameplayCommands.Evaluate(built, new UpgradeBuildingCommand(id, "keep")).Legal);
            string foreign = kind == "barracks" ? "crossbowmen" : "guardhouse";
            Assert.False(GameplayCommands.Evaluate(built, new UpgradeBuildingCommand(id, foreign)).Legal);
            foreach (var o in BuildingUpgrade.UpgradeOptions(Config, kind))
            {
                var branch = new UpgradeBuildingCommand(id, o.Into);
                if (Armies.Exclusive(o.Into) is { } owner && owner.Id != commander)
                {
                    Assert.False(GameplayCommands.Evaluate(built, branch).Legal);
                    continue;
                }
                var chosen = Execute(built, branch);
                Assert.Equal(built.City.Gold - Armies.Options(Config,run.City,kind).Single(v => v.Into == o.Into).Cost,chosen.City.Gold);
                Assert.Equal(2, chosen.City.Kit!.Level(id));
                Assert.Equal(1, chosen.City.Kit.Slots(Config, chosen.City.Buildings[^1]));
                Assert.False(GameplayCommands.Evaluate(chosen, branch).Legal);
                var advanced = Restore(Execute(chosen, new AdvanceSite(id)));
                Assert.Equal(chosen.City.Gold - Armies.AdvanceCost(Config.Buildings[o.Into], commander), advanced.City.Gold);
                Assert.Equal(o.Into, advanced.City.Buildings[^1].Kind);
                Assert.Equal(2, advanced.City.Kit!.Slots(Config, advanced.City.Buildings[^1]));
                Assert.False(GameplayCommands.Evaluate(advanced,new AdvanceSite(id)).Legal);
                Assert.Equal(500, Execute(advanced, new SellBuildingCommand(id)).City.Gold);
                var locked = advanced with { City = advanced.City with { Buildings = PlacementRuntime.LockAllBuildings(advanced.City.Buildings) } };
                Assert.Equal(advanced.City.Gold + Math.Floor((500-advanced.City.Gold)*.6), Execute(locked, new SellBuildingCommand(id)).City.Gold);
            }
        }
    }

    [Fact]
    public void SettlementBonusesHaveOneHouseLimitAndDisappearWithIt()
    {
        var city = Execute(Start(Commander.Merchant),new PlaceBuildingCommand("house",16,14),
            new PlaceBuildingCommand("market",18,14),new PlaceBuildingCommand("farm",16,16),
            new PlaceBuildingCommand("barracks",18,16,1));
        var layout = new CityReadout(city);
        Assert.Equal(4, layout.Buildings["market-3"].GoldPulse);
        Assert.Equal(8, layout.Buildings["farm-4"].Producer!.Source.Effective);
        Assert.Equal(10, layout.Support["barracks-5"].Haste);
        var more = Execute(city, new PlaceBuildingCommand("house",18,12));
        Assert.Equal(4, new CityReadout(more).Buildings["market-3"].GoldPulse);
        var combat = Execute(city,new CommitCityCommand(),new BeginBattleCommand()).Commitment!.Combat;
        combat.World.Buildings.Single(b => b.Side == Player && b.Id == "house-2").Hp = 0;
        combat.AdvanceTick();
        Assert.Equal(0,combat.SupportFor(Player)!["barracks-5"].Haste);
        Assert.Equal(6,combat.Food(Player).Summary.Available - 2);
    }

    [Fact]
    public void HunterSharesOnlyEmptyOwnedLandAndReactsToClearing()
    {
        var city = Execute(Flat(Start(Commander.Horde),(14,16,'1')), new PlaceBuildingCommand("hunter",16,16));
        double Food(RunState r) => new CityReadout(r).Food.Summary.Available;
        var cleared = Execute(city,new GameplayClearTerrainCommand(14,16));
        Assert.True(Food(cleared) < Food(city));
        var crowded = Execute(cleared, new PlaceBuildingCommand("hut", 18,16,1));
        Assert.True(Food(crowded) < Food(cleared));
        var shared = Execute(city,new PlaceBuildingCommand("hunter",16,18));
        Assert.True(Food(shared) < 2 * Food(city));
        Assert.InRange(Food(shared),10,22);
        var free = Execute(crowded, new SellBuildingCommand("hut-3"));
        Assert.Equal(Food(cleared),Food(free));
    }

    [Fact]
    public void RockIsAnOwnedMineExceptionAndIndustryDoesNotRecurse()
    {
        var run = Flat(Start(Commander.Forge),(19,12,'2'),(20,12,'5'));
        Assert.False(GameplayCommands.Evaluate(run,new PlaceBuildingCommand("mushroom",19,12)).Legal);
        Assert.False(GameplayCommands.Evaluate(Flat(run,(19,12,'3')),new PlaceBuildingCommand("mine",19,12)).Legal);
        var city = Execute(run,new PlaceBuildingCommand("mine",19,12),new PlaceBuildingCommand("forge",16,12,1),
            new PlaceBuildingCommand("hall",16,14),new PlaceBuildingCommand("mushroom",14,16));
        var layout = new CityReadout(city);
        Assert.Equal(2,layout.Buildings["mine-2"].GoldPulse);
        Assert.Equal(37,layout.Support["hall-4"].Armor);
        Assert.Equal(12,layout.Support["hall-4"].Haste);
        Assert.True(GameplayCommands.Evaluate(city, new CommitCityCommand()).Legal);
        Assert.Equal(layout.Support["hall-4"], new CityReadout(city).Support["hall-4"]);
        var without = Execute(city,new SellBuildingCommand("mine-2"));
        Assert.Equal(27,new CityReadout(without).Support["hall-4"].Armor);
    }

    [Fact]
    public void AllItemsHaveLegalHomesAndTheMarketCanSuggestPivots()
    {
        Assert.Equal(43, Equipment.All.Length);
        foreach (var leader in Armies.Leaders)
        {
            var run = Start(leader.Id, Opening.Quick);
            bool HasHome(Gear g) => Config.BuildingKindOrder.Any(k => Armies.Allows(ArmyOf(leader.Id), Config, k) && Equipment.FitsSite(Config,k,g));
            var held = new HoldOffer(0,run.City.Kit!.Offers[0]!.Kind);
            var next = Execute(run,held,new RollOffers());
            Assert.Equal(SnapshotJson.Write(next.City.Kit),SnapshotJson.Write(Execute(Restore(run),held,new RollOffers()).City.Kit));
            Assert.True(next.City.Kit!.Offers[0]!.Held);
            Assert.All(next.City.Kit.Offers.OfType<Offer>(), o => Assert.True(HasHome(o.Kind)));
            Assert.All(next.City.Kit.Gifts,g => Assert.True(HasHome(g)));
            Assert.Contains(Equipment.All, item => item.Fits == Fits.Military && HasHome(item.Kind));
            Assert.Equal(leader.Race != Race.Dwarves, HasHome(Gear.Lance));
        }
    }

    [Fact]
    public void AdditionalEquipmentChangesProductionAndCombat()
    {
        var run = Execute(Start(Commander.Marshal),new PlaceBuildingCommand("farm",14,16),new PlaceBuildingCommand("stables",16,16),
            new PlaceBuildingCommand("house",16,14),new PlaceBuildingCommand("tower",18,14));
        var site = "stables-3";
        Support GearOn(Gear gear,string id = "stables-3") => new CityReadout(Item(run,gear,id)).Support[site];
        var original = new CityReadout(run).Support[site];
        Assert.Equal(original.Haste+10,GearOn(Gear.Office).Haste);
        Assert.Equal(1,GearOn(Gear.Kitchen,"farm-2").Relief);
        Assert.Equal(10,GearOn(Gear.Architects).Armor);
        var overtime = new CityReadout(Item(run,Gear.Overtime,"farm-2")).Buildings["farm-2"];
        Assert.Equal(65,overtime.Bonus.Haste);
        Assert.Equal(5,overtime.Producer!.Source.Effective);
        Assert.Equal(12,GearOn(Gear.Spurs).Power);
        Assert.True(GearOn(Gear.Spurs).Apply(Config.Units["lightCav"]).Speed > Config.Units["lightCav"].Speed);
        var tower = new CityReadout(Item(run,Gear.Optics,"tower-5")).Support["tower-5"];
        Assert.Equal(4,tower.Reach);
        Assert.Equal(.85,tower.Rate);
        Assert.Equal(20,GearOn(Gear.Paths,"house-4").Speed);
        var frontier = FullMapRuntime.MapTiles(run.City.Territory.Map!).First(t => SectorLand.Frontier(run.City.Territory.Map!,SectorLand.Anchor(t.X,t.Y)) &&
            GameplayCommands.Evaluate(run,new GameplayBuyTileCommand(t.X,t.Y,0)).Legal);
        run = Execute(run,new GameplayBuyTileCommand(frontier.X,frontier.Y,0));
        Assert.Equal(4,GearOn(Gear.Frontier).Power);
    }

    [Fact]
    public void TransferBranchStowResaleAndReloadPreserveOneOwner()
    {
        var run = Execute(Start(Commander.Marshal),new PlaceBuildingCommand("stables",16,14),
            new PlaceBuildingCommand("barracks",16,16));
        run = run with { City = run.City with { Gold = 150 } };
        run = Item(Item(run,Gear.Axe,"barracks-3"),Gear.Plating,"stables-2");
        run = Execute(run,new AssignItem(1,"stables-2"));
        Assert.Equal("barracks-3",run.City.Kit!.Items[1].Site);
        run = Execute(run,new UpgradeBuildingCommand("stables-2","mountedArchers"));
        Assert.Null(run.City.Kit!.Items[0].Site);
        Assert.False(GameplayCommands.Evaluate(run,new AssignItem(2,"stables-2",1)).Legal);
        run = Execute(run,new AdvanceSite("stables-2"),new AssignItem(2,"stables-2"));
        run = Restore(Item(run,Gear.Lance,"stables-2",1));
        Assert.Equal(2,run.City.Kit!.On("stables-2").Count());
        var sold = Restore(Execute(run,new SellBuildingCommand("stables-2")));
        Assert.Equal(new[]{1,2,3},sold.City.Kit!.Items.Select(i => i.Id));
        Assert.All(sold.City.Kit.Items,i => Assert.Null(i.Site));
    }

    [Fact]
    public void CommanderPerksAndTradeoffsReachTheSimulation()
    {
        RunState Demo(Commander c) => Start(c,Opening.Midgame);
        BuildingOutput Main(Commander c) => new CityReadout(Demo(c)).Buildings.Values.First(b => b.Consumer != null);
        int Branch(Commander c) => (int)Armies.Options(Config,Demo(c).City,"barracks")[0].Cost;
        Assert.Equal(19,Main(Commander.Marshal).Bonus.Haste);
        Assert.Equal(Branch(Commander.Castellan)+5,Branch(Commander.Marshal));
        Assert.Equal(34,Armies.Price(Config,Demo(Commander.Merchant).City,"barracks"));
        Assert.Equal(10,Armies.Options(Config,Demo(Commander.Merchant).City,"market")[0].Cost);
        Assert.Equal(46,Armies.Price(Config,Demo(Commander.Castellan).City,"stables"));
        var cast = Execute(Demo(Commander.Castellan),new PlaceBuildingCommand("wall",19,14));
        Assert.Equal(297,Armies.EffectiveBuilding(Config,cast.City,cast.City.Buildings[^1]).Hp);
        Assert.Equal(14,new CityReadout(cast).Support["barracks-3"].Armor);
        var beast = Main(Commander.Beastmaster).Bonus;
        Assert.Equal(1.2,beast.Movement);
        Assert.Equal(.84,beast.Recruitment);
        Assert.Equal(1.12,beast.Impact);
        Assert.True(beast.Haste >= 16);
        Assert.Equal(.85,Main(Commander.Warlord).Bonus.Recruitment);
        Assert.Equal(10,Main(Commander.Warlord).Bonus.Armor);
        Assert.Equal(29,Armies.Price(Config,Demo(Commander.Warlord).City,"hut"));
        Assert.Equal(1.3,Main(Commander.Horde).Bonus.Recruitment);
        Assert.Equal(.84,Main(Commander.Horde).Bonus.Vitality);
        Assert.Equal(18,Armies.Price(Config,Demo(Commander.Horde).City,"hut"));
        Assert.Equal(39,Armies.Price(Config,Demo(Commander.Forge).City,"hall"));
        Assert.Equal(20,Armies.AdvanceCost(Config.Buildings["axes"],Commander.Forge));
        Assert.Equal(37,Main(Commander.Forge).Bonus.Armor);
        Assert.Equal(1.2,Main(Commander.Engineer).Bonus.Recruitment);
        Assert.Equal(.8,new CityReadout(Demo(Commander.Engineer)).Support["hall-4"].Recruitment);
        Assert.Equal(37,Main(Commander.Engineer).Bonus.Haste);
        Assert.Equal(.9,Main(Commander.Mountain).Bonus.Recruitment);
        Assert.True(new CityReadout(Demo(Commander.Mountain)).Buildings["mine-6"].GoldPulse >
            new CityReadout(Demo(Commander.Forge)).Buildings["mine-6"].GoldPulse);
    }

    [Fact]
    public void EveryTroopSpawnsMovesAndStrikesAnAppropriateTarget()
    {
        var seen = new HashSet<string>();
        foreach (var leader in Armies.Leaders)
        {
            var run = Start(leader.Id);
            run = run with { City = run.City with { Gold = 500 } };
            foreach (var kind in run.Shop.Kinds.Where(k => Config.Buildings[k].IsMilitary))
            {
                var city = Execute(run, new PlaceBuildingCommand(run.Shop.Kinds[0],14,16), new PlaceBuildingCommand(kind,16,14));
                foreach (var role in Armies.Options(Config,run.City,kind).Select(o => o.Into).Prepend(kind))
                {
                    if (!seen.Add(role)) continue;
                    var deployed = role == kind ? city : Execute(city,new UpgradeBuildingCommand(kind+"-3",role),new AdvanceSite(kind+"-3"));
                    // Building-only rams cannot strike an opposing column of rams.
                    // Give them a static city. Duelists have to fight through their own mirror.
                    var unit = Config.Units[Config.Buildings[role].Spawns!];
                    var opponent = unit.TargetsUnits ? deployed.City : run.City;
                    var field = Assert.IsType<BattlePreparationResult.Ok>(BattlePreparation.PrepareBattle(
                        deployed.City, opponent, Config, Prepared, run.Seed));
                    var combat = new BattleSession(field.Context);
                    bool moved = false, hit = false;
                    while (combat.Time < 80 && !hit && combat.AdvanceTick())
                    {
                        moved |= combat.World.Units.Any(u => u.Side == Player && u.Moved);
                        hit |= combat.World.Attacks.Any(a => a.Side == Player && a.AttackerId != null && (unit.TargetsUnits || a.BuildingId != null));
                    }
                    Assert.True(hit && moved, role);
                    Assert.True(Config.Units[Config.Buildings[role].Spawns!].AttackBuildings);
                }
            }
        }
        Assert.Equal(Config.Buildings.Values.Count(b => b.IsMilitary),seen.Count);
    }

    [Fact]
    public void EveryTowerRespectsSidesAndUsesPreviewedDamage()
    {
        var seen = new HashSet<string>();
        foreach (var leader in Armies.Leaders)
        {
            var run = Flat(Start(leader.Id));
            run = run with { City = run.City with { Gold = 500 } };
            foreach (var kind in run.Shop.Kinds.Where(k => Config.Buildings[k].IsTower))
            {
                var city = Execute(run, new PlaceBuildingCommand(kind,16,14));
                var id = city.City.Buildings[^1].Id;
                foreach (var role in Armies.Options(Config,run.City,kind).Select(o => o.Into).Prepend(kind))
                {
                    if (!seen.Add(role)) continue;
                    var deployed = role == kind ? city : Execute(city,new UpgradeBuildingCommand(id,role),new AdvanceSite(id));
                    var view = new CityReadout(deployed).Buildings[id];
                    var world = Execute(deployed,new CommitCityCommand(),new BeginBattleCommand()).Commitment!.Combat.World;
                    var tower = world.Buildings.Single(b => b.Side == Player && b.Id == id);
                    var friend = new Fighter(1, Player, Config.Units["guard"], [new(18,14)]);
                    var target = new Fighter(2, Enemy, Config.Units["guard"], [new(19,14)]);
                    world.Units.AddRange([friend, target]);
                    world.FireTower(tower,0,.85,true);
                    Assert.Equal(friend.Spec.Hp,friend.Hp);
                    Assert.Equal(target.Spec.Hp - view.Damage,target.Hp,6);
                    Assert.True(view.Damage > 0,role);
                }
            }
        }
        Assert.Equal(Config.Buildings.Values.Count(b => b.IsTower),seen.Count);
    }

    [Fact]
    public void ExplicitMirrorAndLargeBatchesSurviveRestore()
    {
        var run = Start(Commander.Horde, Opening.Twins);
        run = Execute(run, new UpgradeBuildingCommand("hut-3","warband"), new AdvanceSite("hut-3"));
        run = Item(run, Gear.Drums, "hut-3", 1);
        Assert.Equal(18, new CityReadout(run).Support["hut-3"].Wave);
        var mirror = Restore(Execute(run, new CommitCityCommand(new MirrorOpponentProvider()), new BeginBattleCommand()));
        var combat = mirror.Commitment!.Combat;
        var result = combat.RunToCompletion();
        Assert.True(result.PlayerSpawned >= 18 && result.EnemySpawned >= 18);
        Assert.InRange(combat.PeakLivingUnits, 2, result.PlayerSpawned + result.EnemySpawned);
    }

    [Fact]
    public void CountersAndSiegeUseDeployedUnits()
    {
        var world = Execute(Start(Commander.Engineer, Opening.Quick),new CommitCityCommand(),new BeginBattleCommand()).Commitment!.Combat.World;
        Fighter Attacker(string kind) => new(1, Player,Config.Units[kind],[new(1,1)]);
        Fighter Victim(string kind) => new(2, Enemy,Config.Units[kind],[new(2,1)]);
        Assert.Equal(24,world.StrikeUnit(Attacker("hooks"),Victim("ironBoar")));
        Assert.Equal(33,world.StrikeUnit(Attacker("hammerer"),Victim("ironOrk")),6);
        Assert.Equal(20,world.StrikeUnit(Attacker("hammerer"),Victim("hut")));
        Assert.Equal(88,Support.None.BuildingDamage(Config.Units["siegeGun"]));
    }

    [Fact]
    public void PreparationReloadAndReplayMatchUninterruptedPlay()
    {
        var run = Start(Commander.Horde, Opening.Twins);
        run = Execute(run,new UpgradeBuildingCommand("hut-3","warband"),new AdvanceSite("hut-3"),
            new HoldOffer(1,run.City.Kit!.Offers[1]!.Kind),new RollOffers());
        RunState Fight(RunState r) => Execute(r,new CommitCityCommand(ClashMatch.FromRun(r).Opponent()),new BeginBattleCommand());
        var loaded = Fight(Restore(run));
        var combat = loaded.Commitment!.Combat;
        for (int i=0;i<100;i++) combat.AdvanceTick();
        var replay = Restore(loaded);
        var result = combat.RunToCompletion();
        Assert.Equal(SnapshotJson.Write(result),SnapshotJson.Write(Fight(run).Commitment!.Combat.RunToCompletion()));
        Assert.Equal(SnapshotJson.Write(result),SnapshotJson.Write(replay.Commitment!.Combat.RunToCompletion()));
        var settled = Restore(Execute(loaded,new ApplyBattleResultCommand(loaded.Commitment.Id,result)));
        var next = Restore(Execute(settled,new BeginBuildPhaseCommand()));
        Assert.Equal(run.Shop.Kinds.ToArray(),next.Shop.Kinds.ToArray());
        Assert.False(GameplayCommands.Evaluate(next,new PlaceBuildingCommand("farm",14,18)).Legal);
        Assert.Equal(run.City.Kit!.Items.ToArray(),next.City.Kit!.Items.ToArray());
    }

    [Fact]
    public void CrowdedMerchantStillInvestsAfterLosingTheFirstFourBattles()
    {
        // This seed previously left the planner with 132g and no purchases on turn seven.
        var match = new ClashMatch(17,Rival.Vanguard,Difficulty.Standard,Opening.Empty,
            ArmyOf(Commander.Merchant),ArmyOf(Commander.Beastmaster));
        var run = match.Start(Config, Prepared);
        var opponent = match.Opponent();
        while (run.Round < 7)
        {
            run = ArmyPlans.Spend(run,match.Rival,match.Difficulty);
            var fight = Execute(run,new CommitCityCommand(opponent),new BeginBattleCommand());
            var result = fight.Commitment!.Combat.RunToCompletion();
            run = Execute(fight,new ApplyBattleResultCommand(fight.Commitment.Id,result),new BeginBuildPhaseCommand());
        }
        var investment = ArmyPlans.Spend(run,match.Rival,match.Difficulty);
        Assert.True(investment.City.Gold < run.City.Gold);
        Assert.True(GameplayCommands.Evaluate(investment,new CommitCityCommand(opponent)).Legal);
        Assert.Contains(investment.City.Buildings,b => b.Kind == "guildHall");
    }

    [Fact]
    public void OpponentsCanRebuildWithoutRememberingPreviousRounds()
    {
        foreach (var leader in Armies.Leaders)
        {
            var match = new ClashMatch(17,Rival.Siege,Difficulty.Standard,Opening.Empty,ArmyOf(Commander.Marshal),ArmyOf(leader.Id));
            var rival = new ClashOpponent(match);
            var early = rival.Build(Config,Prepared,1);
            Assert.Equal(leader.Id,early.City.Kit!.Army!.Commander);
            var late = rival.Build(Config,Prepared,7);
            Assert.Equal(SnapshotJson.Write(late.City),SnapshotJson.Write(new ClashOpponent(match).Build(Config,Prepared,7).City));
            Assert.True(late.City.Gold >= 0);
            Assert.Contains(late.City.Kit!.Levels, x => x.Level == 3);
            Assert.Contains(late.City.Kit.Items,x => x.Site != null);
            Assert.True(GameplayCommands.Evaluate(late,new CommitCityCommand()).Legal);
        }
    }
}
