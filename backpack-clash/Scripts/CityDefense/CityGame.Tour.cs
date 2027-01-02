using BackpackClash.Simulation.CityDefense;
using Godot;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using Shapes = BackpackClash.Simulation.Kingdoms.Shapes;

namespace BackpackClash.CityDefense;

// Opt-in rendered integration test. Isolated stores and scripted pointer input
// on the same scene, controls and preview code that F5 runs.
public partial class CityGame
{
    async Task Frame(int count = 2)
    {
        Redraw();
        for (int i = 0; i < count; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
    async Task Snap(string name)
    {
        await Frame();
        string dir = ProjectSettings.GlobalizePath("user://a6-tour");
        Directory.CreateDirectory(dir);
        using var img = GetViewport().GetTexture().GetImage();
        if (img.SavePng(Path.Combine(dir, name + ".png")) != Error.Ok) throw new IOException(name);
        GD.Print($"A6 {name} {img.GetWidth()}×{img.GetHeight()}");
    }
    async Task WindowSize(int x, int y)
    {
        GetWindow().Size = new(x, y);
        await Frame(5);
        Check(Size == new Vector2(x, y), "Window resize");
    }
    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }
    Vector2 Screen(Control c, Vector2 point) => c.GetGlobalTransform() * point;
    Vector2 Plot(int x, int y) => Screen(map, Point(x, y));
    Vector2 CardCenter(int id) { var c = cards.First(a => a.Offer?.Item.Id == id).Card; return Screen(c, c.Size / 2); }
    void Pointer(Vector2 where, bool? down = null)
    {
        if (down == null) _Input(new InputEventMouseMotion { Position = where });
        else _Input(new InputEventMouseButton { Position = where, ButtonIndex = MouseButton.Left, Pressed = down.Value });
    }
    async Task Drag(Vector2 start, Vector2 end, int turns = 0)
    {
        Pointer(start); Pointer(start, true);
        for (int i = 0; i < turns; i++) Rotate();
        Pointer(end); Pointer(end, false);
        await Frame(3);
    }
    async Task PressButton(Button button)
    {
        var where = Screen(button, button.Size / 2);
        GetViewport().PushInput(new InputEventMouseMotion { Position = where }, true);
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { Position = where, ButtonIndex = MouseButton.Left, Pressed = down }, true);
        await Frame(4);
    }
    async Task ExpandRoad()
    {
        bool blocked = false;
        (string Piece, int Turn, Cell Origin)? bend = null;
        foreach (var piece in City.Expansion)
            for (int r = 0; r < 4; r++)
                for (int y = 0; y < Terrain.Height; y++)
                    for (int x = Terrain.HomeX; x < Terrain.RiverX - 1; x++)
                    {
                        var edit = City.Expand(piece, new(x, y), r);
                        if (!blocked && edit.Error.StartsWith("Blocks"))
                        {
                            await HoldTerrain(piece, r, new(x, y));
                            Check(preview?.Next == null && preview?.Error == edit.Error, "Blocked road preview");
                            await Snap("blocked");
                            var before = City;
                            Pointer(mouse, false);
                            Check(before == City, "Illegal expansion changed the city");
                            Cancel(); blocked = true;
                        }
                        if (bend == null && edit.Next is { } q && Terrain.Paths(q).Where((path, i) => path.Length > home.Paths[i].Length).Any())
                            bend = (piece, r, new(x, y));
                    }
        Check(blocked && bend != null, "Need both a rejected and a longer road");
        var choice = bend!.Value;
        await HoldTerrain(choice.Piece, choice.Turn, choice.Origin);
        Check(future != null, "Missing preview");
        await Snap("expansion");
        Pointer(mouse, false); await Frame(4);
        Check(City.Expansion.Length == 0 && City.Land.Count > Opening.Default.Plots().Count, "Expansion");
        GD.Print($"Blocked road exercised: {blocked}");
    }
    async Task HoldTerrain(string piece, int r, Cell origin)
    {
        var card = cards.First(a => a.Shape == piece).Card;
        Pointer(Screen(card, card.Size / 2), true);
        for (int i = 0; i < r; i++) Rotate();
        Pointer(Plot(origin.X + anchor.X, origin.Y + anchor.Y));
        await Frame();
    }
    Button ShelfButton(string prefix) => shelf.GetChildren().OfType<VBoxContainer>()
        .SelectMany(c => c.GetChildren()).OfType<Button>().Single(b => b.Text.StartsWith(prefix));
    int OfferId(string key) => City.Shop.Single(o => o.Item.Key == key).Item.Id;
    async Task PinOffer(int id)
    {
        var card = cards.First(a => a.Offer?.Item.Id == id).Card;
        var point = Screen(card, new(card.W - 15, 16));
        Pointer(point, true); Pointer(point, false);
        await Frame(3);
    }

