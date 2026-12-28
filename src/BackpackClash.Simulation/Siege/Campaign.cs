using System.Text.Json;
using System.Text.Json.Serialization;
using static BackpackClash.Simulation.Siege.Rules;

namespace BackpackClash.Simulation.Siege;

public enum Phase { Planning, Battle, Results }
public enum Outcome { Undecided, Victory, Defeat, Draw }

/// <summary>Frozen inputs plus a single clock are enough to reconstruct either battle or results.</summary>
public sealed class Campaign
{
    private const string Version = "castle-siege-b2:plan2:cpu2:replay2";
    private sealed record Save(string Version, Settings Settings, int Round, Kingdom Player, Kingdom Cpu,
        Phase Phase, int Tick);
    private static readonly JsonSerializerOptions Json = new() { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    public Settings Settings { get; }
    public Kingdom Player { get; private set; }
    public Kingdom Cpu { get; private set; }
    public Phase Phase { get; private set; }
    public int Round { get; private set; } = 1;
    public int Tick { get; private set; }
    public Front Home { get; private set; } = null!;
    public Front Away { get; private set; } = null!;
    public Outcome Outcome { get; private set; }
    public int HomeLife => Math.Max(0, Player.Life - (Phase == Phase.Results ? Home.Loss : 0));
    public int AwayLife => Math.Max(0, Cpu.Life - (Phase == Phase.Results ? Away.Loss : 0));
    private readonly Stack<Kingdom> _history = [];
    public bool CanUndo => Phase == Phase.Planning && _history.Count > 0;

    public Campaign(Settings settings)
    {
        Settings = settings;
        Player = Scenarios.Start(settings);
        Cpu = Scenarios.Start(settings, true);
    }

    public bool Edit(Func<Kingdom, Kingdom> action, bool continuation = false)
    {
        if (Phase != Phase.Planning) return false;
        var next = action(Player);
        if (next == Player) return false;
        if (!continuation || _history.Count == 0) _history.Push(Player);
        Player = next;
        return true;
    }

    public void Undo()
    {
        if (CanUndo) Player = _history.Pop();
    }

    public bool Commit()
    {
        if (Phase != Phase.Planning || !new Ledger(Player).Legal || !new Ledger(Cpu).Legal) return false;
        _history.Clear();
        Home = new(Player, Cpu, Round);
        Away = new(Cpu, Player, Round);
        Phase = Phase.Battle;
        Settle();
        return true;
    }

    public void Step()
    {
        if (Phase != Phase.Battle) return;
        Home.Step();
        Away.Step();
        Tick++;
        Settle();
    }

    private void Settle()
    {
        if (Home.Result == Finish.Fighting || Away.Result == Finish.Fighting) return;
        Phase = Phase.Results;
        if (Round < Rounds && HomeLife > 0 && AwayLife > 0) return;
        Outcome = Compare(Player.Life - Home.Loss, Cpu.Life - Away.Loss);
    }

    // Compare unclamped remaining health, so simultaneous defeats credit overkill.
    internal static Outcome Compare(int home, int away)
    {
        int margin = home - away;
        return margin == 0 ? Outcome.Draw : margin > 0 ? Outcome.Victory : Outcome.Defeat;
    }

    private static Kingdom Restore(Front field, int life) => field.Land with
    {
        Allowance = Budget,
        Walls = BasicWalls,
        Life = life,
        City = [.. field.Land.City.Select(b => b with { Scar = b.Kind != Site.Keep && field.Health(b) == 0, PaidStone = 0, New = false })]
    };

    public bool Next()
    {
        if (Phase != Phase.Results || Outcome != Outcome.Undecided) return false;
        Player = Restore(Home, HomeLife);
        Cpu = Scenarios.Plan(Restore(Away, AwayLife), Settings, ++Round);
        Tick = 0;
        Phase = Phase.Planning;
        return true;
    }

    public string Capture() => JsonSerializer.Serialize(new Save(Version, Settings, Round, Player, Cpu, Phase, Tick), Json);

    public static Campaign Load(string json)
    {
        var s = JsonSerializer.Deserialize<Save>(json, Json);
        if (s == null || s.Version != Version || s.Round is < 1 or > Rounds ||
            s.Tick is < 0 or > Seconds * TickRate || !Enum.IsDefined(s.Phase) ||
            !Enum.IsDefined(s.Settings.Scenario) || !Enum.IsDefined(s.Settings.Opponent) || !Enum.IsDefined(s.Settings.Level))
            throw new InvalidDataException("Unknown Castle Siege save.");
        var game = new Campaign(s.Settings);
        foreach (var k in new[] { s.Player, s.Cpu })
        {
            bool player = ReferenceEquals(k, s.Player);
            bool emptyAllowed = player && s.Settings.Seasons == 0 && s.Round == 1 && s.Phase == Phase.Planning;
            if (!k.Map.SequenceEqual(player ? game.Player.Map : game.Cpu.Map) ||
                (k.City.IsEmpty ? !emptyAllowed : k.City[0].Kind != Site.Keep) ||
                k.Allowance < 0 || k.Allowance > (s.Round == 1 && s.Settings.Seasons <= 1 ? Opening : Budget) || k.Walls is < 0 or > BasicWalls || k.Life is <= 0 or > Crown)
                throw new InvalidDataException("Invalid kingdom.");
            var seen = new HashSet<int>();
            int id = 0;
            foreach (var b in k.City)
            {
                var spec = b.Kind.Spec();
                if (b.Id != ++id || id > 1 && b.Kind == Site.Keep || b.Rotation is < 0 or > 3 ||
                    b.First < 0 || b.First > spec.Capacity || b.Second < 0 || b.Second > spec.Capacity ||
                    b.Second > 0 && b.Kind is not (Site.Smith or Site.Barracks) ||
                    b.PaidStone < 0 || b.PaidStone > (b.Kind.Barrier() ? 1 : spec.Stone) ||
                    b.Cells.Any(c => !c.Inside() || c.X < Strip || !seen.Add(c.Index()) ||
                        k.GroundAt(c) != Ground.Grass && k.GroundAt(c) != spec.Node && !(b.Kind == Site.Barricade && k.GroundAt(c) == Ground.Bridge)) ||
                    spec.Yield > 0 && b.Count(k) == 0)
                    throw new InvalidDataException("Invalid building.");
            }
            if (k.City.Count(b => b.Kind.Barrier()) > WallLimit || k.City.Count(b => b.Kind.Tower()) > TowerLimit ||
                k.City.Where(b => b.New).Sum(b => b.Kind.Spec().Cost) + k.Allowance !=
                    (s.Round == 1 && s.Settings.Seasons <= 1 ? Opening : Budget) ||
                k.City.Count(b => b.New && b.Kind.Barrier() && b.PaidStone == 0) + k.Walls != BasicWalls)
                throw new InvalidDataException("Invalid construction grant.");
            if (k.Posts.Any(p => !Troops.Contains(p.Unit) || p.Cells.Any(c => !c.Inside() || p.Attack != (c.X < Strip))))
                throw new InvalidDataException("Invalid orders.");
        }
        game.Round = s.Round;
        game.Player = s.Player;
        game.Cpu = s.Cpu;
        if (!new Ledger(game.Cpu).Legal) throw new InvalidDataException("Invalid opponent.");
        if (s.Phase != Phase.Planning)
        {
            if (!game.Commit()) throw new InvalidDataException("Invalid commitment.");
            for (int i = 0; i < s.Tick; i++) game.Step();
        }
        if (s.Phase != game.Phase || s.Tick != game.Tick) throw new InvalidDataException("Invalid playback.");
        return game;
    }
}
