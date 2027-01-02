using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.Saves;

internal static class RunSaveValidation
{
    internal static void CheckTransition(RunSave previous, RunSave next, bool replace)
    {
        if (previous.InstanceId != next.InstanceId)
        {
            if ((!replace && !previous.Over) || next.Phase != GameplayPhase.Build || next.Round != 1)
                throw new InvalidDataException("Unexpected change of run.");
            return;
        }
        // Settled already carries the next round number. A failed Battle write may leave
        // Committed as the durable predecessor of Settled.
        var valid = (previous.Phase, next.Phase) switch
        {
            (GameplayPhase.Build, GameplayPhase.Build or GameplayPhase.Committed) => next.Round == previous.Round,
            (GameplayPhase.Committed or GameplayPhase.Battle, GameplayPhase.Battle or GameplayPhase.Settled) =>
                previous.Battle is { } prior && next.Battle is { } battle && battle.Tick >= prior.Tick
                && SnapshotJson.Write(prior with { Tick = battle.Tick }) == SnapshotJson.Write(battle)
                && previous.Encountered.SequenceEqual(next.Encountered),
            (GameplayPhase.Settled, GameplayPhase.Build) => !previous.Over && next.Round == previous.Round
                && previous.City.ContentId() == next.City.ContentId(),
            _ => false,
        };
        if (previous.History != null && (next.History == null ||
            !next.History.Take(previous.History.Length).SequenceEqual(previous.History)))
            throw new InvalidDataException("A completed encounter changed.");
        if (!valid || previous.Seed != next.Seed || previous.RunKey != next.RunKey)
            throw new InvalidDataException("Stale run or changed encounter.");
    }

    internal static CityState Validate(RunSave save, GameConfigRoot config, PreparedProceduralTerritory prepared)
    {
        if (save.City?.Rules == null || save.City.Map == null || save.Shop?.Kinds == null || save.Encountered == null)
            throw new InvalidDataException("Missing run or city data.");
        if (save.Schema != (config.IsSnapshotRun ? RunSave.SnapshotVersion : RunSave.Version) || save.City.Rules != SnapshotRules.For(config)
            || save.Battle is { } encounter && (encounter.Player.Rules != save.City.Rules || encounter.Enemy.Rules != save.City.Rules))
            throw new IncompatibleSaveException("Save version, gameplay configuration or simulation rules have changed.");
        var build = save.Phase == GameplayPhase.Build;
        var settled = save.Phase == GameplayPhase.Settled;
        if (!Enum.IsDefined(save.Phase) || build != (save.Battle is null)
            || settled != (save.Settlement is not null) || settled != (save.Result is not null)
            || !Guid.TryParseExact(save.InstanceId, "N", out var guid) || guid == Guid.Empty
            || save.InstanceId != guid.ToString("N") || !RunBootstrap.IsRunKey(save.RunKey)
            || new Mulberry32Rng(save.Seed).Seed != save.Seed || save.City.Map.Seed != save.Seed)
            throw new InvalidDataException("Invalid run identity or phase.");

        var match = config.IsClash ? PrototypeA.ClashMatch.Parse(save.RunKey, save.Seed) : null;
        if (config.IsArmies && (match?.Player == null || match.Player != save.City.Kit?.Army ||
            save.Battle is { } fight && (fight.Player.Kit?.Army != match.Player ||
                !(config.IsSnapshotRun && match.Competitive) && fight.Enemy.Kit?.Army != (fight.Opponent.Source == OpponentSource.Mirror ? match.Player : match.Enemy))))
            throw new InvalidDataException("Mismatched armies.");
        var end = save.Wins == config.WinsToEnd ? RunEnd.WinCap :
            save.Losses == config.LossesToEnd ? RunEnd.LossCap : (RunEnd?)null;
        if (save.Wins < 0 || save.Wins > config.WinsToEnd || save.Losses < 0 || save.Losses > config.LossesToEnd
            || save.Round != save.Wins + save.Losses + (config.IsSnapshotRun && save.Over ? 0 : 1) || save.Over != end.HasValue || save.EndReason != end
            || save.Over && !settled || !save.Shop.Kinds.SequenceEqual(config.IsArmies ? PrototypeA.Armies.Cards(match!.Player!) : ShopCatalog.CatalogueShop(config).Kinds)
            || save.FreeLandUnlocks < 0 || save.FreeLandUnlocks > save.City.Map.Ownership.Length
            || save.Encountered.Length > save.Round - (build || settled && !(config.IsSnapshotRun && save.Over) ? 1 : 0)
            || !save.Encountered.All(SnapshotLibrary.ValidId)
            || !save.Encountered.SequenceEqual(save.Encountered.Distinct().Order(StringComparer.Ordinal)))
            throw new InvalidDataException("Invalid run record, resources or opponent history.");

        var city = SnapshotReconstruction.Restore(save.City, config, prepared, build);
        if (config.IsSnapshotRun) ValidateHistory(save, config, match!);
        else SnapshotReconstruction.ValidateSeededCity(city, config, prepared, save.Seed);
        if (city.Kit != null && city.Kit.Round != save.Round)
            throw new InvalidDataException("Item shop is for another round.");
        return city;
    }

