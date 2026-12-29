using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Rng;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Terrain;
using BackpackClash.Simulation.Territory;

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
        if (!valid || previous.Seed != next.Seed || previous.RunKey != next.RunKey)
            throw new InvalidDataException("Stale run or changed encounter.");
    }

    internal static CityState Validate(RunSave save, GameConfigRoot config, PreparedProceduralTerritory prepared)
    {
        if (save.City?.Rules == null || save.City.Map == null || save.Shop?.Kinds == null || save.Encountered == null)
            throw new InvalidDataException("Missing run or city data.");
        if (save.Schema != RunSave.Version || save.City.Rules != SnapshotRules.For(config)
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
                fight.Enemy.Kit?.Army != (fight.Opponent.Source == OpponentSource.Mirror ? match.Player : match.Enemy))))
            throw new InvalidDataException("Mismatched A3 armies.");
        var end = save.Wins == config.WinsToEnd ? RunEnd.WinCap :
            save.Losses == config.LossesToEnd ? RunEnd.LossCap : (RunEnd?)null;
        if (save.Wins < 0 || save.Wins > config.WinsToEnd || save.Losses < 0 || save.Losses > config.LossesToEnd
            || save.Round != save.Wins + save.Losses + 1 || save.Over != end.HasValue || save.EndReason != end
            || save.Over && !settled || !save.Shop.Kinds.SequenceEqual(config.IsArmies ? PrototypeA.Armies.Cards(match!.Player!) : ShopCatalog.CatalogueShop(config).Kinds)
            || save.FreeLandUnlocks < 0 || save.FreeLandUnlocks > save.City.Map.Ownership.Length
            || save.Encountered.Length > save.Round - (build || settled ? 1 : 0)
            || !save.Encountered.All(SnapshotLibrary.ValidId)
            || !save.Encountered.SequenceEqual(save.Encountered.Distinct().Order(StringComparer.Ordinal)))
            throw new InvalidDataException("Invalid run record, resources or opponent history.");

        var city = SnapshotReconstruction.Restore(save.City, config, prepared, build);
        ValidatePlayerCity(city, config, prepared, save.Seed);
        if (city.Kit != null && city.Kit.Round != save.Round)
            throw new InvalidDataException("Item shop is for another round.");
        return city;
    }

    private static void ValidatePlayerCity(CityState city, GameConfigRoot config,
        PreparedProceduralTerritory prepared, string seed)
    {
        var initial = ProceduralRunStart.CreateCity(config, prepared, seed).City;
        var start = initial.Territory.Map!;
        var map = city.Territory.Map!;
        var keep = city.Buildings[0];
        var original = initial.Buildings[0];
        if ((config.IsClash ? city.NextId < 2 : city.NextId != city.Buildings.Count + 1) || !keep.Locked ||
            (keep.Id, keep.Kind, keep.X, keep.Y, keep.Rot) != (original.Id, original.Kind, original.X, original.Y, original.Rot))
            throw new InvalidDataException("Invalid headquarters or next building ID.");
        int previous = 1;
        for (int i = 1; i < city.Buildings.Count; i++)
        {
            var b = city.Buildings[i];
            var split = b.Id.LastIndexOf('-');
            // Prototype sales leave gaps. Never reuse IDs or allow reordering.
            if (split <= 0 || !int.TryParse(b.Id[(split + 1)..], out int sequence)
                || sequence <= previous || sequence >= city.NextId || b.Id[split..] != $"-{sequence}"
                || !ShopCatalog.CanBuy(config, b.Id[..split]) && config.IsClash
                || !ShopCatalog.IsShopKind(config, b.Id[..split])
                || b.Kind != b.Id[..split] && !BuildingUpgrade.UpgradeOptions(config, b.Id[..split]).Any(u => u.Into == b.Kind))
                throw new InvalidDataException("Invalid building order or specialization.");
            previous = sequence;
        }

        // G06 can only acquire locked cells and clear owned terrain according to the terrain table.
        var table = TerrainTableRuntime.FromConfig(prepared.Procedural);
        foreach (var t in FullMapRuntime.MapTiles(start))
        {
            var current = FullMapRuntime.MapTileAt(map, new(t.X, t.Y))!.Value;
            if (t.X < map.Width && (start.Ownership[t.Y * map.Width + t.X] == '1') !=
                (map.Ownership[t.Y * map.Width + t.X] == '1'))
                throw new InvalidDataException("Starting land differs from the seed.");
            var rule = table[t.Terrain].Clearing;
            if (current.Terrain != t.Terrain && (current.State != MapTileStateKind.Owned
                || !rule.Clearable || current.Terrain != rule.Becomes))
                throw new InvalidDataException("Illegal terrain change.");
        }
    }
}
