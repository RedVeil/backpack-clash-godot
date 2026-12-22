using BackpackClash.Battlefield;
using BackpackClash.Simulation.SandCombat;
using BackpackClash.Simulation.Sides;
using BackpackClash.Simulation.Sim;
using Godot;

namespace BackpackClash.UI;

public partial class BattlePlaybackUi : CanvasLayer
{
    public Button FoodToggle { get; private set; } = null!;
    public Label FoodInfo { get; private set; } = null!;
    private Label _mode = null!;
    private Label _title = null!;
    private Button _continue = null!;
    private Button _inspect = null!;
    private Button _reopen = null!;
    private HBoxContainer _transport = null!;
    private Label _complete = null!;
    private Button _pause = null!;
    private readonly List<Button> _debugButtons = [];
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

    [Signal] public delegate void ContinueRequestedEventHandler();
    [Signal] public delegate void FinishRequestedEventHandler();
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
        _resultsBody.TooltipText = "";
        _mode.Text = session.IsRunBattle ? "Run battle" : "Debug sandbox";
        foreach (var button in _debugButtons) button.Visible = !session.IsRunBattle;
        _continue.Visible = session.IsRunBattle;
        _reopen.Visible = false;
        _inspect.Text = "Inspect battlefield";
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
        CityBuilderUiLayout.ApplyTopCenterInset(top, 8f, new Vector2(840, 40));
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 16);
        top.AddChild(topRow);
        topRow.Alignment = BoxContainer.AlignmentMode.Center;
        _mode = MkLabel("");
        _mode.AddThemeColorOverride("font_color", new Color("ffcd75"));
        topRow.AddChild(_mode);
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
        FoodToggle = new Button { Name = "BattleFood", ToggleMode = true };
        FoodToggle.AddToGroup("map_ui");
        topRow.AddChild(FoodToggle);
        root.AddChild(top);
        FoodInfo = new Label { Name = "BattleSupply", Visible = false,
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        FoodInfo.AddThemeConstantOverride("outline_size", 6);
        CityBuilderUiLayout.ApplyTopCenterInset(FoodInfo, 53, new Vector2(940, 30));
        root.AddChild(FoodInfo);

        var bottom = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        bottom.AddToGroup("map_ui");
        CityBuilderUiLayout.ApplyBottomCenterInset(bottom, 12f, new Vector2(520, 48));
        var controls = new HBoxContainer();
        controls.AddThemeConstantOverride("separation", 8);
        bottom.AddChild(controls);
        controls.Alignment = BoxContainer.AlignmentMode.Center;
        _transport = new HBoxContainer();
        _transport.AddThemeConstantOverride("separation", 8);
        controls.AddChild(_transport);
        _complete = MkLabel("Battle complete");
        controls.AddChild(_complete);
        _pause = MkButton("Pause", () => EmitSignal(SignalName.PauseToggled));
        _transport.AddChild(_pause);
        _transport.AddChild(MkButton("Step", () => EmitSignal(SignalName.StepRequested)));
        _transport.AddChild(MkButton("S−", () => ChangeSpeed(-1)));
        _speedLabel = MkLabel("1×");
        _transport.AddChild(_speedLabel);
        _transport.AddChild(MkButton("S+", () => ChangeSpeed(1)));
        _transport.AddChild(MkButton("Finish Battle", () => EmitSignal(SignalName.FinishRequested)));
        _reopen = MkButton("Show results", () =>
        {
            _resultsState.Reset();
            if (_session is not null) Refresh(_session);
        });
        controls.AddChild(_reopen);
        AddDebugActions(controls);
        root.AddChild(bottom);

        _resultsPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _resultsPanel.AddToGroup("map_ui");
        CityBuilderUiLayout.ApplyTopCenterInset(_resultsPanel, 92f, new Vector2(510, 260));
        var background = new StyleBoxFlat { BgColor = new Color("19222bf9"), BorderColor = new Color("596977") };
        background.SetBorderWidthAll(1);
        background.SetCornerRadiusAll(10);
        background.SetContentMarginAll(18);
        _resultsPanel.AddThemeStyleboxOverride("panel", background);
        var resultVBox = new VBoxContainer();
        resultVBox.AddThemeConstantOverride("separation", 12);
        _title = MkLabel("");
        _title.AddThemeFontSizeOverride("font_size", 24);
        _title.AddThemeColorOverride("font_color", new Color("ffcd75"));
        resultVBox.AddChild(_title);
        _resultsBody = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        resultVBox.AddChild(_resultsBody);
        var resultActions = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        resultActions.AddThemeConstantOverride("separation", 12);
        _inspect = MkButton("Inspect battlefield", OnInspectBattlefield);
        resultActions.AddChild(_inspect);
        _continue = MkButton("Continue to next round", () => EmitSignal(SignalName.ContinueRequested));
        resultActions.AddChild(_continue);
        AddDebugActions(resultActions);
        resultVBox.AddChild(resultActions);
        _resultsPanel.AddChild(resultVBox);
        root.AddChild(_resultsPanel);
    }

    private void AddDebugActions(HBoxContainer controls)
    {
        foreach (var button in new[]
        {
            MkButton("Restart", () => EmitSignal(SignalName.RestartRequested)),
            MkButton("Preview", () => EmitSignal(SignalName.ExitToPreviewRequested)),
            MkButton("City", () => EmitSignal(SignalName.ExitToCityRequested)),
        })
        {
            _debugButtons.Add(button);
            controls.AddChild(button);
        }
    }

    public void Refresh(BattlePlaybackSession session)
    {
        if (session != _session) return;
        _pause.Text = session.Controller.Paused ? "Resume" : "Pause";
        _transport.Visible = !session.Combat.IsComplete;
        _complete.Visible = session.Combat.IsComplete;
        _reopen.Visible = session.Combat.IsComplete && _resultsState.IsDismissed;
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
            _timer.Text = $"{FormatTime(result.Duration)} · {Outcome(result)}";
            if (_resultsState.ShouldShowPanel(true, result.Ticks)
                && _resultsState.TryPresent(true, result.Ticks))
                PopulateResults(result, session.SettledRun);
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
        _reopen.Visible = true;
        _resultsPanel.Visible = false;
    }

    private static string Outcome(BattleResult result) => result.Outcome switch
    {
        "win" => "Victory", "loss" => "Defeat", _ => "Draw",
    };

    private static string DescribeChanges(IReadOnlyList<string> ids) => ids.Count switch
    {
        0 => "None",
        <= 3 => string.Join(", ", ids),
        _ => $"{string.Join(", ", ids.Take(2))} and {ids.Count - 2} more",
    };

    private void PopulateResults(BattleResult result, RunState? run)
    {
        _title.Text = $"{Outcome(result)}   ·   {FormatTime(result.Duration)}";
        var playerDeaths = result.UnitDeaths.Count(d => d.Side == BattleSide.Player);
        var enemyDeaths = result.UnitDeaths.Count(d => d.Side == BattleSide.Enemy);
        var opponent = run?.Commitment?.Opponent.Source switch
        {
            OpponentSource.Recorded => "Recorded opponent",
            OpponentSource.Scripted => "Scripted opponent",
            OpponentSource.Mirror => "Mirror fallback",
            _ => "Opponent",
        };
        _resultsBody.Text =
            $"Your forces / {opponent}\n" +
            $"Units spawned    {result.PlayerSpawned} / {result.EnemySpawned}\n" +
            $"Units killed    {enemyDeaths} / {playerDeaths}\n" +
            $"Buildings destroyed    {result.EnemyDestroyedIds.Length} / {result.PlayerDestroyedIds.Length}\n\n" +
            $"Gold remaining  {result.PlayerEndGold}     Loot  {result.Loot}";
        if (run?.Settlement is not { } settlement)
        {
            _resultsBody.Text += $"     Enemy gold  {result.EnemyEndGold}\n" +
                $"Tick {result.Ticks}   ·   {result.EndReason}   ·   Run unchanged";
            return;
        }

        _resultsBody.Text += $"     Stipend  {settlement.Stipend}\n" +
            $"{(run.Over ? "Final" : "Next round")} gold  {settlement.NextGold}\n" +
            $"Wins  {run.Wins}/{run.Config.WinsToEnd}     Losses  {run.Losses}/{run.Config.LossesToEnd}" +
            (result.Outcome == "draw" ? "    Draw counts as a loss" : "") +
            $"\nNew scars    {DescribeChanges(settlement.NewlyScarred)}" +
            $"\nRecovered    {DescribeChanges(settlement.Recovered)}";
        _resultsBody.TooltipText = string.Join("\n", settlement.NewlyScarred.Select(id => $"Scarred  {id}")
            .Concat(settlement.Recovered.Select(id => $"Recovered  {id}")));
        _continue.Text = run.Over ? "Start new run" : "Continue to next round";
        if (!run.Over) return;
        _inspect.Text = "Inspect final battlefield";
        _title.Text = $"Run {(run.EndReason == RunEnd.WinCap ? "victory" : "defeat")}";
        _resultsBody.Text = $"Final battle   {Outcome(result)}   ·   {FormatTime(result.Duration)}\n" + _resultsBody.Text;
        _resultsBody.Text += $"\n\nRounds played  {settlement.Round}     Buildings  {run.City.Buildings.Count}     Tiles owned  {settlement.OwnedTiles}";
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
        var btn = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, MouseFilter = Control.MouseFilterEnum.Stop };
        btn.Pressed += action;
        return btn;
    }

    private static string FormatTime(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalMinutes >= 1 ? $"{(int)t.TotalMinutes}:{t.Seconds:00}" : $"{t.Seconds}.{t.Milliseconds / 100:0}s";
    }
}