    private static void ValidateHistory(RunSave save, GameConfigRoot config, PrototypeA.ClashMatch match)
    {
        var initialCredits = match.Opening is PrototypeA.Opening.Quick or PrototypeA.Opening.Empty ? 1 : 2;
        if (save.History is not { } history || history.Length != save.Wins + save.Losses ||
            history.Count(h => h.Outcome == "win") != save.Wins || save.Round > 7 ||
            match.Enemy == null && !match.Competitive || save.FreeLandUnlocks > initialCredits + (save.Round - 1) / 2 ||
            save.Settlement is { } ledger && (ledger.PriorCredits is null or < 0 ||
                ledger.PriorCredits > initialCredits + (ledger.Round - 1) / 2))
            throw new InvalidDataException("Invalid A4 history or sector balance.");
        var ids = new HashSet<string>();
        void Check(SnapshotOccurrence? e, int round, PrototypeA.Army army)
        {
            army.Validate();
            if (e == null ? match.Competitive || army != match.Enemy :
                !match.Competitive || !e.ValidFor(config) || e.RunId == save.InstanceId ||
                e.Round != round || e.Rules != save.City.Rules || e.Army != army)
                throw new InvalidDataException("Invalid opponent record.");
            if (e != null) ids.Add(e.ContentId);
        }
        for (int i = 0; i < history.Length; i++)
        {
            var h = history[i];
            if (h.Round != i+1 || h.Outcome is not ("win" or "loss" or "draw"))
                throw new InvalidDataException("Invalid round history.");
            Check(h.Snapshot, h.Round, h.Army);
        }
        if (save.Battle is { } b)
        {
            var e = b.Opponent.Entry;
            Check(e, b.Round, b.Enemy.Kit!.Army!);
            if (b.Player.Map.Seed != save.Seed || b.Player.Kit!.Round != b.Round ||
                b.Opponent.Source != (e?.Origin == SnapshotOrigin.Player ? OpponentSource.Recorded : OpponentSource.Scripted) ||
                b.Opponent.ContentId != e?.ContentId || e != null && (e.LayoutId != b.Enemy.LayoutId() ||
                    e.BuildingCount != b.Enemy.Buildings.Length || e.Gold != b.Enemy.Gold || e.Round != b.Enemy.Kit.Round) ||
                save.Result != null && (history[^1].Outcome != save.Result.Outcome || history[^1].Snapshot != e))
                throw new InvalidDataException("Encounter does not match saved battle.");
        }
        if (!ids.SetEquals(save.Encountered)) throw new InvalidDataException("Encounter IDs differ from history.");
    }
}
