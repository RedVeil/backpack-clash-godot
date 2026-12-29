using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Sim;

namespace BackpackClash.Simulation.PrototypeA;

public static class ArmyPlans
{
    private sealed record Plan(string Main, string Branch, string Second, string Support, string Income, string Food,
        string Reserve, Gear Favorite);

    private static Plan Formation(Commander leader) => leader switch
    {
        Commander.Marshal => new("barracks","royal","archery","house","market","farm","stables",Gear.Training),
        Commander.Merchant => new("barracks","pikemenCamp","archery","house","market","farm","stables",Gear.Bazaar),
        Commander.Castellan => new("barracks","pikemenCamp","archery","tower","market","farm","archery",Gear.Shield),
        Commander.Beastmaster => new("pens","tusk","hut","drum","scrap","hunter","throwers",Gear.Lance),
        Commander.Warlord => new("hut","ironOrk","pens","smithy","scrap","hunter","yard",Gear.Blade),
        Commander.Horde => new("hut","warband","hut","shaman","scrap","hunter","throwers",Gear.Rapid),
        Commander.Forge => new("hall","kingsguard","rifle","forge","mine","mushroom","engine",Gear.Architects),
        Commander.Engineer => new("engine","steam","hall","forge","mine","mushroom","rifle",Gear.Powder),
        _ => new("hall","axes","rifle","guardTower","mine","mushroom","engine",Gear.Plating)
    };

    internal static RunState Start(ClashMatch match, RunState run)
    {
        var army = match.Player!;
        var plan = Formation(army.Commander);
        var demo = match.Opening is not (Opening.Quick or Opening.Empty);
        var kit = Loadout.Empty with { Army = army };
        run = run with
        {
            Shop = new(Armies.Cards(army)), FreeLandUnlocks = demo ? 2 : 1,
            City = run.City with { Kit = kit, Gold = demo ? 225 : run.City.Gold }
        };
        void Place(string kind, int x, int y, int rotation = 0, Gear? gear = null, string? branch = null)
        {
            run = ((CommandResult.Success)GameplayCommands.Execute(run,
                new PlaceBuildingCommand(kind, SectorLand.Home + x, SectorLand.Home + y, rotation))).Run;
            var id = run.City.Buildings[^1].Id;
            if (branch != null)
                run = ((CommandResult.Success)GameplayCommands.Execute(run, new UpgradeBuildingCommand(id, branch))).Run;
            if (gear != null)
            {
                var current = run.City.Kit!;
                run = run with { City = run.City with { Kit = current with
                    { Items = current.Items.Add(new(current.Items.Length + 1, gear.Value, id)) } } };
            }
        }
        if (match.Opening != Opening.Empty)
        {
            var (infantry, ranged, support) = army.Race switch
            {
                Race.Orks => ("hut", "throwers", "drum"),
                Race.Dwarves => ("hall", "rifle", "forge"),
                _ => ("barracks", "archery", "house")
            };
            Place(plan.Food, 2, 4, branch: demo ? run.Config.Upgrades[plan.Food][0].Into : null);
            if (!demo) Place(plan.Main, 4, 2);
            else
            {
                string main = match.Opening == Opening.Volley ? ranged : match.Opening == Opening.Twins ? infantry : plan.Main;
                string second = match.Opening switch
                {
                    Opening.Twins or Opening.Volley => infantry,
                    Opening.Orchard => army.Race switch { Race.Humans => "stables", Race.Orks => "pens", _ => "engine" },
                    _ => plan.Second
                };
                Place(main, 4, 2, gear: match.Opening == Opening.Volley ? Gear.Explosive : Gear.Conscription);
                Place(second, 4, 5, gear: Gear.Elite);
                Place(support, 4, 0, 1);
                Place(plan.Income, 7, 0, branch: match.Opening == Opening.Orchard ?
                    army.Commander == Commander.Merchant ? "guildHall" : run.Config.Upgrades[plan.Income][0].Into : null);
                if (match.Opening == Opening.Orchard || FoodNetwork.ForCity(run.Config, run.City).Allocation.Summary.Unsatisfied > .01)
                    Place(plan.Food, 2, 6);
                if (match.Opening == Opening.Volley && army.Race == Race.Dwarves) Place("cannonTower", 0, 6);
            }
        }
        return run with { City = run.City with { Kit = run.City.Kit!.Deal(run.Config, run.City, 1) } };
    }

