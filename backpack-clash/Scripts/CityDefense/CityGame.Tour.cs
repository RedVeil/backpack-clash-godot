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
                for (int y = 0; y < 12; y++)
                    for (int x = 1; x < 10; x++)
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
                        if (bend == null && edit.Next is { } q && Terrain.Paths(q.Land).Any(path => path.Length > 11))
                            bend = (piece, r, new(x, y));
                    }
        Check(bend != null, "No bend");
        var choice = bend!.Value;
        await HoldTerrain(choice.Piece, choice.Turn, choice.Origin);
        Check(future != null, "Missing preview");
        await Snap("expansion");
        Pointer(mouse, false); await Frame(4);
        Check(City.Expansion.Length == 0 && City.Land.Count > Terrain.Start().Count, "Expansion");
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
    async Task PlayTour()
    {
        try
        {
            await Frame(6);
            await WindowSize(1280, 720);
            await Snap("opening");
            await Drag(Plot(3, 3), Plot(Terrain.HomeX, 5));
            Check(City.Find(1)!.Pos == new Cell(Terrain.HomeX, 5), "Barracks at rear edge");
            await Drag(Plot(1, 8), Plot(Terrain.HomeX, 7));
            Check(City.Find(2)!.Pos == new Cell(Terrain.HomeX, 7), "Market behind the bastion");
            Pointer(default);
            await Snap("rear");
            Undo(); Undo(); await Frame(3);
            Pointer(Plot(5, 4)); await Snap("coverage");
            var opponent = run.Rival.Source;
            await Drag(CardCenter(7), Plot(2, 3));
            Check(home.Sites[1].Health == 46, "Banner");
            Pointer(Plot(2, 3)); await Snap("synergy");
            await Drag(Plot(2, 3), Screen(reserve, reserve.Size / 2));
            Check(City.Reserve.Single().Id == 7 && home.Sites[1].Health == 36, "Store");
            await Drag(Screen(reserve, stored.Single().Rect.GetCenter()), Plot(2, 4));
            Check(home.Sites[1].Health == 46, "Retrieve");
            await Drag(CardCenter(13), Plot(5, 4));
            Check(home.Sites[3].Reach == 480, "Engineer");
            await Drag(Screen(map, Slot(City.Find(3)!, 0)), Screen(reserve, reserve.Size / 2));
            Check(home.Sites[3].Reach == 330, "Unslot");
            Undo(); await Frame(3);
            await Drag(Plot(5, 4), Plot(0, 6));
            Check(City.Find(3)!.Pos == new Cell(0, 6), "Tower");
            await WindowSize(1920, 1080);
            Pointer(Plot(0, 6)); await Snap("engineer");
            await Drag(Plot(3, 8), Plot(0, 5), 1);
            // The tower at the rear initially prevents this rotation.
            Check(City.Find(5)!.Turn == 0, "Overlap");
            Cancel();
            await Drag(Plot(0, 6), Plot(5, 4));
            await Drag(Plot(3, 8), Plot(0, 5), 1);
            Check(home.Sites[5].Nearest().SequenceEqual(new[] { 1 }), "Reassignment");
            Pointer(Plot(0, 6)); await Snap("army");
            await Drag(CardCenter(11), Plot(5, 8), 1);
            Check(City.Find(11) != null, "Market");
            Apply(City.Pin(9)); Apply(City.Roll()); await Frame(3);
            Check(City.Shop.Any(o => o.Pin && o.Item.Id == 9), "Pin");
            Undo(); await Frame();
            run = saves.Load()!;
            Check(run.Rival.Source == opponent, "Frozen preparation");
            Pointer(default);
            await WindowSize(2560, 1440); await Snap("large");
            await WindowSize(2560, 1080); await Snap("wide");
            await WindowSize(1024, 768); await Snap("narrow");
            await WindowSize(1280, 720); await PressButton(fight);
            Check(Playing, "Fight button");
            for (int i = 0; i < 310; i++) battle!.Step();
            run = run with { Tick = battle!.Tick }; Save();
            run = saves.Load()!; battle = run.Recover();
            Check(battle.Tick == 310, "Recovered tick");
            Speed(); Pause(); await Frame(); Pause(); await Frame();
            await Snap("battle");
            await WindowSize(1920, 1080); await Snap("battle-hd");
            await WindowSize(1024, 768); await Snap("combat-narrow");
            await WindowSize(1280, 720);
            Finish(); await Snap("report");
            var result = run.Result!;
            Replay(); Finish();
            Check(battle!.Result == result && run.History.Length == 1, "Replay mismatch");
            await PressButton(top.GetChildren().OfType<Button>().Single(b => b.Text == "Continue"));
            Check(Planning, "Continue button");
            await Snap("round2");
            await ExpandRoad();
            while (true)
            {
                Check(!run.History.Any(h => h.Source == run.Rival.Source), "Repeat opponent");
                Apply(new Edit(Planner.Prepare(City, Strategy.Economic)));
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
            await Showcase(Strategy.Offensive);
            await Showcase(Strategy.Economic);
            await EquipmentRoute();
            await FrontlineRoute();
            GetTree().Quit();
        }
        catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }

    async Task EquipmentRoute()
    {
        for (uint seed = 1; seed < 80; seed++)
        {
            run = Campaign.Start(seed, "gearTest", library);
            if (!City.Shop.Any(o => o.Item.Key == "armor")) continue;
            battle = null;
            Refresh();
            await Frame(4);
            var armor = City.Shop.First(o => o.Item.Key == "armor");
            Pointer(CardCenter(armor.Item.Id), true);
            Pointer(Plot(4, 3)); await Snap("equipment");
            Pointer(mouse, false); await Frame(3);
            Check(home.Sites[1].Armor == 3, "Heavy Armor");
            await Drag(Screen(map, Slot(City.Find(1)!, 0)), Plot(3, 8));
            Check(home.Sites[1].Armor == 0 && home.Sites[5].Armor == 3, "Reassignment");
            GD.Print($"A6 equipment on seed {seed}");
            return;
        }
        throw new InvalidOperationException("No armor");
    }

    async Task FrontlineRoute()
    {
        Recording Starter(string name) => library.Entries.Single(x => !x.Local && x.Name == name &&
            x.City.Round == 3 && x.City.Wins == 0);
        void Duel(City city, Recording opponent)
        {
            saves = new(new Simulation.Saves.MemoryRunSaveStore(),
                new Library(new Simulation.Snapshot.MemorySnapshotStore()));
            run = new Campaign("duel" + opponent.Source, city, opponent, []);
            battle = null;
            Refresh();
            Fight();
            Pointer(default);
        }
        void Until(int tick)
        {
            while (Playing && battle!.Tick < tick) battle.Step();
        }

        await WindowSize(1280, 720);
        var army = Starter("Redvale 1").City;
        Duel(army, Starter("Goldleaf 3"));
        await Snap("neutral");
        Until(210);
        Check(battle!.Fronts.Count(f => f.Income(0) > 1) >= 2, "Two advances");
        await Snap("advance");
        Until(330);
        Check(battle.Fronts.Any(f => f.Income(0) > 1) && battle.Fronts.Any(f => f.Income(1) > 1), "Split pressure");
        await Snap("split");
        Pointer(Screen(map, Badge(1)));
        await Snap("lane-detail");
        await WindowSize(1920, 1080);
        Duel(army, Starter("Goldleaf 27"));
        Until(180);
        Check(Math.Abs(battle.Point(1, battle.Fronts[1].Distance).Y - Terrain.Row(1)) > .8, "Curved front");
        await Snap("curve");

        Duel(Starter("Redvale 17").City, Starter("Goldleaf 27"));
        while (Playing && battle.Forts[1].All(f => f.Hp > 0)) battle.Step();
        Check(Playing && battle.Fronts.Any(f => f.Control(0) == 1), "Held capture");
        await Snap("captured");
        Finish();
        var r = run.Result!;
        Check(!r.Conquest && r.Outcome == 1 && r.Home.BasePoints < r.Away.BasePoints && r.DecidedByControl, "Timeout reversal");
        await Snap("territory-win");
        Pointer(Screen(map, new(250, 16)));
        await Snap("score-detail");

        // Deliberately extreme legal footprints to demonstrate conquest against a richer city.
        var attackers = new City(42) { Items = [new(1, "barracks", 9, new(1, 3))], Next = 2 };
        var merchants = new City(43)
        {
            Items = [new(1, "market", 8, new(1, 3)), new(2, "market", 8, new(3, 3)),
                new(3, "market", 8, new(1, 8)), new(4, "market", 8, new(3, 8)),
                new(5, "market", 8, new(-2, 4)), new(6, "market", 8, new(-2, 7)),
                new(7, "work", 5, new(0, 4), 1), new(8, "work", 5, new(0, 7), 1),
                .. Enumerable.Range(1, 6).Select(i => new Item(8 + i, "merchant", 4, Host: i))],
            Next = 15
        };
        await WindowSize(1280, 720);
        Duel(attackers, new("merchants", "Merchants", merchants));
        Finish();
        r = run.Result!;
        Check(r.Conquest && r.Outcome == 1 && r.Home.Total < r.Away.Total, "Conquest overrides points");
        await Snap("override");
    }

    async Task Showcase(Strategy style)
    {
        library = new(new Simulation.Snapshot.MemorySnapshotStore(), ProjectSettings.GlobalizePath("res://../" + Library.Pack));
        saves = new(new Simulation.Saves.MemoryRunSaveStore(), library);
        uint seed = style == Strategy.Offensive ? 178u : 170u;
        run = Campaign.Start(seed, "tour" + seed, library);
        battle = null;
        Refresh();
        await WindowSize(1920, 1080);
        bool seen = false;
        while (true)
        {
            Apply(new Edit(Planner.Prepare(City, style)));
            Pointer(default);
            await Frame(3);
            Fight();
            await Frame(3);
            for (int i = 0; i < 310 && Playing; i++) battle!.Step();
            if (City.Round == 3 && style == Strategy.Offensive) await Snap("fronts");
            if (Playing) Finish(); else Settle();
            var report = run.Result!;
            GD.Print($"{style} {City.Round} vs {run.Rival.Name} {report.Tick} ticks {report.Home} vs {report.Away}");
            if (report.Outcome == 1 && (style == Strategy.Offensive ? report.Conquest : report.Home.Bastions < report.Away.Bastions))
            {
                seen = true;
                await Snap(style == Strategy.Offensive ? "conquest" : "comeback");
            }
            if (run.City.Over) break;
            Continue(); await Frame(3);
        }
        Check(seen && run.City.Wins == 5, "Expected victory route");
        GD.Print($"A6 completed {style} {run.City.Wins}–{run.City.Losses}");
    }
}