    async Task PlayTour()
    {
        try
        {
            await Frame(6);
            await WindowSize(1280, 720);
            Check(City.Items.Length == 0 && City.Gold == 60, "Empty opening");
            await Snap("opening");
            var opponent = run.Rival.Source;
            await PressButton(ShelfButton("Upgrades"));
            int storedUpgrade = OfferId("engineer");
            await Drag(CardCenter(storedUpgrade), Screen(reserve, reserve.Size / 2));
            Check(City.Reserve.Single().Id == storedUpgrade && City.Gold == 56, "Buy for future use");
            Undo(); await Frame(3);
            await PressButton(ShelfButton("Buildings"));
            int army = OfferId("stable");
            Pointer(CardCenter(army), true); Pointer(mouse, false);
            await PressButton(ShelfButton("Upgrades"));
            Check(held?.Id == army && City.Gold == 60, "Tab change cancelled or charged a purchase");
            Cancel();
            await PressButton(ShelfButton("Buildings"));
            Pointer(Plot(-2, 4), true);
            Rotate(); Pointer(Plot(4, 3));
            Check(future != null, "Rotated roads");
            await Snap("rotate");
            Pointer(mouse, false); await Frame(3);
            Check(City.Starting.Origin == new Cell(-1, 3) && City.Starting.Turn == 1, "Move and rotate");
            Undo(); await Frame(3);
            await Drag(Plot(1, 1), Plot(2, 2));
            await Drag(Plot(6, 6), Plot(1, 5));
            await Drag(Plot(1, 11), Plot(3, 10));
            Check(City.Starting == new Opening(new(-2, 3), 0, new(2, 2), new(1, 5), new(3, 10)), "Three bastions");
            Pointer(Plot(1, 5), true); Pointer(Plot(8, 6));
            Check(preview is { Next: null }, "Too short");
            await Snap("short");
            Cancel(); Pointer(default);
            int stable = OfferId("stable"), banner = OfferId("banner"), bolt = OfferId("bolt");
            await Drag(CardCenter(stable), Plot(1, 3));
            await Drag(CardCenter(banner), Plot(3, 3));
            Check(home.Sites[stable].Health == 90, "Banner synergy");
            await Drag(Plot(3, 3), Screen(reserve, reserve.Size / 2));
            Check(City.Reserve.Single().Id == banner && home.Sites[stable].Health == 80, "Store");
            await Drag(Screen(reserve, stored.Single().Rect.GetCenter()), Plot(3, 3));
            Check(home.Sites[stable].Health == 90, "Retrieve");
            await Drag(CardCenter(bolt), Plot(3, 4));
            await Drag(CardCenter(OfferId("mortar")), Plot(-1, 4));
            await Drag(CardCenter(OfferId("mine")), Plot(1, 8));
            var upgradeStock = City.Offers(Shelf.Upgrades).ToArray();
            int rack = OfferId("rack");
            await PinOffer(rack);
            await PressButton(ShelfButton("Reroll"));
            Check(City.Shop.Single(o => o.Item.Id == rack).Pin && upgradeStock.SequenceEqual(City.Offers(Shelf.Upgrades)), "Building pin");
            var stock = City.Offers(Shelf.Buildings).ToArray();
            Pointer(default); await Snap("pinned");
            await PressButton(ShelfButton("Upgrades"));
            int engineer = OfferId("engineer");
            Pointer(CardCenter(engineer)); await Snap("upgrades");
            await Drag(CardCenter(engineer), Plot(4, 4));
            Check(home.Sites[bolt].Reach == 630, "Engineer");
            await Drag(Screen(map, Slot(City.Find(bolt)!, 0)), Screen(reserve, reserve.Size / 2));
            Check(home.Sites[bolt].Reach == 480, "Unslot");
            Undo(); await Frame(3);
            int armor = OfferId("armor");
            await PinOffer(armor);
            await PressButton(ShelfButton("Reroll"));
            Check(City.Shop.Single(o => o.Item.Id == armor).Pin && stock.SequenceEqual(City.Offers(Shelf.Buildings)), "Upgrade pin");
            await Drag(CardCenter(armor), Plot(1, 3));
            Check(home.Sites[stable].Armor == 3 && City.Gold == 8, "Armor and prices");
            await PressButton(ShelfButton("Buildings"));
            run = saves.Load()!;
            Check(run.Rival.Source == opponent, "Frozen preparation");
            Pointer(Plot(2, 2), true); Pointer(Plot(1, 2));
            Check(future != null && future.Paths.Take(2).All(path =>
                future.Sites.Values.Count(t => t.Def.Kind == Kind.Tower && t.Covers(path[0].X, path[0].Y)) >= 2), "Overlapping bastion coverage");
            await Snap("coverage");
            Pointer(mouse, false); await Frame(4);
            Pointer(default);
            var paid = City;
            await PressButton(top.GetChildren().OfType<Button>().Single(b => b.Text == "Reset layout"));
            await Drag(Plot(-2, 6), Plot(2, 3), 1);
            Check(City.Starting.Turn == 1 && City.Gold == paid.Gold && City.Gear(stable)?.Id == armor &&
                City.Gear(bolt)?.Id == engineer && City.Items.Length == paid.Items.Length, "Carried inventory");
            await Snap("carried");
            Undo(); Undo(); await Frame(4);
            Check(City == paid, "Undo carried city");
            Pointer(default);
            await WindowSize(1920, 1080); await Snap("purchases");
            await WindowSize(2560, 1440); await Snap("large");
            await WindowSize(2560, 1080); await Snap("wide");
            await WindowSize(1024, 768); await Snap("narrow");
            await WindowSize(1280, 720); await PressButton(fight);
            Check(Playing && !City.CanDesign, "Fight button");
            for (int i = 0; i < 310; i++) battle!.Step();
            run = run with { Tick = battle!.Tick }; Save();
            run = saves.Load()!; battle = run.Recover();
            Check(battle.Tick == 310, "Recovered tick");
            Speed(); Pause(); await Frame(); Pause(); await Frame();
            Pointer(default); await Snap("battle");
            Pointer(Screen(map, Badge(1))); await Snap("lane-detail");
            Pointer(Screen(map, new(250, 16))); await Snap("score-detail");
            Pointer(default);
            await WindowSize(1920, 1080); await Snap("battle-hd");
            await WindowSize(1024, 768); await Snap("combat-narrow");
            await WindowSize(1280, 720);
            Finish(); await Snap("report");
            var result = run.Result!;
            Replay(); Finish();
            Check(battle!.Result == result && run.History.Length == 1, "Replay mismatch");
            await PressButton(top.GetChildren().OfType<Button>().Single(b => b.Text == "Continue"));
            Check(Planning && !City.CanDesign, "Continue button");
            await Snap("round2");
            await ExpandRoad();
            while (true)
            {
                Check(!run.History.Any(h => h.Source == run.Rival.Source), "Repeat opponent");
                Apply(new Edit(Planner.Prepare(City, Strategy.Mixed)));
                Pointer(default);
                await Frame(4);
                if (City.Round == 3) await Snap("developed");
                Fight(); await Frame(3);
                Finish(); await Frame(3);
                GD.Print($"Round {City.Round} vs {run.Rival.Name} {run.Result!.Home.Total} to {run.Result.Away.Total}");
                if (run.City.Over) break;
                Continue(); await Frame(4);
            }
            await Snap("final");
            GD.Print($"A6 completed {run.City.Wins}–{run.City.Losses}");
            Continue(); await Frame(4);
            Check(Planning && City.Round == 1, "New campaign");
            foreach (var style in new[] { Strategy.Offensive, Strategy.Defensive, Strategy.Economic, Strategy.Turtle })
            {
                run = Campaign.Start(42, "tourLayout", library);
                Apply(new Edit(Planner.Prepare(City, style)));
                await Snap(style.ToString().ToLowerInvariant());
            }
            await Duel("Stonebank 15", "Redvale 6", 0, 1, "hold");
            await Duel("Redvale 26", "Ironwood 52", 3, 0, "conquest");
            await Duel("Ironwood 7", "Ironwood 2", 0, 2, "territory-win");
            GetTree().Quit();
        }
        catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }

    async Task Duel(string player, string enemy, int wins, int losses, string name)
    {
        Recording Starter(string label) => library.Entries.Single(x => !x.Local && x.Name == label &&
            x.City.Wins == wins && x.City.Losses == losses);
        saves = new(new Simulation.Saves.MemoryRunSaveStore(), new Library(new Simulation.Snapshot.MemorySnapshotStore()));
        run = new Campaign("duel" + name.Replace("-", ""), Starter(player).City, Starter(enemy), []);
        battle = null; Refresh(); Fight();
        await Snap(name + "-start");
        while (Playing && battle!.Tick < 320) battle.Step();
        await Snap(name + "-front");
        Finish();
        var report = run.Result!;
        Check(report.Outcome == 1 && report.Conquest == (name == "conquest"), "Duel outcome");
        if (name == "hold") Check(report.Home.Economy > report.Away.Economy && report.Home.Territory < report.Away.Territory, "Economic defense");
        if (name == "territory-win") Check(report.DecidedByControl, "Control reversal");
        GD.Print($"{player} vs {enemy}: {report}");
        await Snap(name);
    }
}
