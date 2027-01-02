using BackpackClash.Simulation.Kingdoms;
using Godot;
using Race = BackpackClash.Simulation.PrototypeA.Race;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;

namespace BackpackClash.Kingdoms;

// An opt-in integration route on the real main scene, using isolated in-memory persistence.
public partial class KingdomGame
{
    async Task DrawFrame()
    {
        QueueRedraw();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
    async Task Snap(string name)
    {
        await DrawFrame();
        string dir = ProjectSettings.GlobalizePath("user://a5-tour");
        Directory.CreateDirectory(dir);
        using var img = GetViewport().GetTexture().GetImage();
        if (img.SavePng(Path.Combine(dir, name + ".png")) != Error.Ok) throw new IOException(name);
        GD.Print($"A5   {name}   {img.GetWidth()}×{img.GetHeight()}");
    }
    async Task Pointer(Vector2 where, bool? pressed = null)
    {
        if (pressed == null) _Input(new InputEventMouseMotion { Position = where });
        else _Input(new InputEventMouseButton { Position = where, ButtonIndex = MouseButton.Left, Pressed = pressed.Value });
        await DrawFrame();
    }
    async Task Tap(int x, int y)
    {
        await Pointer(new(x, y));
        await Pointer(new(x, y), true);
        await Pointer(new(x, y), false);
    }
    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }
    async Task PlayTour()
    {
        try
        {
            await Snap("setup");
            await Tap(167, 212); await Tap(152, 401); seed = 80000;
            await Tap(1088, 648);
            Check(screen == Screen.City, "Start");
            await Snap("opening");
            await Tap(137, 361);
            await Tap(229, 84);
            Check(P.Shop.Any(o => o.Pin && o.Item.Key == "shield"), "Pin through reroll");
            await Tap(767, 33); await Tap(767, 33);
            await Tap(224, 238);
            Check(P.Reserve.Single().Key == "spears", "Free pick");
            await Tap(72, 328);
            Check(P.Reserve.Any(i => i.Key == "shield"), "Paid pick");
            await Tap(378, 84);
            await Snap("recipes");
            await Tap(108, 136);
            Check(transaction?.Action == Op.Craft, "Choose recipe");
            await Tap(1085, 581);
            Check(P.Find(1)!.Key == "pikes", "Craft from recipe book");
            await Tap(767, 33); await Tap(767, 33); await Tap(767, 33);
            await Tap(378, 84);
            Check(P.Gold == 56 && P.Items.Count == 4, "Transaction undo");
            await Tap(638, 34);
            await Tap(1127, 198);
            Check(P.Find(1)!.Lane == 0, "Assign");
            await Tap(764, 32);
            await Pointer(new(960, 247), true);
            await Pointer(Pad(1, 3, 2));
            await Snap("coverage");
            await Pointer(Pad(1, 3, 2), false);
            Check(P.Posts.Single().Lane == 1, "Deploy");
            await Tap(763, 33); await Tap(494, 34);
            while (!P.Over)
            {
                int round = P.Round;
                if (round == 2)
                {
                    await Tap(675, 82);
                    await Pointer(new(446, 275));
                    await Snap("expansion"); await Tap(446, 275);
                    Check(P.Land.Count > 25, "Attach expansion"); await Tap(767, 33);
                }
                await Tap(995, 34);
                if (round == 1 || round >= 4) await Snap("city-" + round);
                await Tap(643, 34);
                if (round == 2) await Snap("deployment");
                await Tap(1150, 30);
                if (warning) await Tap(1150, 30);
                Check(screen == Screen.Battle, "Commit");
                Advance(204);
                if (round == 1)
                {
                    await Tap(990, 685);
                    Check(screen == Screen.Setup && saved!.Fight?.Tick == 204, "Frozen");
                    await Tap(791, 643);
                    Check(screen == Screen.Battle && paused && battle!.Tick == 204, "Restore");
                    await Snap("resume");
                }
                if (round == 2) await Snap("battle");
                while (screen == Screen.Battle && !Enumerable.Range(0, 3).Any(battle!.Closed)) Advance(1);
                if (screen == Screen.Battle && round == 1) { Advance(2); await Snap("capture"); }
                if (screen == Screen.Battle) await Tap(1170, 688);
                Check(screen == Screen.Results, "Report");
                await Snap("report-" + round);
                if (round == 1)
                {
                    await Tap(340, 661); await Tap(1180, 680);
                    Check(run.History.Count == 1, "Replay cannot settle");
                }
                if (!P.Over) await Tap(1094, 652);
            }
            GD.Print($"A5 run {P.Wins}-{P.Losses}");
            await Tap(107, 660);
            await Tap(132, 646); await Snap("recording");
            await Tap(862, 40); await Snap("recording-field");
            await Tap(1182, 40);
            seed = 42;
            await Tap(330, 648);
            var pair = P.Reserve.Where(a => a.Key == "barracks").ToArray();
            Check(pair.Length == 2 && pair[0].Word != pair[1].Word, "Distinct rolls");
            await Snap("workshop");
            await Pointer(new(550, 617), true);
            _Input(new InputEventKey { Keycode = Key.R, Pressed = true });
            await Pointer(Point(new Cell(2, 3)) + Vector2.One * (tile / 2));
            await Snap("rotate");
            await Pointer(Point(new Cell(2, 3)) + Vector2.One * (tile / 2), false);
            Check(P.Items.Any(a => a.Key == "shield" && a.Pos != null && a.Turn == 1), "Drag rotation");
            Undo();
            var smith = P.Items.First(i => i.Key == "smith");
            Apply(new(Op.Move, smith.Id, Pos: new(2, 3)));
            Apply(new(Op.Move, 1, Pos: new(0, 3)));
            await DrawFrame();
            await Pointer(new(655, 617), true);
            await Pointer(Point(new(2, 3)) + Vector2.One * (tile / 2)); await Snap("socket");
            await Pointer(mouse, false);
            Check(P.Gear(smith.Id).Any() && stats.Sites[1].Armor > 8, "Attach");
            await Snap("reflection");
            Cancel();
            var original = P.Find(1)!;
            foreach (string ing in new[] { "spears", "shield" })
            {
                var other = P.Items.First(i => i.Key == ing);
                transaction = new(Op.Craft, 1, other.Id);
                await Snap("recipe-" + ing); await Tap(1108, 587);
                Check(P.Find(1)!.Word == original.Word && P.Find(other.Id) == null, "Inheritance");
            }
            Check(P.Find(1)!.Key == "phalanx", "Two crafts");
            await Snap("phalanx"); Menu();
            foreach (var faction in new[] { Race.Orks, Race.Dwarves })
            {
                await DrawFrame();
                await Tap(faction == Race.Orks ? 523 : 957, 234);
                await Tap(489, 507); await Tap(344, 636);
                int id = P.Items.First(i => i.Key == "barracks").Id;
                transaction = faction == Race.Orks ? new(Op.Improve, 1, id) : new(Op.Improve, id, P.Items.Last(i => i.Key == "barracks").Id);
                int primary = transaction.Id;
                await Snap("ability-" + faction); await Tap(1091, 578);
                Check(P.Find(primary)!.Level == 1, "Improvement");
                Menu();
            }
            race = Race.Humans; chief = Chief.General; seed = 91;
            Start(); if (confirmStart) Start();
            UpdatePlan(new Planner(Strategy.Fortress).Spend(P));
            await Snap("alternate");
            await Tap(1155, 35);
            if (warning) await Tap(1155, 35);
            Check(run.Fight!.Rival.Local, "Recorded opponent");
            Advance(260); await Snap("local");
            bool defended = false;
            while (true)
            {
                while (!defended && screen == Screen.Battle)
                {
                    Advance(1);
                    if (screen == Screen.Battle && battle!.Scores.SelectMany(x => x).Any(x => x.Defense > 100))
                    { await Snap("defense"); defended = true; }
                }
                if (screen == Screen.Battle) Advance(Battle.Limit);
                if (P.Over) break;
                run = run.Continue(); Prepare();
                UpdatePlan(new Planner(Strategy.Fortress).Spend(P)); Fight(); if (warning) Fight();
            }
            await Snap("alternate-result");
            GD.Print($"A5 second run {P.Wins}-{P.Losses}");
            GetTree().Quit();
        }
        catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }
}
