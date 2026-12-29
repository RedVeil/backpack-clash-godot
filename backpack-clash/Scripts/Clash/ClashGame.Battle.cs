using BackpackClash.Battlefield;
using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Geometry;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.Clash;

public partial class ClashGame
{
    private sealed record Effect(double Time, GridCoord From, GridCoord To, Color Color, bool Arrow);
    private readonly List<Effect> _effects = [];
    private static Color Team(BattleSide side) => side == BattleSide.Player ? Mint : Red;

    private void OnTick(BattleFrame before, BattleFrame after)
    {
        _motion.OnTickAdvanced(before, after, Playback!.Combat.TickDuration);
        _effects.RemoveAll(e => after.Time - e.Time > 0.4);
        foreach (var a in after.Attacks)
            _effects.Add(new(after.Time, a.From, a.To, Team(a.Side), a.Kind == UnitAttackKind.Ranged));
        foreach (var s in after.Spawns) _effects.Add(new(after.Time, s.Cell, s.Cell, Team(s.Side), false));
        foreach (var d in after.BuildingDeaths)
        {
            var b = after.Buildings.Single(b => b.Side == d.Side && b.Id == d.Id);
            foreach (var c in b.Cells) _effects.Add(new(after.Time, c, c, Gold, false));
        }
    }

    private void Bar(Vector2 pos, double portion, float width, Color color, float height = 4)
    {
        float x = pos.X - width / 2;
        Box(x - 1, pos.Y - 1, width + 2, height + 2, Ink);
        Box(x, pos.Y, width * (float)Math.Clamp(portion, 0, 1), height, color);
    }

    private void DrawGround()
    {
        if (_menu || Playback == null) return;
        _ground.DrawRect(new Rect2(0, 0, 1280, 720), Ink);
        var field = Playback.PreparedBattle.Battlefield;
        for (int y = 0; y < field.Height; y++)
        for (int x = 0; x < field.Width; x++)
        {
            var cell = new GridCoord(x, y);
            var tile = field.CellAt(cell)!;
            Tile(cell, tile.Terrain, tile.OwnerSide != null, true, target: _ground);
            if (tile.OwnerSide is { } side) _ground.DrawColoredPolygon(Diamond(At(cell), _size), Team(side) with { A = 0.2f });
        }
    }

