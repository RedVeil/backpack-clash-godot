using BackpackClash.Simulation.CityDefense;
using Godot;
using Shapes = BackpackClash.Simulation.Kingdoms.Shapes;
using static BackpackClash.CityDefense.Surface;

namespace BackpackClash.CityDefense;

public partial class CityGame
{
    static Color Hue(Kind kind) => kind switch
    {
        Kind.Army => Blue,
        Kind.Tower => Red,
        Kind.Economy => Gold,
        Kind.Support => Mint,
        _ => new("d1abff")
    };
    void DrawHud(Surface s)
    {
        float mid = s.H / 2;
        s.Icon("fort", 32, mid, 41);
        s.Text(62, mid - 7, "Crownreach", 19, Milk, true);
        s.Text(62, mid + 11, "PROTOTYPE  A6.2", 10, Dim, true);
        float w = (s.W - 198) / 5;
        void Metric(int i, string title, string value, Color color)
        {
            float x = 186 + w * i;
            s.Line(x, 13, x, 47, Edge);
            s.Text(x + 13, mid - 11, title, 11, Dim, true, w - 18);
            s.Text(x + 13, mid + 9, value, 18, color, true, w - 18);
        }
        var p = run.Result != null && !Playing ? run.City : City;
        Metric(0, "TREASURY", p.Gold + " gold", Gold);
        Metric(1, "ROUND", City.Round.ToString(), Milk);
        Metric(2, "WINS", p.Wins + " / 5", Mint);
        Metric(3, "LIVES", string.Join(" ", Enumerable.Range(0, 3).Select(i => i < 3 - p.Losses ? "♥" : "♡")), Red);
        if (battle != null)
            Metric(4, replay ? "REPLAY" : paused && Playing ? "PAUSED" : Playing ? "TIME LEFT" : "DURATION",
                Playing ? $"{(Battle.Limit - battle.Tick + 9) / 10}s" : $"{battle.Tick / 10.0:0.#}s", Milk);
        else Metric(4, "NEXT ROUND", $"+{Book.Stipend}g + trade", Milk);
    }
    static string Bastions(Score score) => score.Bastions == 1 ? "1 bastion" : $"{score.Bastions} bastions";

    string Points(decimal value)
    {
        // Keep close finishes distinguishable even when the gap is a fraction of a point.
        bool close = battle?.Result is { } r && Math.Abs(r.Home.Total - r.Away.Total) < 1;
        return value.ToString(close ? "#,0.####" : "#,0.#");
    }

    Vector2 Badge(int lane)
    {
        var bridge = Bridge(lane);
        float above = 0, below = 0;
        // Both approaches can bend near the bridge. Keep the badge within
        // this bridge's half of the gap so adjacent badges cannot collide.
        for (int side = 0; side < 2; side++)
        {
            var path = (side == 0 ? future ?? home : rival).Paths[lane];
            foreach (var cell in path)
            {
                var offset = Point(cell, side) - bridge;
                if (Math.Abs(offset.X) > 85 + Tile.X * .5f) continue;
                above = Math.Max(above, -offset.Y);
                below = Math.Max(below, offset.Y);
            }
        }
        float gap = Tile.Y * .5f + 15;
        bool under = above > below || bridge.Y - above - gap < MapHeader + 12;
        float separation = Math.Min((under ? below : above) + gap, Tile.Y * 2 - 12);
        return bridge + Vector2.Down * (under ? separation : -separation);
    }

