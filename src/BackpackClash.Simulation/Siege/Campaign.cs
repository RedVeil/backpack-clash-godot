using System.Text.Json;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public enum Verdict { Pending, Victory, Defeat, MutualLoss }
public enum EndReason { None, KeepDestroyed, AttackersEliminated, Timeout }

public sealed record RoundResult(Verdict Verdict, EndReason Reason)
{
    internal static RoundResult Resolve(Front home, Front away, int tick)
    {
        var result = Decide(home.Keep, home.Land.City[0].MaxHealth, away.Keep, away.Land.City[0].MaxHealth,
            home.Result == Finish.Repelled && away.Result == Finish.Repelled, tick >= TickRate * Seconds);
        if (result.Verdict != Verdict.Pending)
        {
            home.Close(result.Verdict != Verdict.Victory);
            away.Close(result.Verdict != Verdict.Defeat);
        }
        return result;
    }

    internal static RoundResult Decide(int home, int homeMax, int away, int awayMax, bool exhausted, bool timeout)
    {
        var reason = home == 0 || away == 0 ? EndReason.KeepDestroyed : exhausted ? EndReason.AttackersEliminated :
            timeout ? EndReason.Timeout : EndReason.None;
        if (reason == EndReason.None) return new(Verdict.Pending, reason);
        long margin = (long)home * awayMax - (long)away * homeMax;
        return new(margin == 0 ? Verdict.MutualLoss : margin > 0 ? Verdict.Victory : Verdict.Defeat, reason);
    }
}

public enum Phase { Planning, Battle, Results }
public enum Outcome { Undecided, Victory, Defeat, Draw }

/// <summary>Frozen inputs plus a single clock reconstruct either battle. The
/// selected opponent is part of the save, independent of later library changes.</summary>
public sealed class Campaign
{
    private sealed record Order(Site Site, Geometry.GridCoord At, int First, int Second, int Staff);
    private Order[]? _orders;
    private sealed record Muster(bool Auto, int[] Targets, int[] Manual);
    private Muster? _muster;
    public bool CanRecall => _orders != null;
    public void Pin()
    {
        if (Phase != Phase.Planning) return;
        _muster = Player.Stock is { } stock ? new(stock.Auto, [.. stock.Targets], [.. stock.Manual]) : null;
        _orders = Player.City.Where(b => b.Staffing > 0 || b.Kind.Spec().Capacity > 0)
            .Select(b => new Order(b.Kind, b.At, b.First, b.Second, b.Staff)).ToArray();
    }
    public bool Recall()
    {
        if (_orders == null) return false;
        return Edit(k =>
        {
            if (_muster != null && k.Stock is { } stock)
                k = k with { Stock = stock with { Auto = _muster.Auto, Targets = [.. _muster.Targets], Manual = [.. _muster.Manual] } };
            foreach (var order in _orders)
            {
                var b = k.At(order.At);
                if (b == null || b.Kind != order.Site || b.At != order.At) continue;
                k = k.Assign(b.Id, order.Staff);
                foreach (var recipe in b.Recipes.Where(p => k.Stock == null || p < Product.Militia)) k = k.Set(b.Id, recipe, recipe is Product.Armor or Product.Guard ? order.Second : order.First);
            }
            return k;
        });
    }

    private sealed record Save(string Version, Settings Settings, int Round, Kingdom Player, SiegeSnapshot Locked,
        bool Guest, int RivalLife, Phase Phase, int Tick, Order[]? Orders, Muster? Army, PastOpponent[]? Past = null);
    private sealed record Envelope(string Data, string Check);
    private readonly SiegeArchive? _archive;
    private SiegeSnapshot _locked = null!;
    // Opposing Crown is cumulative campaign scoring, never a guest's health.
    private int _rivalLife = Crown;
    private PastOpponent[] _past = [];
    public Guid OpponentId => _locked.PlayerId;
    private Rival AiStyle => _locked.Style ?? Settings.Opponent;
    public string OpponentName => Guest
        ? OpponentId == Guid.Empty ? "Recorded" : $"Player {OpponentId.ToString("N")[..6]}"
        : $"AI {AiStyle}";
    public Settings Settings { get; }
    public Kingdom Player { get; private set; } = null!;
    internal Kingdom Cpu => _locked.Land;
    public bool Guest { get; private set; }
    public Transfer? Incoming { get; private set; }
    public int Redirected { get; private set; }
    public string? Warning { get; private set; }
    public Phase Phase { get; private set; }
    public int Round { get; private set; } = 1;
    public int Tick { get; private set; }
    public Front Home { get; private set; } = null!;
    public Front Away { get; private set; } = null!;
    public RoundResult Result { get; private set; } = new(Verdict.Pending, EndReason.None);
    public Outcome Outcome { get; private set; }
    public int HomeLife => Math.Max(0, Player.Life - (Phase == Phase.Results ? Home.Loss : 0));
    public int RivalLife => _rivalLife;
    public int AwayLife => Math.Max(0, _rivalLife - (Phase == Phase.Results ? Away.Loss : 0));
    private readonly Stack<Kingdom> _history = [];
    public bool CanUndo => Phase == Phase.Planning && _history.Count > 0;
    private Recon? _report;
    private int _level = -1;
    public Recon Report
    {
        get
        {
            if (_report == null || Player.Intel != _level)
            {
                _level = Player.Intel;
                _report = Recon.Survey(Cpu, _level);
            }
            return _report;
        }
    }

