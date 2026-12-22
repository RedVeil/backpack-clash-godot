using BackpackClash.Battlefield;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.UI;

public partial class BattlePlaybackUi : CanvasLayer
{
    private Label _playerHq = null!;
    private Label _enemyHq = null!;
    private Label _timer = null!;
    private Label _units = null!;
    private Label _gold = null!;
    private Label _speedLabel = null!;
    private BattlePlaybackSession? _session;

    [Signal] public delegate void PauseToggledEventHandler();
    [Signal] public delegate void StepRequestedEventHandler();
    [Signal] public delegate void SpeedChangedEventHandler(int speedIndex);
    [Signal] public delegate void RestartRequestedEventHandler();
    [Signal] public delegate void ExitToPreviewRequestedEventHandler();
    [Signal] public delegate void ExitToCityRequestedEventHandler();

    public void Bind(BattlePlaybackSession session) => _session = session;

    public void Clear() => _session = null;

    public override void _Ready()
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        CityBuilderUiLayout.ApplyFullRect(root);
        AddChild(root);

        var top = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        top.AddToGroup("map_ui");
        CityBuilderUiLayout.ApplyTopCenterInset(top, 8f, new Vector2(720, 40));
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 16);
        top.AddChild(topRow);
        _playerHq = Label("Player HQ");
        _enemyHq = Label("Enemy HQ");
        _timer = Label("0:00");
        _units = Label("Units 0 / 0");
        _gold = Label("Gold 0 / 0");
        topRow.AddChild(_playerHq);
        topRow.AddChild(_timer);
        topRow.AddChild(_units);
        topRow.AddChild(_gold);
        topRow.AddChild(_enemyHq);
        root.AddChild(top);

        var bottom = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        bottom.AddToGroup("map_ui");
        CityBuilderUiLayout.ApplyBottomCenterInset(bottom, 12f, new Vector2(520, 48));
        var controls = new HBoxContainer();
        controls.AddThemeConstantOverride("separation", 8);
        bottom.AddChild(controls);
        controls.AddChild(MakeButton("Pause", () => EmitSignal(SignalName.PauseToggled)));
        controls.AddChild(MakeButton("Step", () => EmitSignal(SignalName.StepRequested)));
        controls.AddChild(MakeButton("S−", () => ChangeSpeed(-1)));
        _speedLabel = Label("1×");
        controls.AddChild(_speedLabel);
        controls.AddChild(MakeButton("S+", () => ChangeSpeed(1)));
        controls.AddChild(MakeButton("Restart", () => EmitSignal(SignalName.RestartRequested)));
        controls.AddChild(MakeButton("Preview", () => EmitSignal(SignalName.ExitToPreviewRequested)));
        controls.AddChild(MakeButton("City", () => EmitSignal(SignalName.ExitToCityRequested)));
        root.AddChild(bottom);
    }

    public void Refresh(BattlePlaybackSession session)
    {
        _session = session;
        var frame = session.Combat.Current;
        var cfg = session.PreparedBattle.Config;
        var playerHq = frame.Buildings.FirstOrDefault(b => b.Side == BattleSide.Player && BuildingCatalog.IsHeadquartersKind(b.Kind));
        var enemyHq = frame.Buildings.FirstOrDefault(b => b.Side == BattleSide.Enemy && BuildingCatalog.IsHeadquartersKind(b.Kind));
        _playerHq.Text = playerHq.Alive || playerHq.MaxHp > 0
            ? $"Player HQ {(int)playerHq.Hp}/{(int)playerHq.MaxHp}"
            : "Player HQ —";
        _enemyHq.Text = enemyHq.Alive || enemyHq.MaxHp > 0
            ? $"Enemy HQ {(int)enemyHq.Hp}/{(int)enemyHq.MaxHp}"
            : "Enemy HQ —";
        _timer.Text = FormatTime(frame.Time);
        var livingPlayer = frame.Units.Count(u => u.Alive && u.Side == BattleSide.Player);
        var livingEnemy = frame.Units.Count(u => u.Alive && u.Side == BattleSide.Enemy);
        _units.Text = $"Units {livingPlayer} / {livingEnemy}";
        _gold.Text = $"Gold {(int)frame.Resources.PlayerGold} / {(int)frame.Resources.EnemyGold}";
        _speedLabel.Text = $"{session.Controller.PlaybackSpeed:0.##}×";
        if (session.Combat.IsComplete && session.Combat.Result is { } result)
            ShowResults(result);
    }

    private void ShowResults(BattleResult result)
    {
        _timer.Text = $"{FormatTime(result.Duration)} — {result.Outcome} ({result.EndReason})";
    }

    private void ChangeSpeed(int delta)
    {
        if (_session is null) return;
        if (delta < 0) _session.Controller.DecreaseSpeed();
        else _session.Controller.IncreaseSpeed();
        EmitSignal(SignalName.SpeedChanged, _session.Controller.SpeedIndex);
        _speedLabel.Text = $"{_session.Controller.PlaybackSpeed:0.##}×";
    }

    private static Label Label(string text) => new() { Text = text };

    private static Button MakeButton(string text, Action action)
    {
        var btn = new Button { Text = text, MouseFilter = Control.MouseFilterEnum.Stop };
        btn.Pressed += action;
        return btn;
    }

    private static string FormatTime(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalMinutes >= 1 ? $"{(int)t.TotalMinutes}:{t.Seconds:00}" : $"{t.Seconds}.{t.Milliseconds / 100:0}s";
    }
}