using Cell = BackpackClash.Simulation.Geometry.GridCoord;
using BackpackClash.Simulation.CityDefense;
using BackpackClash.Simulation.Saves;
using BackpackClash.Simulation.Snapshot;
using Godot;
using static BackpackClash.CityDefense.Surface;

namespace BackpackClash.CityDefense;

public partial class CityGame : Control
{
    static bool Tour => OS.GetCmdlineUserArgs().Contains("--a6-tour");
    static string Root => ProjectSettings.GlobalizePath("user://prototype-a/v62");
    Campaign run = null!;
    Library library = null!;
    Checkpoint saves = null!;
    City City => run.Player?.City ?? run.City;
    Layout home = null!, rival = null!;
    Battle? battle;
    bool Planning => run.Player == null;
    bool Playing => battle is { Result: null };
    bool replay, paused, panning, pressed;
    int speed = 1, reservePage;
    double elapsed;
    float zoom = 1;
    Vector2 pan, mouse, down;
    string notice = "";
    double expiry;
    readonly Stack<City> undo = [];
    Item? held;
    City? pending;
    int turn;
    Cell anchor;
    string? shape;
    int movingFort = -1;
    bool MovingLand => shape == Terrain.Island;
    bool Routing => shape != null || movingFort >= 0;
    bool Holding => held != null || Routing;
    Shelf category;
    bool showLand;
    Edit? preview;
    Layout? future;
    Control root = null!;
    HBoxContainer top = null!, shelf = null!, footer = null!;
    Surface map = null!, overlay = null!, info = null!, hints = null!, reserve = null!;
    Button fight = null!;
    readonly List<(Surface Card, Offer? Offer, string? Shape)> cards = [];
    readonly List<(Rect2 Rect, Item Item)> stored = [];
    Vector2 Local(Control c) => c.GetGlobalTransform().AffineInverse() * mouse;
    bool Over(Control c) => c.IsVisibleInTree() && new Rect2(Vector2.Zero, c.Size).HasPoint(Local(c));
    void Note(string message) { notice = message; expiry = 4; }

    public override void _Ready()
    {
        try
        {
            GetWindow().MinSize = new(900, 600);
            GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.Disabled;
            library = new(Tour ? new MemorySnapshotStore() : new DirectorySnapshotStore(Path.Combine(Root, "players")),
                ProjectSettings.GlobalizePath("res://../" + Library.Pack));
            saves = new(Tour ? new MemoryRunSaveStore() : new DirectoryRunSaveStore(Root), library);
            run = saves.Load() ?? Campaign.Start(42, Guid.NewGuid().ToString("N"), library);
            if (run.Player != null) { battle = run.Recover(); paused = true; }
            root = new Control();
            AddChild(root);
            var stack = new VBoxContainer();
            root.AddChild(stack);
            stack.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            stack.AddThemeConstantOverride("separation", 0);
            top = Row(stack, 60);
            map = Canvas(stack, DrawMap);
            map.ClipContents = true;
            map.SizeFlagsVertical = SizeFlags.ExpandFill;
            map.Resized += () => { if (Holding) { Preview(); Redraw(); } };
            hints = Canvas(stack, DrawHints, 32);
            shelf = Row(stack, 118);
            footer = Row(stack, 50);
            overlay = Canvas(root, DrawOverlay);
            overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            overlay.MouseFilter = MouseFilterEnum.Ignore;
            Resized += Resize;
            Resize();
            Refresh();
            Save();
            if (library.Skipped > 0) Note($"{library.Skipped} incompatible local recordings skipped.");
            if (Tour) _ = PlayTour();
        }
        catch (Exception e)
        {
            GD.PrintErr(e);
            AddChild(new Label { Text = $"Unable to open A6. Check the full checkout and A6.2 save.\n{e.Message}", Position = new(20, 30) });
            SetProcess(false); SetProcessInput(false);
            if (Tour) GetTree().Quit(1);
        }
    }