    private Campaign(Settings settings, SiegeArchive? archive, bool restore)
    {
        if (!Enum.IsDefined(settings.Scenario) || !Enum.IsDefined(settings.Opponent) || !Enum.IsDefined(settings.Level)
            || !Enum.IsDefined(settings.Economy) || !Board.Sizes.Contains(settings.Size) || settings.Reinforcement is < 50 or > 200) throw new InvalidDataException("Invalid match settings.");
        _archive = archive; Settings = settings;
        if (restore) return;
        Player = Scenarios.Start(settings);
        Lock();
    }
    public Campaign(Settings settings, SiegeArchive? archive = null) : this(settings, archive, false) { }

    private void Lock(int? batch = null)
    {
        int season = Settings.Season(Round);
        SiegeSnapshot? match = null;
        if (Settings.Library && _archive != null)
        {
            try { match = _archive.Match(Round, season, Player, _past); Warning = _archive.Warning; }
            catch (Exception e) { Warning = e.Message; }
        }
        Guest = match != null;
        _locked = match ?? Matchmaking.Generate(Settings, Round, Player, _past, batch);
        _report = null;
        Redirected = 0;
        if (!SiegeSnapshot.Matches(Player.Enemy, Cpu.Board))
        {
            var moved = Deployment.Apply(Player.Posts.Where(p => p.Attack).Select(p => Landing.Encode(p, Player.Enemy)), Cpu.Board);
            Redirected = moved.Moved;
            Player = Player.Clear(null, true) with { Posts = [.. Player.Posts.Where(p => !p.Attack), .. moved.Orders] };
        }
        Player = Player with { Target = Cpu.Board };
    }

    public bool Edit(Func<Kingdom, Kingdom> action, bool continuation = false)
    {
        if (Phase != Phase.Planning) return false;
        var next = action(Player);
        if (next == Player) return false;
        // The player cannot unlearn a report. A purchase closes the undo
        // history, but reconnecting or moving an existing guild is reversible.
        if (next.Explored != Player.Explored || next.City.Any(b => b.Kind == Site.Guild && b.Level >
            (Player.City.FirstOrDefault(x => x.Kind == Site.Guild)?.Level ?? 0)))
            _history.Clear();
        else if (!continuation || _history.Count == 0) _history.Push(Player);
        Player = next;
        return true;
    }

    public void Undo() { if (CanUndo) Player = _history.Pop(); }

    public bool Commit() => Begin(true);
    private bool Begin(bool record)
    {
        if (Phase != Phase.Planning || !new Ledger(Player).Legal || !SiegeSnapshot.Matches(Player.Enemy, Cpu.Board)) return false;
        var player = SiegeSnapshot.Freeze(Player, Round, Settings.Season(Round));
        Incoming = Deployment.Apply(_locked.Invasion, Player.Board);
        if (record && _archive != null)
        {
            try { _archive.Record(Settings, player, _locked, Guest, _rivalLife, _past); }
            catch (Exception e) { Warning = e.Message; return false; }
        }
        _history.Clear();
        Home = new(Player, Cpu with { Posts = Incoming.Orders }, Round, Settings.Reinforcement);
        Away = new(Cpu, Player, Round);
        Phase = Phase.Battle;
        Settle();
        return true;
    }

    public void Step()
    {
        if (Phase != Phase.Battle) return;
        Home.Step(); Away.Step(); Tick++;
        Settle();
    }

