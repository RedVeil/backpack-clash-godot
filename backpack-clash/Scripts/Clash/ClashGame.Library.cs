using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;
using BackpackClash.Simulation.Territory;
using Godot;

namespace BackpackClash.Clash;

public partial class ClashGame
{
    private string CitySummary() => $"{Run.City.Buildings.Count} sites   ·   {Kit.Levels.Count(l => l.Level == 3)} level III   ·   " +
        $"{Kit.Items.Count(i => i.Site != null)} equipped   ·   {Map.Acquired / 9} sectors added";

    private void HistoryPanel(int x, int y, int width, bool compact)
    {
        Box(x, y, width, 518, Ink, Edge);
        Text("ENCOUNTERS", x + 19, y + 36, 15, Gold);
        if (Run.History.IsEmpty) Text("Your first battle is ahead.", x + 19, y + 95, 16, Muted);
        foreach (var h in Run.History)
        {
            int top = y + 74 + (h.Round - 1) * 61;
            var alias = h.Snapshot?.Alias ?? "Sandbox";
            var record = !compact && h.Snapshot is { } e ? $"   ·   {e.Wins}–{e.Losses}" : "";
            Text($"R{h.Round}    {alias}{record}", x + 19, top, 16, Paper, width - 106);
            Text(h.Outcome.ToUpperInvariant(), x + width - 73, top, 14, h.Outcome == "win" ? Mint : Red);
            Text($"{h.Army.Race}   /   {Armies.Leader(h.Army.Commander).Name}", x + 19, top + 22, 14, Muted, width - 36);
            Box(x + 18, top + 34, width - 36, 1, Edge);
        }
    }

    private void DrawHistory()
    {
        _buttons.Clear();
        Box(0, 0, 1280, 720, new Color(0, 0, 0, .60f));
        HistoryPanel(410, 92, 460, false);
        Button("Back    /    Esc", 410, 621, 460, 43, () => _history = false, primary: true);
    }

    private void CityPanel()
    {
        Box(992, 100, 265, 518, Ink, Edge);
        Text("FINAL CITY", 1010, 136, 15, Gold);
        int y = 172;
        foreach (var group in Run.City.Buildings.GroupBy(b => b.Kind).Take(18))
        {
            Text($"{group.Count()}   {_config.Buildings[group.Key].Label}", 1010, y, 14, Paper, 224);
            y += 24;
        }
    }

    private int _sitePage;
    private int _roundFilter, _leaderFilter, _originFilter, _index;
    private SnapshotOccurrence? _inspected;
    private CityState? _sample;
    private string _trial = "";