    private void DrawBattle()
    {
        var p = Playback!;
        var ctrl = p.Controller;
        var frame = p.Combat.Current;
        foreach (var b in frame.Buildings)
        {
            var team = Team(b.Side);
            foreach (var c in b.Cells)
                Poly(b.Alive ? team.Darkened(0.44f) : Ink.Lightened(0.18f), Diamond(At(c), _size - 0.5f));
            if (b.Alive && b.Output is { } door) Exit(At(door.Cell), door.Facing, team);
        }
        foreach (var b in frame.Buildings.Where(b => b.Alive).OrderBy(b => b.Cells.Average(c => c.X + c.Y)))
        {
            var pos = At(b.Cells.Average(c => c.X), b.Cells.Average(c => c.Y));
            var team = Team(b.Side);
            Icon(b.Kind, pos, _size / (b.Kind == "keep" ? 24 : 36), team);
            if (b.Side == BattleSide.Enemy) Poly(Red, pos + new Vector2(-4, 0), pos + new Vector2(4, 0), pos + new Vector2(0, 7));
            else Poly(Mint, Diamond(pos, 5));
            if (b.Hp < b.MaxHp) Bar(pos + new Vector2(0, -1.6f * _size), b.Hp / b.MaxHp, 36, team);
            if (b.Output != null) Bar(pos + new Vector2(0, 0.65f * _size), b.Cycle, 28, Gold, 3);
        }
        string? hover = null, loadout = null;
        string Items(BattleSide side, string? site)
        {
            if (site == null) return "";
            var kit = p.PreparedBattle.Cities[(int)side].Kit!;
            var city = p.PreparedBattle.Cities[(int)side];
            var def = _config.Buildings[city.Buildings.Single(s => s.Id == site).Kind];
            return $"{kit.Army!.Race}  /  {Armies.Leader(kit.Army.Commander).Name}    ·    {def.Label} #{site.Split('-')[^1]}  ·  Lv {kit.Level(site)}    " +
                string.Join("   /   ", kit.On(site).Select(i => Equipment.Spec(i.Kind).Name));
        }
        foreach (var u in frame.Units.Where(u => u.Alive).OrderBy(u => u.Cell.Y + u.Cell.X))
        {
            _motion.TryGetVisualCenter(u.Id, u, out var center);
            var pos = At(center.X - 0.5, center.Y - 0.5);
            Soldier(pos, u);
            if (p.Combat.FighterStats(u.Id) is not { } stats) continue;
            if (stats.Poison > 0) DrawCircle(pos - new Vector2(0, 18), 3, new Color("c0f56c"));
            if (stats.Revived) DrawCircle(pos - new Vector2(5, 18), 2, Gold);
            if ((pos - new Vector2(0, 7)).DistanceTo(_mouse) < 14)
            {
                loadout = Items(u.Side, stats.Origin) + (stats.Poison > 0 ? $"    Poison ×{stats.Poison}" : "") +
                    (stats.LastStand ? "    Last Stand active" : "") + (stats.Revived ? "    Revived" : "");
                var kit = stats.Gear;
                loadout += $"    ·    {kit.Armor} armor    +{kit.Power}% hit    +{kit.Haste}% rate";
                double hit = u.TargetKey?.StartsWith("b:") == true || !_config.Units[u.Kind].TargetsUnits ? stats.StructureHit : stats.Hit;
                hover = $"{_config.Units[u.Kind].Label}  ·  {u.Hp:0.#}/{u.MaxHp:0.#} HP  ·  {hit:0.#} hit  ·  " +
                    $"{stats.Interval:0.##}s  ·  reach {stats.Range}  ·  {stats.Speed:0.#} tiles/s  ·  blocks {stats.Reduction:0%}  ·  {u.Intent} {u.Target}";
            }
        }
        foreach (var e in _effects)
        {
            float t = (float)((frame.Time - e.Time) / 0.4);
            var to = At(e.To);
            if (e.From == e.To) DrawArc(to, 4 + t * 13, 0, Mathf.Tau, 16, e.Color with { A = 1 - t }, 2, true);
            else if (e.Arrow)
            {
                var a = At(e.From);
                Vector2 Flight(float f) => a.Lerp(to, f) + Vector2.Up * (6 + 17 * Mathf.Sin(Mathf.Pi * f));
                DrawLine(Flight(Math.Max(0, t - 0.28f)), Flight(t), Gold, 2, true);
                DrawCircle(Flight(t), 2.5f, Paper);
            }
            else DrawLine(to - new Vector2(6, -6), to + new Vector2(6, -6), Paper with { A = 1 - t }, 3, true);
        }
        var building = frame.Buildings.FirstOrDefault(b => b.Alive && b.Cells.Contains(Cursor()));
        if (hover == null && building != null)
        {
            hover = $"{_config.Buildings[building.Kind].Label}   ·   {building.Hp:0}/{building.MaxHp} HP";
            var support = p.Combat.SupportFor(building.Side)!;
            var bonus = support[building.Id];
            var def = _config.Buildings[building.Kind];
            if (Equipment.Eligible(building.Kind))
            {
                loadout = Items(building.Side, building.Id);
                var sources = support.Links.Where(l => l.Target == building.Id && l.Source != l.Target)
                    .Select(l => "#" + l.Source.Split('-')[^1]).Distinct().ToArray();
                if (sources.Length > 0) loadout += "    ·    Support " + string.Join(" ", sources);
            }
            double cycle = p.Combat.CycleSeconds(building.Side, building.Id);
            if (def.IsEco) hover += $"   ·   {def.GoldPulse + bonus.Gold} gold / {cycle:0.##}s   ·   {p.Combat.Food(building.Side).Producers[building.Id].Source.Effective:0.#} food";
            if (def.IsTower)
            {
                hover += $"   ·   {bonus.TowerDamage(def, false, 1):0.#} hit (+80% vs siege)   ·   reach {def.Range + bonus.Reach}   ·   {cycle:0.##}s";
            }
            if (building.Output is { } door && p.Combat.Food(building.Side).Consumers.TryGetValue(building.Id, out var supply))
            {
                var blocked = frame.Units.Any(u => u.Alive && u.Cell == door.Cell);

                hover += $"   ·   {supply.Received:0.#}/{supply.Consumer.Demand} food   ·   {bonus.Armor} armor   ·   " +
                    $"{Production(bonus.Wave, cycle)}   ·   " +
                    MilitaryProductionStatus.Describe(supply, building.Cycle, building.SpawnCharge, building.SpawnQueue, blocked);
            }
        }
        if (hover != null && !Results)
        {
            Box(214, 572, 852, 56, Ink, Edge);
            Center(hover, 225, 595, 830, 15);
            Center(loadout ?? (Armies.Wall(building?.Kind ?? "") ? "Fortification" : "Headquarters"), 225, 616, 830, 14, Gold);
        }
        Box(0, 0, 1280, 65, Ink);
        foreach (var side in Enum.GetValues<BattleSide>())
        {
            var keep = frame.Buildings.Single(b => b.Side == side && b.Kind == "keep");
            int x = side == BattleSide.Player ? 24 : 908;
            var count = frame.Units.Count(u => u.Side == side && u.Alive);
            var army = p.PreparedBattle.Cities[(int)side].Kit!.Army!;
            Text((side == BattleSide.Player ? "You  /  " : "Foe  /  ") + army.Race, x, 27, 16, Team(side));
            Text(Armies.Leader(army.Commander).Name + "   ·   Info", x, 61, 12, Muted, 156);
            Text($"{keep.Hp:0} HP     ·     {count} in field", x + 141, 28);
            Bar(new(x + 170, 41), keep.Hp / keep.MaxHp, 340, Team(side), 7);
        }
        Center($"{frame.Time:0.0}s   /   {_config.Fight.Duration}s", 431, 30, 418, 22, Gold);
        var commitment = Run.Commitment!;
        string rival = commitment.Opponent.Entry is { } entry ? $"{entry.Alias}   ·   {entry.Wins}–{entry.Losses}" : "Sandbox";
        string mode = _replay != null ? "REPLAY" : ctrl.Paused ? "PAUSED" : $"ROUND  {commitment.Round}";
        Center($"{mode}    /    {commitment.Wins}W {commitment.Losses}L     •     {rival}", 431, 53, 418, 13);
        if (Results) return;
        Box(0, 655, 1280, 65, Ink);
        Button(ctrl.Paused ? "Resume" : "Pause", 17, 669, 115, 36, Pause, ctrl.Paused);
        Button("−", 146, 669, 36, 36, () => Speed(-1));
        Center($"{ctrl.PlaybackSpeed}×", 186, 693, 67, 16, Gold);
        Button("+", 256, 669, 36, 36, () => Speed(1));
        Button("Fit   F", 305, 669, 82, 36, Frame);
        Text("Space   Pause    →   Step    Wheel   Zoom    Middle drag   Pan    Hover   Inspect", 409, 692, 15, Muted, 590);
        if (_replay == null) Button("Finish", 1015, 669, 109, 36, () =>
        {
            p.Controller.Paused = false;
            p.Combat.RunToCompletion();
            _rounds.OnFrame(p);
        });
        Button(_replay != null ? "End replay" : "Save & exit", 1138, 669, 125, 36, () =>
        {
            if (_replay != null) _replay = null;
            else Menu();
        });
        if (_size <= 16 && _pan.Length() < 5)
        {
            Roster(frame, BattleSide.Player, 22, 428);
            Roster(frame, BattleSide.Enemy, 974, 88);
        }
        if (_mouse.Y < 65 && (_mouse.X < 182 || _mouse.X >= 908))
            DrawTraits(Armies.Leader(p.PreparedBattle.Cities[_mouse.X < 182 ? 0 : 1].Kit!.Army!.Commander));
        Text("Timeout    Keep HP, then buildings destroyed. A tie costs a loss.", 20, 641, 13, Muted);
    }

