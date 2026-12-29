using BackpackClash.Simulation.Siege;
using Godot;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Siege;

public partial class CastleSiege
{
    private void BattleDesk()
    {
        Box(0, 0, 1280, 64, Ink);
        Text($"{(_resume == null ? _game.Player.Mode : "REPLAY")}    /    {_game.Round} of {Rounds}", 22, 8, 16, Gold);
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
        else Text("Wheel zoom  •  MMB pan", 746, 22, 14, Muted);
        Btn(_max.HasValue ? "Both" : Twin ? "Stack   L" : "Side by side   L", 937, 13, 170, 38, () =>
        {
            if (_max.HasValue) _max = null;
            else _stacked = !_stacked;
        });
        if (_resume != null) Btn("Exit replay", 1132, 13, 129, 38, ExitReplay);
        else Btn("New match", 1132, 13, 129, 38, NewMatch);
        if (Twin)
        {
            Box(639, 64, 2, 656, Line);
            Dashboard(_game.Away, true, 0); Dashboard(_game.Home, false, 640);
            return;
        }
        if (_max != false) FrontCard(_game.Away, true, 64);
        if (_max != true) FrontCard(_game.Home, false, _max.HasValue ? 64 : 392);
        if (_error != "") Tag(new(510, 86), _error, Red);
    }

