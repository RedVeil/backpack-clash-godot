using System.Diagnostics;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Snapshot;

internal static class SnapshotTrials
{
    private static readonly ParallelOptions Workers = new() { MaxDegreeOfParallelism = 4 };
    private sealed class Peer(CityState city) : IOpponentProvider
    {
        public OpponentMatch SelectOpponent(MatchmakingContext c) =>
            c.Prepare(city, new(OpponentSource.Scripted, null, "Bootstrap"));
    }

    private static RunState Apply(RunState run, GameplayCommand command) => GameplayCommands.Execute(run, command) switch
    {
        CommandResult.Success ok => ok.Run,
        CommandResult.Rejection error => throw new InvalidOperationException($"{run.RunKey} {run.Round} {error.Message}"),
        _ => throw new InvalidOperationException()
    };

    internal static void Play(string[] args)
    {
        var config = ArmyCatalogue.LoadSnapshotRules(Directory.GetCurrentDirectory());
        var prepared = ProceduralTerritoryRules.Prepare(((TerritoryConfig.Procedural)config.Territory!).Details, config.Buildings);
        bool generate = args.Contains("--generate");
        bool mixed = !generate && args.Contains("--mixed");
        var jobs = Enumerable.Range(0, generate ? 252 : mixed ? 72 : 306).ToArray();
        var runs = new RunState[jobs.Length];
        var watch = Stopwatch.StartNew();
        Parallel.ForEach(jobs, Workers, i =>
        {
            var a = Armies.Leaders[i % 9];
            uint seed = (uint)((generate ? 10000 : mixed ? 90000 : 50000) + 37 * i + i / 9);
            var match = new ClashMatch(seed, (Rival)(i % 5), (i / 9) % 3 == 0 ? Difficulty.Veteran : Difficulty.Standard,
                Opening.Empty, new(a.Race, a.Id));
            runs[i] = match.Start(config, prepared) with { InstanceId = Sha256Hex.Hash(mixed ? $"mixed/{i}" : $"a4/{generate}/{i}")[..32] };
        });
        var path = Path.Combine("docs", "prototype-a4", StarterPack.Filename);
        if (!generate) { Evaluate(path, runs, mixed); return; }
        var commits = new List<StarterPack.Snapshot>();
        for (int round = 1; round <= 7; round++)
        {
            var active = jobs.Where(i => !runs[i].Over).ToArray();
            Parallel.ForEach(active, Workers, i =>
            {
                var match = ClashMatch.FromRun(runs[i]);
                runs[i] = ArmyPlans.Spend(runs[i], match.Rival, match.Difficulty);
            });
            // Freeze the whole population. Each member settles one independent game as the
            // attacking player. Defending copies never earn or spend anything.
            var peers = active.ToDictionary(i => i, i => MatchmakingContext.FromRun(runs[i]).Player);
            var order = active.OrderBy(i => runs[i].Wins).ThenBy(i => Sha256Hex.Hash($"{round}/{i}"), StringComparer.Ordinal).ToArray();
            Console.Error.WriteLine($"R{round} {watch.Elapsed} " + string.Join(" ", active.GroupBy(i => runs[i].Wins).Select(g => $"{g.Key}W={g.Count()}")));
            var batch = new StarterPack.Snapshot[runs.Length];
            Parallel.For(0, order.Length, Workers, j =>
            {
                int i = order[j];
                var rival = order[j == order.Length - 1 && j % 2 == 0 ? j - 1 : j ^ 1];
                var run = Apply(runs[i], new CommitCityCommand(new Peer(peers[rival])));
                batch[i] = StarterPack.Capture(run);
                run = Apply(run, new BeginBattleCommand());
                var c = run.Commitment!;
                var result = c.Combat.RunToCompletion();
                run = Apply(run, new ApplyBattleResultCommand(c.Id, result));
                runs[i] = run.Over ? run with { Commitment = null } : Apply(run, new BeginBuildPhaseCommand());
            });
            commits.AddRange(active.Select(i => batch[i]));
        }
        if (runs.Any(r => !r.Over) || commits.GroupBy(r => (r.Entry.Wins, r.Entry.Losses)).Count(g => g.Count() >= 12) != 15)
            throw new InvalidDataException("Incomplete starter coverage.");
        StarterPack.Write(path + ".tmp", commits);
        File.Move(path + ".tmp", path, true);
        Console.Error.WriteLine($"{commits.Count} snapshots in {watch.Elapsed}");
    }