    private void Settle()
    {
        Result = RoundResult.Resolve(Home, Away, Tick);
        if (Result.Verdict == Verdict.Pending) return;
        Phase = Phase.Results;
        if (Round < Rounds && HomeLife > 0 && AwayLife > 0) return;
        Outcome = Compare(Player.Life - Home.Loss, _rivalLife - Away.Loss);
    }
    internal static Outcome Compare(int home, int away) => home == away ? Outcome.Draw : home > away ? Outcome.Victory : Outcome.Defeat;

    // The UI can prepare the next plan off-thread while keeping the completed
    // round available for saving until its replacement is ready.
    public Campaign PrepareNext(int? batch = null)
    {
        if (Phase != Phase.Results || Outcome != Outcome.Undecided)
            throw new InvalidOperationException("No further round.");
        var next = new Campaign(Settings, _archive, true);
        next.AdvanceFrom(this, batch);
        return next;
    }

    public bool Next()
    {
        if (Phase != Phase.Results || Outcome != Outcome.Undecided) return false;
        AdvanceFrom(this);
        return true;
    }

    private void AdvanceFrom(Campaign completed, int? batch = null)
    {
        _past = [.. completed._past, new(completed.OpponentId, completed.Cpu.Board.Seed, completed.Guest ? null : completed.AiStyle)];
        _rivalLife = completed.AwayLife;
        Player = Scenarios.Renew(completed.Player, completed.Home, completed.HomeLife, completed.Away);
        _orders = completed._orders;
        _muster = completed._muster;
        Round = completed.Round + 1;
        Lock(batch);
        Result = new(Verdict.Pending, EndReason.None);
        Home = Away = null!;
        Incoming = null; Tick = 0; Phase = Phase.Planning;
    }

    public string Capture()
    {
        string data = JsonSerializer.Serialize(new Save(SiegeSnapshot.Format, Settings, Round, Player, _locked, Guest, _rivalLife, Phase, Tick, _orders, _muster, _past), SiegeSnapshot.Json);
        return JsonSerializer.Serialize(new Envelope(data, Snapshot.Sha256Hex.Hash(data)));
    }
    public static Campaign Load(string json, SiegeArchive? archive = null)
    {
        var wrap = JsonSerializer.Deserialize<Envelope>(json, SiegeSnapshot.Json);
        if (wrap == null || Snapshot.Sha256Hex.Hash(wrap.Data) != wrap.Check) throw new InvalidDataException("Damaged siege save.");
        var s = JsonSerializer.Deserialize<Save>(wrap.Data, SiegeSnapshot.Json);
        if (s == null || s.Player.Mode != s.Settings.Economy || s.Locked.Land.Mode != s.Settings.Economy || s.Version != SiegeSnapshot.Format || s.Round != s.Locked.Round || s.Settings.Season(s.Round) != s.Locked.Season ||
            s.RivalLife is <= 0 or > Crown || s.Tick is < 0 or > Seconds * TickRate || !Enum.IsDefined(s.Phase) ||
            !SiegeSnapshot.Matches(s.Player.Enemy, s.Locked.Land.Board) || s.Player.Board.Seed != Scenarios.Seed(s.Settings, false)
            || s.Player.Board.Profile != s.Settings.Scenario || s.Player.Board.Side != s.Settings.Size)
            throw new InvalidDataException("Unknown Castle Siege save.");
        // Before opponent history was added, the default was AI only.
        // Keep the existing lock and start player matching on the next round.
        var settings = s.Past == null ? s.Settings with { Library = true } : s.Settings;
        var game = new Campaign(settings, archive, true)
        {
            Round = s.Round,
            Player = SiegeSnapshot.Check(s.Player, s.Locked.Season, s.Phase == Phase.Planning),
            _locked = s.Locked.Validate(),
            Guest = s.Guest,
            _rivalLife = s.RivalLife,
            _orders = s.Orders, _muster = s.Army, _past = s.Past ?? []
        };
        if (s.Phase != Phase.Planning)
        {
            if (!game.Begin(false)) throw new InvalidDataException("Invalid commitment.");
            for (int i = 0; i < s.Tick; i++) game.Step();
        }
        if (s.Phase != game.Phase || s.Tick != game.Tick) throw new InvalidDataException("Invalid playback.");
        return game;
    }

    internal static Campaign Watch(Settings settings, SiegeSnapshot player, SiegeSnapshot opponent, bool guest, int rivalLife, PastOpponent[]? past = null)
    {
        var game = new Campaign(settings, null, true) { Round = player.Round, Player = player.Land, _locked = opponent, Guest = guest, _rivalLife = rivalLife, _past = past ?? [] };
        if (!game.Begin(false)) throw new InvalidDataException("Invalid replay.");
        return game;
    }
}