    // Try nearby legal alternatives. Food and mine sites compete on actual yield, including the
    // cost of lost wilderness. Keep a bounded search even when the treasury cannot clear a forest.
    private static RunState Build(RunState run, string kind, int dx, int dy)
    {
        var config = run.Config;
        if (run.City.Gold < Armies.Price(config, run.City, kind)) return run;
        bool supply = kind is "hunter" or "mushroom" or "farm";
        var before = FoodNetwork.ForCity(config, run.City).Allocation.Summary;
        var best = run;
        double high = double.NegativeInfinity;
        int tried = 0;
        for (int d = 0; d <= 10; d++)
        for (int i = -d; i <= d; i++)
        foreach (int j in d == Math.Abs(i) ? new[] { 0 } : new[] { d - Math.Abs(i), Math.Abs(i) - d })
        {
            int x = SectorLand.Home + dx + i, y = SectorLand.Home + dy + j;
            if (PlacementRuntime.BuildingAt(run.City.Buildings, x, y) != null && kind is not ("archery" or "throwers" or "rifle")) continue;
            for (int r = 0; r < (config.Buildings[kind].IsMilitary ? 4 : config.Buildings[kind].Footprint.W == config.Buildings[kind].Footprint.H ? 1 : 2); r++)
            {
                var next = CityPlan.AcquireAndBuild(run, new PlaceBuildingCommand(kind, x, y, r));
                if (next == null) continue;
                var food = FoodNetwork.ForCity(config, next.City).Allocation;
                var site = next.City.Buildings[^1];
                double score = next.City.Gold - d - 15 * food.Summary.Unsatisfied + food.Summary.Available;
                if (kind == "mine") score += 4 * Math.Min(5, SupportMap.Deposits(config, site, next.City.Territory.Map!));
                if (food.Consumers.TryGetValue(site.Id, out var c) && c.Received <= 0 ||
                    supply && before.Unsatisfied > .01 && food.Summary.Unsatisfied >= before.Unsatisfied) score = double.NegativeInfinity;
                if (score > high) { high = score; best = next; }
                if (++tried >= (supply && before.Unsatisfied > .01 ? 18 : supply || kind == "mine" ? 6 : 3) || !supply && kind != "mine" && food.Summary.Unsatisfied < .01) return best;
            }
        }
        return best;
    }

