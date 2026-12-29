using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.Clash;

// Opt-in rendered integration test. Exercise the normal input handlers in design coordinates
// and capture the viewport after the renderer has finished. Never use the player's autosave.
public partial class ClashGame
{
    private static bool Tour => OS.GetCmdlineUserArgs().Contains("--a3-tour");

    private async Task AfterDraw()
    {
        QueueRedraw();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    private async Task Pointer(Vector2 position, bool? pressed = null)
    {
        if (pressed == null) _Input(new InputEventMouseMotion { Position = position });
        else _Input(new InputEventMouseButton { Position = position, ButtonIndex = MouseButton.Left, Pressed = pressed.Value });
        await AfterDraw();
    }

    private async Task Click(int x, int y)
    {
        await Pointer(new(x,y));
        await Pointer(new(x,y), true);
        await Pointer(new(x,y), false);
    }

    private async Task Capture(string name)
    {
        await AfterDraw();
        var path = ProjectSettings.GlobalizePath("user://a3-tour");
        Directory.CreateDirectory(path);
        using var img = GetViewport().GetTexture().GetImage();
        if (img.SavePng(Path.Combine(path, name + ".png")) != Error.Ok) throw new IOException(name);
        GD.Print($"A3 tour  {name}   {img.GetWidth()}×{img.GetHeight()}");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private async Task Open(Commander leader, Opening start, Race rival = Race.Orks)
    {
        if (!_menu) await Click(1220, 29);
        Check(_menu, "Expected setup");
        var race = Armies.Leader(leader).Race;
        await Click(645 + (int)race * 213, 82);
        await Click(645 + (int)leader % 3 * 213, 123);
        await Click(645 + ((int)rival + 1) * 160, 197);
        await Click(640 + (int)start * 106, 504);
        if (leader == Commander.Marshal && start == Opening.Midgame) await Capture("setup");
        await Click(742, 600);
        if (_menu && _confirm) await Click(742, 600);
        Check(!_menu && Kit.Army!.Commander == leader && _match.Opening == start &&
            _match.Enemy!.Race == rival && Run.Shop.Kinds.SequenceEqual(Armies.Cards(Kit.Army)), "Menu failed  " + _message);
        await Pointer(new(600,680));
    }

    private async Task PickSite(string family)
    {
        var site = Run.City.Buildings.First(b => SupportMap.Family(_config, b.Kind) == family);
        var pos = At(site.Cells[0].X, site.Cells[0].Y);
        await Click((int)pos.X, (int)pos.Y);
        Check(_selected == site.Id, "Selection failed " + family);
        await Pointer(new(600,680));
    }

    private async Task StartFight()
    {
        await Click(1120,683);
        if (_warning) await Click(1120,683);
        Check(Playback != null, "Could not commit " + _message);
        await Click(270,680);
        await Click(270,680);
        await Click(270,680);
    }

    private async Task InspectBattle(string shot)
    {
        await StartFight();
        while (Playback!.Combat.Time < 15 && !Results) await AfterDraw();
        await Click(56,684);
        Check(Playback.Controller.Paused, "Pause");
        var unit = Playback.Combat.Current.Units.Where(u => u.Alive).MinBy(u => Math.Abs(u.Cell.X - 36))!;
        var pos = At(unit.Cell) + Vector2.Up * 6;
        await Pointer(pos);
        await Capture(shot);
        if (shot == "battle")
        {
            await Pointer(new(28,48));
            await Capture("traits");
        }
        await Click(1050,685);
        Check(Results, "Finish");
    }

    private async void Playtest()
    {
        try
        {
            await AfterDraw();
            await Open(Commander.Castellan, Opening.Quick);
            await Open(Commander.Horde, Opening.Empty);
            await Open(Commander.Mountain, Opening.Quick);
            await Open(Commander.Marshal, Opening.Midgame);
            await PickSite("house");
            await Capture("settlement");
            await PickSite("barracks");
            await Pointer(new(1110,577));
            await Capture("branches");
            await Click(1110,577);
            Check(Selected?.Kind == "royal", "Royal Guard unavailable");
            await Click(1110,479);
            Check(Kit.Level(Selected!.Id) == 3, "Advancement");
            await Click(147,88);
            var first = Kit.Items[0];
            var second = Kit.Items[1];
            await Pointer(new(68,490),true);
            await Pointer(new(1050,205));
            await Capture("transfer");
            await Pointer(new(1050,205),false);
            Check(Kit.At(first.Site!,1)?.Id == second.Id && Kit.At(second.Site!,0) == null, "Drag");
            await Pointer(new(601,682));
            await Capture("advanced");
            await Click(1210,31);
            await Click(1040,599);
            Check(!_menu && Kit.At(first.Site!,1)?.Id == second.Id, "Resume");
            await InspectBattle("battle");
            await Click(540,600);
            Check(_replay != null, "Replay");
            await Click(1200,680);
            await Click(790,600);
            Check(Run.Round == 2 && Run.Phase == GameplayPhase.Build, "Round two");
            await Open(Commander.Marshal, Opening.Volley);
            await PickSite("archery");
            await Capture("volley");
            await Open(Commander.Marshal, Opening.Orchard);
            await PickSite("stables");
            await Click(1110,481);
            Check(Selected?.Kind == "heavyCavalry", "Cavalry branch");
            await Pointer(new(600,680));
            await Capture("marshal-cavalry");
            await Open(Commander.Merchant, Opening.Orchard);
            await PickSite("market");
            await Capture("commerce");
            await Open(Commander.Beastmaster, Opening.Midgame, Race.Humans);
            await PickSite("hunter");
            await Capture("wilderness");
            await Click(160,595);
            var tree = At(12,16);
            await Pointer(tree);
            await Capture("clearing");
            await Click((int)tree.X,(int)tree.Y);
            await Click(50,680);
            await PickSite("pens");
            await Click(1100,547);
            Check(Selected?.Kind == "tusk", "Tuskgard");
            await Capture("boars");
            await InspectBattle("cavalry");
            await Click(800,600);
            await Open(Commander.Warlord, Opening.Twins);
            await PickSite("hut");
            await Click(1100,577);
            Check(Selected?.Kind == "ironOrk", "Ironclads");
            await Capture("ironclads");
            await InspectBattle("mirror");
            await Click(800,600);
            await Open(Commander.Forge, Opening.Midgame);
            await PickSite("forge");
            await Capture("industry");
            await Open(Commander.Engineer, Opening.Volley);
            await PickSite("cannonTower");
            await Capture("artillery");
            await Click(1100,480);
            Check(Selected?.Kind == "howitzer", "Howitzer");
            await Pointer(new(600,680));
            await Capture("howitzer");
            await Click(50,680);
            await PickSite("rifle");
            await Click(1100,480);
            await Pointer(new(600,680));
            await InspectBattle("rifles");
            while (!Run.Over)
            {
                await Click(800,600);
                // Delegate later shopping to the same legal planner used in the league.
                _builder.ResetRun(ArmyPlans.Spend(Run, Rival.Siege, Difficulty.Standard));
                RefreshCity();
                Frame();
                await Pointer(new(600,680));
                if (Run.Round == 5) await Capture("late");
                await StartFight();
                await Click(1060,685);
                Check(Results, "Round settlement");
            }
            await Capture("results");
            GD.Print($"A3 tour complete  {Run.Wins}–{Run.Losses}");
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PrintErr(ex.ToString());
            await Capture("failed");
            GetTree().Quit(1);
        }
    }
}
