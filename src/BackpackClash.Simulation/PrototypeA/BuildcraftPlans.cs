using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.PrototypeA;

public static class BuildcraftPlans
{
    internal static RunState Start(ClashMatch match, RunState run)
    {
        var kit = Loadout.Empty;
        void Place(string kind, int x, int y, int rotation = 0, params Gear[] items)
        {
            run = ((CommandResult.Success)GameplayCommands.Execute(run,
                new PlaceBuildingCommand(kind, SectorLand.Home + x, SectorLand.Home + y, rotation))).Run;
            string site = run.City.Buildings[^1].Id;
            if (items.Length > 1) kit = kit with { Levels = kit.Levels.Add(new(site, items.Length)) };
            for (int i = 0; i < items.Length; i++)
                kit = kit with { Items = kit.Items.Add(new(kit.Items.Length + 1, items[i], site, i)) };
        }

        if (match.Opening is not (Opening.Quick or Opening.Empty))
            run = run with { City = run.City with { Gold = 172 }, FreeLandUnlocks = 2 };
        switch (match.Opening)
        {
            case Opening.Empty: break;
            case Opening.Twins:
                Place("farm", 2, 4);
                Place("temple", 0, 4);
                Place("barracks", 4, 2, 0, Gear.Conscription, Gear.Drums, Gear.Poison);
                Place("barracks", 4, 5, 0, Gear.Elite, Gear.Plating, Gear.Blade);
                Place("smithy", 4, 0, 1);
                break;
            case Opening.Volley:
                Place("farm", 2, 4);
                Place("archery", 4, 2, 0, Gear.Explosive, Gear.Piercing, Gear.Scope);
                Place("barracks", 4, 5, 0, Gear.Shield, Gear.Rations);
                Place("lookout", 4, 0, 1, Gear.Reach);
                break;
            case Opening.Orchard:
                Place("farm", 0, 7, 0, Gear.Fertilizer, Gear.Granary, Gear.Tax);
                Place("toll", 0, 4);
                Place("market", 2, 4, 0, Gear.Bazaar);
                Place("workshop", 4, 2, 0, Gear.Powder, Gear.Rations);
                Place("stables", 4, 5, 0, Gear.Lance, Gear.Rapid);
                break;
            default:
                Place("farm", 2, 4);
                Place("barracks", 4, 2);
                if (match.Opening == Opening.Midgame)
                {
                    Place("smithy", 4, 0, 1);
                    Place("smithy", 5, 5);
                    Place("temple", 0, 4);
                    run = CityPlan.Extend(run, "archery", 2, 7);
                }
                break;
        }
        return run with { City = run.City with { Kit = kit.Deal(run.Config, run.City, 1) } };
    }

    // Reconstruct a ghost without consulting the player's city, outcomes or inventory.
    // Income is projected for 54 seconds with intact sites, no loot and no loss grant.
    internal static RunState Opponent(ClashMatch match, GameConfigRoot config, PreparedProceduralTerritory prepared, int round, RunState? prior)
    {
        int stages = round + (match.Opening is Opening.Quick or Opening.Empty ? 0 : 2);
        if (prior?.Round > stages || !ReferenceEquals(prior?.Config, config) || !ReferenceEquals(prior.Prepared, prepared))
            prior = null;
        var run = prior ?? (match with { Opening = Opening.Empty, Player = match.Enemy ?? (config.IsArmies ? Army.Resolve(match.Seed) : null), Enemy = match.Player }).Start(config, prepared);
        for (int stage = (prior?.Round ?? 0) + 1; stage <= stages; stage++)
        {
            if (stage > 1)
            {
                var income = new CityReadout(run).Buildings.Values.Where(b => b.GoldPulse > 0)
                    .Sum(b => Math.Floor(54 / b.WaveSeconds) * b.GoldPulse);
                run = run with
                {
                    Round = stage, FreeLandUnlocks = SectorLand.Reward(run, false),
                    City = run.City with
                    {
                        Gold = GoldBalance.Add(run.City.Gold, config.Stipend + income),
                        Kit = run.City.Kit!.Deal(config, run.City, stage),
                        Buildings = PlacementRuntime.LockAllBuildings(run.City.Buildings)
                    }
                };
            }
            run = Spend(run, match.Rival, match.Difficulty);
        }
        return run;
    }

    private sealed record Plan(string Main, string Special, string Second, string Support, params Gear[] Preferred);
    private static Plan Formation(Rival rival) => rival switch
    {
        Rival.Citadel => new("archery", "crossbowmen", "barracks", "lookout",
            Gear.Explosive, Gear.Piercing, Gear.Poison, Gear.Scope, Gear.Shield),
        Rival.Legion => new("stables", "heavyCavalry", "barracks", "smithy",
            Gear.Elite, Gear.Plating, Gear.Blade, Gear.Lance, Gear.Axe, Gear.Armory),
        Rival.Guild => new("barracks", "pikemenCamp", "archery", "toll",
            Gear.Bazaar, Gear.Tax, Gear.Rations, Gear.Training, Gear.Rear),
        Rival.Siege => new("workshop", "batteringRam", "barracks", "infirmary",
            Gear.Powder, Gear.Boots, Gear.Plating, Gear.Rapid, Gear.Banner),
        _ => new("barracks", "guardhouse", "barracks", "signal",
            Gear.Conscription, Gear.Drums, Gear.Rapid, Gear.District, Gear.Reserves, Gear.Poison)
    };

