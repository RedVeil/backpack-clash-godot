using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.Clash;

// Opt-in rendered integration test. Exercise the normal input handlers in design coordinates
// and capture the viewport after the renderer has finished. Never use the player's autosave.
public partial class ClashGame
{
    private static bool SnapshotTour => OS.GetCmdlineUserArgs().Contains("--a4-tour");
    private static bool Tour => SnapshotTour || OS.GetCmdlineUserArgs().Contains("--a3-tour");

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
        var path = ProjectSettings.GlobalizePath(SnapshotTour ? "user://a4-tour" : "user://a3-tour");
        Directory.CreateDirectory(path);
        using var img = GetViewport().GetTexture().GetImage();
        if (img.SavePng(Path.Combine(path, name + ".png")) != Error.Ok) throw new IOException(name);
        GD.Print($"Tour  {name}   {img.GetWidth()}×{img.GetHeight()}");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private async Task Open(Commander leader, Opening start, Race rival = Race.Orks)
    {
        if (!_menu) await Click(1220, 29);
        Check(_menu, "Expected setup");
        if (!_sandbox) await Click(850,170);
        var race = Armies.Leader(leader).Race;
        await Click(645 + (int)race * 213, 82);
        await Click(645 + (int)leader % 3 * 213, 123);
        await Click(645 + ((int)rival + 1) * 160, 232);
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
            if (SnapshotTour)
            {
                await RunTour();
                GetTree().Quit();
                return;
            }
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

    private async Task RunTour()
    {
        Check(!_library.Entries.Any(e => e.Origin == Simulation.Snapshot.SnapshotOrigin.Player), "Expected clean install");
        await Capture("setup");
        await Click(1080,82);
        await Click(1050,506);
        // Reuse a seven-battle evaluation seed, including its shopping strategy.
        _choice = _choice with { Seed = 50222, Rival = Rival.Citadel, Difficulty = Difficulty.Veteran };
        await Click(713,600);
        Check(!_menu && Kit.Army!.Commander == Commander.Forge, "Start " + _message);
        for (int r = 1; r <= 7; r++)
        {
            _builder.ResetRun(ArmyPlans.Spend(Run, _match.Rival, _match.Difficulty));
            RefreshCity();
            Frame();
            await Pointer(new(600,680));
            if (r == 1) await Capture("dwarves");
            if (r == 7)
            {
                Check((Run.Wins,Run.Losses) == (4,2), "Final round");
                await Capture("decider");
            }
            await StartFight();
            var entry = Run.Commitment!.Opponent.Entry!;
            Check(!Run.History.Any(h => h.Snapshot!.RunId == entry.RunId), "Repeated source");
            if (r <= 2)
            {
                var combat = Playback!.Combat;
                while (combat.Time < 15 && !combat.IsComplete) combat.AdvanceTick();
                if (!Playback.Controller.Paused) await Click(56,684);
                await Capture($"battle-{r}");
                if (r == 1)
                {
                    await Click(1200,680);
                    await Capture("resume");
                    await Click(1050,600);
                    Check(Playback?.Controller.Paused == true && Run.Commitment!.Opponent.Entry == entry, "Resume " + _message);
                }
            }
            await Click(1050,685);
            Check(Results && _save.Error == null, "Settlement " + _save.Error);
            GD.Print($"R{r} {entry.Alias} {entry.Army} {Run.Wins}-{Run.Losses}");
            if (r == 1)
            {
                await Click(540,600);
                Check(_replay != null, "Replay");
                await Capture("replay");
                await Click(1200,680);
            }
            if (r == 2) await Capture("credit");
            if (r == 6)
            {
                await Click(842,529);
                await Capture("history");
                await Click(600,634);
            }
            if (r < 7) await Click(800,600);
        }
        Check(Run.Over && Run.Wins == 5 && Run.History.Select(h=>h.Army.Race).Distinct().Count()>1, "Victory");
        await Capture("victory");
        await Click(401,599);
        await Click(1100,168);
        await Click(912,129);
        await Click(912,129);
        await Click(488,128);
        await Click(488,128);
        await Click(488,128);
        await Click(488,128);
        await Capture("library");
        await Click(520,645);
        Check(_trial.Contains("No settlement"), "Sandbox");
        await Click(1125,32);
        await Click(660,81);
        await Click(702,504);
        // Pick a reproducible coin flip for a recorded opponent, using only the source draw.
        uint seed = 1;
        while (new Simulation.Rng.Mulberry32Rng(Simulation.Rng.Mulberry32Rng.BattleSeed(
            Simulation.Rng.Mulberry32Rng.FormatSeed(seed),1)).Derive("snapshot-match:v4").NextFloat() >= .5) seed++;
        _choice = _choice with { Seed = seed };
        await Click(720,607);
        Check(!_menu && Kit.Army!.Race == Race.Humans, "Humans");
        await Capture("humans");
        for (int r=1;r<=3;r++)
        {
            await StartFight();
            if (r==1)
            {
                Check(Run.Commitment!.Opponent.Entry!.Origin == Simulation.Snapshot.SnapshotOrigin.Player, "Local city");
                await Capture("local");
            }
            await Click(1050,685);
            Check(Results && _save.Error == null, "Settlement " + _save.Error);
            if (r==1)
            {
                Check(Run.Losses==1 && Run.Settlement!.Stipend==42 && Run.FreeLandUnlocks==1, "First loss");
                await Capture("loss");
                var destroyed = Playback!.Combat.Result!.PlayerDestroyedIds;
                GD.Print("Destroyed: " + string.Join(", ",destroyed));
                await Click(800,600);
                Check(destroyed.All(id=>Run.City.Buildings.Any(b=>b.Id==id && !b.Scarred)), "Restoration");
                await Capture("restored");
            }
            if (r==2) await Click(800,600);
        }
        Check(Run.Over && Run.Losses==3,"Elimination");
        await Capture("eliminated");
        await Click(400,598);
        await Click(884,83);
        await Click(700,604);
        Check(!_menu && Kit.Army!.Race==Race.Orks, "Orks");
        await Capture("orks");
        await StartFight();
        await Click(1050,685);
        Check(Results && Run.History.Length==1,"Ork battle");
        GD.Print("A4 tour complete");
    }
}