    private void DrawLibrary()
    {
        var all = _library.Entries;
        var valid = all.Where(e => _library.Status(e, _config) == SnapshotStatus.Compatible).ToArray();
        int total = all.Count + _library.Unreadable;
        int local = all.Count(e => e.Origin == SnapshotOrigin.Player);
        Text("OFFLINE SNAPSHOTS    /    DEVELOPER", 38, 44, 20, Gold);
        Button("Reset test", 789, 19, 144, 37, () =>
        {
            _trial = "";
            _roundFilter = _originFilter = _leaderFilter = _index = 0;
            RefreshLibrary();
        });
        Button("Refresh", 944, 19, 136, 37, RefreshLibrary);
        Button("Back    /    Esc", 1090, 19, 151, 37, () => _inspect = false);
        Text($"{total} total     ·     {all.Count - local} generated     ·     {local} local     ·     {valid.Length} compatible     ·     " +
            $"{total - valid.Length} invalid or incompatible     ·     {valid.DistinctBy(e => e.RunId).Count()} sources", 38, 82, 17, Paper, 1195);
        Box(35, 110, 400, 569, Panel, Edge);
        Text("ROUND    /    RECORDS", 55, 143, 14, Gold);
        for (int r = 1; r <= 7; r++)
        {
            var pool = valid.Where(e => e.Round == r).ToArray();
            int y = 144 + 29 * r;
            Text($"R{r}    {pool.Length}", 55, y, 15, Mint);
            Text(string.Join("    ", pool.GroupBy(e => e.Wins).OrderByDescending(g => g.Key)
                .Select(g => $"{g.Key}–{r - 1 - g.Key}  ({g.Count()})")), 143, y, 14, Paper, 274);
        }
        foreach (var race in Enum.GetValues<Race>())
        {
            int y = 390 + (int)race * 96;
            Text($"{race}    {valid.Count(e => e.Army!.Race == race)}", 55, y, 15, Livery(race));
            foreach (var a in Armies.For(race))
            {
                y += 21;
                Text($"{a.Name}     {valid.Count(e => e.Army!.Commander == a.Id)}", 70, y, 14, Muted);
            }
        }
        void Filter() { _index = 0; _trial = ""; }
        Button(_roundFilter == 0 ? "All rounds" : $"Round {_roundFilter}", 459, 110, 168, 38,
            () => { _roundFilter = (_roundFilter + 1) % 8; Filter(); });
        Button(_leaderFilter == 0 ? "All commanders" : Armies.Leaders[_leaderFilter - 1].Name, 636, 110, 220, 38,
            () => { _leaderFilter = (_leaderFilter + 1) % 10; Filter(); });
        Button(new[] { "All origins", "Generated", "Local" }[_originFilter], 865, 110, 189, 38,
            () => { _originFilter = (_originFilter + 1) % 3; Filter(); });
        var list = valid.Where(e => (_roundFilter == 0 || e.Round == _roundFilter) &&
            (_leaderFilter == 0 || (int)e.Army!.Commander + 1 == _leaderFilter) &&
            (_originFilter == 0 || (e.Origin == SnapshotOrigin.Player) == (_originFilter == 2)))
            .OrderBy(e => e.Round).ThenBy(e => e.RunId, StringComparer.Ordinal).ToArray();
        Button("‹", 1064, 110, 79, 38, () => _index += list.Length - 1);
        Button("›", 1153, 110, 87, 38, () => _index++);
        if (list.Length == 0) { Text("No matching snapshots.", 466, 195, 17, Muted); return; }
        _index %= list.Length;
        var entry = list[_index];
        if (_inspected != entry)
        {
            _sitePage = 0;
            _inspected = entry;
            _sample = _library.Load(entry, _config, _prepared);
            _trial = "";
        }
        if (_sample is not { } city) { Text("Invalid snapshot. See log.", 466, 195, 17, Red); return; }
        Text($"{_index + 1} / {list.Length}      {entry.Alias}    ·    {entry.Army!.Race}    /    {Armies.Leader(entry.Army.Commander).Name}", 462, 190, 20, Mint, 770);
        Text($"R{entry.Round}    {entry.Wins}–{entry.Losses}   ·   {city.Gold}g   ·   {entry.Credits} credits   ·   {city.Territory.Map!.Seed}", 462, 220, 15, Muted, 770);
        Box(458, 243, 781, 366, Panel, Edge);
        _center = new(15, 15);
        _pan = new(393, 113);
        _size = 6.8f;
        foreach (var t in FullMapRuntime.MapTiles(city.Territory.Map!).Where(t => t.X < 30))
            Tile(new(t.X, t.Y), t.Terrain, t.State == MapTileStateKind.Owned, false);
        foreach (var b in city.Buildings.OrderBy(b => b.X + b.Y))
            Icon(b.Kind, At(b.X, b.Y), .45f, Livery(entry.Army.Race));
        int step = Math.Min(24, 335 / Math.Min(18, city.Buildings.Count)), top = 263;
        if (city.Buildings.Count > 18)
            Button($"Sites   {_sitePage + 1} / {(city.Buildings.Count + 17) / 18}   ›", 1048, 194, 182, 32,
                () => _sitePage = (_sitePage + 1) % ((city.Buildings.Count + 17) / 18));
        foreach (var b in city.Buildings.Skip(18 * _sitePage).Take(18))
        {
            var items = string.Join(", ", city.Kit!.On(b.Id).Select(i => i.Kind));
            Text($"{_config.Buildings[b.Kind].Label}  {city.Kit.Level(b.Id)}   {items}", 896, top, Math.Min(14, step - 1), Paper, 328);
            top += step;
        }
        Button("Test vs Quick start", 458, 631, 216, 44, () =>
        {
            var probe = (_choice with { Opening = Opening.Quick, Enemy = null }).Start(_config, _prepared);
            var pair = MatchmakingContext.FromRun(probe).Prepare(city, new(OpponentSource.Scripted, null, "Inspection"));
            if (pair.Result is BattlePreparationResult.Ok ok)
            {
                var fight = new BattleSession(ok.Context).RunToCompletion();
                _trial = $"{probe.City.Kit!.Army!.Commander}   /   {fight.Outcome} in {fight.Duration:0.0}s   ·   No settlement";
            }
            else _trial = "Cannot prepare this matchup.";
        });
        Text(_trial == "" ? "Uses setup army and seed. No saves or recordings." : _trial, 694, 660, 15, Muted, 540);
    }
}