    // Also used by the headless league to steer a normal, settling player run.
    public static RunState Spend(RunState run, Rival rival, Difficulty difficulty)
    {
        if (run.Config.IsArmies) return ArmyPlans.Spend(run, rival, difficulty);
        var plan = Formation(rival);
        var config = run.Config;
        int round = run.Round;
        Loadout Bag() => run.City.Kit!;
        string Family(PlacedBuilding b) => SupportMap.Family(config, b.Kind);
        int Count(string kind) => run.City.Buildings.Count(b => Family(b) == kind);
        bool Try(GameplayCommand command)
        {
            if (GameplayCommands.Execute(run, command) is not CommandResult.Success ok) return false;
            run = ok.Run;
            return true;
        }
        void Add(string kind, int x, int y) => run = CityPlan.Extend(run, kind, x, y);
        void Upgrade(string kind, string target)
        {
            if (run.City.Buildings.FirstOrDefault(b => b.Kind == kind) is { } b) Try(new UpgradeBuildingCommand(b.Id, target));
        }
        PlacedBuilding? Target(Gear g) => run.City.Buildings
            .Where(b => Equipment.FitsSite(config, b.Kind, g) && !Bag().Has(b.Id, g) && Bag().On(b.Id).Count() < 3)
            .OrderByDescending(b => Bag().On(b.Id).Count() < Bag().Level(b.Id))
            .ThenByDescending(b => Family(b) == plan.Main).FirstOrDefault();
        int Score(Gear g) => Target(g) == null ? 0 : plan.Preferred.Contains(g) ? 5 :
            g is Gear.Isolation or Gear.Forest or Gear.Irrigation or Gear.Fertilizer or Gear.Armory ? 1 :
            Equipment.Spec(g).Fits is Fits.Economy or Fits.Farm ? 2 : 3;
        void Equip()
        {
            foreach (var item in Bag().Items.Where(i => i.Site == null).OrderByDescending(i => Score(i.Kind)))
            {
                if (Target(item.Kind) is not { } target) continue;
                int slot = Bag().On(target.Id).Count();
                if (slot >= Bag().Level(target.Id) && !Try(new LevelSite(target.Id))) continue;
                Try(new AssignItem(item.Id, target.Id, slot));
            }
        }
        bool Short() => FoodNetwork.ForCity(config, run.City).Allocation.Summary.Unsatisfied > .01;
        if (round == 1)
        {
            Add("farm", 2, 4);
            Add(plan.Main, 4, 2);
            if (rival == Rival.Guild) Add("market", 0, 4);
        }
        var gifts = Bag().Gifts;
        int pick = Enumerable.Range(0, gifts.Length).OrderByDescending(i => Score(gifts[i])).First();
        Try(new TakeItem(pick, gifts[pick], true));
        Equip();
        if (difficulty == Difficulty.Relaxed && round == 1) return run;
        if (Short()) Add("farm", 2, 6);
        if (rival == Rival.Guild && round == 2) Upgrade("market", "treasury");
        if (rival == Rival.Legion || round >= 2) Upgrade(plan.Main, plan.Special);
        if (Count(plan.Second) < (plan.Main == plan.Second ? 2 : 1)) Add(plan.Second, 4, 5);
        if (Short()) Upgrade("farm", "plantation");
        if (Short()) Add("farm", 2, 6);
        if (round >= 2 && Count(plan.Support) == 0) Add(plan.Support, 5, 0);
        if (round >= 3 && !Short())
        {
            int index = run.City.Buildings.Count(b => config.Buildings[b.Kind].IsMilitary);
            Add(index % 3 == 0 ? plan.Second : plan.Main, 7, index % 2 == 0 ? 1 : 6);
            if (Short()) Add("farm", 7, 4);
        }
        if (round >= 4 && rival == Rival.Guild) Add("archery", 1, 7);
        if (round >= 4 && Count("smithy") == 0) Add("smithy", 3, 0);
        Equip();
        if (difficulty == Difficulty.Relaxed) return run;
        if (difficulty == Difficulty.Veteran && run.City.Gold > 24 && Bag().Offers.OfType<Offer>().All(o => Score(o.Kind) < 5))
            Try(new RollOffers());
        foreach (int i in Enumerable.Range(0, 5).Where(i => Bag().Offers[i] != null)
                     .OrderByDescending(i => Score(Bag().Offers[i]!.Kind)))
        {
            var offer = Bag().Offers[i]!;
            if (Score(offer.Kind) < 3) continue;
            var target = Target(offer.Kind)!;
            int level = Bag().Level(target.Id);
            int price = Equipment.Spec(offer.Kind).Price +
                (Bag().On(target.Id).Count() == level ? Equipment.LevelPrice(level) : 0);
            if (price > run.City.Gold)
            {
                if (!offer.Held && Score(offer.Kind) == 5) Try(new HoldOffer(i, offer.Kind));
                continue;
            }
            if (Try(new TakeItem(i, offer.Kind))) Equip();
            if (difficulty == Difficulty.Standard) break;
        }
        return run;
    }
}