    private void Roster(BattleFrame frame, BattleSide side, int x, int y)
    {
        var troops = frame.Buildings.Where(b => b.Side == side && b.Output != null).ToArray();
        if (troops.Length == 0) return;
        Text("IN FIELD   /   PRODUCTION", x, y, 13, Team(side));
        var combat = Playback!.Combat;
        foreach (var site in troops.Take(5))
        {
            y += 26;
            var spec = _config.Buildings[site.Kind];
            var unit = _config.Units[spec.Spawns!];
            var count = combat.FieldCount(side, site.Id);
            var supply = combat.Food(side).Consumers.GetValueOrDefault(site.Id);
            string state = !site.Alive ? "destroyed" : supply?.Received == 0 ? "no food" :
                site.SpawnCharge >= 1 ? "queued" : $"{site.Cycle:0%}";
            Text($"{unit.Label}   ×{count}", x, y, 15, Paper, 147);
            if (site.Alive) Bar(new(x + 182, y - 7), site.Cycle, 61, Gold);
            Text(state, x + (site.Alive ? 223 : 152), y, 14,
                site.Alive && supply?.Unsatisfied < 1e-6 ? Muted : Red);
        }
        if (troops.Length > 5) Text($"+ {troops.Length - 5} other sites", x, y + 23, 14, Muted);
    }

