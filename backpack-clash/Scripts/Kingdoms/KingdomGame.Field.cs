using BackpackClash.Simulation.Kingdoms;
using Godot;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using static BackpackClash.Simulation.Kingdoms.Category;

namespace BackpackClash.Kingdoms;

public partial class KingdomGame
{
    static readonly Rect2 FieldBox = new(15, 86, 845, 539);
    static Vector2 Pad(int lane, int column, int row) => new(146 + column * 56, 169 + lane * 180 + (row - 1) * 50);
    static (int lane, int column, int row) Nearest(Vector2 v) => (
        Mathf.RoundToInt((v.Y - 169) / 180), Mathf.RoundToInt((v.X - 146) / 56), Mathf.RoundToInt((v.Y - 169 - 180 * Mathf.Round((v.Y - 169) / 180)) / 50));
    Edit? PostEdit()
    {
        if (picked == 0 || !FieldBox.HasPoint(mouse)) return null;
        var (lane, col, row) = Nearest(mouse);
        return new(Op.Deploy, picked, copy, new(col, row + 1), Lane: lane);
    }
    void Deploy()
    {
        if (PostEdit() is { } edit) Apply(edit, "Defense stationed");
    }
    void River(float x, float y, float w)
    {
        Box(x, y - 14, w, 28, new("284654"));
        Box(x, y - 8, w, 16, new("306578"));
        for (int i = 0; i < w - 34; i += 41)
        {
            Box(x + i + 7, y + i % 7 - 4, 17, 2, new("56889a"));
            Box(x + i + 17, y + 6, 10, 3, new("233e4a"));
        }
    }
    void Grass(float x, float y, float w, float h)
    {
        Box(x, y, w, h, new("395e50"));
        Box(x, y + h * .32f, w, h * .36f, new("897956"));
        Box(x, y + h * .36f, w, h * .28f, new("a28b64"));
        for (int i = 0; i < 160; i++)
        {
            int dx = i * 397 % (int)(w - 12), dy = i * 103 % (int)(h - 7);
            Box(x + dx, y + dy, 4 + i % 6, 2, Ink with { A = .13f });
            if (dy < h * .24f || dy > h * .76f) Box(x + dx + 3, y + dy - 2, 2, 4, Gold with { A = .16f });
        }
    }
    void Field()
    {
        var proposal = PostEdit();
        var valid = proposal != null && Planning.Try(P, proposal).Next != null;
        var rates = stats.Lanes();
        for (int l = 0; l < 3; l++)
        {
            int y = 169 + l * 180;
            Grass(15, y - 80, 845, 160);
            if (l < 2) River(15, y + 90, 845);
            Box(15, y - 80, 380, 160, Mint with { A = .09f });
            Castle(74, y + 12, .87f, Mint);
            for (int col = 0; col < 4; col++) for (int row = 0; row < 3; row++)
                {
                    var v = Pad(l, col, row);
                    bool ok = picked != 0 && Post.Inside(P.Find(picked)!.Def, col, row);
                    Box(v.X - 23, v.Y - 21, 46, 42, Ink with { A = .5f }, ok ? Mint : Dim with { A = .55f });
                    var d = P.Posts.Find(d => d.Lane == l && d.Column == col && d.Row == row);
                    if (d != null)
                    {
                        Icon(P.Find(d.Id)!.Def, v.X, v.Y, 36);
                        handles.Add((new(v - new Vector2(23, 21), new(46, 42)), d.Id, d.Copy));
                    }
                }
            Box(412, y - 61, 429, 122, Ink with { A = .86f });
            Label(lanes[l].ToUpperInvariant(), 431, y - 31, 17, Mint);
            Label($"{rates[l]:0.##} / wave", 688, y - 31, 17, Gold);
            var troops = stats.Troops.Where(s => s.Item.Lane == l).ToArray();
            Label(troops.Length == 0 ? "No offensive wave" : string.Join("  ·  ", troops.Select(s => s.Def.Name)), 431, y - 3, 16, Cream, 390);
            Label($"Wave 1    {troops.Sum(s => (int)Math.Floor(s.Output(1) + 1e-8))} troops     /     {P.Posts.Count(d => d.Lane == l)} defenses", 431, y + 24, 15, Dim);
            Label("Opponent hidden until commitment", 431, y + 47, 13, Dim);
        }
        foreach (var post in P.Posts)
        {
            var v = Pad(post.Lane, post.Column, post.Row);
            if ((post.Id == selected && post.Copy == copy || v.DistanceTo(mouse) < 22) && proposal == null)
                Range(v, stats.Sites[post.Id].Reach, true, 14);
        }
        if (proposal != null && proposal.Lane is >= 0 and < 3 && proposal.Pos.X is >= 0 and < 4 && proposal.Pos.Y is >= 0 and < 3)
        {
            var v = Pad(proposal.Lane, proposal.Pos.X, proposal.Pos.Y);
            Range(v, stats.Sites[picked].Reach, valid, 14);
            Icon(P.Find(picked)!.Def, v.X, v.Y, 37, valid ? Mint : Coral);
        }
        Box(875, 81, 389, 597, Deep, Line);
        Label("WAVES & DEFENSES", 891, 111, 17, Cream);
        Btn("Spread", 889, 126, 91, 36, () => Apply(new(Op.All, Other: 1)));
        for (int i = 0; i < 3; i++)
        {
            int l = i;
            Btn(lanes[l], 987 + 89 * i, 126, 83, 36, () => Apply(new(Op.All, Lane: l)));
        }
        var entries = stats.Troops.Select(s => (site: s, slot: 0)).Concat(stats.Defenses.SelectMany(s => Enumerable.Range(0, s.Copies).Select(k => (s, k)))).ToArray();
        fieldPage = Math.Clamp(fieldPage, 0, Math.Max(0, (entries.Length - 1) / 7));
        for (int i = 0; i < 7 && fieldPage * 7 + i < entries.Length; i++)
        {
            var (s, k) = entries[fieldPage * 7 + i];
            int y = 174 + 54 * i, id = s.Item.Id;
            Box(889, y, 360, 48, Panel, id == selected && copy == k ? Gold : Line);
            Icon(s.Def, 913, y + 23, 31);
            Label(s.Def.Name + " #" + id, 936, y + 19, 15, Cream, 162);
            if (s.Def.Kind == Army)
            {
                Label($"{s.Rate:0.##} / wave", 936, y + 39, 14, Dim);
                for (int j = 0; j < 3; j++)
                {
                    int lane = j;
                    Btn(lanes[j][..1], 1108 + j * 44, y + 7, 39, 34, () => Apply(new(Op.Assign, id, Lane: lane)), s.Item.Lane == j);
                }
            }
            else
            {
                var d = P.Posts.Find(d => d.Id == id && d.Copy == k);
                handles.Add((new(889, y, 360, 48), id, k));
                Label($"{k + 1}/{s.Copies}   {(d == null ? "Unplaced" : lanes[d.Lane])}   ·   {s.Hit} hit    {s.Reach} reach", 936, y + 39, 13, d == null ? Gold : Dim, 215);
                if (d != null) Btn("Recall", 1165, y + 7, 74, 34, () => Apply(new(Op.Recall, id, k)), size: 13);
            }
        }
        Label($"{stats.Defenses.Sum(s => s.Copies) - P.Posts.Count} unplaced    ·    Page {fieldPage + 1}", 892, 578, 15, Gold);
        Btn("‹", 1150, 554, 44, 31, () => fieldPage--); Btn("›", 1202, 554, 44, 31, () => fieldPage++);
        Label("REDIRECT AFTER A CAPTURE", 892, 611, 14, Dim);
        Btn("Balance", 889, 624, 90, 36, () => Apply(new(Op.Fallback, Other: 1)), P.Fallback < 0);
        for (int j = 0; j < 3; j++)
        {
            int l = j;
            Btn(lanes[l], 987 + 89 * l, 624, 83, 36, () => Apply(new(Op.Fallback, Lane: l)), P.Fallback == l);
        }
        Label(proposal != null && !valid ? Planning.Try(P, proposal).Message : $"Wave every {Battle.Interval / 10}s   ·   Both sides redirect future troops from resolved lanes", 18, 660, 15, Dim);
    }
    void Range(Vector2 p, int reach, bool ok, float scale)
    {
        Color c = ok ? Mint : Coral;
        // Clip the same distance rule as combat to this lane's reachable strip.
        int lane = Nearest(p).lane;
        float center = 169 + lane * 180;
        if (!ok || reach == 0) { DrawRect(new(p - new Vector2(23, 21), new(46, 42)), c, false, 3); return; }
        for (int j = -39; j <= 39; j++)
        {
            float dy = Math.Abs(center + j - p.Y) / 12.5f;
            float dx = Math.Min(reach - .4f * dy, (reach - dy) / .4f);
            if (dx < 0) continue;
            float left = Math.Max(90, p.X - scale * dx), right = Math.Min(409, p.X + scale * dx);
            if (left >= right) continue;
            Box(left, center + j, right - left, 1, c with { A = .24f });
            Box(right - 2, center + j, 2, 1, c);
            Box(left, center + j, 2, 1, c);
        }
    }
    Vector2 World(int lane, float x, float y) => new Vector2(640, 350) + pan +
        new Vector2((x - 3000) * .178f, (lane - 1) * 179 + 14 + y * .14f) * zoom;
    void Fighter(Actor u, Vector2 v, Color team)
    {
        var s = u.Site!;
        if (u.Structure) { Icon(s.Def, v.X, v.Y, 31 * zoom, team); return; }
        float dir = u.Side == 0 ? 1 : -1;
        float gait = u.Ready < battle!.Tick ? Mathf.Sin((battle.Tick + u.X) * .55f) : 0;
        DrawSetTransform(v, 0, new(dir * zoom, zoom));
        Box(-8, 4, 16, 4, Ink with { A = .5f });
        Box(-5, 0, 3, 6 + gait, Ink); Box(2, 0, 3, 6 - gait, Ink);
        if (s.Def.Role == "horse") { Box(-11, -3, 21, 6, new("633933")); Box(7, -8, 6, 9, Gold); }
        if (s.Def.Role == "siege") { Box(-10, -8, 19, 10, Gold, Ink); DrawCircle(new(-5, 1), 4, Ink); DrawCircle(new(5, 1), 4, Ink); }
        Box(-6, -9, 12, 11, team, Ink); Box(-5, -16, 10, 8, Cream, Ink);
        Box(-6, -17, 12, 4, team); Box(1, -12, 4, 2, Ink);
        if (s.Def.Role == "heal")
        {
            Box(-1, -24, 3, 9, Mint); Box(-4, -21, 9, 3, Mint);
        }
        if (s.Def.Role == "pike") { DrawLine(new(5, -3), new(21, -10), Gold, 2); Poly(Cream, new(20, -12), new(26, -13), new(21, -7)); }
        else if (u.Reach >= 500) DrawArc(new(4, -6), 8, -1.2f, 1.2f, 9, Gold, 2);
        else { DrawLine(new(5, -3), new(10, -16), Cream, 2); DrawCircle(new(-4, -4), 4, u.Guard ? Gold : team.Darkened(.4f)); }
        DrawSetTransform(Vector2.Zero);
    }
    void Combat()
    {
        var b = battle!;
        Actor? inspect = null;
        for (int l = 0; l < 3; l++)
        {
            var left = World(l, 0, 0);
            float y = left.Y;
            Grass(0, y - 82 * zoom, 1280, 164 * zoom);
            if (l < 2) River(0, y + 89 * zoom, 1280);
            foreach (int side in new[] { 0, 1 })
            {
                var col = side == 0 ? Mint : Coral;
                float x = World(l, side == 0 ? 0 : 6000, 0).X;
                var score = b.Scores[side][l];
                Castle(x, y + 18 * zoom, .84f * zoom, col, score.Bastion == 0);
                Box(x - 63, y - 76 * zoom, 126, 23, Ink);
                Box(x - 61, y - 74 * zoom, 122 * score.Bastion / Battle.Hp, 19, col.Darkened(.49f));
                Mid($"{score.Bastion} / {Battle.Hp}", x - 63, y - 59 * zoom, 126, 13);
            }
            if (b.Closed(l))
            {
                Box(0, y - 82 * zoom, 1280, 164 * zoom, Ink with { A = .65f });
                int win = b.Scores[1][l].Bastion == 0 ? 1 : 0;
                Mid(lanes[l].ToUpperInvariant() + "   /   " + (win == 1 ? "CAPTURED" : "LOST") + "    ·    Waves redirected", 300, y + 6, 680, 20, win == 1 ? Mint : Coral);
                continue;
            }
            Box(565, y - 81 * zoom, 150, 19, Ink);
            Mid(lanes[l].ToUpperInvariant(), 565, y - 67 * zoom, 150, 13, Cream);
            foreach (var u in b.Fronts[l].Where(a => !a.Bastion).OrderBy(a => a.Y))
            {
                var v = World(l, u.ScreenX, u.Y);
                if (!u.Structure) v.X += (u.Y / 91 % 2) * 7 * zoom;
                var color = u.Side == 0 ? Mint : Coral;
                Fighter(u, v, color);
                Box(v.X - 10 * zoom, v.Y - 23 * zoom, 20 * zoom, 3 * zoom, Ink);
                Box(v.X - 10 * zoom, v.Y - 23 * zoom, 20 * zoom * u.Health / u.Max, 3 * zoom, color);
                if ((v - new Vector2(0, 7)).DistanceTo(mouse) < 15 * zoom) inspect = u;
            }
        }
        foreach (var fx in b.Events)
        {
            var start = World(fx.Lane, fx.X, fx.Y);
            var end = World(fx.Lane, fx.ToX, fx.ToY);
            float t = (b.Tick - fx.Tick) / 10f;
            var col = (fx.Type == "heal" ? Mint : fx.Type == "death" ? Coral : Gold) with { A = 1 - t };
            if (fx.Type is "death" or "wave" or "fall")
                DrawArc(start, 5 + (fx.Type == "fall" ? 83 : 19) * t, 0, Mathf.Tau, 28, col, 2);
            else
            {
                var tip = start.Lerp(end, Math.Min(1, t * 2));
                DrawLine(tip.Lerp(start, .32f), tip, col, 2);
                DrawCircle(tip, 3, col);
            }
        }
        Box(0, 0, 1280, 92, Ink); Box(0, 633, 1280, 87, Ink);
        var rival = run.Fight!.Rival;
        Label($"You    /    {P.Race} · {P.Leader}", 21, 32, 20, Mint, 400);
        Label($"{rival.Name}    /    {rival.City.Race} · {rival.City.Leader}", 850, 32, 20, Coral, 410);
        Label($"Taken  {b.Scores[1].Count(s => s.Bastion == 0)} / 2     ·     Round {P.Round}", 21, 64, 16, Dim);
        Label($"Taken  {b.Scores[0].Count(s => s.Bastion == 0)} / 2     ·     Record {rival.City.Wins}–{rival.City.Losses}", 850, 64, 16, Dim);
        Mid($"{(Battle.Limit - b.Tick) / 10f:0.0}s", 454, 41, 372, 31, Cream);
        Mid($"{(replay ? "REPLAY   ·   " : "")}Wave {b.Wave}    /    Next in {(b.Wave * Battle.Interval - b.Tick) / 10f:0.#}s", 437, 71, 406, 16, Gold);
        if (inspect != null)
        {
            var a = inspect.Site!;
            Label($"{a.Def.Name} #{a.Item.Id}    {inspect.Health}/{inspect.Max} HP    Hit {a.Hit}    Armor {a.Armor}    Range {inspect.Reach / 100}    {a.Def.Role}   {string.Join("  ", a.Gear)}", 21, 660, 16, Cream, 1230);
        }
        else Label("Space pauses   ·   Right steps   ·   Wheel zooms   ·   Middle drag pans   ·   F resets   ·   Hover to inspect", 21, 660, 15, Dim);
        Btn(paused ? "Resume" : "Pause", 20, 671, 129, 37, () => paused = !paused);
        foreach (int n in new[] { 1, 2, 4, 8 }) Btn(n + "×", 164 + 70 * (int)Math.Log2(n), 671, 62, 37, () => speed = n, speed == n);
        Btn("Step", 454, 671, 84, 37, () => { paused = true; Advance(1); });
        Btn("Save & exit", 940, 671, 139, 37, Menu);
        Btn("Finish", 1093, 671, 165, 37, () => Advance(Battle.Limit), main: true);
    }
    void Results()
    {
        var f = run.Fight!;
        var report = f.Result!;
        var last = run.History.Last();
        string outcome = report.Outcome == 1 ? "Victory" : report.Outcome == 0 ? "Draw · life lost" : "Defeat";
        Label(outcome, 48, 73, 40, report.Outcome == 1 ? Mint : Coral);
        Label($"vs {last.Name}   /   {f.Rival.City.Race} · {f.Rival.City.Leader}    /    {report.Ticks / 10f:0.0}s    /    {(report.Ticks == Battle.Limit ? "Timeout" : "Two bastions")}", 51, 110, 18, Dim);
        Label($"{P.Wins} wins    {3 - P.Losses} lives", 942, 65, 26, Gold);
        Label(P.Over ? P.Wins == 5 ? "KINGDOM TRIUMPHANT" : "RUN ENDED" : "RUN IN PROGRESS", 943, 99, 16, Cream);
        string[] titles = ["LANE", "BASTION HP", "TROOPS", "KILLS", "DAMAGE", "DEFENSE DMG", "REDIRECTED"];
        for (int j = 0; j < titles.Length; j++) Label(titles[j], 64 + j * 169, 165, 14, Dim);
        for (int i = 0; i < 3; i++)
        {
            int y = 180 + 60 * i;
            Box(48, y, 1182, 53, Panel);
            var a = report.Lanes[0][i]; var b = report.Lanes[1][i];
            Label(lanes[i], 64, y + 34, 19, a.Bastion == 0 ? Coral : b.Bastion == 0 ? Mint : Cream);
            int[] Values(LaneScore s) => [s.Bastion, s.Sent, s.Kills, s.Damage, s.Defense, s.Redirected];
            for (int j = 0; j < 6; j++) Label($"{Values(a)[j]}  /  {Values(b)[j]}", 233 + 169 * j, y + 34, 17, Cream);
        }
        Label("Your totals / opponent totals      ·      Timeout compares surviving bastions, then remaining HP.", 50, 386, 15, Dim);
        Label("SETTLEMENT", 50, 437, 16, Gold);
        Label($"{f.Player.City.Gold}g saved   +   {last.Income - (P.Over ? 0 : Market.Stipend)}g produced   +   {(P.Over ? 0 : Market.Stipend)}g stipend   =   {P.Gold}g", 50, 475, 19, Cream);
        if (report.Contributions.Count > 0)
        {
            var top = report.Contributions.MaxBy(p => p.Value);
            Label($"Most damage    {P.Find(top.Key)!.Def.Name} #{top.Key}   ·   {top.Value}", 50, 520, 18, Mint);
        }
        if (!P.Over) Label("Your expansion and free pick are ready.", 50, 563, 16, Dim);
        Label("ENCOUNTERS", 720, 437, 16, Gold);
        int k = 0;
        foreach (var e in run.History)
            Label($"{++k}     {e.Name}      {e.Ticks / 10f:0.#}s      {(e.Outcome == 1 ? "Victory" : e.Outcome == 0 ? "Draw" : "Defeat")}", 720, 446 + k * 23, 16, e.Outcome > 0 ? Mint : Coral);
        Btn("Menu", 49, 637, 171, 50, Menu);
        Btn("Watch replay", 239, 637, 198, 50, () => Play(true));
        Btn(P.Over ? "New run" : "Next round  →", 947, 637, 280, 50, () =>
        {
            if (P.Over) Menu(); else { run = run.Continue(); Prepare(); Save(); }
        }, main: true, size: 19);
    }
    void LibraryView()
    {
        var entries = library.Entries.OrderByDescending(s => s.Local).ToArray();
        libraryIndex = (libraryIndex + entries.Length) % entries.Length;
        var s = entries[libraryIndex]; var plan = s.City; var read = Spatial.Resolve(plan);
        Label("Opponent library", 26, 51, 26, Gold);
        Btn("‹", 325, 21, 63, 42, () => libraryIndex--);
        Btn("›", 398, 21, 63, 42, () => libraryIndex++);
        Label($"{libraryIndex + 1} / {entries.Length}", 482, 49, 16, Dim);
        Btn("Next round", 636, 21, 150, 42, () => libraryIndex = Math.Max(0, Array.FindIndex(entries, a => a.City.Round == plan.Round % 7 + 1)));
        Btn(inspectField ? "Inventory" : "Deployment", 799, 21, 164, 42, () => inspectField = !inspectField);
        Btn("Menu", 1096, 21, 153, 42, Menu);
        zoom = 1; pan = default; hover = null;
        Label($"{s.Name}    ·    {plan.Race} {plan.Leader}     ·     {plan.Wins} W   {plan.Losses} L", 328, 100, 19, Cream);
        if (inspectField)
        {
            for (int l = 0; l < 3; l++)
            {
                int y = 181 + l * 142;
                Grass(330, y - 63, 585, 126);
                Castle(380, y + 10, .68f, Mint);
                foreach (var post in plan.Posts.Where(d => d.Lane == l)) Icon(plan.Find(post.Id)!.Def, 420 + post.X * 15, y + post.Y * 10, 33);
                Label($"{lanes[l]}   {read.Lanes()[l]:0.##}/wave", 708, y, 16, Cream);
            }
        }
        else Paint(plan, read, false);
        int j = 0;
        foreach (var a in plan.Active)
        {
            float x = j < 18 ? 20 : 942, y = 116 + j % 18 * 30;
            Label($"{a.Def.Name}   {a.Trait}", x, y, 15, ColorOf(a.Def), 291); j++;
        }
        Mid($"{read.Gold}g / round   ·   Food {read.Demand}/{read.Food}   ·   {plan.Posts.Count} defenses    ·    {plan.Items.Count(a => a.Host != 0)} overlays", 320, 596, 600, 16, Mint);
        Mid("Recorded kingdoms appear first. These snapshots are read-only.", 320, 644, 600, 15, Dim);
    }
}