    void DrawStrip(Surface s, Layout plan)
    {
        s.Box(0, 0, s.W, MapHeader, new("142b36"));
        if (battle == null)
        {
            s.Text(17, 16, "YOUR CITY", 14, Blue, true);
            s.Text(118, 16, $"{City.Land.Count - City.Active.Sum(i => i.Cells.Length)} open plots", 13, Dim);
            s.Text(s.W - 250, 16, "RIVAL    " + run.Rival.Name, 14, Red, true, 238);
            s.Center(s.W / 2, 16, "Take two bastions or lead on points after 90s", 14, Milk, true, s.W - 535);
        }
        else
        {
            for (int i = 0; i < 2; i++)
            {
                float start = i * s.W / 2;
                var score = battle.Score(i);
                float width = s.W / 2;
                var accent = Team(i);
                var income = battle.Fronts.Sum(f => f.Income(i));
                string bonus = Playing ? $"  +{income:0.0}/s" : "";
                s.Box(start, 0, 5, MapHeader, accent);
                s.Text(start + 15, 16, (i == 0 ? "YOU   " : "RIVAL   ") + Points(score.Total), 16, accent, true, width * .24f);
                s.Text(start + width * .27f, 16, $"{Bastions(score)}  {score.BastionPoints:N0}", 13, Milk, true, width * .21f);
                s.Text(start + width * .50f, 16, $"Economy  {score.Economy:N0}", 13, Milk, true, width * .20f);
                s.Text(start + width * .72f, 16, battle.Territorial ? $"Control  {Points(score.Territory)}{bonus}" : "A6 • legacy score",
                    13, accent, true, width * .27f);
            }
        }
        for (int i = 0; i < 3; i++)
        {
            var a = Badge(i);
            if (a.Y < MapHeader + 12) continue;
            bool open = battle?.Open(i) ?? true;
            s.Box(a.X - 79, a.Y - 11, 158, 22, new("112234f5"), 8);
            s.Center(a.X, a.Y, open ? Terrain.Lanes[i] : "Taken", 12, Milk, true);
            decimal blue = decimal.Round((battle?.Fronts[i].Control(0) ?? .5m) * 100, 1);
            for (int side = 0; side < 2; side++)
            {
                string number = battle == null ? $"{(side == 0 ? plan : rival).PerMinute[i]:0.#}" :
                    battle.Territorial ? $"{(side == 0 ? blue : 100 - blue):0.#}%" : battle.Forts[side][i].Sent.ToString();
                s.Center(a.X + (side == 0 ? -53 : 53), a.Y, number, 12, Team(side), true, 44);
            }
        }
    }

