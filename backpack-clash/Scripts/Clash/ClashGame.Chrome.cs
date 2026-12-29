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

    private Race? _enemyRace;
    private Commander? _enemyLeader;
    private static Color Livery(Race race) => race switch
    {
        Race.Orks => new("d79561"), Race.Dwarves => new("9ec4ec"), _ => Mint
    };
    private static string Homeland(Race race) => race switch
    {
        Race.Orks => "Hunter Camps feed fast, fragile hordes. Leave forests and open land intact. Send boar cavalry around a melee screen.",
        Race.Dwarves => "Mines turn rock into gold. Cluster Foundries, Mushroom Farms and slow, durable troops around them. Bombard distant Keeps.",
        _ => "Build Houses near fertile Farms, Markets and military sites. Support your infantry with archers, cavalry and siege."
    };

    private void DrawMenu()
    {
        var army = _choice.Player!;
        var leader = Armies.Leader(army.Commander);
        var accent = Livery(army.Race);
        for (int i = 0; i < 16; i++) Box(0, i * 45, 1280, 45, Ink.Lerp(Panel, i / 18f));
        Text("BACKPACK CLASH     /     PROTOTYPE A3", 46, 49, 16, Gold);
        Text(army.Race.ToString(), 42, 114, 55, accent);
        Text(army.Race switch
        {
            Race.Orks => "Wilderness  /  Boar Riders  /  Ironclads",
            Race.Dwarves => "Industry  /  Hammerers  /  Field Guns",
            _ => "Settlements  /  Pikemen  /  Mounted Archers"
        }, 47, 147, 18, Paper);
        _center = new(4, 4);
        _pan = Vector2.Zero;
        _size = 32;
        for (int d = 0; d < 17; d++)
        for (int x = 0; x <= 8; x++)
        {
            int y = d - x;
            if (y is < 0 or > 8 || d < 2 || d > 14 || x - y > 6 || y - x > 6) continue;
            Tile(new(x, y), x + y < 4 || x < 2 || y < 2 ? army.Race == Race.Dwarves ? "rock" : "forest"
                : x > 6 ? army.Race == Race.Dwarves ? "mineral" : "fertile" : "grass", true, false);
        }
        Icon("keep", At(3, 3), 1.18f, accent);
        Icon(Armies.Cards(army)[0], At(3, 6), .94f, accent);
        Icon(army.Race switch { Race.Orks => "pens", Race.Dwarves => "forge", _ => "house" }, At(6, 3), 1.05f, accent);
        Icon(army.Race switch { Race.Orks => "drum", Race.Dwarves => "mine", _ => "temple" }, At(6, 6), .9f, accent);
        Wrap(Homeland(army.Race), 48, 449, 471);
        Box(42, 514, 486, 145, Ink, Edge);
        Box(42, 514, 4, 145, accent);
        Text(leader.Name, 63, 546, 22, accent);
        Wrap(leader.Perk, 63, 574, 443);
        Text(leader.Cost, 63, 640, 15, Red, 443);
        Text("Win five battles before five defeats. Plan at your own pace.", 44, 688, 15, Muted);

        Box(558, 24, 690, 672, Ink, Edge);
        void Choice(ClashMatch next) { _choice = next; _message = ""; _confirm = false; }
        void Row<T>(IEnumerable<T> choices, int y, Func<T,string> title, Func<T,bool> selected, Action<T> act)
        {
            var list = choices.ToArray();
            float w = 640f / list.Length;
            for (int i = 0; i < list.Length; i++)
            {
                var value = list[i];
                Button(title(value), 586 + i*w, y, w-7, 34, () => act(value), selected(value));
            }
        }
        Text("YOUR RACE    /    COMMANDER", 587, 55, 14, Gold);
        Row(Enum.GetValues<Race>(), 66, r => r.ToString(), r => r == army.Race,
            r => Choice(_choice with { Player = new(r, Armies.For(r)[0].Id) }));
        Row(Armies.For(army.Race), 107, l => l.Name, l => l.Id == army.Commander,
            l => Choice(_choice with { Player = new(l.Race, l.Id) }));
        Text("RIVAL    /    RACE & COMMANDER", 587, 171, 14, Gold);
        Row<Race?>([null, Race.Humans, Race.Orks, Race.Dwarves], 182, r => r?.ToString() ?? "Random",
            r => _enemyRace == r, r => { _enemyRace = r; _enemyLeader = null; Choice(_choice); });
        if (_enemyRace is { } race)
            Row<Leader?>([null, .. Armies.For(race)], 223, l => l?.Name ?? "Random", l => _enemyLeader == l?.Id,
                l => { _enemyLeader = l?.Id; Choice(_choice); });
        else Text("Random commander from the seeded rival race", 587, 246, 15, Muted);
        Text("RIVAL PLAN    /    DIFFICULTY", 587, 287, 14, Gold);
        Row(Enum.GetValues<Rival>(), 298, Strategy, r => r == _choice.Rival, r => Choice(_choice with { Rival = r }));
        Row(Enum.GetValues<Difficulty>(), 339, d => d.ToString(), d => d == _choice.Difficulty,
            d => Choice(_choice with { Difficulty = d }));
        Text("MAP SEED", 587, 403, 14, Gold);
        Row<uint>([17, 42, 91], 414, s => s.ToString(), s => s == _choice.Seed, s => Choice(_choice with { Seed = s }));
        Text("OPENING    /    EDITABLE EXAMPLES", 587, 478, 14, Gold);
        Row(Enum.GetValues<Opening>(), 489, o => o switch
        {
            Opening.Empty => "Keep only", Opening.Orchard => "Economy", _ => o.ToString()
        }, o => o == _choice.Opening, o => Choice(_choice with { Opening = o }));
        Text(_choice.Opening switch
        {
            Opening.Midgame => "Combined arms, local support and a developed rival.",
            Opening.Empty => "Start from a single Keep, 102 gold and one sector credit.",
            Opening.Twins => "Two infantry lines. Compare mass recruitment with elite training.",
            Opening.Volley => "Explosive ranged fire backed by an elite infantry screen.",
            Opening.Orchard => "Upgraded trade, extra food and an expensive second troop line.",
            _ => "Quick start with food, a supplied army and one free equipment choice."
        }, 587, 553, 15, Muted, 634);
        _choice = _choice with { Enemy = Army.Resolve(_choice.Seed, _enemyRace, _enemyLeader) };
        Button(_confirm ? "Replace save & start" : "Start match    ›", 586, 577, _load.Run == null ? 633 : 303, 52,
            () => Start(false), primary: true, size: 19);
        if (_load.Run is { } saved)
            Button($"Resume   /   {saved.City.Kit!.Army!.Race}    {saved.Wins}W {saved.Losses}L", 899, 577, 320, 52, () => Start(true));
        Text(_message.Length > 0 ? _message : "Offline   ·   One local A3 save   ·   Choose a race to change your roster.",
            587, 665, 15, _message.Length > 0 ? Red : Muted, 633);
    }
}
