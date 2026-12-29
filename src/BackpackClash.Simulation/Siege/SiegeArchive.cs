using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Geometry;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

/// <summary>The attacker and defender come from one checked ledger. Orientation
/// is implicit in Edge.Inward. There are no per-unit equipment modifiers.</summary>
public sealed record SiegeSnapshot(string Version, string Balance, int Frequency, int Round, int Season,
    Kingdom Land, string Control, ImmutableArray<Landing> Invasion)
{
    public const string Format = "castle-b4-1", Tuning = "frontier-1";
    internal static readonly JsonSerializerOptions Json = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    public static SiegeSnapshot Freeze(Kingdom land, int round, int season)
    {
        var result = new SiegeSnapshot(Format, Tuning, TickRate, round, season, land, land.Zone.Encode(),
            [.. land.Posts.Where(p => p.Attack).Select(p => Landing.Encode(p, land.Enemy))]);
        return result.Validate();
    }

    internal static bool Matches(Board b, Board expected) => b.Side == expected.Side && b.Seed == expected.Seed &&
        b.Profile == expected.Profile && b.Tiles.SequenceEqual(expected.Tiles) && b.Settlements.SequenceEqual(expected.Settlements);

    internal static Kingdom Check(Kingdom k, int season, bool planning)
    {
        foreach (var b in new[] { k.Board, k.Enemy })
            if (!Matches(b, Board.Create(b.Seed, b.Side, b.Profile))) throw new InvalidDataException("Invalid geography.");
        if (k.Explored.IsDefault || k.Explored.Length != k.Map.Length || k.Explored.Any(x => x > 1) ||
            k.Surveys < 0 || k.Surveys > k.Map.Length || k.Stock != null && (!k.Stock.Valid() || k.Allowance != 0 ||
            k.Walls != 0 || k.Shortage(default) != null || season == 1 && !k.Stock.Opening.SequenceEqual(Stores.Start.Opening)))
            throw new InvalidDataException("Invalid stockpile or survey.");
        if (k.Target == null || k.Life is <= 0 or > Crown || k.Allowance < 0 || k.Walls is < 0 or > BasicWalls ||
            k.TaxGrant is < 0 or > TaxCap || season == 1 && k.TaxGrant != 0 ||
            (k.City.IsEmpty ? (!planning || season > 1) : k.City[0].Kind != Site.Keep))
            throw new InvalidDataException("Invalid kingdom.");
        var seen = new HashSet<GridCoord>();
        int id = 0;
        foreach (var b in k.City)
        {
            var spec = b.Kind.Spec();
            bool guild = b.Kind == Site.Guild;
            if (b.Id != ++id || id > 1 && b.Kind == Site.Keep || b.Rotation is < 0 or > 3 ||
                b.First < 0 || b.First > spec.Capacity || b.Second < 0 || b.Second > spec.Capacity ||
                b.Second > 0 && b.Kind is not (Site.Smith or Site.Barracks) ||
                b.Staff < 0 || b.Staff > b.Staffing || b.Investment < 0 ||
                (guild ? b.Level is < 1 or > 5 || !Enumerable.Range(1, b.New ? 1 : b.Level).Any(start =>
                    GuildCost.Skip(start + 1).Take(b.Level - start).Sum() == b.Investment) : b.Level != 0 || b.Investment != 0) ||
                !b.New && season == 1 || b.Scar && (b.New || b.Kind == Site.Keep) ||
                (guild ? b.Upgrades < 0 || b.Upgrades >= b.Level ||
                    GuildCost.Skip(b.Level - b.Upgrades + 1).Take(b.Upgrades).Sum() != b.Investment : b.Upgrades != 0) ||
                b.Surveyed && (!b.New || !Kingdom.Reveals(b.Kind)) ||
                (k.Stock != null ? b.PaidStone != 0 || b.Scar || b.Recipes.Any(p => p >= Product.Militia && b.Order(p) > 0) :
                    b.New && b.Kind.Barrier() && spec.Stone == 0 ? b.PaidStone is < 0 or > 1 : b.PaidStone != (b.New ? spec.Stone : 0)) ||
                b.Kind == Site.Keep && !k.Board.CanFound(b.At) ||
                b.Cells.Any(c => !k.Known(c) || !seen.Add(c) || !Kingdom.Fits(b.Kind, k.GroundAt(c)))) throw new InvalidDataException("Invalid building.");
        }
        if (k.City.Count(b => b.Kind.Barrier()) > WallLimit || k.City.Count(b => b.Kind.Tower()) > TowerLimit ||
            k.City.Count(b => b.Kind == Site.Guild) > 1 ||
            k.Stock == null && (k.Surveys * Treasury.SurveyPoints + k.City.Sum(b => (b.New ? b.Kind.Spec().Cost : 0) + b.Investment) + k.Allowance != (season == 1 ? Opening : Budget + k.TaxGrant) ||
            k.City.Count(b => b.New && b.Kind.Barrier() && b.PaidStone == 0) + k.Walls != BasicWalls))
            throw new InvalidDataException("Invalid construction grant.");
        if (k.Posts.Any(p => !Troops.Contains(p.Unit) || (p.Attack ? !Deployment.Entry(p, k.Enemy) : p.Cells.Any(c => !k.Board.Interior(c)))))
            throw new InvalidDataException("Invalid orders.");
        var checkedLand = k.Reflow();
        if (checkedLand.Discover().Explored != k.Explored || !k.City.SequenceEqual(checkedLand.City) || !planning && !new Ledger(checkedLand).Legal)
            throw new InvalidDataException("Invalid territory or production.");
        return checkedLand;
    }

    public SiegeSnapshot Validate()
    {
        if (Version != Format || Balance != Tuning || Frequency != TickRate || Round is < 1 or > Rounds || Season < Round || Season > Round + 4)
            throw new InvalidDataException("Incompatible siege recording.");
        var land = Check(Land, Season, false);
        if (Control != land.Zone.Encode() || !Invasion.SequenceEqual(land.Posts.Where(p => p.Attack).Select(p => Landing.Encode(p, land.Enemy))))
            throw new InvalidDataException("Invalid snapshot deployment.");
        return this with { Land = land };
    }
}

