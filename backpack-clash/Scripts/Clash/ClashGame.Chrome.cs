using BackpackClash.Simulation.PrototypeA;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.Clash;

public partial class ClashGame
{
    private static readonly Color Ink = new("101c27"), Paper = new("f9f2d9"), Muted = new("a5bac1"),
        Gold = new("f3c367"), Mint = new("75e4c3"), Red = new("ff8978"), Panel = new("192d39"),
        Edge = new("38535e"), Blue = new("8ec8ff"), Active = new("295257");
    private static readonly Rect2 Board = new(228, 64, 744, 590);

    private void Box(float x, float y, float w, float h, Color fill, Color? stroke = null)
    {
        var rect = new Rect2(x, y, w, h);
        DrawRect(rect, fill);
        if (stroke is { } color) DrawRect(rect, color, false, 1, true);
    }

    private void Text(string text, float x, float y, int size = 15, Color? color = null, float width = -1,
        HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        var font = ThemeDB.FallbackFont;
        while (width > 0 && size > 11 && font.GetStringSize(text, fontSize: size).X > width) size--;
        DrawString(font, new(x, y), text, alignment, width, size, color ?? Paper);
    }

    private void Center(string text, float x, float y, float width, int size = 15, Color? color = null) =>
        Text(text, x, y, size, color, width, HorizontalAlignment.Center);

    private bool Button(string title, float x, float y, float w, float h, Action onClick,
        bool selected = false, bool primary = false, int size = 15)
    {
        var rect = new Rect2(x, y, w, h);
        _buttons.Add((rect, onClick));
        bool hover = rect.HasPoint(_mouse);
        Color fill = primary ? Gold : selected ? Active : Panel;
        Box(x, y, w, h, hover ? fill.Lightened(0.13f) : fill, hover || primary ? Gold : selected ? Mint : Edge);
        Center(title, x + 5, y + h / 2 + size * 0.34f, w - 10, size, primary ? Ink : selected ? Mint : Paper);
        return hover;
    }

    private void Notice(string text, Color color)
    {
        Box(245, 604, 710, 36, Ink, color);
        Center(text, 254, 628, 692, 15, color);
    }

    private static string Strategy(Rival rival) => rival switch
    {
        Rival.Citadel => "Ranged", Rival.Legion => "Elite", Rival.Guild => "Economy",
        Rival.Siege => "Siege", _ => "Swarm"
    };

    private void DrawMenu()
    {
        // A little island on the atlas, separate from the hidden opposition.
        for (int i = 0; i < 16; i++)
            Box(0, i * 45, 1280, 45, Ink.Lerp(Panel, i / 18f));
        _center = new(4, 4);
        _pan = Vector2.Zero;
        _size = 44;
        for (int d = 0; d < 17; d++)
        for (int x = 0; x <= 8; x++)
        {
            int y = d - x;
            if (y is < 0 or > 8 || d < 2 || d > 14 || x - y > 6 || y - x > 6) continue;
            Tile(new(x, y), x + y < 4 || x < 2 || y < 2 ? "forest" : x > 6 ? "fertile" : "grass", true, false);
        }
        Icon("keep", At(3, 3), 1.65f, Mint);
        Icon("farm", At(3, 6), 1.12f, Mint);
        Icon("barracks", At(6, 3), 1.3f, Mint);
        Icon("temple", At(6, 6), 1.2f, Mint);
        Text("PROTOTYPE   A2      /      BUILDCRAFT", 72, 81, 16, Mint);
        Text("Backpack Clash", 68, 148, 57, Paper);
        Text("Fit a city. Equip your army. Break the enemy Keep.", 72, 190, 20, Gold);
        Text("Win five battles before five defeats.", 72, 590, 21);
        Text("Plan at your own pace. Your city persists between rounds.", 72, 625, 16, Muted);
        Text("Rivals build in secret. Both armies march on one field.", 72, 651, 16, Muted);
        Box(703, 45, 523, 625, Ink, Edge);
        Text("Match setup", 735, 93, 26);
        Text("MAP SEED", 735, 131, 14, Gold);
        void Choice(ClashMatch next) { _choice = next; _message = ""; _confirm = false; }
        uint[] seeds = [17, 42, 91];
        for (int i = 0; i < seeds.Length; i++)
        {
            var seed = seeds[i];
            Button(seed.ToString(), 735 + 155 * i, 143, 148, 38, () => Choice(_choice with { Seed = seed }), _choice.Seed == seed);
        }
        Text("OPPONENT", 735, 217, 14, Gold);
        foreach (var rival in Enum.GetValues<Rival>())
            Button(Strategy(rival), 735 + 93 * (int)rival, 229, 86, 38,
                () => Choice(_choice with { Rival = rival }), _choice.Rival == rival, size: 14);
        Text("DIFFICULTY", 735, 295, 14, Gold);
        foreach (var level in Enum.GetValues<Difficulty>())
            Button(level.ToString(), 735 + 155 * (int)level, 305, 148, 38,
                () => Choice(_choice with { Difficulty = level }), level == _choice.Difficulty);
        Text("OPENING    /    EDITABLE DEMOS ON SECOND ROW", 735, 368, 14, Gold);
        foreach (var opening in Enum.GetValues<Opening>())
            Button(opening == Opening.Empty ? "Keep only" : opening.ToString(), 735 + 155 * ((int)opening % 3), 378 + 38 * ((int)opening / 3), 148, 33,
                () => Choice(_choice with { Opening = opening }), opening == _choice.Opening);
        Text(_choice.Opening switch
        {
            Opening.Midgame => "Two Smiths, a Mill and a larger rival. All editable.",
            Opening.Empty => "Build from scratch with 102 gold and one free sector.",
            Opening.Twins => "Twin Barracks. Compare poison waves with armored elites.",
            Opening.Volley => "Long-range blasts, piercing bolts and a shield line.",
            Opening.Orchard => "Tax a fertile Farm to fund rams and charging cavalry.",
            _ => "A supplied Barracks and 60 gold. Pick a free item first."
        }, 735, 477, 15, Muted, 458);
        Button(_confirm ? "Replace save & start" : "Start match", 735, 497, 458, 50, () => Start(false), primary: true, size: 19);
        if (_load.Run is { } saved)
            Button($"Resume   /   {ClashMatch.FromRun(saved).Rival}   ·   {saved.Wins}W  {saved.Losses}L   ·   {saved.Phase}",
                735, 559, 458, 42, () => Start(true));
        Text(_message.Length > 0 ? _message : "A2 saves separately. The bottom row opens editable demos.", 735, 636, 15,
            _message.Length > 0 ? Red : Muted, 458);
    }
}