    int Capacity => Math.Max(1, (int)((reserve.W - 154) / 43));
    void DrawReserve(Surface s)
    {
        var items = City.Reserve.ToArray();
        int cap = Capacity;
        reservePage %= Math.Max(1, (items.Length + cap - 1) / cap);
        stored.Clear();
        s.Box(0, 6, s.W, s.H - 12, CardFill.Darkened(.23f), 6, Holding ? Mint : Edge);
        s.Text(11, 25, "Reserve  " + items.Length, 14, Milk, true);
        if (items.Length == 0) s.Text(111, 25, "Drop here to store", 13, Dim, false, s.W - 118);
        int index = 0;
        foreach (var item in items.Skip(cap * reservePage).Take(cap))
        {
            var rect = new Rect2(107 + 43 * index++, 7, 41, 36);
            stored.Add((rect, item));
            s.Icon(item.Key, rect.GetCenter().X, 25, 34);
        }
        if (items.Length > cap) s.Text(s.W - 40, 25, $"{reservePage + 1} ›", 14, Gold, true);
    }
    void DrawCard(Surface s, Offer? offer, string? piece)
    {
        bool terrain = offer == null;
        var item = offer?.Item;
        var accent = terrain ? Mint : Hue(item!.Def.Kind);
        bool chosen = item != null ? item.Id == held?.Id : shape == piece;
        bool hover = Over(s);
        float w = s.W;
        float center = w / 2;
        var fill = terrain ? new Color("173a39") : CardFill;
        s.Box(0, 4, w, 110, hover || chosen ? fill.Lightened(.11f) : fill, 8, chosen || hover ? Gold : terrain ? new("357e67") : Edge);
        if (terrain) s.Center(center, 17, "EXPAND  •  CHOOSE ONE", 11, Mint, true, w - 8);
        else
        {
            s.Dot(15, 18, 6, Gold);
            s.Text(26, 18, item!.Paid.ToString(), 15, item.Paid > City.Gold ? Red : Gold, true);
            var col = offer!.Pin ? Gold : Dim;
            if (offer.Pin) s.Center(center, 17, "PINNED", 10, Gold, true);
            s.Box(w - 23, 12, 12, 3, col); s.Box(w - 21, 15, 8, 7, col); s.Box(w - 24, 21, 14, 2, col);
            s.Line(w - 17, 21, w - 17, 28, col, 2);
        }
        if (item == null)
        {
            var cells = Shapes.Tiles(piece!);
            int cols = cells.Max(c => c.X) + 1;
            foreach (var c in cells) s.Box(center + (c.X - cols / 2f) * 16, 29 + c.Y * 16, 15, 15, Mint, 2);
            s.Center(center, 90, $"+{cells.Length} plots", 15, Milk, true);
            return;
        }
        s.Icon(item.Key, center, 49, 44);
        s.Center(center, 80, item.Def.Name, 14, Milk, true, w - 7);
        s.Center(center, 100, item.Def.Kind == Kind.Upgrade ? item.Def.Text.Split('•')[0].Trim() : item.Def.Kind.ToString(), 11, accent, true, w - 8);
        if (item.Def.Kind != Kind.Upgrade)
            foreach (var c in Shapes.Tiles(item.Def.Shape)) s.Box(9 + c.X * 6, 39 + c.Y * 6, 5, 5, accent);
    }
    void DrawHints(Surface s)
    {
        if (run.Result is { } r && !Playing)
        {
            string outcome = r.Outcome == 1 ? "Victory" : r.Outcome == 0 ? "Draw  •  life lost" : "Defeat";
            string end = run.City.Over ? (run.City.Wins == 5 ? "Campaign won" : "Campaign over") : $"+{Book.Stipend + r.Home.Purse} gold next round";
            string reason = r.Conquest ? "Conquest • two bastions fallen" :
                r.DecidedByControl ? "Time up • control decided the result" : "Time up • total points";
            s.Center(s.W / 2, 16, $"{outcome}     •     {reason}     •     {Points(r.Home.Total)} to {Points(r.Away.Total)}     •     {end}", 16,
                r.Outcome == 1 ? Mint : Red, true, s.W - 20);
            return;
        }
        string message = !Planning ? battle!.Territorial ?
            "Advance two troops beyond a bridge to earn control points   •   Hover a lane for details   •   Space pauses   •   → changes speed" :
            "Original A6 replay   •   Lane labels show troops sent   •   Space pauses" :
            movingFort >= 0 ? $"Move {Terrain.Lanes[movingFort]} bastion   •   Gate follows   •   Right click cancels" :
            MovingLand ? "Move city   •   R rotates   •   Right click cancels" :
            Holding ? (Equipment ? "Drop on a gold outline to equip" : "Drop to place   •   R rotates") + "   •   Right click cancels" :
            showLand ? "Choose one expansion   •   Join an edge of your city   •   R rotates" :
            City.CanDesign ? "Drag a + plot to move land   •   R rotates   •   Drag bastions to reroute   •   Drop cards to buy   •   Fight locks layout" :
            "Drag a card onto a + plot   •   Hover to inspect   •   Middle drag to pan   •   Wheel to zoom";
        if (Routing && future != null && home.Sites.Values.Any(t => t.Def.Kind == Kind.Tower))
            message += "   •   Mint covers once, gold overlaps";
        if (held != null && City.Find(held.Id) == null)
            message = $"{held.Def.Name}  •  {held.Paid}g   •   " + (Equipment ? "Equip or drop in reserve" : "Place or store to buy   •   R rotates") + "   •   Right click cancels";
        if (notice != "") message = notice;
        if (preview?.Next == null && preview != null) message = preview.Error;
        if (held != null && City.Find(held.Id) != null) message += $"   •   Sell for {held.Sell}g";
        if (!Holding && InReserve() is { } storedItem) message = $"Drag {storedItem.Def.Name} back onto the map   •   Click then Sell for {storedItem.Sell}g";
        bool lengths = Routing && future != null;
        s.Text(16, 16, message, 13, preview is { Next: null } ? Red : Milk, true, s.W - (lengths ? 508 : Planning ? 288 : 24));
        if (lengths)
        {
            s.Text(s.W - 484, 16, "To bridge", 13, Dim);
            for (int i = 0; i < 3; i++)
            {
                int change = future!.Paths[i].Length - home.Paths[i].Length;
                string delta = change == 0 ? "" : $"  ({change:+0;-0})";
                s.Text(s.W - 400 + i * 130, 16, $"{Terrain.Lanes[i]}  {future.Paths[i].Length - .5}{delta}", 13,
                    change == 0 ? Milk : change > 0 ? Gold : Blue, true);
            }
        }
        else if (Planning) s.Text(s.W - 261, 16, "Lane numbers  •  recruits per minute", 13, Dim, false, 250);
    }