    void Resize()
    {
        float scale = Math.Clamp(Math.Min(Size.X / 1220f, Size.Y / 720f), .8f, 1.9f);
        root.Scale = Vector2.One * scale;
        root.Size = Size / scale;
        pan = default;
        Redraw();
    }
    static HBoxContainer Row(Control parent, float height)
    {
        var row = new HBoxContainer { CustomMinimumSize = new(0, height) };
        row.AddThemeConstantOverride("separation", 6);
        parent.AddChild(row);
        return row;
    }
    static Surface Canvas(Control parent, Action<Surface> draw, float height = 0, float width = 0)
    {
        var s = new Surface
        {
            Paint = draw,
            CustomMinimumSize = new(width, height),
            SizeFlagsHorizontal = width == 0 ? SizeFlags.ExpandFill : SizeFlags.Fill
        };
        parent.AddChild(s);
        return s;
    }
    static void Clear(Control row)
    {
        foreach (var child in row.GetChildren()) { row.RemoveChild(child); child.QueueFree(); }
    }
    static Button ActionButton(Control row, string label, Action action, float width = 84, bool primary = false)
    {
        var b = new Button
        {
            Text = label,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            CustomMinimumSize = new(width, 34),
            SizeFlagsVertical = SizeFlags.ShrinkCenter
        };
        var fill = primary ? Gold : CardFill;
        b.AddThemeFontOverride("font", Face(true));
        b.AddThemeFontSizeOverride("font_size", primary ? 17 : 14);
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled" })
        {
            b.AddThemeColorOverride("font_" + (state == "normal" ? "" : state + "_") + "color", primary ? Ink : Milk);
            var style = Style(state == "hover" ? fill.Lightened(.14f) : state == "pressed" ? fill.Darkened(.1f) : fill, 7,
                primary ? Gold : Edge);
            style.ContentMarginTop = style.ContentMarginBottom = primary ? 9 : 6;
            style.ContentMarginLeft = style.ContentMarginRight = 9;
            b.AddThemeStyleboxOverride(state, style);
        }
        b.Pressed += action;
        row.AddChild(b);
        return b;
    }
    void Refresh()
    {
        Cancel();
        home = battle?.Layouts[0] ?? new(City);
        rival = battle?.Layouts[1] ?? new(run.Rival.City);
        Clear(top); Clear(shelf); Clear(footer);
        cards.Clear(); stored.Clear();
        info = Canvas(top, DrawHud);
        ActionButton(top, "Fit  F", Fit, 65);
        if (Planning)
        {
            if (City.CanDesign)
                ActionButton(top, "Reset layout", () => Apply(City.Design(Opening.Default)), 110);
            fight = ActionButton(top, "Fight   ›", Fight, 122, true);
        }
        else if (Playing)
        {
            ActionButton(top, "Pause", Pause, 82).Text = paused ? "Resume" : "Pause";
            ActionButton(top, speed + "×", Speed, 58);
            ActionButton(top, "Finish", Finish, 90, true);
        }
        else
        {
            ActionButton(top, "Replay", Replay);
            ActionButton(top, run.City.Over ? "New run" : "Continue", Continue, 114, true);
        }
        Canvas(top, _ => { }, 0, 9);
        shelf.Visible = Planning;
        footer.Visible = Planning;
        if (Planning)
        {
            DrawShelf();
            Canvas(footer, _ => { }, 0, 8);
            reserve = Canvas(footer, DrawReserve);
            if (City.CanDesign) ActionButton(footer, "Move land", PickLand, 101);
            ActionButton(footer, "Rotate  R", Rotate);
            ActionButton(footer, "Store", StoreHeld, 70);
            ActionButton(footer, "Sell", SellHeld, 65);
            ActionButton(footer, "Undo", Undo, 70);
            Canvas(footer, _ => { }, 0, 8);
        }
        Redraw();
    }
    void DrawShelf()
    {
        Clear(shelf);
        cards.Clear();
        Canvas(shelf, _ => { }, 0, 8);
        var tabs = new VBoxContainer { CustomMinimumSize = new(163, 0), Alignment = BoxContainer.AlignmentMode.Center };
        shelf.AddChild(tabs);
        void Tab(Shelf kind)
        {
            bool active = !showLand && category == kind;
            ActionButton(tabs, $"{kind}   {City.Offers(kind).Count()}/{City.Capacity(kind)}", () =>
            {
                category = kind;
                showLand = false;
                DrawShelf(); Redraw();
            }, 160, active);
        }
        showLand &= City.Expansion.Length > 0;
        Tab(Shelf.Buildings);
        Tab(Shelf.Upgrades);
        if (City.Expansion.Length > 0)
            ActionButton(tabs, "Expand   •   free", () => { showLand = true; DrawShelf(); Redraw(); }, 160, showLand);
        if (showLand)
        {
            foreach (var piece in City.Expansion) Card(null, piece);
        }
        else
        {
            for (int i = 0; i < City.Capacity(category); i++)
            {
                var offer = City.Offers(category).FirstOrDefault(o => o.Slot == i);
                if (offer != null) Card(offer, null);
                else Canvas(shelf, s =>
                {
                    s.Box(0, 4, s.W, s.H - 8, CardFill.Darkened(.18f), 7, CardFill);
                    s.Center(s.W / 2, s.H / 2, "Sold", 13, Dim);
                });
            }
            var roll = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
            shelf.AddChild(roll);
            Canvas(roll, s => s.Center(s.W / 2, 15, category.ToString().ToUpperInvariant(), 11, Dim, true), 29, 113);
            ActionButton(roll, $"Reroll   {City.Price(category)}g", () => Apply(City.Roll(category)), 113);
            Canvas(roll, s => s.Center(s.W / 2, 15, $"{City.Gold}g left", 14, Gold, true), 29, 113);
        }
        Canvas(shelf, _ => { }, 0, 8);
    }

