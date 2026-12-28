using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege
{
    private void BattleDesk()
    {
        Box(0, 0, 1280, 64, Ink);
        Text($"SIEGE   /   {_game.Round} of {Rounds}", 22, 8, 18, Gold);
        Text($"Crown    {_game.HomeLife}   vs   {_game.AwayLife}", 22, 34, 13, Pale);
        Text($"{_game.Tick / 10:D2}s   /   {Seconds}s", 207, 16, 20, Pale);
        Bar(202, 48, 134, 4, _game.Tick / (float)(Seconds * TickRate), Gold);
        Btn(_paused ? "Resume" : "Pause", 366, 13, 105, 38, () => _paused = !_paused, Blue, _paused, "", 15, !Fighting);
        int x = 483;
        foreach (int speed in new[] { 1, 2, 4, 8 })
        {
            Btn($"{speed}×", x, 13, 57, 38, () => _speed = speed, Gold, _speed == speed);
            x += 62;
        }
        if (!Fighting) Btn("Battle results", 745, 13, 170, 38, () => _overlay = Overlay.Report, Gold, true);
        else Text("Space pauses   •   Wheel zooms   •   Middle drag pans", 748, 21, 14, Muted);
        Btn("New match", 1132, 13, 129, 38, NewMatch);
        if (_max != false) FrontCard(_game.Away, true, 64);
        if (_max != true) FrontCard(_game.Home, false, _max.HasValue ? 64 : 392);
        if (_error != "") Tag(new(510, 86), _error, Red);
    }

    private void FrontCard(Front f, bool away, int y)
    {
        var tint = away ? Red : Blue;
        Box(1030, y, 250, WindowHeight, Panel);
        Box(0, y, 1280, 2, Line);
        Box(1030, y, 3, WindowHeight, tint);
        Text(away ? "INVASION" : "DEFENSE", 1046, y + 13, 17, Pale);
        Text(f.Result == Finish.Fighting ? "LIVE" : f.Result.ToString().ToUpperInvariant(), 1160, y + 16, 13,
            f.Result == Finish.Fighting ? Green : Gold, 103, HorizontalAlignment.Right);
        Text($"{(away ? "Enemy" : "Your")} Keep   {f.Keep} / {Site.Keep.Spec().Health}", 1046, y + 46, 15, tint);
        Bar(1047, y + 72, 215, 8, f.Keep / (float)Site.Keep.Spec().Health, tint);
        Text($"Our troops    {(away ? f.Raiders : f.Defenders)}", 1046, y + 94, 14, Blue);
        Text($"Enemy   {(away ? f.Defenders : f.Raiders)}", 1172, y + 94, 14, Red);
        Text($"Raids  {f.Raids}      Breaches  {f.Breaches}", 1046, y + 121, 14, Pale);
        Text(f.Result == Finish.Fighting ? "FIELD REPORT" : $"FINISHED AT  {f.Tick / 10f:0.0}s", 1046, y + 153, 12, Gold);
        int line = y + 176;
        foreach (var e in f.Events.Reverse().Take(_max.HasValue ? 13 : 3))
        {
            string action = !e.Destroyed ? "hit" : e.Site.Kind.Barrier() ? "breach" :
                e.Site.Kind < Site.Wall ? "−25%" : "lost";
            Btn($"{e.Tick / 10}s   {e.Site.Kind.Title()}   •   {action}", 1046, line, 216, 26, () =>
            {
                _away = away;
                Focus(e.Site.At);
            }, e.Destroyed ? Gold : Pale, false, "", 13);
            line += 29;
        }
        if (f.Events.Count == 0) Text("No structures hit yet.", 1046, line, 14, Muted);
        var cy = y + WindowHeight - 49;
        Btn("−", 1046, cy, 32, 33, () => { _away = away; Zoom(.8f, Center); });
        Btn("+", 1082, cy, 32, 33, () => { _away = away; Zoom(1.25f, Center); });
        Btn("Fit", 1118, cy, 45, 33, () => { _away = away; Fit(); });
        Btn(_max.HasValue ? "Both" : "Expand", 1167, cy, 95, 33, () =>
        {
            Expand(away);
        }, Gold, _max.HasValue);
    }

    private void Dialog()
    {
        Box(214, 79, 852, 563, Line);
        Box(216, 81, 848, 559, Panel);
        Box(216, 81, 848, 4, Gold);
        if (_overlay != Overlay.Recovery)
            Btn("Close", 962, 102, 81, 33, () => _overlay = Overlay.None);
        switch (_overlay)
        {
            case Overlay.Report: Report(); break;
            case Overlay.New: Setup(); break;
            case Overlay.Help: Help(); break;
            case Overlay.Confirm:
                Text($"Commit round {_game.Round}", 254, 111, 28, Gold);
                Text("Both plans freeze together. The two sieges run at the same time.", 255, 172, 18, Pale);
                Text("POSTS", 255, 230, 14, Muted);
                Text("Home", 522, 230, 14, Blue);
                Text("Invasion", 685, 230, 14, Red);
                Text("Unused", 851, 230, 14, Gold);
                int y = 264;
                foreach (var type in Troops)
                {
                    Text(type.ToString(), 255, y, 18, Pale);
                    Text(_ledger.Assigned(type, false).ToString(), 522, y, 18, Pale);
                    Text(_ledger.Assigned(type, true).ToString(), 685, y, 18, Pale);
                    Text(_ledger.Left(type).ToString(), 851, y, 18, Pale);
                    y += 39;
                }
                Text($"{_ledger.Idle} troops, {_game.Player.Allowance} build points and all surplus goods expire.", 255, 483, 17, Gold);
                Text(_game.Player.Posts.All(p => !p.Attack) ? "No invasion • lose 8 extra crown health!" : "Destroyed sites lose 25% next round. Orders stay in place.", 255, 516, 16, Pale);
                Btn("Begin both sieges", 728, 562, 291, 48, Fight, Gold, true, "", 18);
                break;
            case Overlay.Recovery:
                Text("Save unavailable", 255, 127, 24, Red);
                Text("Castle Siege could not read this save. Start a new match to archive it.", 255, 220, 17, Pale);
                Btn("Archive and start", 255, 321, 242, 42, Start, Gold, true);
                break;
        }
    }

    private void Setup()
    {
        Text("New match", 254, 105, 26, Gold);
        Btn("Swap maps", 789, 102, 156, 33, () => _settings = _settings with { SwapMaps = !_settings.SwapMaps }, Blue, _settings.SwapMaps);
        Text("KINGDOM", 255, 170, 14, Muted);
        string[] titles = ["Empty kingdom", "Quick opening", "Exposed iron", "Open farmland", "Mountain fort", "River realm", "Grand siege"];
        int i = 0;
        foreach (var scenario in Enum.GetValues<Scenario>())
        {
            Btn(titles[i], 389 + i % 4 * 158, 158 + i / 4 * 43, 152, 37,
                () => _settings = _settings with { Scenario = scenario }, Blue, _settings.Scenario == scenario);
            i++;
        }
        Text("MAP SEED", 255, 269, 14, Muted);
        int x = 389;
        foreach (int seed in Seeds)
        {
            Btn(seed.ToString(), x, 260, 145, 38, () => _settings = _settings with { Seed = seed }, Blue, _settings.Seed == seed);
            x += 152;
        }
        Btn(Seeds.Contains(_settings.Seed) ? "Roll map" : $"Roll  /  {_settings.Seed}", x, 260, 169, 38,
            () => _settings = _settings with { Seed = (int)GD.RandRange(100, 99999) }, Blue, !Seeds.Contains(_settings.Seed));
        Text("OPPONENT", 255, 330, 14, Muted);
        x = 389;
        foreach (var style in Enum.GetValues<Rival>())
        {
            Btn(style.ToString(), x, 320, 120, 38, () => _settings = _settings with { Opponent = style }, Red, _settings.Opponent == style);
            x += 126;
        }
        string[] tactic = ["Fast assault with cavalry", "Fortified economy and stone walls", "Armored infantry columns", "Ranged defense and counterfire", "Rams and breach tactics"];
        Text(tactic[(int)_settings.Opponent], 389, 366, 15, Pale);
        Text("DIFFICULTY", 255, 418, 14, Muted);
        x = 389;
        foreach (var level in Enum.GetValues<Difficulty>())
        {
            Btn(level.ToString(), x, 408, 202, 39, () => _settings = _settings with { Level = level }, Gold, _settings.Level == level);
            x += 210;
        }
        Text(_settings.Seasons == 0 ? "Start with a free Keep, 60 construction points and 15 free defenses." :
            $"Editable preset   •   Both sides have built for {_settings.Seasons} {(_settings.Seasons == 1 ? "season" : "seasons")}. Inspect orders before committing.", 255, 478, 16, Pale);
        Text("Starting replaces the current match and save.", 255, 555, 15, Muted);
        Btn("Start match", 758, 543, 245, 48, Start, Gold, true, "", 18);
    }

    private void Help()
    {
        Text("Field guide", 253, 104, 27, Gold);
        var lines = new (string, string)[] {
            ("OBJECTIVE","Keep more crown health after seven rounds. At zero, the match ends."),
            ("BUILD","60 points, then 25 per round. Cover 1–4 matching tiles per collector."),
            ("SUPPLY","Mine → Smith → Weapons + Armor. Forest → Bowyer → Bows."),
            ("RECRUIT","Use Orders or + for a recruit with inputs. Shift-click + for up to five."),
            ("REPAIR","Damage costs 25% for one round, rounded down. Edit red orders or use Trim."),
            ("DEPLOY","Pick a row to paint. Box fills a rectangle. Attack % replaces both layouts."),
            ("EDIT","Right-drag erases. Esc cancels. Ctrl+Z undoes. R rotates. F fits."),
            ("DEFEND","15 free palisades or gates. Right-drag to remove. Mountains block fire."),
            ("ATTACK","Aim your column at a pocket. Rams breach walls. Archers shoot from range."),
            ("DAMAGE","Keep hits cost up to 22 health. Raids cost 2 each, plus round pressure."),
            ("TIES","Both scores count at timeout. Overkill breaks double defeats. Equal scores draw.")
        };
        int y = 168;
        foreach (var (label, description) in lines)
        {
            Text(label, 254, y, 13, Blue);
            Text(description, 374, y, 15, Pale, 666);
            y += 39;
        }
        Text("Wheel zooms   •   Middle drag or WASD pans   •   Space pauses both sieges", 254, 595, 15, Gold);
    }

    private void Report()
    {
        bool end = _game.Outcome != Outcome.Undecided;
        Text(end ? $"Match over   /   {_game.Outcome}" : $"Round {_game.Round}   /   Aftermath", 250, 102, 26, Gold);
        Text($"Both sieges resolved in {_game.Tick / 10f:0.0}s   •   Crown losses are capped at 42 per round.", 251, 148, 15, Muted);
        ReportCard(_game.Home, false, 250);
        ReportCard(_game.Away, true, 645);
        Btn("Home damage", 251, 311, 173, 33, () => { _reportAway = false; _reportScroll = 0; }, Blue, !_reportAway);
        Btn("Enemy damage", 430, 311, 173, 33, () => { _reportAway = true; _reportScroll = 0; }, Red, _reportAway);
        Text(end ? "Final damage" : "Next round   /   25% loss, rounded down", 626, 318, 13, Muted);
        Btn("↑", 955, 311, 32, 33, () => _reportScroll--);
        Btn("↓", 994, 311, 32, 33, () => _reportScroll++);
        var field = _reportAway ? _game.Away : _game.Home;
        var list = field.Events.Where(e => !e.Destroyed).OrderBy(e => field.Health(e.Site) > 0).ToArray();
        _reportScroll = Math.Clamp(_reportScroll, 0, Math.Max(0, list.Length - 6));
        int y = 359;
        foreach (var item in list.Skip(_reportScroll).Take(6))
        {
            var b = item.Site;
            var spec = b.Kind.Spec();
            int hp = field.Health(b);
            string impact = end ? $"{b.MaxHealth - hp} damage" :
                hp > 0 ? "Repaired • full output" :
                spec.Yield > 0 ? $"{spec.Source}    {b.Output(field.Land)} → {(b with { Scar = true }).Output(field.Land)}" :
                spec.Capacity > 0 ? $"Capacity    {b.Limit} → {(b with { Scar = true }).Limit}" :
                b.Kind == Site.Keep ? "Restored • crown damage stays" : $"Strength    {(b with { Scar = true }).MaxHealth} HP";
            if (Area(250, y, 779, 28, () => { _overlay = Overlay.None; MapTo(_reportAway); Focus(b.At); })) Box(250, y, 779, 28, Line);
            Text($"{b.Kind.Title()} #{b.Id}   {b.At}", 255, y, 15, Pale);
            Text(hp > 0 ? $"Hit • {hp} HP" : "Destroyed", 521, y, 15, hp > 0 ? Muted : Red);
            Text(impact, 711, y, 15, Gold);
            y += 30;
        }
        if (list.Length == 0) Text("No buildings were hit.", 254, y, 15, Pale);
        Text(list.Length > 6 ? $"Wheel for more • {_reportScroll + 1}–{_reportScroll + 6} of {list.Length}" : "Click a site to inspect the field.", 253, 559, 14, Muted);
        Text(end ? "Both fronts count • overkill breaks ties." : "Sites rebuild. A safe round clears raid damage.", 253, 586, 14, Pale);
        Btn(end ? "Play again" : "Next round  →", 764, 555, 262, 49, Next, Gold, true, "", 18);
    }

    private void ReportCard(Front f, bool away, int x)
    {
        Box(x, 184, 382, 110, Ink);
        Text($"{(away ? "ENEMY" : "HOME")}    /    {f.Result}    •    {f.Tick / 10f:0.0}s", x + 13, 193, 16, away ? Red : Blue);
        string damage = f.KeepDamage == 0 ? "Keep intact" : $"Keep −{f.KeepDamage} HP";
        string raids = f.Raids == 1 ? "1 raid" : $"{f.Raids} raids";
        string breaches = f.Breaches == 1 ? "1 breach" : $"{f.Breaches} breaches";
        Text($"{damage}   •   {raids}   •   {breaches}", x + 13, 222, 14, Pale);
        Text($"Crown  {f.Land.Life} → {Math.Max(0, f.Land.Life - f.Loss)}   (−{f.Loss})", x + 13, 246, 14, Gold);
        string extra = f.Loss > f.Land.Life ? $"   •   {f.Loss - f.Land.Life} overkill" : "";
        Text($"{f.KeepLoss} Keep + {f.RaidLoss} raids + {f.Pressure} pressure{extra}", x + 13, 268, 13, Muted);
    }
}
