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
    private PanelContainer _resultsPanel = null!;
    private Label _resultsBody = null!;
    private BattlePlaybackSession? _session;
    private readonly BattleResultsPresentationState _resultsState = new();

    [Signal] public delegate void PauseToggledEventHandler();
    [Signal] public delegate void StepRequestedEventHandler();
    [Signal] public delegate void SpeedChangedEventHandler(int speedIndex);
    [Signal] public delegate void RestartRequestedEventHandler();
    [Signal] public delegate void ExitToPreviewRequestedEventHandler();
    [Signal] public delegate void ExitToCityRequestedEventHandler();

    public void Bind(BattlePlaybackSession session)
    {
        _session = session;
        _resultsState.Reset();
    }

    public void Clear()
    {
        _session = null;
        _resultsState.Reset();
        _resultsPanel.Visible = false;
    }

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
        _playerHq = MkLabel("Player HQ");
        _enemyHq = MkLabel("Enemy HQ");
        _timer = MkLabel("0:00");
        _units = MkLabel("Units 0 / 0");
        _gold = MkLabel("Gold 0 / 0");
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
        controls.AddChild(MkButton("Pause", () => EmitSignal(SignalName.PauseToggled)));
        controls.AddChild(MkButton("Step", () => EmitSignal(SignalName.StepRequested)));
        controls.AddChild(MkButton("S−", () => ChangeSpeed(-1)));
        _speedLabel = MkLabel("1×");
        controls.AddChild(_speedLabel);
        controls.AddChild(MkButton("S+", () => ChangeSpeed(1)));
        controls.AddChild(MkButton("Restart", () => EmitSignal(SignalName.RestartRequested)));
        controls.AddChild(MkButton("Preview", () => EmitSignal(SignalName.ExitToPreviewRequested)));
        controls.AddChild(MkButton("City", () => EmitSignal(SignalName.ExitToCityRequested)));
        root.AddChild(bottom);

        _resultsPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _resultsPanel.AddToGroup("map_ui");
        CityBuilderUiLayout.ApplyTopCenterInset(_resultsPanel, 52f, new Vector2(440, 220));
        var resultVBox = new VBoxContainer();
        resultVBox.AddChild(new Label { Text = "Battle results" });
        _resultsBody = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        resultVBox.AddChild(_resultsBody);
        var resultActions = new HBoxContainer();
        resultActions.AddChild(MkButton("Restart", () => EmitSignal(SignalName.RestartRequested)));
        resultActions.AddChild(MkButton("Inspect", OnInspectBattlefield));
        resultActions.AddChild(MkButton("Preview", () => EmitSignal(SignalName.ExitToPreviewRequested)));
        resultActions.AddChild(MkButton("City", () => EmitSignal(SignalName.ExitToCityRequested)));
        resultVBox.AddChild(resultActions);
        _resultsPanel.AddChild(resultVBox);
        root.AddChild(_resultsPanel);
    }

    public void Refresh(BattlePlaybackSession session)
    {
        _session = session;
        var frame = session.Combat.Current;
        var playerHq = FindHq(frame, BattleSide.Player);
        var enemyHq = FindHq(frame, BattleSide.Enemy);
        _playerHq.Text = playerHq is not null
            ? $"Player HQ {(int)playerHq.Hp}/{(int)playerHq.MaxHp}"
            : "Player HQ —";
        _enemyHq.Text = enemyHq is not null
            ? $"Enemy HQ {(int)enemyHq.Hp}/{(int)enemyHq.MaxHp}"
            : "Enemy HQ —";
        _timer.Text = FormatTime(frame.Time);
        var livingPlayer = frame.Units.Count(u => u.Alive && u.Side == BattleSide.Player);
        var livingEnemy = frame.Units.Count(u => u.Alive && u.Side == BattleSide.Enemy);
        _units.Text = $"Units {livingPlayer} / {livingEnemy}";
        _gold.Text = $"Gold {(int)frame.Resources.PlayerGold} / {(int)frame.Resources.EnemyGold}";
        _speedLabel.Text = $"{session.Controller.PlaybackSpeed:0.##}×";
        if (session.Combat.IsComplete && session.Combat.Result is { } result)
        {
            _timer.Text = $"{FormatTime(result.Duration)} — {result.Outcome} ({result.EndReason})";
            if (_resultsState.ShouldShowPanel(true, result.Ticks)
                && _resultsState.TryPresent(true, result.Ticks))
                PopulateResults(result, playerHq, enemyHq);
            _resultsPanel.Visible = _resultsState.ShouldShowPanel(true, result.Ticks);
        }
        else
        {
            _resultsState.Reset();
            _resultsPanel.Visible = false;
        }
    }

    private void OnInspectBattlefield()
    {
        _resultsState.Dismiss();
        _resultsPanel.Visible = false;
    }

    private void PopulateResults(BattleResult result, BattleBuilding? playerHq, BattleBuilding? enemyHq)
    {
        var playerDeaths = result.UnitDeaths.Count(d => d.Side == BattleSide.Player);
        var enemyDeaths = result.UnitDeaths.Count(d => d.Side == BattleSide.Enemy);
        _resultsBody.Text =
            $"Outcome: {result.Outcome} ({result.EndReason})\n" +
            $"Duration: {FormatTime(result.Duration)} (tick {result.Ticks})\n" +
            $"Spawns: {result.PlayerSpawned} / {result.EnemySpawned}\n" +
            $"Unit deaths: {playerDeaths} / {enemyDeaths}\n" +
            $"Buildings destroyed: {result.PlayerDestroyedIds.Length} / {result.EnemyDestroyedIds.Length}\n" +
            $"HQ HP: {(playerHq is null ? "—" : $"{(int)playerHq.Hp}/{(int)playerHq.MaxHp}")} / " +
            $"{(enemyHq is null ? "—" : $"{(int)enemyHq.Hp}/{(int)enemyHq.MaxHp}")}\n" +
            $"Gold remaining: {(int)result.PlayerEndGold} / {(int)result.EnemyEndGold}\n" +
            $"Loot earned: {(int)result.Loot}";
    }

    private static BattleBuilding? FindHq(BattleFrame frame, BattleSide side)
    {
        foreach (var building in frame.Buildings)
        {
            if (building.Side == side && BuildingCatalog.IsHeadquartersKind(building.Kind))
                return building;
        }

        return null;
    }

    private void ChangeSpeed(int delta)
    {
        if (_session is null) return;
        if (delta < 0) _session.Controller.DecreaseSpeed();
        else _session.Controller.IncreaseSpeed();
        EmitSignal(SignalName.SpeedChanged, _session.Controller.SpeedIndex);
        _speedLabel.Text = $"{_session.Controller.PlaybackSpeed:0.##}×";
    }

    private static Label MkLabel(string text) => new() { Text = text };

    private static Button MkButton(string text, Action action)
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