    private void Soldier(Vector2 pos, BattleUnit u)
    {
        float s = Math.Clamp(_size / 16, 0.88f, 2.8f);
        int facing = u.Side == BattleSide.Player ? 1 : -1;
        var color = Team(u.Side);
        var shade = color.Darkened(0.43f);
        var role = _config.Units[u.Kind].Role;
        bool mounted = Armies.Cavalry(u.Kind);
        var race = Playback!.PreparedBattle.Cities[(int)u.Side].Kit!.Army!.Race;
        Vector2 V(float x, float y) => pos + new Vector2(facing * x, y) * s;
        void Line(float x, float y, float x2, float y2, Color c, float width) =>
            DrawLine(V(x, y), V(x2, y2), c, width * s, true);
        void Disc(float x, float y, float radius, Color c) => DrawCircle(V(x, y), radius * s, c);
        Poly(new Color(0, 0, 0, 0.45f), Diamond(pos, (mounted ? 11 : 8) * s));
        if (u.Side == BattleSide.Enemy) Poly(color, V(-4,4), V(4,4), V(0,8));
        else Poly(color, Diamond(V(0,5), 4*s));
        if (role == UnitRoleKind.Siege)
        {
            Poly(Ink, V(-9, -9), V(7, -9), V(9, -3), V(-8, -1));
            Line(-7, -6, 8, -6, color, 5);
            Line(-6, -6, 7, -13, Gold, 2.5f);
            if (race == Race.Dwarves) Line(1,-10,11,-14,Muted,5);
            if (u.Kind == "catapult") Disc(7, -13, 3, Paper);
            if (u.Kind == "ballista") Line(3, -15, 9, -8, Gold, 2);
            foreach (int i in new[] { -5, 5 })
            {
                Disc(i, -1, 3.6f, Ink);
                Disc(i, -1, 1.8f, Gold);
            }
        }
        else
        {
            if (mounted)
            {
                Line(-7, -4, 6, -4, Ink, 8);
                Line(-6, -4, 7, -4, Gold, 5);
                Line(5, -4, 7, -12, Gold, 4.5f);
                Line(6, -11, 12, -9, Gold, 4);
                Disc(8, -12, 0.8f, Ink);
                if (race == Race.Orks)
                {
                    Disc(7,-7,5,new("9f6349"));
                    Line(9,-5,13,-10,Paper,2.4f);
                }
                Line(-6, -3, -7, 2, Ink, 2);
                Line(5, -3, 6, 2, Ink, 2);
            }
            int y = mounted ? -9 : -5;
            Disc(-1, y, 7, Ink);
            Disc(-1, y, 5.5f, color);
            Poly(shade, V(-6, y - 2), V(0, y + 5), V(-5, y + 3));
            Disc(-1, y - 5, 4, Ink);
            Disc(-1, y - 5, 3.1f, role == UnitRoleKind.Ranged ? shade : Paper);
            Line(0, y - 5, 3, y - 5, role == UnitRoleKind.Ranged ? Paper : Ink, 1.4f);
            if (race == Race.Orks)
            {
                Disc(-1,y-5,3.2f,new("99ba54"));
                Poly(Paper,V(1,y-2),V(4,y-8),V(4,y-3));
            }
            if (race == Race.Dwarves)
            {
                Line(-4,y-7,2,y-7,Gold,3);
                Poly(new Color("de8045"),V(-3,y-4),V(3,y-5),V(2,y+2));
            }
            if (role == UnitRoleKind.Ranged && race == Race.Dwarves)
                Line(2,y,13,y-3,Paper,2.6f);
            else if (role == UnitRoleKind.Ranged || u.Kind == "skirmisher")
            {
                DrawArc(V(1, y), 7 * s, facing > 0 ? -1.2f : Mathf.Pi - 1.2f,
                    facing > 0 ? 1.2f : Mathf.Pi + 1.2f, 8, Gold, 1.8f * s, true);
                Line(3, y - 6, 3, y + 6, Paper, 0.8f);
                if (u.Kind == "crossbow") Line(1, y, 10, y, Paper, 1.6f);
            }
            else if (role == UnitRoleKind.AntiCav || mounted)
            {
                Line(2, y + 5, 8, y - 12, Gold, 1.6f);
                Poly(Paper, V(6, y - 11), V(10, y - 17), V(10, y - 10));
            }
            else
            {
                Line(4, y + 1, 9, y - 7, Paper, 2);
                Line(3, y - 3, 8, y, Gold, 1.4f);
                Poly(shade, V(-7, y), V(-1, y), V(-2, y + 5), V(-5, y + 7), V(-7, y + 4));
                Line(-6, y + 1, -2, y + 1, color, 1.7f);
            }
        }
        if (u.Hp < u.MaxHp) Bar(V(0, 5), u.Hp / u.MaxHp, 13 * s, color, 2);
    }