    static string Stats(Site site) => !site.Active ? "Inactive • needs an adjacent Mine" : site.Def.Kind switch
    {
        Kind.Army => $"{site.Yield} every {site.Period / 10.0:0.#}s   •   {site.Health} HP   {site.Hit} damage   {site.Armor} armor",
        Kind.Economy => $"{site.Yield} {Goods(site)} every {site.Period / 10.0:0.#}s",
        Kind.Tower => $"{BattleRules.Default.TowerHit(site.Hit)} damage every {site.Period / 10.0:0.#}s   •   {site.Reach / 100.0:0.##} range",
        _ => ""
    };
    static string Goods(Site site) => site.Item.Key switch { "market" => "gold", "mine" => "stone", _ => "food" };
    bool ScoreTip(Surface s)
    {
        var p = Local(map);
        if (p.Y < MapHeader)
        {
            if (battle == null) return false;
            int side = p.X < map.W / 2 ? 0 : 1;
            var score = battle.Score(side);
            var rows = new List<(string, Color)> {
                ($"{(side == 0 ? "Your score" : "Rival score")}   •   {score.Total:#,0.####}", Team(side)),
                ($"{Bastions(score)} × 1,000", Milk),
                ($"{score.Gold} gold × 5    {score.Stone} stone × 3    {score.Food} food × 2", Gold)
            };
            if (battle.Territorial)
                for (int i = 0; i < 3; i++) rows.Add(($"{Terrain.Lanes[i]} control    {score.Lanes[i]:0.####} pts", Team(side)));
            Tip(s, rows);
            return true;
        }
        if (battle?.Territorial == false) return false;
        for (int i = 0; i < 3; i++)
        {
            var a = Badge(i);
            bool badge = a.Y >= MapHeader + 12 && Math.Abs(a.X - p.X) <= 79 && Math.Abs(a.Y - p.Y) <= 11;
            var cell = Cursor;
            int bank = cell.X < Terrain.RiverX ? 0 : 1;
            bool road = (bank == 0 ? home : rival).Paths[i].Skip(2).Contains(Terrain.World(bank, cell));
            if (!badge && !road && p.DistanceTo(Boundary(i)) > Tile.Y * .52f + 9) continue;
            var f = battle?.Fronts[i];
            var rows = new List<(string, Color)> { ($"{Terrain.Lanes[i]}   •   {(battle?.Open(i) == false ? "Captured" : "Frontline")}", Mint) };
            for (int side = 0; side < 2; side++)
            {
                string name = side == 0 ? "You" : "Rival";
                decimal income = Playing ? f!.Income(side) : 0;
                rows.Add(($"{name}    {(f?.Control(side) ?? .5m) * 100:0.#}%    +{income:0.##}/s    {f?.Earned(side) ?? 0:0.##} pts", Team(side)));
            }
            if (battle == null)
                rows.Add(($"To bridge    {home.Paths[i].Length - .5} vs {rival.Paths[i].Length - .5} tiles", Milk));
            if (battle != null) rows.Add(($"Troops sent    {battle.Forts[0][i].Sent} vs {battle.Forts[1][i].Sent}", Milk));
            if (battle?.Open(i) == false)
                rows.Add(($"A captured lane pays {Battle.MaxLanePointsPerSecond} pts/s until the battle ends.", Milk));
            else rows.Add(($"Two troops past halfway earn up to {Battle.MaxLanePointsPerSecond} pts/s.", Milk));
            Tip(s, rows);
            return true;
        }
        return false;
    }

