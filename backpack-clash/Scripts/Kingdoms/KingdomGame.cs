using BackpackClash.Simulation.Kingdoms;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Godot;
using Race = BackpackClash.Simulation.PrototypeA.Race;
using Cell = BackpackClash.Simulation.Geometry.GridCoord;

namespace BackpackClash.Kingdoms;

public partial class KingdomGame : Node2D
{
    enum Screen { Setup, City, Field, Battle, Results, Library }
    Screen screen;
    Archive library = null!;
    Checkpoint saves = null!;
    Campaign? saved;
    Campaign run = null!;
    Plan P => run.City;
    Readout stats = null!;
    Battle? battle;
    int speed = 1, selected, turn, expansion = -1, reservePage, recipePage, recipeIndex, libraryIndex, fieldPage;
    bool enteringSeed, savePending, paused, replay, recipes, confirmStart, warning, sandbox, inspectField;
    double elapsed;
    Race race;
    Chief chief;
    uint seed = 42;
    string note = "", status = "";
    int picked, copy;
    Edit? transaction;
    Vector2 mouse, down, pan;
    Cell anchor;
    bool dragging, panning;
    float zoom = 1;
    readonly Stack<Plan> undo = [];
    readonly List<(Rect2 Rect, Action Press)> buttons = [];
    readonly List<(Rect2 Rect, int Id, int Copy)> handles = [];
    readonly string[] lanes = ["Top", "Middle", "Bottom"];
    static bool Tour => OS.GetCmdlineUserArgs().Contains("--a5-tour");
    static string Root => ProjectSettings.GlobalizePath("user://prototype-a/v5");
    public override void _Ready()
    {
        try
        {
            library = new Archive(Tour ? new MemorySnapshotStore() : new DirectorySnapshotStore(Path.Combine(Root, "players")),
                ProjectSettings.GlobalizePath("res://../" + Archive.Pack));
            saves = new(Tour ? new MemoryRunSaveStore() : new DirectoryRunSaveStore(Root), library);
            saved = saves.Load();
            if (library.Errors.Count > 0) status = $"{library.Errors.Count} damaged recordings skipped.";
            if (Tour) _ = PlayTour();
        }
        catch (Exception e) { status = e.Message; GD.PrintErr(e); if (Tour) GetTree().Quit(1); }
        QueueRedraw();
    }
    void Save()
    {
        if (sandbox || replay) return;
        try { saves.Write(run); saved = run; savePending = false; }
        catch (Exception e)
        {
            status = "Could not save. " + e.Message;
            savePending = true;
            throw;
        }
    }
    void Menu()
    {
        if (screen is not (Screen.Library or Screen.Setup)) Save();
        screen = Screen.Setup; battle = null; confirmStart = false; replay = false;
        if (!sandbox) saved = saves.Load();
        sandbox = false; Cancel();
    }
    void Start(bool demo = false)
    {
        if (!demo && saved is { City.Over: false } && !confirmStart)
        { confirmStart = true; status = "Start again to replace the unfinished run."; return; }
        sandbox = demo; status = "";
        var plan = Plan.Start(seed, race, chief);
        if (demo) plan = Workshop(plan);
        // A repeatable source ID keeps the isolated tour library identical across viewport sizes.
        string source = Tour ? Sha256Hex.Hash($"tour-{seed}-{race}-{chief}") : Guid.NewGuid().ToString("N");
        run = new(source, plan, []);
        Prepare(); Save();
    }
    static Plan Workshop(Plan p)
    {
        // Unranked teaching kit. Excluded from the recorder, save slot and evaluation.
        p.Gold = 150;
        foreach (string key in new[] { "barracks", "spears", "shield", "mirror", "mag", "smith", "rack", "barracks", "stables", "bow", "draft" })
            p.Items.Add(Market.Make(p, key, 0, "lab" + p.Next));
        return p;
    }
    void Resume()
    {
        if (saved == null) return;
        run = saved; Prepare();
        if (run.Fight is { Result: not null }) screen = Screen.Results;
        else if (run.Fight != null) { battle = run.Recover(); paused = true; screen = Screen.Battle; }
    }
    void Prepare()
    {
        screen = Screen.City; recipes = false; battle = null; replay = false; warning = false; note = "";
        undo.Clear(); Cancel(); stats = Spatial.Resolve(P); viewLand = null;
        fieldPage = reservePage = recipePage = recipeIndex = 0;
        zoom = 1; pan = default;
    }
    void Cancel()
    {
        selected = picked = copy = turn = 0; expansion = -1; dragging = false; transaction = null; warning = false;
        anchor = default;
    }
    void Pick(int id, int slot = 0)
    {
        Cancel(); note = ""; selected = picked = id; copy = slot;
        var item = P.Find(id)!; turn = item.Turn;
        if (item.Pos is { } origin && screen == Screen.City && item.Cells.Contains(Cursor()))
            anchor = Cursor().Shift(origin, -1);
        else if (item.Def.Kind != Category.Overlay) anchor = Shapes.Tiles(item.Def.Shape, turn)[0];
    }
    void UpdatePlan(Plan next, string message = "")
    {
        undo.Push(P);
        run = run with { City = next }; stats = Spatial.Resolve(P);
        note = message; Cancel(); Save();
    }
    void Apply(Edit action, string message = "")
    {
        var preview = Planning.Try(P, action);
        if (preview.Next == null) { note = preview.Message; return; }
        UpdatePlan(preview.Next, message);
        if (action.Action == Op.Buy) { recipes = false; Pick(action.Id); reservePage = (P.Reserve.Count() - 1) / 6; }
        if (action.Action is Op.Move or Op.Assign or Op.Improve or Op.Craft or Op.Deploy) selected = action.Id;
        if (action.Action == Op.Equip) selected = action.Other;
        if (action.Action == Op.Expand) viewLand = null;
    }
    void Undo()
    {
        if (!undo.TryPop(out var previous)) return;
        run = run with { City = previous }; stats = Spatial.Resolve(P); Cancel(); viewLand = null; note = "Edit undone"; Save();
    }
    void Fight()
    {
        if (!warning && (stats.Supply < 1 || P.Shop.Any(o => o.Free) || stats.Defenses.Sum(s => s.Copies) > P.Posts.Count || !stats.Troops.Any()))
        { warning = true; note = "Check free picks, food, troops and idle defenses. Fight again to commit."; return; }
        var opponent = library.Select(P, run.Source, run.History);
        var locked = run.Commit(opponent);
        run = locked; Cancel(); Play(false); Save();
    }
    void Play(bool watch)
    {
        screen = Screen.Battle; replay = watch;
        battle = new(run.Fight!.Player.City, run.Fight.Rival.City);
        paused = false; elapsed = 0; speed = 1; zoom = 1; pan = default;
    }
    void Advance(int ticks)
    {
        var b = battle!;
        int previous = b.Tick;
        for (int i = 0; i < ticks && b.Result == null; i++) b.Step();
        if (b.Result != null)
        {
            if (!replay) { run = run.Settle(b); screen = Screen.Results; Save(); }
            screen = Screen.Results; replay = false;
        }
        else if (!replay)
        {
            run = run with { Fight = run.Fight! with { Tick = b.Tick } };
            if (previous / 30 != b.Tick / 30) Save();
        }
    }
    public override void _Process(double delta)
    {
        if (savePending || screen != Screen.Battle || paused || Tour) return;
        elapsed += delta * speed * Battle.Hz;
        try { Advance((int)elapsed); elapsed -= Math.Floor(elapsed); }
        catch (Exception e) { paused = true; status = e.Message; GD.PrintErr(e); }
        QueueRedraw();
    }
    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && screen is Screen.Battle or Screen.City or Screen.Field) Save();
    }
    void Rotate()
    {
        if (expansion < 0 && picked == 0 && selected != 0) Pick(selected);
        string? shape = expansion >= 0 ? P.Expansions[0][expansion] : P.Find(picked)?.Def.Shape;
        if (string.IsNullOrEmpty(shape)) return;
        anchor = new(Shapes.Tiles(shape, turn).Max(c => c.Y) - anchor.Y, anchor.X);
        turn = (turn + 1) % 4;
    }
    void InputKey(Key k, bool ctrl)
    {
        if (k == Key.Escape)
        {
            if (screen == Screen.Library) Menu();
            else { Cancel(); recipes = false; note = ""; }
        }
        if (screen is Screen.City or Screen.Field)
        {
            if (k == Key.Z && ctrl) Undo();
            if (k == Key.Enter) Fight();
            if (k == Key.Tab) { picked = 0; expansion = -1; screen = screen == Screen.City ? Screen.Field : Screen.City; }
            if (k == Key.R && screen == Screen.City) Rotate();
        }
        if (screen == Screen.Battle)
        {
            if (k == Key.Space) paused = !paused;
            if (k == Key.Right) { paused = true; Advance(1); }
            if (k is Key.Equal or Key.Plus) speed = Math.Min(8, 2 * speed);
            if (k == Key.Minus) speed = Math.Max(1, speed / 2);
            if (k == Key.F) { zoom = 1; pan = default; }
        }
    }
    public override void _Input(InputEvent input)
    {
        try
        {
            if (savePending)
            {
                if (input is InputEventMouseButton { Pressed: true } || input is InputEventKey { Pressed: true })
                { Save(); status = ""; QueueRedraw(); }
                return;
            }
            if (input is InputEventKey { Pressed: true, Echo: false } k)
            {
                if (screen == Screen.Setup && enteringSeed)
                {
                    if (k.Keycode == Key.Backspace) seed /= 10;
                    else if (k.Unicode is >= 48 and <= 57 && uint.TryParse(seed.ToString() + (char)k.Unicode, out uint value)) seed = value;
                    else enteringSeed = false;
                }
                else InputKey(k.Keycode, k.CtrlPressed);
            }
            if (input is InputEventMouse m)
            {
                if (input is InputEventMouseMotion && panning)
                    pan = (pan + m.Position - mouse).Clamp(new Vector2(-620, -300), new Vector2(620, 300));
                mouse = m.Position;
                if (input is InputEventMouseButton e)
                {
                    if (e.ButtonIndex == MouseButton.Middle && screen is Screen.Battle or Screen.City) panning = e.Pressed;
                    else if (e.Pressed && e.ButtonIndex == MouseButton.Right) { Cancel(); note = ""; }
                    else if (e.Pressed && e.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp &&
                        (screen == Screen.Battle || screen == Screen.City && Board.HasPoint(mouse)))
                        zoom = Math.Clamp(zoom * (e.ButtonIndex == MouseButton.WheelUp ? 1.12f : .89f), .5f, 2.4f);
                    else if (e.ButtonIndex == MouseButton.Left) Click(e.Pressed);
                }
            }
        }
        catch (Exception e) { status = note = e.Message; GD.PrintErr(e); }
        QueueRedraw();
    }
    void Click(bool press)
    {
        if (!press)
        {
            if (dragging && mouse.DistanceTo(down) > 6)
            {
                if (screen == Screen.City && Board.HasPoint(mouse)) Drop();
                else if (screen == Screen.City && Tray.HasPoint(mouse) && picked > 0) Apply(new(Op.Store, picked));
                else if (screen == Screen.Field && FieldBox.HasPoint(mouse)) Deploy();
            }
            dragging = false;
            return;
        }
        down = mouse; enteringSeed = false;
        var button = buttons.LastOrDefault(b => b.Rect.HasPoint(mouse));
        if (button.Press != null) { button.Press(); return; }
        if (screen is not (Screen.City or Screen.Field)) return;
        var handle = handles.LastOrDefault(b => b.Rect.HasPoint(mouse));
        if (handle.Id != 0)
        {
            if (screen == Screen.City && picked != 0 && P.Find(picked)?.Def.Kind == Category.Overlay && Board.HasPoint(mouse))
                Drop();
            else { Pick(handle.Id, handle.Copy); dragging = true; }
            return;
        }
        if (screen == Screen.Field && FieldBox.HasPoint(mouse)) Deploy();
        if (screen == Screen.City && Board.HasPoint(mouse)) Drop();
    }
    public override void _Draw()
    {
        buttons.Clear(); handles.Clear();
        DrawRect(new(0, 0, 1280, 720), Ink);
        switch (screen)
        {
            case Screen.Setup: Setup(); break;
            case Screen.Library: LibraryView(); break;
            case Screen.City: Header(); City(); break;
            case Screen.Field: Header(); Field(); break;
            case Screen.Battle: Combat(); break;
            case Screen.Results: Results(); break;
        }
        if (savePending)
        {
            Box(0, 0, 1280, 720, Ink with { A = .86f });
            Mid(status, 80, 330, 1120, 19, Coral);
            Mid("Edits are paused. Click to retry saving.", 80, 384, 1120, 19, Gold);
        }
    }
}