public record Recording(string Key, int Seed, int Round, int Season, Economy Economy, string? Version, string? Balance);
public sealed class SiegeArchive(ISnapshotStore store)
{
    private sealed record Pair(Settings Settings, SiegeSnapshot Player, SiegeSnapshot Opponent, bool Guest, int RivalLife);
    public string? Warning { get; private set; }
    public void Record(Settings settings, SiegeSnapshot player, SiegeSnapshot opponent, bool guest, int rivalLife)
    {
        var data = JsonSerializer.Serialize(new Pair(settings, player, opponent, guest, rivalLife), SiegeSnapshot.Json);
        string key = Sha256Hex.Hash(data);
        store.PutOnce("city-" + key, data);
        store.PutOnce("record-" + key, JsonSerializer.Serialize(new Recording(key, player.Land.Board.Seed, player.Round, player.Season, player.Land.Mode, player.Version, player.Balance)));
    }
    public IEnumerable<Recording> List()
    {
        foreach (var id in store.OccurrenceKeys().Order(StringComparer.Ordinal))
        {
            Recording? r;
            try
            {
                r = JsonSerializer.Deserialize<Recording>(store.Read(id));
                if (r == null || r.Version != SiegeSnapshot.Format || r.Balance != SiegeSnapshot.Tuning || id != "record-" + r.Key) throw new InvalidDataException("Bad recording index.");
            }
            catch (Exception e) { Warning = e.Message; continue; }
            yield return r;
        }
    }

    private Pair Read(Recording r)
    {
        string json = store.Read("city-" + r.Key);
        if (Sha256Hex.Hash(json) != r.Key) throw new InvalidDataException("Recording checksum failed.");
        var p = JsonSerializer.Deserialize<Pair>(json, SiegeSnapshot.Json) ?? throw new InvalidDataException();
        if (p.Settings.Economy != r.Economy || p.Player.Land.Mode != r.Economy || p.Opponent.Land.Mode != r.Economy || p.RivalLife is <= 0 or > Crown || p.Player.Round != r.Round || p.Player.Season != r.Season || p.Opponent.Round != r.Round || p.Opponent.Season != r.Season ||
            p.Player.Land.Board.Seed != r.Seed || p.Settings.Season(r.Round) != r.Season ||
            !SiegeSnapshot.Matches(p.Player.Land.Enemy, p.Opponent.Land.Board)) throw new InvalidDataException("Wrong recording.");
        return p with { Player = p.Player.Validate(), Opponent = p.Opponent.Validate() };
    }

    public Campaign Replay(Recording r)
    {
        var p = Read(r);
        return Campaign.Watch(p.Settings, p.Player, p.Opponent, p.Guest, p.RivalLife);
    }

    internal SiegeSnapshot? Match(int round, int season, int seed, Economy economy)
    {
        foreach (var r in List().Where(x => x.Economy == economy && x.Seed != seed && x.Round == round && x.Season == season)
            .OrderBy(x => Sha256Hex.Hash($"{seed}-{x.Key}"), StringComparer.Ordinal))
        {
            try { return Read(r).Player; }
            catch (Exception e) { Warning = e.Message; }
        }
        return null;
    }
}