    private void Dashboard(Front f, bool away, int x)
    {
        Color color = away ? Red : Blue;
        Box(x, 570, 639, 150, Panel);
        Box(x, 570, 639, 3, color);
        Text(away ? "OUR INVASION" : "HOME DEFENSE", x + 17, 584, 18, Pale);
        Text(f.Result == Finish.Fighting ? "LIVE" : $"{f.Result}   •   {f.Tick / 10f:0.0}s", x + 200, 586, 14, f.Result == Finish.Fighting ? Green : Gold);
        Text($"{(away ? "Enemy" : "Your")} Keep   {f.Keep} / {Site.Keep.Spec().Health}", x + 17, 617, 15, color);
        Bar(x + 202, 623, 168, 7, f.Keep / (float)Site.Keep.Spec().Health, color);
        Text($"Allies  {(away ? f.Raiders : f.Defenders)}", x + 17, 646, 14, Blue);
        Text($"Enemy  {(away ? f.Defenders : f.Raiders)}", x + 115, 646, 14, Red);
        Text($"Raids  {f.Raids}    Breaches  {f.Breaches}", x + 201, 646, 14, Pale);
        Text($"Crown  −{f.Loss}    •    {f.RaidLoss} economic damage", x + 17, 678, 14, Gold);
        Btn("−", x + 391, 582, 35, 30, () => { _away = away; Zoom(.8f, Center); });
        Btn("+", x + 430, 582, 35, 30, () => { _away = away; Zoom(1.25f, Center); });
        Btn("Fit", x + 469, 582, 54, 30, () => { _away = away; Fit(); });
        Btn("Expand", x + 527, 582, 94, 30, () => Expand(away), Gold);
        int y = 619;
        foreach (var e in f.Events.Reverse().Take(3))
        {
            Btn($"{e.Tick / 10}s   {e.Site.Kind.Title()}   •   {(!e.Destroyed ? "hit" : e.Site.Kind.Barrier() ? "breach" : "lost")}",
                x + 391, y, 230, 26, () => { _away = away; Focus(e.Site.At); }, e.Destroyed ? Gold : Pale, false, "", 13);
            y += 30;
        }
        if (f.Events.Count == 0) Text("Select an event to zoom", x + 396, 633, 14, Muted);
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
                !Persistent && e.Site.Kind < Site.Wall ? "−25%" : "lost";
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
        if (_overlay is not (Overlay.Recovery or Overlay.Matching))
            Btn("Close", 962, 102, 81, 33, () => _overlay = Overlay.None);
        switch (_overlay)
        {
            case Overlay.Matching:
                Text($"Finding a new opponent for round {_game.Round + 1}", 253, 247, 25, Gold);
                Text("Matching the same economy, round and development stage.", 254, 308, 18, Pale);
                Text("If no new player is available, an AI kingdom plays through the earlier rounds.", 254, 349, 16, Muted);
                break;
            case Overlay.Archive:
                Text("Recorded sieges", 254, 109, 26, Gold);
                Text($"Your ID    {_archive.PlayerId.ToString("N")[..6]}     •     Only other players can be matched.", 254, 155, 15, Pale);
                Btn("Open folder", 754, 153, 164, 32, () => OS.ShellOpen(ProjectSettings.GlobalizePath("user://prototype-b/frontiers-v4/recordings/v1")), Blue);
                Btn("↑", 932, 153, 49, 32, () => _offsetArchive--); Btn("↓", 988, 153, 49, 32, () => _offsetArchive++);
                _offsetArchive = Math.Clamp(_offsetArchive, 0, Math.Max(0, _recordings.Length - 8));
                int row = 200;
                foreach (var r in _recordings.Skip(_offsetArchive).Take(8))
                {
                    string owner = r.PlayerId == Guid.Empty ? "Legacy" : r.PlayerId == _archive.PlayerId ? "You" : r.PlayerId.ToString("N")[..6];
                    Btn($"{owner}   •   {r.Economy}   /   Seed {r.Seed}   •   Round {r.Round}   /   Season {r.Season}   •   {r.Key[..8]}   →   Replay", 255, row, 761, 43, () => Replay(r));
                    row += 49;
                }
                if (_recordings.Length == 0) Text("Commit a plan to save your first replay.", 255, 251, 17, Muted);
                if (_archive.Warning != null) Text("A damaged recording was skipped.", 255, 598, 14, Red);
                else Text("To share a replay, copy its matching city and record files into another player’s folder.", 255, 598, 14, Muted);
                break;
            case Overlay.Survey:
                Text("Survey the frontier", 254, 117, 26, Gold);
                Text($"Reveal a radius of {Kingdom.SurveyRadius} at {_surveyAt} for {SurveyCost}.", 255, 215, 19, Pale);
                Text("This permanently reveals land and clears undo history.", 255, 266, 16, Muted);
                Btn("Send scouts", 730, 540, 270, 48, () =>
                {
                    _overlay = Overlay.None; _survey = false; Change(k => k.Survey(_surveyAt));
                }, Gold, true);
                break;
            case Overlay.Disband:
                Text($"Disband one {_unit}?", 254, 117, 26, Gold);
                Text("Frees a soldier slot and upkeep. No gold or equipment returns.", 255, 200, 17, Pale);
                Text("This cancels outstanding requests for this type. Review your posts.", 255, 241, 17, Muted);
                Btn("Disband one", 730, 540, 270, 48, () =>
                {
                    _overlay = Overlay.None; Change(k => k.Disband(_unit,1));
                }, Red, true);
                break;
            case Overlay.Trim:
                var revised = _ledger.Trim();
                var ledger = new Ledger(revised);
                Text("Review adjustments", 254, 110, 26, Gold);
                Text(Persistent ? "Keep survivors. For remaining shortages, restore supply or disband in Army." : "Prioritize food and early orders. Unfunded new defenses may be dismantled.", 254, 169, 17, Pale);
                int ty = 231;
                foreach (var (label, before, after) in new (string, int, int)[]{
                    ("Residents",_ledger.Population,ledger.Population),("Jobs",_ledger.Jobs,ledger.Jobs),
                    ("Equipment orders",Goods.Skip(4).Sum(_ledger.Made),Goods.Skip(4).Sum(ledger.Made)),
                    ("Troops",Troops.Sum(_ledger.Made),Troops.Sum(ledger.Made)),
                    ("Posts",_game.Player.Posts.Length,revised.Posts.Length),("Buildings",_game.Player.City.Length,revised.City.Length)})
                {
                    Text(label, 255, ty, 17, Pale); Text($"{before}    →    {after}", 630, ty, 17, before != after ? Gold : Muted); ty += 43;
                }
                Text("Ctrl+Z restores the original plan.", 255, 551, 16, Muted);
                Btn("Apply changes", 727, 540, 277, 49, () => { _overlay = Overlay.None; PageTo(Page.Deploy); Change(_ => revised); }, Gold, true);
                break;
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
                Text(Persistent ? $"{_ledger.Idle} stay in reserve. Bank {_ledger.Net(Product.Gold)} gold. Fallen soldiers need replacements." : $"{_ledger.Idle} troops, {_game.Player.Allowance} build points and all surplus goods expire.", 255, 483, 17, Gold);
                Text(_game.Player.Posts.All(p => !p.Attack) ? "No invasion • lose 8 extra crown health!" : Persistent ? "All sites recover. Surviving troops return at full health." : "Destroyed sites lose 25% next round. Orders stay in place.", 255, 516, 16, Pale);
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
        Btn("Replays", 615, 102, 157, 33, ShowArchive, Gold);
        Btn("Swap maps", 789, 102, 156, 33, () => _settings = _settings with { SwapMaps = !_settings.SwapMaps }, Blue, _settings.SwapMaps);
        Text("KINGDOM", 255, 161, 14, Muted);
        string[] titles = ["Empty kingdom", "Quick opening", "Exposed iron", "Open farmland", "Mountain fort", "River realm", "Outpost chain", "Grand siege", "Intelligence"];
        foreach (var scenario in Enum.GetValues<Scenario>())
        {
            int i = (int)scenario;
            Btn(titles[i], 389 + i % 3 * 211, 152 + i / 3 * 37, 205, 32, () => _settings = _settings with { Scenario = scenario }, Blue, _settings.Scenario == scenario);
        }
        Text("MAP SEED", 255, 277, 14, Muted);
        int x = 389;
        foreach (int seed in Seeds)
        {
            Btn(seed.ToString(), x, 271, 55, 33, () => _settings = _settings with { Seed = seed }, Blue, _settings.Seed == seed);
            x += 60;
        }
        Btn(Seeds.Contains(_settings.Seed) ? "Roll map" : $"Roll  /  {_settings.Seed}", x, 271, 132, 33, () => _settings = _settings with { Seed = (int)GD.RandRange(100, 99999) }, Blue, !Seeds.Contains(_settings.Seed));
        foreach (int n in Board.Sizes) Btn($"{n} × {n}", 710 + Array.IndexOf(Board.Sizes,n)*104, 271, 99, 33, () => _settings = _settings with { Size = n }, Gold, _settings.Size == n);
        Text("FIRST AI", 255, 326, 14, Muted);
        foreach (var style in Enum.GetValues<Rival>())
        {
            int i = (int)style;
            Btn(style.ToString(), 389 + i % 5 * 126, 319 + i / 5 * 36, 120, 31, () => _settings = _settings with { Opponent = style }, Red, _settings.Opponent == style);
        }
        string[] tactics = ["Early cavalry assault", "Stone walls and fortified passes", "Heavy infantry", "Ranged defense", "Rams and breach tactics", "Population and tax growth", "Rapid outpost expansion", "Four-sided invasion", "Concentrated breakthrough", "Economic raids"];
        Text(tactics[(int)_settings.Opponent], 389, 391, 14, Pale);
        Text("MATCHING", 255, 428, 14, Muted);
        x = 389;
        foreach (var level in Enum.GetValues<Difficulty>())
        {
            Btn(level.ToString(), x, 422, 108, 33, () => _settings = _settings with { Level = level }, Gold, _settings.Level == level);
            x += 114;
        }
        Btn(_settings.Library ? "Players first" : "AI only", x, 422, 284, 33, () => _settings = _settings with { Library = !_settings.Library }, Blue, _settings.Library);
        Text(_settings.Library ? "New player each round. Same round and season. AI fills empty slots." :
            "New AI each round. Choose Players first to include shared recordings.", 389, 459, 13, Muted);
        Text("ECONOMY", 255, 497, 14, Gold);
        foreach (var mode in Enum.GetValues<Economy>())
        {
            bool budget = mode == Economy.Budget;
            Btn(budget ? "B4a    /    Round Budget" : "B4b    /    Persistent Economy", budget ? 389 : 705, 487, 309, 38,
                () => _settings = _settings with { Economy = mode }, Green, _settings.Economy == mode, "", 16);
        }
        Text(_settings.Economy == Economy.Budget ? "Buildings stay. Spend fresh build points and train a new army each round." :
            "Bank supplies. Construction and recruits share resources. Replace fallen soldiers.", 255, 533, 16, Pale);
        Text("Starting replaces this match and its save.", 255, 581, 15, Muted);
        Btn("Start match", 758, 569, 245, 45, Start, Gold, true, "", 18);
    }

    private void Help()
    {
        Text("Field guide", 253, 104, 27, Gold);
        var lines = new (string, string)[] {
            ("OBJECTIVE","Face a new opponent each round. Beat their shared Crown over nine rounds."),
            ("BUILD",Persistent ? "Build from opening stock. This harvest funds orders and future projects." : "60 points, then 24 + tax. Cover matching deposits for yield."),
            ("GROW","Keep gives 12 workers and 6 food. Feed 2 per food. 4 residents yield 1 tax."),
            ("EXPAND","Connect outposts. New discoveries lock purchases and clear undo."),
            ("INTEL","Explore at home with a guild. Tab for separate enemy intelligence."),
            ("RECRUIT","Use Orders or + for a recruit with inputs. Shift-click + for up to five."),
            ("REPAIR",Persistent ? "Set army targets or turn Auto off to order manually. Survivors eat each round." : "One round at −25%. Pin orders before Trim, then Recall on the Orders tab."),
            ("DEPLOY","Pick a row to paint. Box fills a rectangle. Attack % replaces both layouts."),
            ("EDIT","Right-drag erases. Esc cancels. Ctrl+Z undoes. R rotates. F fits."),
            ("DEFEND","Right-drag to remove barriers. Mountains block fire. Gates allow passage."),
            ("ATTACK","Aim your column at a pocket. Rams breach walls. Archers shoot from range."),
            ("DAMAGE","First Keep down stops both fronts. Losing costs 24 plus raids and pressure."),
            ("TIES","Otherwise lower Keep % loses. Equal % costs both crowns.")
        };
        int y = 168;
        foreach (var (label, description) in lines)
        {
            Text(label, 254, y, 13, Blue);
            Text(description, 374, y, 15, Pale, 666);
            y += 32;
        }
        Text("Wheel zooms   •   Middle drag or WASD pans   •   Space pauses both sieges", 254, 595, 15, Gold);
    }

    private void Report()
    {
        bool end = _game.Outcome != Outcome.Undecided;
        string verdict = _game.Result.Verdict == Verdict.MutualLoss ? "Mutual loss" : _game.Result.Verdict.ToString();
        Text($"Round {_game.Round}    /    {verdict}" + (end ? $"     •     Campaign   {_game.Outcome}" : ""), 250, 102, 24, Gold);
        string reason = _game.Result.Reason switch { EndReason.Timeout => "Timeout", EndReason.KeepDestroyed => "Keep destroyed", _ => "Attackers eliminated" };
        int dead = Troops.Sum(p => _ledger.Casualties(p, _game.Home, _game.Away));
        Text($"{reason} at {_game.Tick / 10f:0.0}s   •   Your army   {_ledger.Army - dead} survived   /   {dead} fallen   •   {_game.Player.Mode}", 251, 148, 15, Muted);
        ReportCard(_game.Home, false, 250);
        ReportCard(_game.Away, true, 645);
        Btn("Home damage", 251, 311, 173, 33, () => { _reportAway = false; _reportScroll = 0; }, Blue, !_reportAway);
        Btn("Enemy damage", 430, 311, 173, 33, () => { _reportAway = true; _reportScroll = 0; }, Red, _reportAway);
        Text(end ? "Final damage" : Persistent ? "All buildings fully restored" : "Next round   /   25% loss, rounded down", 626, 318, 13, Muted);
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
            string impact = end || Persistent ? $"{b.MaxHealth - hp} damage" :
                hp > 0 ? "Repaired" :
                b.Kind is Site.House or Site.Village ? $"Residents    {b.Residents} → {(b with { Scar = true }).Residents}" :
                b.Kind == Site.Outpost ? "Dependent sites −25%" :
                b.Kind == Site.Market ? "Tax bonus suspended" :
                b.Kind == Site.Guild ? "Intelligence retained" :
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
        if (Persistent)
        {
            var cost = Troops.SelectMany(p => Treasury.RecruitCost(p, _ledger.Casualties(p, _game.Home, _game.Away)))
                .GroupBy(x => x.Input).Where(g => g.Sum(x => x.Cost) > 0).Select(g => $"{g.Sum(x => x.Cost)} {g.Key}");
            Text("Full replacement cost", 253, 550, 14, Gold);
            Text(dead == 0 ? "No casualties" : string.Join("  ", cost), 253, 576, 13, Pale, 503);
        }
        else
        {
            Text(list.Length > 6 ? $"Wheel for more • {_reportScroll + 1}–{_reportScroll + 6} of {list.Length}" : "Click a site to inspect the field.", 253, 559, 14, Muted);
            Text($"{_game.Incoming!.Moved} landings shifted   •   {_game.Incoming.ChangedEdge} changed edge", 253, 586, 13, Pale);
        }
        if (_error != "") Text(_error, 254, 608, 14, Red);
        Btn(_resume != null ? "Exit replay" : end ? "Play again" : "Next round  →", 764, 555, 262, 49, Next, Gold, true, "", 18);
    }

    private void ReportCard(Front f, bool away, int x)
    {
        Box(x, 184, 382, 110, Ink);
        Text($"{(away ? _game.OpponentName : "HOME")}    /    {f.Result}    •    {f.Tick / 10f:0.0}s", x + 13, 193, 16, away ? Red : Blue);
        string damage = $"Keep {f.Keep}/{f.Land.City[0].MaxHealth} HP";
        string raids = f.Raids == 1 ? "1 raid" : $"{f.Raids} raids";
        string breaches = f.Breaches == 1 ? "1 breach" : $"{f.Breaches} breaches";
        Text($"{damage}   •   {raids}   •   {breaches}", x + 13, 222, 14, Pale);
        int original = away ? _game.RivalLife : f.Land.Life;
        Text($"{(away ? "Rivals’ Crown" : "Crown")}  {original} → {Math.Max(0, original - f.Loss)}   (−{f.Loss})", x + 13, 246, 14, Gold);
        string extra = f.Loss > original ? $"   •   {f.Loss - original} overkill" : "";
        Text($"{f.RoundLoss} round + {f.RaidLoss} raids + {f.Pressure} pressure{extra}", x + 13, 268, 13, Muted);
    }
}