    public static RunState Spend(RunState run, Rival style, Difficulty difficulty)
    {
        var config = run.Config;
        Loadout Bag() => run.City.Kit!;
        var army = Bag().Army!;
        double budget = run.City.Gold;
        var plan = Formation(army.Commander);
        string reserve = style switch
        {
            Rival.Citadel => army.Race switch { Race.Orks => "throwers", Race.Dwarves => "rifle", _ => "archery" },
            Rival.Siege => army.Race switch { Race.Orks => "yard", Race.Dwarves => "engine", _ => "workshop" },
            Rival.Legion => army.Race switch { Race.Orks => "pens", Race.Dwarves => "hall", _ => "stables" },
            _ => plan.Reserve
        };
        // Vary the opening, district anchors and investment order independently of market RNG.
        int variant = config.IsSnapshotRun ? (int)(ClashMatch.FromRun(run).Seed % 6) : -1;
        if (variant == 1) plan = plan with { Second = reserve };
        if (variant == 2) plan = plan with { Second = plan.Main };
        if (variant == 3) plan = plan with { Support = army.Race switch
            { Race.Humans => "tower", Race.Orks => "watch", _ => "guardTower" } };
        bool Try(GameplayCommand command)
        {
            if (GameplayCommands.Execute(run, command) is not CommandResult.Success ok) return false;
            run = ok.Run;
            return true;
        }
        bool Add(string kind, int x, int y)
        {
            var old = run;
            run = Build(run, kind, x + (variant is 1 or 4 ? 1 : 0), y + (variant is 2 or 5 ? 1 : 0));
            return !ReferenceEquals(old, run);
        }
        int Count(string root) => run.City.Buildings.Count(b => SupportMap.Family(config, b.Kind) == root);
        bool Short() => FoodNetwork.ForCity(config, run.City).Allocation.Summary.Unsatisfied > .01;
        bool Upgrade(string kind, string? into = null)
        {
            var site = run.City.Buildings.FirstOrDefault(b => b.Kind == kind);
            if (site == null) return false;
            var options = Armies.Options(config, run.City, kind);
            into ??= options.FirstOrDefault()?.Into;
            return into != null && Try(new UpgradeBuildingCommand(site.Id, into));
        }
        void Feed()
        {
            if (!Short()) return;
            Upgrade(plan.Food);
            if (!Short()) return;
            var hungry = FoodNetwork.ForCity(config, run.City).Allocation.Consumers.Values.MaxBy(c => c.Unsatisfied)!;
            var site = run.City.Buildings.Single(b => b.Id == hungry.Consumer.Id);
            Add(plan.Food, site.X - SectorLand.Home, site.Y - SectorLand.Home - 2);
        }
        int round = run.Round;
        if (Count(plan.Food) == 0) Add(plan.Food, 2, 4);
        if (round == 1 && variant is 1 or 4) Add(reserve, 4, 2);
        if (Count(plan.Main) == 0) Add(plan.Main, 4, 2);
        if (round > 1 || difficulty != Difficulty.Relaxed)
        {
            bool commercial = army.Commander == Commander.Merchant || style == Rival.Guild;
            Feed();
            if ((commercial || round >= 2 && army.Race == Race.Dwarves) && Count(plan.Income) == 0) Add(plan.Income, commercial ? 4 : 7, 0);
            if (commercial && round == 2) Upgrade(plan.Income, army.Commander == Commander.Merchant ? "guildHall" : null);
            if (variant == 3 && Count(plan.Support) == 0) Add(plan.Support, 7, 1);
            if (variant == 5 && round == 1)
            {
                var pick = Bag().Offers.OfType<Offer>().FirstOrDefault(o =>
                    run.City.Buildings.Any(b => config.Buildings[b.Kind].IsMilitary && Equipment.FitsSite(config,b.Kind,o.Kind)));
                if (pick != null) Try(new TakeItem(Bag().Offers.IndexOf(pick), pick.Kind));
            }
            if (army.Commander is Commander.Warlord or Commander.Forge or Commander.Beastmaster || round >= 2)
                Upgrade(plan.Main, plan.Branch);
            if (army.Commander == Commander.Castellan && Count("wall") < 2) Add("wall", 6, 1);
            if (Count(plan.Second) < (plan.Second == plan.Main ? 2 : 1)) Add(plan.Second, 4, 5);
            Feed();
            if (Count(plan.Support) == 0) Add(plan.Support, commercial ? 6 : 5, 0);
            if (round >= (variant == 2 ? 4 : 2) && !Short())
            {
                var leader = Armies.Leader(army.Commander);
                foreach (var target in leader.Unlocks)
                    Upgrade(config.Buildings[target].UpgradeOf!, target);
                if (run.City.Buildings.FirstOrDefault(b => Bag().Level(b.Id) == 2 && config.Buildings[b.Kind].IsMilitary) is { } veteran)
                    Try(new AdvanceSite(veteran.Id));
            }
            if (round >= 3)
            {
                string next = variant != 1 && round % 2 == 0 ? plan.Main : reserve;
                if (!Short() && !Add(next, 7, 4)) Add(plan.Second, 2, 7);
                Feed();
                if (round >= 4) Upgrade(reserve);
                if (army.Commander is Commander.Castellan or Commander.Mountain && Count("house") + Count("forge") == 0)
                    Add(army.Race == Race.Humans ? "house" : "forge", 4, 1);
                if (run.City.Gold >= 45 && !Short()) Add(plan.Second, 7, 7);
                if (run.City.Gold >= 24 && army.Race == Race.Humans && Count("smithy") == 0) Add("smithy", 4, 0);
                Feed();
                if (round >= 5) Upgrade(plan.Support);
                if (run.City.Gold > 24) Upgrade(plan.Second);
                if (run.City.Gold > 50)
                {
                    Upgrade(plan.Income);
                    foreach (var b in run.City.Buildings.Where(b => Bag().Level(b.Id) == 2))
                        if (run.City.Gold > 40) Try(new AdvanceSite(b.Id));
                }
                Feed();
            }
        }

        // In a packed city the preferred sites can be fully upgraded with no fed exit
        // near the usual anchors. Try an existing line, then a different edge of town.
        if (round >= 4 && budget >= 70 && run.City.Gold == budget)
        {
            foreach (var b in run.City.Buildings.Where(b => config.Buildings[b.Kind].IsMilitary))
            {
                if (Bag().Level(b.Id) == 1 && Upgrade(b.Kind) ||
                    Bag().Level(b.Id) == 2 && Try(new AdvanceSite(b.Id))) break;
            }
            if (run.City.Gold == budget && !Add(plan.Second, 0, 5))
            {
                var fort = army.Race switch { Race.Orks => "watch", Race.Dwarves => "cannonTower", _ => "tower" };
                if (!Add(fort, 9, 1)) Add(plan.Support, 0, 5);
            }
            Feed();
        }

        PlacedBuilding? Target(Gear g) => run.City.Buildings
            .Where(b => Equipment.FitsSite(config, b.Kind, g) && !Bag().Has(b.Id, g) && Bag().On(b.Id).Count() < Bag().Slots(config, b))
            .OrderByDescending(b => SupportMap.Family(config, b.Kind) == plan.Main).FirstOrDefault();
        int Score(Gear g) => Target(g) == null ? 0 : g == plan.Favorite ? 6 :
            g is Gear.Rapid or Gear.Poison or Gear.Blade or Gear.Banner or Gear.Explosive or Gear.Elite ? 4 :
            Equipment.Spec(g).Fits is Fits.Support or Fits.Farm or Fits.Economy ? 1 : 3;
        void Equip()
        {
            foreach (var item in Bag().Items.Where(i => i.Site == null))
                if (Target(item.Kind) is { } site) Try(new AssignItem(item.Id, site.Id, Bag().On(site.Id).Count()));
        }
        Equip();
        var gifts = Bag().Gifts;
        if (!gifts.IsEmpty)
        {
            int i = Enumerable.Range(0, gifts.Length).OrderByDescending(i => Score(gifts[i])).First();
            Try(new TakeItem(i, gifts[i], true));
            Equip();
        }
        if (difficulty == Difficulty.Relaxed) return run;
        if (difficulty == Difficulty.Veteran && run.City.Gold > 24 && Bag().Offers.OfType<Offer>().All(o => Score(o.Kind) < 4))
            Try(new RollOffers());
        foreach (int i in Enumerable.Range(0, 5).Where(i => Bag().Offers[i] != null).OrderByDescending(i => Score(Bag().Offers[i]!.Kind)))
        {
            var offer = Bag().Offers[i]!;
            if (Score(offer.Kind) < 2) continue;
            if (Try(new TakeItem(i, offer.Kind)))
            {
                Equip();
                if (difficulty == Difficulty.Standard) break;
            }
            else if (!offer.Held && Score(offer.Kind) >= 4) Try(new HoldOffer(i, offer.Kind));
        }
        return run;
    }
}