    void DrawOverlay(Surface s)
    {
        if (Planning && Over(info) && Local(info).X > info.W - 165)
        {
            Tip(s, [("Next round's budget",Gold),($"Keep your coins and receive {Book.Stipend} more.",Milk),
                ("Markets add 1 per 20 gold made in battle, up to 4.",Mint)]);
            return;
        }
        if (Over(map) && !Holding && ScoreTip(s)) return;
        var item = Inspect(out int side);
        bool socket = item != null && Socket(item, side);
        if (Planning && !Over(map))
        {
            var card = cards.FirstOrDefault(c => Over(c.Card));
            item = card.Offer?.Item ?? InReserve();
            if (card.Offer != null && Local(card.Card).X > card.Card.W - 34 && Local(card.Card).Y < 34)
            {
                Tip(s, [("Pin through rerolls and rounds", Gold)]); return;
            }
        }
        if (Holding && Over(map)) { side = 0; item = held; }
        if (item == null)
        {
            if (Over(map) && !Holding)
            {
                var cell = Terrain.World(side, Cursor);
                var start = (side == 0 ? City : run.Rival.City).Starting;
                for (int lane = 0; lane < 3; lane++)
                {
                    bool bastion = start.Fort(lane) == cell;
                    if (!bastion && start.Gate(lane) != cell) continue;
                    var f = battle?.Forts[side][lane];
                    var details = new List<(string, Color)>
                    {
                        ($"{Terrain.Lanes[lane]} " + (bastion ? $"bastion   •   {f?.Hp ?? Battle.BastionHp} HP" : $"gate   •   {f?.Gate ?? Battle.GateHp} HP"), Team(side)),
                        (bastion ? "Sends one guard every 5.5 seconds." : "Falls before the bastion can take damage.", Milk),
                        ($"{(side == 0 ? home : rival).Paths[lane].Length - .5} tiles to the bridge", Dim)
                    };
                    if (side == 0 && Planning && City.CanDesign) details.Add(("Drag to move before your first fight.", Gold));
                    Tip(s, details);
                    break;
                }
            }
            return;
        }
        var layout = side == 0 ? future ?? home : rival;
        var id = item.Id;
        if (Equipment && future != null && City.At(Cursor) is { } host) id = host.Id;
        List<(string, Color)> rows = [($"{item.Def.Name}    •    {item.Def.Cost}g", Hue(item.Def.Kind)), (item.Def.Text, Milk)];
        if (item.Def.Kind == Kind.Upgrade && side == 0 && Planning)
        {
            var targets = City.Active.Where(i => item.Def.Fits(i.Def)).Select(i => i.Def.Name).Distinct().ToArray();
            if (targets.Length == 0) rows.Add(("No current target. Drop in reserve to buy.", Gold));
            else foreach (var names in targets.Chunk(3)) rows.Add(("Fits   •   " + string.Join(", ", names), Gold));
        }
        if (layout.Sites.TryGetValue(id, out var site))
        {
            if (future != null && home.Sites.TryGetValue(id, out var old) && Stats(old) != Stats(site)) rows.Add(("Was   " + Stats(old), Dim));
            if (Stats(site) != "") rows.Add((Stats(site), Mint));
            if (site.Def.Kind == Kind.Army && site.Active)
            {
                string destination = string.Join(" / ", site.Nearest(battle == null ? null : battle.Open).Select(i => Terrain.Lanes[i]));
                rows.Add(("Deploy at   " + destination, Gold));
                if (future != null)
                    for (int lane = 0; lane < 3; lane++)
                        if (home.PerMinute[lane] != future.PerMinute[lane])
                            rows.Add(($"{Terrain.Lanes[lane]}   {home.PerMinute[lane]:0.#} → {future.PerMinute[lane]:0.#} recruits/min", Mint));
            }
            if (site.Gear != null)
            {
                if (Equipment) rows.Add(("Attach to " + site.Def.Name, Gold));
                else
                {
                    rows.Add(("Slot   •   " + site.Gear.Def.Name + (socket && side == 0 ? "   •   Drag to move" : ""), Gold));
                    rows.Add((site.Gear.Def.Text, Milk));
                }
            }
            else if (site.Def.Slot) rows.Add(("Open slot   •   " + string.Join(", ", Book.All.Where(d => d.Fits(site.Def)).Select(d => d.Name)), Dim));
            if (site.Sources.Length > 0) rows.Add(("From   " + string.Join(", ", site.Sources.Select(k => layout.Sites[k].Def.Name)), Dim));
            var before = future == null && (site.Def.Kind == Kind.Support || item.Key == "mine") ?
                new Layout((side == 0 ? City : run.Rival.City).Store(id).Require()) : home;
            foreach (var target in layout.Sites.Values)
            {
                if (!before.Sites.TryGetValue(target.Item.Id, out var prior)) continue;
                if (target.Sources.Contains(id) || future != null && prior.Sources.Contains(id))
                {
                    rows.Add((target.Def.Name + "   •   " + Stats(prior), Dim));
                    rows.Add(("→  " + Stats(target), Mint));
                }
            }
        }
        else if (item.Def.Period > 0)
        {
            var d = item.Def;
            rows.Add((d.Kind == Kind.Tower ? $"{BattleRules.Default.TowerHit(d.Hit)} damage every {d.Period / 10.0:0.#}s   •   {d.Reach / 100.0:0.##} range" :
                $"{d.Yield} every {d.Period / 10.0:0.#}s", Mint));
        }
        if (item.Def.Slot && site == null)
            rows.Add(("Fits   •   " + string.Join(", ", Book.All.Where(d => d.Fits(item.Def)).Select(d => d.Name)), Dim));
        Tip(s, rows);
    }
    void Tip(Surface s, List<(string Text, Color Color)> rows)
    {
        var pointer = Local(s);
        float width = Math.Clamp(rows.Max(r => Face().GetStringSize(r.Text, fontSize: 14).X) + 32, 220, 425);
        float height = 18 + rows.Count * 22;
        float x = pointer.X + width + 28 < s.W ? pointer.X + 23 : pointer.X - width - 23;
        float y = Mathf.Clamp(pointer.Y - height / 2, 6, s.H - height - 6);
        // Keep the pointer, adjacent bonuses and targeting overlays unobscured.
        if (Over(map))
        {
            x = pointer.X < s.W / 2 ? Math.Min(s.W - width - 15, pointer.X + Math.Max(198, 4.8f * Tile.X)) :
                Math.Max(15, pointer.X - width - Math.Max(198, 4.8f * Tile.X));
            y = Mathf.Clamp(y, 96, Math.Max(96, s.H - height - 12));
        }
        else if (pointer.Y > s.H - 175)
            y = (s.GetGlobalTransform().AffineInverse() * shelf.GlobalPosition).Y - height - 6;
        s.Box(x, y, width, height, new("0b1825f7"), 8, Edge);
        for (int i = 0; i < rows.Count; i++)
            s.Text(x + 13, y + 20 + i * 22, rows[i].Text, i == 0 ? 16 : 14, rows[i].Color, i == 0, width - 24);
    }
}
