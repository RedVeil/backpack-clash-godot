using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Food;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Territory;

namespace BackpackClash.Simulation.PrototypeA;

public enum Rival { Vanguard, Citadel, Legion, Guild, Siege }
public enum Difficulty { Relaxed, Standard, Veteran }
public enum Opening { Quick, Midgame, Empty, Twins, Volley, Orchard }

public sealed record ClashMatch(uint Seed, Rival Rival, Difficulty Difficulty, Opening Opening, Army? Player = null, Army? Enemy = null)
{
    public string Key => $"A/{Seed}/{Rival}/{Difficulty}/{Opening}" +
        (Player == null ? "" : $"/{Player.Commander}/{Enemy?.Commander.ToString() ?? "Local"}");

    public static ClashMatch FromRun(RunState run) => Parse(run.RunKey, run.Seed);

    internal static ClashMatch Parse(string key, string seed)
    {
        if (key.Split('/') is [_, _, _, _, _, var p, var e] &&
            Enum.TryParse<Commander>(p, out var a) && Enum.IsDefined(a) &&
            (e == "Local" || Enum.TryParse<Commander>(e, out var b) && Enum.IsDefined(b)))
        {
            Commander? enemyId = e == "Local" ? null : Enum.Parse<Commander>(e);
            var options = Parse(string.Join('/', key.Split('/').Take(5)), seed) with
            {
                Player = new(Armies.Leader(a).Race, a), Enemy = enemyId is { } id ? new(Armies.Leader(id).Race, id) : null
            };
            if (options.Key == key) return options;
        }
        if (key.Split('/') is ["A", var number, var enemy, var level, var start]
            && uint.TryParse(number, out uint value) && Mulberry32Rng.FormatSeed(value) == seed
            && Enum.TryParse<Rival>(enemy, out var rival) && Enum.IsDefined(rival)
            && Enum.TryParse<Difficulty>(level, out var difficulty) && Enum.IsDefined(difficulty)
            && Enum.TryParse<Opening>(start, out var opening) && Enum.IsDefined(opening))
        {
            var match = new ClashMatch(value, rival, difficulty, opening);
            if (match.Key == key) return match;
        }
        throw new InvalidDataException("Invalid Prototype A match options.");
    }

    public bool Competitive => Enemy == null && Opening is Opening.Empty or Opening.Quick;

    public RunState Start(GameConfigRoot config, PreparedProceduralTerritory prepared)
    {
        if (config.IsArmies && (Player == null || Enemy == null && !(config.IsSnapshotRun && Competitive)))
            return (this with { Player = Player ?? new(Race.Humans, Commander.Marshal), Enemy = config.IsSnapshotRun && Competitive ? null : Enemy ?? Army.Resolve(Seed) }).Start(config, prepared);
        Player?.Validate();
        Enemy?.Validate();
        var run = RunBootstrap.CreateProceduralRun(config, prepared, Mulberry32Rng.FormatSeed(Seed), Key)
            with { FreeLandUnlocks = 3 };
        if (config.IsArmies) return ArmyPlans.Start(this, run with { FreeLandUnlocks = 1 });
        if (config.IsBuildcraft) return BuildcraftPlans.Start(this, run with { FreeLandUnlocks = 1 });
        if (Opening == Opening.Empty) return run;
        var k = run.City.Buildings[0];
        void Place(string kind, int x, int y, int rot = 0)
        {
            run = ((CommandResult.Success)GameplayCommands.Execute(run,
                new PlaceBuildingCommand(kind, k.X + x, k.Y + y, rot))).Run;
        }
        Place("farm", 2, 4);
        Place("barracks", 4, 2);
        if (Opening == Opening.Quick) return run;

        // A fresh match with a larger treasury and two rounds of development on both sides.
        run = run with { City = run.City with { Gold = 164 }, FreeLandUnlocks = 14 };
        Place("smithy", 4, 0, 1);
        Place("smithy", 5, 5);
        Place("temple", 0, 4);
        return CityPlan.Extend(run, "archery", 2, 7);
    }

    public IOpponentProvider Opponent() => new ClashOpponent(this);
}

/// <summary>Repeatable ghost cities. Replay the same purchases to the requested round without reading the player's layout.</summary>
public sealed class ClashOpponent(ClashMatch match) : IOpponentProvider
{
    private RunState? _ghost;

