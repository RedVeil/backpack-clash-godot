using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege
{
    private void BattleDesk()
    {
        Text($"{_game.Tick / 10:D2}s   /   {Seconds}s", 972, 80, 22, Gold);
        Btn(_paused ? "Resume" : "Pause", 1168, 80, 96, 34, () => _paused = !_paused, Blue, _paused, "Space • shared clock", 14, !Fighting);
        int x = 971;
        foreach (int speed in new[] { 1, 2, 4, 8 })
        {
            Btn($"{speed}×", x, 126, 69, 32, () => _speed = speed, Gold, _speed == speed);
            x += 75;
        }
        FrontCard(_game.Home, false, 175);
        FrontCard(_game.Away, true, 305);
        Text("FIELD REPORT   /   " + (_away ? "INVASION" : "HOME"), 972, 447, 14, Gold);
        int y = 478;
        foreach (var e in Field.Events.AsEnumerable().Reverse().Take(5))
        {
            string action = e.Destroyed ? e.Site.Kind.Barrier() ? "breached" : "lost" : "under attack";
            string text = $"{e.Tick / 10}s   {e.Site.Kind.Title()} #{e.Site.Id}  •  {action}";
            Btn(text, 970, y, 294, 29, () => Focus(e.Site.At), e.Destroyed ? Red : Pale, false, "Locate this site", 13);
            y += 32;
        }
        if (Field.Events.Count == 0) Text("No structures hit yet.", 971, 479, 14, Muted);
        if (Fighting)
        {
            Btn(_follow ? "Tracking invaders" : "Follow invaders", 970, 653, 294, 44, () => _follow = !_follow, Blue, _follow);
        }
        else Btn("Battle results", 970, 653, 294, 44, () => _overlay = Overlay.Report, Gold, true);
    }

    private void FrontCard(Front f, bool away, int y)
    {
        var tint = away ? Red : Blue;
        Box(970, y, 294, 119, Ink);
        if (_away == away) Box(970, y, 3, 119, tint);
        Area(970, y, 294, 119, () => MapTo(away), "Switch view • both sieges run together");
        Text(away ? "INVASION" : "HOME", 984, y + 9, 14, tint);
        Text(f.Result.ToString(), 1130, y + 9, 14, Pale);
        Bar(984, y + 39, 261, 8, f.Keep / (float)Site.Keep.Spec().Health, tint);
        Text($"Keep {f.Keep}    •    Raids {f.Raids}    •    Breaches {f.Breaches}", 984, y + 55, 13, Pale);
        Text($"Invaders {f.Raiders}    /    Defenders {f.Defenders}", 984, y + 82, 14, Muted);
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
                Text(_game.Player.Posts.All(p => !p.Attack) ? "No invasion • lose 8 extra crown health!" : "Destroyed sites lose 50% next round. Orders stay in place.", 255, 516, 16, Pale);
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
        Text("New match", 254, 109, 28, Gold);
        Text("Fight for seven rounds or until a crown falls.", 255, 156, 16, Muted);
        Text("SCENARIO", 255, 209, 14, Muted);
        Btn("Quick opening", 421, 197, 225, 42, () => _settings = _settings with { Midgame = false }, Blue, !_settings.Midgame);
        Btn("Exposed iron • midgame", 656, 197, 271, 42, () => _settings = _settings with { Midgame = true }, Blue, _settings.Midgame);
        Text("MAP SEED", 255, 279, 14, Muted);
        int x = 421;
        foreach (int seed in Seeds)
        {
            Btn(seed.ToString(), x, 268, 162, 42, () => _settings = _settings with { Seed = seed }, Blue, _settings.Seed == seed);
            x += 172;
        }
        Text("OPPONENT", 255, 348, 14, Muted);
        Btn("Raiders • fast assault", 421, 336, 225, 42, () => _settings = _settings with { Opponent = Rival.Raiders }, Red, _settings.Opponent == Rival.Raiders);
        Btn("Wardens • archers & walls", 656, 336, 271, 42, () => _settings = _settings with { Opponent = Rival.Wardens }, Red, _settings.Opponent == Rival.Wardens);
        Text("DIFFICULTY", 255, 416, 14, Muted);
        x = 421;
        foreach (var level in Enum.GetValues<Difficulty>())
        {
            Btn(level.ToString(), x, 405, 162, 42, () => _settings = _settings with { Level = level }, Gold, _settings.Level == level);
            x += 172;
        }
        Text(_settings.Opponent == Rival.Raiders
            ? "Raiders target your iron mine early. Red arrows mark incoming sectors."
            : "Wardens invest in towers and archers. Bring rams to breach their line.", 255, 480, 16, Pale);
        Text("Starting replaces this match. All plans are editable.", 255, 555, 15, Muted);
        Btn("Start match", 758, 543, 245, 48, Start, Gold, true, "", 18);
    }

    private void Help()
    {
        Text("Field guide", 253, 104, 27, Gold);
        var lines = new (string, string)[] {
            ("OBJECTIVE","Keep more crown health after seven rounds. At zero, the match ends."),
            ("BUILD","Spend 10 points each round. Collectors need 1–4 matching tiles."),
            ("SUPPLY","Mine → Smith → Weapons + Armor. Forest → Bowyer → Bows."),
            ("RECRUIT","Use Orders or + for one recruit with inputs. Militia and bows need no iron."),
            ("REPAIR","Click red goods to cut orders. Damage halves output for one round, rounded down."),
            ("DEPLOY","Choose a row. Drag at home or Tab to paint on the enemy landing strip."),
            ("EDIT","Right-drag erases. Esc cancels. Ctrl+Z undoes. R rotates. F fits."),
            ("DEFEND","Red arrows show landing sectors. Troops stay local. Gates let allies through."),
            ("ATTACK","Aim your column at a pocket. Rams breach walls. Archers shoot from range."),
            ("DAMAGE","Keep hits cost up to 22 health. Raids cost 3 each, plus round pressure."),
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
        Text(end ? "Final damage" : "Next round   /   50% loss, rounded down", 626, 318, 13, Muted);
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
                b.Kind == Site.Keep ? "Restored • crown damage stays" : $"Strength    {spec.Health / 2} HP";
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