    void Card(Offer? offer, string? piece)
    {
        var card = Canvas(shelf, s => DrawCard(s, offer, piece));
        cards.Add((card, offer, piece));
    }
    void Redraw()
    {
        if (root == null) return;
        QueueRedraw(); map.QueueRedraw(); overlay.QueueRedraw(); hints.QueueRedraw(); info?.QueueRedraw();
        if (Planning) { reserve?.QueueRedraw(); foreach (var card in cards) card.Card.QueueRedraw(); }
    }
    public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, Size), Ink);
    void Save()
    {
        if (replay) return;
        try { saves.Save(run); }
        catch (Exception e) { Note("Autosave failed. Check free disk space."); GD.PrintErr(e); }
    }
    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && run != null) Save();
    }
    void Fit() { pan = default; zoom = 1; Preview(); Redraw(); }
    void Apply(Edit edit)
    {
        if (!Planning) return;
        if (edit.Next == null) { Note(edit.Error); Redraw(); return; }
        undo.Push(City);
        run = run with { City = edit.Next };
        notice = "";
        Refresh(); Save();
    }
    void Undo()
    {
        if (Planning && undo.TryPop(out var previous))
        {
            run = run with { City = previous };
            Refresh(); Save(); Note("Last change undone.");
        }
    }
    void Fight()
    {
        if (!Planning) return;
        if (Holding) { Note("Place or cancel your selection first."); return; }
        run = run.Commit();
        Save();
        battle = run.Recover();
        paused = false; elapsed = 0; undo.Clear(); notice = "";
        Fit(); Refresh();
    }
    void Pause() { if (Playing) { paused = !paused; Refresh(); Save(); } }
    void Speed() { if (Playing) { speed = speed == 4 ? 1 : speed * 2; Refresh(); } }
    void Finish() { if (Playing) { battle!.Finish(); Settle(); } }
    void Settle()
    {
        if (!replay) run = run.Settle(battle!);
        replay = false; paused = true; Save(); Refresh();
    }
    void Replay()
    {
        if (run.Result == null) return;
        replay = true; paused = false; elapsed = 0;
        battle = run.Replay();
        Refresh();
    }
    void Continue()
    {
        if (run.Result == null || Playing) return;
        run = run.City.Over ? Campaign.Start(City.Seed + 1, Guid.NewGuid().ToString("N"), library) : run.Continue(library);
        battle = null; category = Shelf.Buildings; showLand = City.Expansion.Length > 0; reservePage = 0; notice = "";
        Refresh(); Fit(); Save();
    }
    public override void _Process(double delta)
    {
        if (expiry > 0 && (expiry -= delta) <= 0) { notice = ""; Redraw(); }
        if (!Playing || paused || Tour) return;
        elapsed += delta * Battle.Hz * speed;
        if (elapsed < 1) return;
        while (elapsed >= 1 && Playing)
        {
            elapsed--;
            battle!.Step();
            if (!replay) run = run with { Tick = battle.Tick };
            if (battle.Result != null) Settle();
            else if (battle.Tick % 30 == 0) Save();
        }
        Redraw();
    }
}
