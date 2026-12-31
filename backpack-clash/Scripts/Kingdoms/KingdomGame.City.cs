using BackpackClash.Simulation.Kingdoms;
using Godot;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Race = BackpackClash.Simulation.PrototypeA.Race;
using static BackpackClash.Simulation.Kingdoms.Category;

namespace BackpackClash.Kingdoms;

public partial class KingdomGame
{
    static readonly Rect2 Board = new(328, 118, 590, 412), Tray = new(328, 579, 590, 104);
    HashSet<Cell>? viewLand;
    Vector2 origin;
    float tile;
    Piece? hover;
    Cell Cursor() => new((int)Math.Floor((mouse.X - origin.X) / tile), (int)Math.Floor((mouse.Y - origin.Y) / tile));
    Vector2 Point(Cell c) => origin + new Vector2(c.X, c.Y) * tile;
    bool CellVisible(Cell c) => Board.Encloses(new Rect2(Point(c), Vector2.One * tile));
    void Frame(Plan plan)
    {
        var land = plan.Land;
        if (viewLand == null) { pan = default; zoom = 1; viewLand = land; }
        int left = land.Min(c => c.X), top = land.Min(c => c.Y), w = land.Max(c => c.X) - left + 1, h = land.Max(c => c.Y) - top + 1;
        float padding = expansion >= 0 ? 7 : 1;
        tile = Mathf.Floor(Math.Min(72, Math.Min(580 / (w + padding), 408 / (h + padding))) * zoom);
        tile = Math.Max(4, tile);
        origin = Board.GetCenter() + pan - new Vector2(left + w / 2f, top + h / 2f) * tile;
    }
    Edit? Proposed()
    {
        if (!Board.HasPoint(mouse)) return null;
        var pos = Cursor().Shift(anchor, -1);
        if (expansion >= 0) return new(Op.Expand, expansion, Pos: pos, Turn: turn);
        if (P.Find(picked) is not { } item) return null;
        if (item.Def.Kind == Overlay) return new(Op.Equip, picked, P.Active.FirstOrDefault(i => i.Cells.Contains(Cursor()))?.Id ?? 0);
        return new(Op.Move, picked, Pos: pos, Turn: turn);
    }
    void Drop()
    {
        if (Proposed() is { } edit) Apply(edit, edit.Action == Op.Expand ? "Inventory expanded" : "");
        else Cancel();
    }
    void Tile(Cell c, Color fill, Color edge, float width = 1)
    {
        if (!CellVisible(c)) return;
        var v = Point(c);
        Box(v.X + 1, v.Y + 1, tile - 2, tile - 2, fill, edge, width);
    }
    void Paint(Plan plan, Readout field, bool interactive)
    {
        Frame(plan);
        Box(328, 118, 590, 412, new("101f29"), Line);
        foreach (var c in plan.Land) Tile(c, Panel, Line);
        var edit = interactive ? Proposed() : null;
        var preview = edit == null ? null : Planning.Try(plan, edit);
        var after = preview?.Next;
        var shown = after != null ? Spatial.Resolve(after) : field;
        var focus = interactive ? (Board.HasPoint(mouse) ? plan.Find(picked) ?? hover : hover ?? plan.Find(picked)) ?? plan.Find(selected) : hover;
        int target = edit is { Action: Op.Equip } ? edit.Other : focus?.Id ?? 0;
        var site = shown.Sites.GetValueOrDefault(target);
        foreach (var i in (after ?? plan).Active)
        {
            var def = i.Def;
            var col = ColorOf(def);
            bool linked = site != null && (site.Targets.Contains(i.Id) || site.Neighbors.Contains(i.Id));
            bool compatible = focus?.Def.Kind == Overlay && Planning.Try(plan, new(Op.Equip, focus.Id, i.Id)).Next != null;
            var cells = i.Cells;
            foreach (var c in cells)
            {
                if (!CellVisible(c)) continue;
                var v = Point(c);
                Box(v.X, v.Y, tile, tile, Ink.Lerp(col, linked ? .57f : .30f));
                DrawRect(new(v.X + 2, v.Y + 2, tile - 4, tile - 4), col with { A = .16f }, false);
                for (int n = 0; n < 4; n++)
                {
                    if (cells.Contains(c.Shift(Shapes.Steps[n]))) continue;
                    float a = tile - 1;
                    Vector2[] corners = [new(a, 1), new(a, a), new(1, a), new(1, 1)];
                    DrawLine(v + corners[n], v + corners[(n + 1) % 4], i.Id == target ? Cream : compatible || linked ? Mint : col, linked || i.Id == target ? 3 : 2);
                }
            }
            var home = cells.FirstOrDefault(CellVisible);
            if (!cells.Any(CellVisible)) continue;
            var center = Point(home) + Vector2.One * tile / 2;
            Icon(def, center.X, center.Y, Math.Min(44, tile * .70f));
            var gear = (after ?? plan).Gear(i.Id).ToArray();
            for (int j = 0; j < gear.Length; j++) Gem(center.X - tile * .32f + j * 10, center.Y + tile * .32f, 5, Lilac);
            if (tile >= 40 && cells.Length > 1 && CellVisible(cells[^1]))
            {
                var tag = Point(cells[^1]);
                string name = def.Name.Split(' ')[0];
                if (tile < 56 && name.Length > 5) name = name[..4] + ".";
                Mid(name, tag.X + 1, tag.Y + tile * .55f, tile - 2, 13, Cream);
                if (def.Kind == Army) Mid(lanes[i.Lane], tag.X + 2, tag.Y + tile * .55f + 14, tile - 4, 11, Dim);
            }
            if (i.Id == target && tile > 25)
            {
                string[] arrows = ["→", "↓", "←", "↑"];
                Label(arrows[i.Turn], center.X + tile * .21f, center.Y - tile * .18f, 17, Gold);
            }
        }
        foreach (var i in plan.Active)
            foreach (var c in i.Cells.Where(CellVisible))
                if (interactive) handles.Add((new(Point(c), Vector2.One * tile), i.Id, 0));
        if (site != null)
        {
            foreach (var c in site.Area) Tile(c, Gold with { A = .10f }, Gold with { A = .85f }, 2);
            foreach (var c in site.Field) Tile(c, Mint with { A = .13f }, Mint, 2);
        }
        if (edit is { Action: Op.Move or Op.Expand })
        {
            var shape = edit.Action == Op.Expand ? plan.Expansions[0][expansion] : plan.Find(edit.Id)!.Def.Shape;
            foreach (var c in Shapes.At(shape, turn, edit.Pos))
                Tile(c, after == null ? Coral with { A = .4f } : Mint with { A = .16f }, after == null ? Coral : Mint, 2);
        }
        if (interactive)
        {
            if (preview != null && after == null) Mid(preview.Message, 328, 111, 590, 14, Coral);
            else Mid($"{plan.Active.Sum(x => x.Cells.Length)} / {plan.Land.Count} cells   ·   Gold outline = keyword    Mint = support", 330, 111, 586, 14, Dim);
            Inspector(focus, site, shown, edit);
        }
    }
    void City()
    {
        hover = null;
        if (recipes) Book(); else Shop();
        if (Board.HasPoint(mouse) && tile > 0) hover = P.Active.FirstOrDefault(i => i.Cells.Contains(Cursor()));
        Btn(recipes ? "Market" : "Recipes", 328, 72, 112, 26, () => { recipes = !recipes; transaction = null; });
        Btn("Fit view", 448, 72, 91, 26, () => viewLand = null);
        if (P.Expansions.Count > 0)
        {
            Label($"Expand ({P.Expansions.Count})", 552, 91, 14, Gold);
            for (int j = 0; j < P.Expansions[0].Length; j++)
            {
                int k = j, x = 648 + 65 * j;
                Btn("", x, 69, 60, 30, () => { Cancel(); expansion = k; anchor = Shapes.Tiles(P.Expansions[0][k])[0]; }, expansion == j);
                Mini(P.Expansions[0][j], x + 17, 71, 26, Gold);
            }
        }
        else Label("New expansion after each battle", 572, 91, 15, Dim);
        TrayView();
        Paint(P, stats, true);
    }
    void Shop()
    {
        Label("MARKET", 15, 95, 18, Gold);
        Btn("Reroll  5g", 196, 72, 116, 30, () => Apply(new(Op.Roll)));
        Label("Choose one free", 15, 122, 14, Mint);
        int gift = 0, paid = 0;
        foreach (var o in P.Shop.OrderByDescending(o => o.Free))
        {
            int i = o.Free ? gift++ : paid++;
            int x = 13 + (i % 2) * 154, y = (o.Free ? 129 : 305) + i / 2 * 75;
            var a = o.Item; var d = a.Def;
            var rect = new Rect2(x, y, 148, 69);
            var col = ColorOf(d);
            bool hot = rect.HasPoint(mouse);
            Box(x, y, 148, 69, hot ? Line : Panel, o.Pin ? Gold : hot ? Mint : Line);
            Box(x, y, 3, 69, col);
            Label(d.Name, x + 8, y + 18, 14, Cream, 136);
            Mini(d.Shape, x + 6, y + 23, 25, col);
            Label(a.Trait, x + 35, y + 40, 13, col, 110);
            Label(o.Free ? "FREE" : $"{a.Paid}g", x + 8, y + 61, 14, o.Free ? Mint : a.Paid > P.Gold ? Coral : Gold);
            Label(d.Rarity == 3 ? "Rare" : d.Rarity == 2 ? "Fine" : "", x + 50, y + 61, 12, Dim);
            if (hot) hover = a;
            buttons.Add((rect, () => Apply(new(Op.Buy, a.Id))));
            if (!o.Free) Btn(o.Pin ? "Held" : "Pin", x + 96, y + 46, 46, 21, () => Apply(new(Op.Pin, a.Id)), o.Pin, size: 12);
        }
        if (gift == 0) Mid("Free item claimed", 13, 201, 300, 17, Dim);
        Label("Paid offers   /   click to buy", 15, 297, 14, Dim);
    }
    void TrayView()
    {
        var items = P.Reserve.ToArray();
        reservePage = Math.Clamp(reservePage, 0, Math.Max(0, (items.Length - 1) / 6));
        Label($"RESERVE    {items.Length} inactive", 329, 561, 15, Dim);
        Btn("‹", 816, 539, 44, 31, () => reservePage--);
        Btn("›", 871, 539, 44, 31, () => reservePage++);
        for (int i = 0; i < 6; i++)
        {
            int x = 328 + 99 * i;
            Box(x, 579, 94, 101, Deep, Line);
            if (i + reservePage * 6 >= items.Length) continue;
            var a = items[i + reservePage * 6]; var d = a.Def;
            var rect = new Rect2(x, 579, 94, 101);
            handles.Add((rect, a.Id, 0));
            if (rect.HasPoint(mouse)) hover = a;
            if (a.Id == picked || rect.HasPoint(mouse)) DrawRect(rect, Gold, false, 2);
            Icon(d, x + 29, 608, 34); Mini(d.Shape, x + 53, 596, 27, ColorOf(d));
            Mid(d.Name, x + 3, 646, 88, 14, Cream);
            Mid(a.Trait, x + 3, 666, 88, 12, ColorOf(d));
        }
    }
    void Book()
    {
        Label("RECIPES", 14, 99, 18, Gold);
        int j = 0;
        foreach (var r in Catalogue.Recipes.OrderByDescending(r => P.Items.Any(i => i.Key == r.Primary) && P.Items.Any(i => i.Key == r.Other))
            .ThenByDescending(r => P.Find(selected)?.Key == r.Primary).Skip(recipePage * 10).Take(10))
        {
            var a = P.Items.Where(i => i.Key == r.Primary).OrderByDescending(i => i.Id == selected).FirstOrDefault();
            var b = P.Items.Find(i => i.Key == r.Other);
            int y = 117 + j++ * 52;
            bool available = a != null && b != null;
            var d = Catalogue.All[r.Result];
            Btn("", 14, y, 296, 47, () =>
            {
                if (available) { selected = a!.Id; picked = 0; transaction = new(Op.Craft, a.Id, b!.Id); }
                else note = "Collect both ingredients first";
            }, available);
            Label(Catalogue.All[r.Primary].Name + " + " + Catalogue.All[r.Other].Name, 22, y + 17, 13, Dim, 275);
            Label("→ " + d.Name, 22, y + 38, 15, available ? Mint : Cream, 234);
            Mini(d.Shape, 274, y + 17, 26, ColorOf(d));
        }
        Btn($"Page {recipePage + 1} / 2   ›", 14, 643, 296, 34, () => recipePage = 1 - recipePage);
    }
    static string Change(Site? before, Site after)
    {
        if (before == null) return after.Def.Name + " → " + after.Summary;
        List<string> changes = [];
        void Delta(string name, double x, double y)
        {
            if (Math.Abs(x - y) > .0001) changes.Add($"{name} {x:0.##}→{y:0.##}");
        }
        Delta("wave", before.Rate, after.Rate); Delta("hit", before.Hit, after.Hit);
        Delta("HP", before.Hp, after.Hp); Delta("armor", before.Armor, after.Armor);
        Delta("gold", before.Gold, after.Gold); Delta("food", before.Food, after.Food);
        Delta("cost", before.Demand, after.Demand); Delta("reach", before.Reach, after.Reach);
        Delta("speed", before.Speed, after.Speed); Delta("ticks", before.Delay, after.Delay);
        Delta("posts", before.Copies, after.Copies); Delta("links", before.Targets.Count, after.Targets.Count);
        if (after.Def.Kind == Support) Delta("aura", before.Effect, after.Effect);
        if (after.Def.Kind == Army)
        {
            Delta("first", before.Output(1) - before.Rate, after.Output(1) - after.Rate);
            Delta("third", before.Output(3) - before.Rate, after.Output(3) - after.Rate);
        }
        if (changes.Count == 0 && !before.Gear.SetEquals(after.Gear)) changes.Add("overlay changed");
        return changes.Count == 0 ? "" : after.Def.Name + "   " + string.Join("   ", changes.Take(2));
    }
    void Inspector(Piece? focus, Site? site, Readout shown, Edit? edit)
    {
        Box(931, 77, 334, 604, Deep, Line);
        void Row(string s, int y, Color? c = null, int size = 15) => Label(s, 948, y, size, c, 301);
        if (transaction != null)
        {
            Confirm(transaction); return;
        }
        if (expansion >= 0)
        {
            Row("Expand your kingdom", 122, Gold, 22);
            Mini(P.Expansions[0][expansion], 1022, 178, 142, Mint, turn);
            Row("R rotates. Touch an unlocked side.", 369);
            Row("Click the board to add all marked cells.", 398);
            Btn("Defer", 951, 475, 294, 43, Cancel);
            return;
        }
        if (focus == null)
        {
            Row("Your kingdom", 119, Cream, 23);
            Row(Catalogue.Tradeoffs[(int)P.Leader].Split(" | ")[0], 154, Mint);
            Row(Catalogue.Tradeoffs[(int)P.Leader].Split(" | ")[1], 178, Coral);
            Row("TROOPS PER WAVE   /   average", 232, Dim);
            var rates = stats.Lanes();
            for (int i = 0; i < 3; i++) Row($"{lanes[i]}     {rates[i]:0.##}", 265 + 31 * i, Sky, 18);
            Row($"{P.Posts.Count} / {stats.Defenses.Sum(s => s.Copies)} defenses placed", 377, Gold);
            Row($"Recruitment   {stats.Supply:P0} supplied", 412, stats.Supply < 1 ? Coral : Mint);
            Row("Click an offer to claim it, then place it.", 464);
            Row("Drag to reserve to free space.", 490);
            Row(P.Race switch
            {
                Race.Orks => "Feed a 12g+ matching or economy site.",
                Race.Dwarves => "Select a duplicate to fuse it.",
                _ => "Select a site to craft or improve it."
            }, 516);
            Row("Use Deployment to assign lanes.", 542);
            Row("Win two lanes or lead at timeout.", 568);
            Row("Draws cost a life.", 594, Coral);
            Row($"Seed   {P.Seed}", 654, Dim);
            return;
        }
        var a = focus; var d = a.Def;
        bool owned = P.Find(a.Id) != null;
        var col = ColorOf(d);
        Row($"{d.Kind.ToString().ToUpperInvariant()}   /   #{a.Id}   {(a.Level > 0 ? "+" + a.Level : "")}", 107, col, 14);
        Label(d.Name, 948, 142, 24, Cream, 244); Icon(d, 1220, 119, 42);
        Row(d.Description, 171, TextColor);
        Row(a.Trait, 201, col, 18);
        if (d.Kind != Overlay) Row(Spatial.Rule(a.Word) + " · cap 80%", 224, Dim);
        else Row("Place on a highlighted site", 224, Dim);
        if (site != null)
        {
            Row($"{site.Def.Name}   ·   {site.Count} {(site.Count == 1 ? "match" : "matches")}  +{site.Word:0.#}%", 254, Gold);
            Row(site.Summary, 280, Mint, 18);
            if (site.Def.Body != null) Row($"Armor {site.Armor}  Reach {site.Reach}  {site.Delay / 10.0:0.#}s  {d.Role}", 303, Dim);
            else if (site.Def.Aura != null) Row(site.Targets.Count == 0 ? "No compatible targets" : "Affects " + string.Join(", ", site.Targets.Select(n => P.Find(n)!.Def.Name)), 303, Dim);
            if (edit != null)
            {
                var changes = shown.Sites.Values.Select(s => Change(stats.Sites.GetValueOrDefault(s.Item.Id), s))
                    .Where(line => line != "").ToArray();
                Row($"Preview   {changes.Length} changed   ·   {shown.Gold - stats.Gold:+0;-0;0}g    Food {shown.Demand}/{shown.Food}", 328, Gold);
                int y = 350;
                foreach (var line in changes.Take(4)) { Row(line, y, Mint, 13); y += 19; }
            }
            else
            {
                int y = 329;
                foreach (var s in site.Sources.Take(4)) { Row(s, y, Gold, 14); y += 21; }
                if (d.Kind == Army) Row($"Wave 1: {site.Output(1):0.##}  ·  Wave 3: {site.Output(3):0.##}  ·  {lanes[a.Lane]} lane", 419, Sky);
            }
        }
        else if (d.Body is { } b)
        {
            Row($"Base   {b.Hp} HP  ·  {b.Hit} hit  ·  {b.Armor} armor", 260);
            Row($"Reach {b.Range}   Interval {b.Delay / 10f:0.#}s   {b.Skill}", 283, Dim);
        }
        if (!owned)
        {
            if (d.Kind == Defense) Row($"Grants {d.Copies} deployment(s)   ·   {d.Role}", 307, Sky);
            var pair = Catalogue.Recipes.FirstOrDefault(r => r.Primary == a.Key || r.Other == a.Key);
            if (pair != null) Row($"With {Catalogue.All[pair.Primary == a.Key ? pair.Other : pair.Primary].Name} → {Catalogue.All[pair.Result].Name}", 551, Mint);
            Mini(d.Shape, 1025, 375, 135, col);
            Row(a.Paid == 0 ? "Free pick   ·   choose just one" : $"Click to buy for {a.Paid}g", 609, Gold, 18); return;
        }
        if (d.Kind != Overlay)
        {
            var gears = P.Gear(a.Id).ToArray();
            Row($"Sockets   {gears.Length} / {a.Slots(P.Leader)}    ·    drag to transfer", 450, Lilac);
            for (int k = 0; k < gears.Length; k++)
            {
                var g = gears[k]; int y = 460 + 28 * k;
                handles.Add((new(948, y, 208, 25), g.Id, 0));
                Box(948, y, 208, 25, Panel); Label(g.Def.Name, 957, y + 18, 14, Lilac);
                Btn("Remove", 1164, y, 82, 25, () => Apply(new(Op.Store, g.Id)), size: 13);
            }
            var combos = P.Items.SelectMany(i => new[] { new Edit(Op.Craft, a.Id, i.Id), new Edit(Op.Improve, a.Id, i.Id) })
                .Where(e => Planning.Try(P, e).Next != null).ToArray();
            if (combos.Length > 0)
            {
                var e = combos[recipeIndex % combos.Length]; var other = P.Find(e.Other)!;
                var verb = e.Action == Op.Craft ? "Combine" : P.Race == Race.Orks ? "Sacrifice" : "Fuse";
                Btn($"{verb}  {other.Def.Name} #{other.Id}", 948, 550, 243, 35, () => transaction = e, true);
                Btn("›", 1200, 550, 46, 35, () => recipeIndex++);
            }
            Btn("Rotate R", 948, 595, 142, 33, Rotate);
            Btn("Store", 1100, 595, 146, 33, () => Apply(new(Op.Store, a.Id)));
        }
        Btn($"Sell  {a.Sell}g", 948, 637, 142, 32, () => Apply(new(Op.Sell, a.Id)));
        Btn("Cancel", 1100, 637, 146, 32, Cancel);
    }
    void Confirm(Edit edit)
    {
        var after = Planning.Try(P, edit).Require();
        var result = after.Find(edit.Id)!;
        var consumed = P.Find(edit.Other)!;
        var d = result.Def;
        Label(edit.Action == Op.Craft ? "Craft item" : P.Race == Race.Orks ? "Sacrifice" : "Fusion", 950, 118, 23, Gold);
        Label($"Consume {consumed.Def.Name} #{consumed.Id}", 950, 157, 16, Coral, 292);
        Mini(d.Shape, 1026, 181, 137, ColorOf(d), result.Turn);
        Mid(d.Name, 950, 356, 296, 23, Cream);
        Mid(d.Description, 950, 384, 296, 16, Dim);
        Mid($"Retain #{result.Id} · {result.Trait}", 950, 414, 296, 16, Mint);
        Mid(result.Pos == null ? "Result goes to reserve" : Spatial.Resolve(after).Sites[result.Id].Summary, 950, 442, 296, 16, Gold);
        Mid($"Level {result.Level}/2   ·   {after.Gear(result.Id).Count()} / {result.Slots(P.Leader)} sockets", 950, 473, 296);
        var released = P.Items.Where(i => i.Host != 0 && after.Find(i.Id)?.Host == 0);
        Mid("Returned gear   " + (released.Any() ? string.Join(", ", released.Select(i => i.Def.Name)) : "None"), 950, 503, 296, 14, Lilac);
        if (edit.Action == Op.Improve) Mid(P.Race == Race.Orks ? "+22% base per level" : "+35% base per level", 950, 531, 296);
        else Mid("Keep   " + string.Join(", ", after.Gear(result.Id).Select(i => i.Def.Name)), 950, 531, 296, 14, Mint);
        Btn("Confirm", 951, 563, 294, 43, () => Apply(edit, d.Name + " ready"), main: true);
        Btn("Back", 951, 618, 294, 39, () => transaction = null);
    }
}