    public OpponentMatch SelectOpponent(MatchmakingContext context)
    {
        var city = Build(context.Config, context.Prepared, context.Round).City;
        return context.Prepare(city with { Buildings = PlacementRuntime.LockAllBuildings(city.Buildings) },
            new(OpponentSource.Scripted, null, match.Key));
    }

    public RunState Build(GameConfigRoot config, PreparedProceduralTerritory prepared, int round)
    {
        if (config.IsBuildcraft) return _ghost = BuildcraftPlans.Opponent(match, config, prepared, round, _ghost);
        bool rush = match.Rival == Rival.Vanguard;
        var run = (match with { Opening = Opening.Empty }).Start(config, prepared);
        int stage = round + (match.Opening == Opening.Midgame ? 2 : 0);
        var k = run.City.Buildings[0];
        void Try(GameplayCommand command)
        {
            if (GameplayCommands.Execute(run, command) is CommandResult.Success ok &&
                !DeploymentPreview.Inspect(ok.Run).Any(w => w.Risk is DeploymentRisk.Blocked or DeploymentRisk.Sealed))
                run = ok.Run;
        }
        void Place(string kind, int x, int y, int rot = 0) => Try(new PlaceBuildingCommand(kind, k.X + x, k.Y + y, rot));
        void Upgrade(string kind, string target)
        {
            if (run.City.Buildings.FirstOrDefault(b => b.Kind == kind) is { } b)
                Try(new UpgradeBuildingCommand(b.Id, target));
        }
        // Difficulty changes when savings are spent. No combat multipliers or free buildings.
        Place("farm", 2, 4);
        Place(rush ? "barracks" : "archery", 4, 2);
        void Reinforce()
        {
            if (rush) Place("stables", 0, 6);
            else Place("tower", 5, 0);
        }
        if (match.Difficulty == Difficulty.Standard) Reinforce();
        if (match.Difficulty == Difficulty.Veteran)
        {
            Upgrade(rush ? "barracks" : "archery", rush ? "guardhouse" : "crossbowmen");
            Place("smithy", 4, 0, 1);
        }
        for (int i = 2; i <= stage; i++)
        {
            run = run with
            {
                Round = i,
                FreeLandUnlocks = run.FreeLandUnlocks + run.Procedural.FullMap.FreeUnlocksPerReward,
                City = run.City with { Gold = run.City.Gold + config.Stipend,
                    Buildings = PlacementRuntime.LockAllBuildings(run.City.Buildings) }
            };
            // Once the first formation is established, feed an under-supplied expansion
            // before specializing it or adding another producer.
            if (i >= 4 && FoodNetwork.ForCity(config, run.City).Allocation.Summary.Unsatisfied > 0)
                run = CityPlan.Extend(run, "farm", 7, 1);
            if (i == 2 && match.Difficulty != Difficulty.Standard)
            {
                if (match.Difficulty == Difficulty.Veteran && !rush) Place("barracks", 4, 5);
                else Reinforce();
                if (match.Difficulty == Difficulty.Relaxed) continue;
            }
            if (rush)
            {
                if (i <= 3) Upgrade("farm", "plantation");
                Place("smithy", 4, 0, 1);
                Upgrade("barracks", "guardhouse");
                Upgrade("stables", "heavyCavalry");
                Upgrade("smithy", "weaponsmith");
                Place("farm", 0, 4);
            }
            else
            {
                Place("barracks", 4, 5);
                Upgrade("farm", "ranch");
                Upgrade("archery", "crossbowmen");
                Upgrade("tower", "cannon");
                if (match.Difficulty == Difficulty.Veteran) Place("tower", 0, 4);
                else Place("academy", 0, 4);
                Upgrade("barracks", "pikemenCamp");
            }
            if (i >= 4 && run.City.Gold >= 28)
                run = CityPlan.Extend(run, rush ? "barracks" : "archery", 7, 1);
        }
        return run;
    }
}