    private void DrawResults()
    {
        var battle = Playback!.Combat;
        var f = battle.Result!;
        var settled = Run.Settlement!;
        _buttons.Clear();
        Box(0, 0, 1280, 720, new Color(0.04f, 0.09f, 0.14f, 0.65f));
        Box(309, 64, 662, 592, Ink, Edge);
        bool victory = f.Outcome == "win";
        var opponent = Run.History[^1];
        var foe = opponent.Snapshot;
        string label = foe == null ? "Sandbox" : $"{foe.Alias}  ·  {foe.Wins}–{foe.Losses}";
        Text($"ROUND  {settled.Round}     /     {Run.Wins} of 5 wins     ·     {3-Run.Losses} {(Run.Losses == 2 ? "life" : "lives")} left", 348, 106, 16, Gold);
        var outcome = victory ? "Victory" : f.Outcome == "draw" ? "Draw counts as a loss" : "Defeat";
        string final = f.Outcome == "draw" ? "Run lost on a draw" : victory ? "Run won" : "Run lost";
        Text(Run.Over ? $"{final}   {Run.Wins}–{Run.Losses}" : outcome,
            345, 156, 35, victory ? Mint : Red, 585);
        string reason = f.EndReason switch
        {
            "timeout" => "Timeout. Higher Keep HP wins, then more buildings destroyed.",
            "armies-gone" => "Neither city can field more units.",
            _ => f.Outcome == "draw" ? "Both Keeps fell." : victory ? "The enemy Keep fell." : "Your Keep fell."
        };
        Text($"{reason}   {f.Duration:0.0}s", 348, 192, 16, Paper, 585);
        Text($"{label}   /   {opponent.Army.Race}", 348, 232, 15, Gold, 335);
        Text("You", 697, 232, 15, Mint);
        Text(Armies.Leader(opponent.Army.Commander).Name, 813, 232, 15, Red, 140);
        void Row(int y, string label, double ours, double theirs)
        {
            Text(label, 348, y, 16);
            Text($"{ours:0}", 697, y, 16);
            Text($"{theirs:0}", 813, y, 16);
        }
        double Damage(BattleSide side)
        {
            var keep = battle.Current.Buildings.Single(b => b.Side == side && b.Kind == "keep");
            return keep.MaxHp - keep.Hp;
        }
        Row(262, "Troops deployed", f.PlayerSpawned, f.EnemySpawned);
        Row(288, "Troops lost", f.UnitDeaths.Count(d => d.Side == BattleSide.Player), f.UnitDeaths.Count(d => d.Side == BattleSide.Enemy));
        Row(314, "Buildings lost", f.PlayerDestroyedIds.Length, f.EnemyDestroyedIds.Length);
        Row(340, "Keep damage taken", Damage(BattleSide.Player), Damage(BattleSide.Enemy));
        var held = Run.Commitment!.Prepared.Cities[0].Gold;
        Text(Run.Over ? "FINAL LEDGER" : "NEXT ROUND", 348, 382, 14, Gold);
        Text($"{held:0} banked  +  {f.PlayerEndGold-held:0} production  +  {f.Loot} loot  +  {settled.Stipend} stipend   =   {settled.NextGold:0} gold",
            348, 410, 16, Paper, 584);
        int gained = Run.FreeLandUnlocks - settled.PriorCredits!.Value;
        Text($"Sector credits    +{gained} this round   ·   {Run.FreeLandUnlocks} available", 348, 439, 15, Blue);
        if (!Run.Over)
        {
            Text("All sites return at full strength.", 348, 477, 16, Mint);
            string hint = f.PlayerSpawned == 0 ? "No troops deployed. Feed a military site and check its exit."
                : !victory && f.PlayerSpawned * 1.3 < f.EnemySpawned ? "Outnumbered. Check food, recruitment bonuses and blocked exits."
                : f.EnemyDestroyedIds.Length == 0 ? "Try siege behind a front line to reach enemy buildings."
                : "Plan for a new city next round.";
            Text(hint, 348, 501, 15, Muted, 585);
        }
        else
        {
            Text($"{Armies.Leader(Kit.Army!.Commander).Name}   /   {Kit.Army.Race}    ·    Seed {_match.Seed}", 348, 477, 16, Mint);
            Text(CitySummary(), 348, 501, 15, Muted, 585);
            HistoryPanel(23, 100, 265, true);
            CityPanel();
        }
        Text(_planning > 0 ? $"Planning time   {_planning:0}s" : "Resumed from checkpoint", 348, 540, 14, Muted);
        Button("History", 777, 513, 151, 34, () => _history = true);
        Button("Menu", 348, 573, 111, 48, Menu);
        Button("Watch replay", 473, 573, 178, 48, () =>
        {
            _replay = BattlePlaybackSession.FromPrepared(Run.Commitment!.Prepared, RunLaunchFingerprint.FromRun(Run));
            Watch();
        });
        Button(Run.Over ? "Start another run" : "Next round   ›", 665, 573, 263, 48, Continue, primary: true, size: 18);
    }
}