    private static void Evaluate(string path, RunState[] runs, bool mixed)
    {
        var clock = Stopwatch.StartNew();
        using var pack = new StarterPack(path);
        var library = new SnapshotLibrary(new MemorySnapshotStore(), Console.Error.WriteLine, pack);
        Console.Error.WriteLine($"Index {clock.Elapsed.TotalMilliseconds:0.0} ms, {new FileInfo(path).Length} bytes");
        var sample = runs[0];
        foreach (var e in pack.Index)
            if (library.Load(e, sample.Config, sample.Prepared) == null)
                throw new InvalidDataException($"Bad starter {e.RunId}/{e.Round}");
        Console.Error.WriteLine($"Verified {pack.Index.Length} starters in {clock.Elapsed}");
        var rows = new List<string>[runs.Length];
        void PlayOne(int i, SnapshotLibrary pool)
        {
            var run = runs[i];
            var match = ClashMatch.FromRun(run);
            var army = match.Player!;
            var provider = new LocalOpponentProvider(pool);
            var log = rows[i] = [];
            while (!run.Over)
            {
                var old = run.City;
                run = ArmyPlans.Spend(run, match.Rival, match.Difficulty);
                var timer = Stopwatch.StartNew();
                run = Apply(run, new CommitCityCommand(provider));
                timer.Stop();
                if (mixed && !pool.RecordCommit(run)) throw new InvalidDataException(pool.LastError);
                var c = run.Commitment!;
                var e = c.Opponent.Entry!;
                run = Apply(run, new BeginBattleCommand());
                var combat = c.Combat;
                var result = combat.RunToCompletion();
                var city = run.City;
                var kit = city.Kit!;
                var food = new CityReadout(run).Food.Summary;
                double Damage(bool keep) => combat.Current.Buildings.Where(b => b.Side == BattleSide.Enemy &&
                    (b.Kind == "keep") == keep).Sum(b => b.MaxHp - Math.Max(0, b.Hp));
                var forces = city.Buildings.Where(b => run.Config.Buildings[b.Kind].IsMilitary);
                int upgrades = kit.Levels.Sum(l => l.Level - 1) - old.Kit!.Levels.Sum(l => l.Level - 1);
                int bought = kit.Items.Length - old.Kit.Items.Length - (kit.Gifts.IsEmpty ? 1 : 0);
                log.Add($"{i},{match.Seed},{army.Race},{army.Commander},{match.Rival},{match.Difficulty},{run.Round},{run.Wins},{run.Losses}," +
                    $"{e.RunId},{e.ContentId},{e.Army!.Race},{e.Army.Commander},{e.Wins},{e.Origin},{timer.Elapsed.TotalMilliseconds:0.00}," +
                    $"{result.Outcome},{result.EndReason},{result.Duration:0.0},{combat.PeakLivingUnits},{Damage(false):0.0},{Damage(true):0.0}," +
                    $"{old.Gold},{result.PlayerEndGold - city.Gold},{result.Loot},{old.Gold - city.Gold},{city.Gold},{city.Buildings.Count - old.Buildings.Count}," +
                    $"{upgrades},{bought},{kit.Items.Count(t => t.Site != null)},{(city.Territory.Map!.Acquired - old.Territory.Map!.Acquired) / 9}," +
                    $"{food.Available:0.##},{food.Allocated:0.##},{food.Unsatisfied:0.##},{kit.Levels.Count(l => l.Level == 2)},{kit.Levels.Count(l => l.Level == 3)}," +
                    $"{string.Join(' ', forces.Select(b => SupportMap.Family(run.Config, b.Kind)))},{result.PlayerDestroyedIds.Length}");
                run = Apply(run, new ApplyBattleResultCommand(c.Id, result));
                if (!run.Over) run = Apply(run, new BeginBuildPhaseCommand());
            }
            Console.Error.WriteLine($"{i} {match.Seed} {army.Commander} {run.Wins}-{run.Losses} {clock.Elapsed}");
        }
        // Independent, repeatable installation histories. Never open the Godot player store.
        int series = mixed ? 18 : 1;
        Parallel.For(0, runs.Length / series, Workers, group =>
        {
            var pool = new SnapshotLibrary(new MemorySnapshotStore(), Console.Error.WriteLine, pack);
            for (int j = 0; j < series; j++) PlayOne(group * series + j, pool);
        });
        Console.WriteLine("run,seed,race,leader,style,difficulty,round,wins,losses,source,content,enemyRace,enemy,enemyWins,origin,commitMs,outcome,end,seconds,peak,buildingDamage,keepDamage,gold,income,loot,spent,bank,built,upgrades,bought,equipped,sectors,supply,allocated,shortage,II,III,forces,destroyed");
        foreach (var log in rows)
            foreach (var line in log) Console.WriteLine(line);
    }
}