/// <summary>Try a short sequence of legal land purchases and a placement atomically on immutable states.</summary>
public static class CityPlan
{
    public static RunState? AcquireAndBuild(RunState run, GameplayCommand edit)
    {
        if (!run.Config.IsClash || run.Phase != GameplayPhase.Build) return null;
        var b = edit switch
        {
            PlaceBuildingCommand p when ShopCatalog.CanBuy(run.Config, p.Kind) =>
                PlacedBuilding.Make(run.Config, p.Kind, "probe", p.X, p.Y, p.Rot),
            MoveBuildingCommand m when run.City.Buildings.FirstOrDefault(b => b.Id == m.BuildingId) is { } source =>
                PlacedBuilding.Make(run.Config, source.Kind, source.Id, m.X, m.Y, m.Rot),
            _ => null
        };
        if (b == null) return null;
        var spec = run.Config.Buildings[b.Kind];
        var cells = b.Cells.ToList();
        if (spec.IsMilitary && BuildingFacing.BuildingOutput(b, run.Config) is { } door) cells.Add(door);
        var map = run.City.Territory.Map!;
        var pending = new List<GridCoord>();
        foreach (var c in cells)
        {
            var tile = FullMapRuntime.MapTileAt(map, new(c.X, c.Y));
            if (tile == null || tile.Value.State == MapTileStateKind.Neutral ||
                tile.Value.Terrain == "water" || tile.Value.Terrain == "rock" &&
                !(run.Config.IsArmies && SupportMap.Family(run.Config, b.Kind) == "mine") ||
                PlacementRuntime.BuildingAt(run.City.Buildings, c.X, c.Y) is { } obstacle && obstacle.Id != b.Id)
                return null;
            if (tile.Value.State == MapTileStateKind.Locked)
            {
                var cell = run.Config.IsBuildcraft ? SectorLand.Anchor(c.X, c.Y) : new GridCoord(c.X, c.Y);
                if (!pending.Contains(cell)) pending.Add(cell);
            }
        }
        if (edit is PlaceBuildingCommand && run.City.Gold < Armies.Price(run.Config, run.City, b.Kind) +
            Math.Max(0, pending.Count - run.FreeLandUnlocks) * run.Procedural.FullMap.Pricing.BasePrice)
            return null;
        while (pending.Count != 0)
        {
            int i = pending.FindIndex(c => run.Config.IsBuildcraft ? SectorLand.Frontier(run.City.Territory.Map!, c) : FullMapRuntime.IsPurchaseFrontier(run.City.Territory.Map!, c));
            if (i < 0) return null;
            var cell = pending[i];
            var price = TileLand.LandPrice(run.City.Territory, run.Procedural.FullMap.Pricing, run.FreeLandUnlocks);
            if (GameplayCommands.Execute(run, new GameplayBuyTileCommand(cell.X, cell.Y, price.Price))
                is not CommandResult.Success bought) return null;
            run = bought.Run;
            pending.RemoveAt(i);
        }
        foreach (var c in b.Cells)
            if (FullMapRuntime.MapTileAt(map, new(c.X, c.Y))?.Terrain == "forest")
            {
                if (GameplayCommands.Execute(run, new GameplayClearTerrainCommand(c.X, c.Y))
                    is not CommandResult.Success cleared) return null;
                run = cleared.Run;
            }
        if (GameplayCommands.Execute(run, edit) is not CommandResult.Success ok || ok.Preview.OutputWarning != null)
            return null;
        return DeploymentPreview.Inspect(ok.Run).Any(w => w.Risk is DeploymentRisk.Blocked or DeploymentRisk.Sealed)
            ? null : ok.Run;
    }

    public static RunState Extend(RunState run, string kind, int offsetX, int offsetY)
    {
        if (run.City.Gold < Armies.Price(run.Config, run.City, kind)) return run;
        var k = run.City.Buildings[0];
        var map = run.City.Territory.Map!;
        double unmet = kind == "farm" ? FoodNetwork.ForCity(run.Config, run.City).Allocation.Summary.Unsatisfied : 0;
        var candidates = from x in Enumerable.Range(0, map.Width)
                         from y in Enumerable.Range(0, map.Height)
                         let distance = Math.Abs(x - k.X - offsetX) + Math.Abs(y - k.Y - offsetY)
                         orderby distance, y, x
                         select (x, y);
        foreach (var (x, y) in candidates)
        for (int r = 0; r < 4; r++)
        {
            var next = AcquireAndBuild(run, new PlaceBuildingCommand(kind, x, y, r));
            if (next == null) continue;
            if (unmet > 0 && FoodNetwork.ForCity(run.Config, next.City).Allocation.Summary.Unsatisfied >= unmet)
                continue;
            if (run.Config.Buildings[kind].IsMilitary &&
                FoodNetwork.ForCity(run.Config, next.City).Allocation.Consumers[next.City.Buildings[^1].Id].Received <= 0)
                continue;
            return next;
        }
        return run;
    }
}
